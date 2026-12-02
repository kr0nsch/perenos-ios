"""Refresh the downloadable App Store candidate catalog without Apple Account access."""

import argparse
import csv
import io
import json
import sys
import tempfile
import time
from datetime import date, datetime, timezone
from pathlib import Path
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parents[1]
SEED = ROOT / "catalog" / "russian-app-catalog.json"
PUBLISHED_URL = "https://kr0nsch.github.io/perenos-ios/catalog/russian-app-catalog.json"
CANDIDATES_URL = "https://raw.githubusercontent.com/ToXiTy13/RestoreIPA/main/removed_ru_appstore_app_ids.csv"
LOOKUP_URL = "https://itunes.apple.com/lookup"
BATCH_SIZE = 100
# Apple documents an approximate limit of 20 calls per minute.
LOOKUP_INTERVAL = 3.2
MAX_RESPONSE_BYTES = 8 * 1024 * 1024
MAX_APPS = 5000
MAX_INTEGER = 2**63 - 1
APPLE_FIELDS = {
    "bundleId": "bundleId",
    "trackName": "appStoreName",
    "artistName": "developer",
    "version": "version",
    "minimumOsVersion": "minimumOSVersion",
    "primaryGenreName": "appStoreCategory",
}
REFRESHED_FIELDS = (*APPLE_FIELDS.values(), "sizeBytes", "metadataChecked", "storefronts")


def get(url: str) -> bytes:
    request = Request(url, headers={"User-Agent": "Perenos catalog refresh"})
    try:
        with urlopen(request, timeout=30) as response:
            body = response.read(MAX_RESPONSE_BYTES + 1)
    except HTTPError as exc:
        exc.close()
        raise
    if len(body) > MAX_RESPONSE_BYTES:
        raise ValueError(f"Response exceeds the size limit: {url}")
    return body


def positive_integer(value: object) -> int | None:
    if isinstance(value, str) and value.isascii() and value.isdecimal() and len(value) <= 19:
        value = int(value)
    return value if type(value) is int and 0 < value <= MAX_INTEGER else None


def read_catalog(body: bytes) -> dict:
    catalog = json.loads(body)
    if (not isinstance(catalog, dict) or type(catalog.get("schemaVersion")) is not int
            or catalog["schemaVersion"] != 1 or not isinstance(catalog.get("lastChecked"), str)
            or not isinstance(catalog.get("source"), dict)):
        raise ValueError("Invalid catalog header")
    if date.fromisoformat(catalog["lastChecked"]).isoformat() != catalog["lastChecked"]:
        raise ValueError("Invalid catalog check date")
    apps = catalog.get("apps")
    if not isinstance(apps, list) or not 1 <= len(apps) <= MAX_APPS:
        raise ValueError("Invalid catalog app count")

    ids = set()
    for app in apps:
        if not isinstance(app, dict):
            raise ValueError("Invalid catalog entry")
        app_id = app.get("appId")
        storefronts = app.get("storefronts")
        if (type(app_id) is not int or positive_integer(app_id) is None or app_id in ids
                or not all(isinstance(app.get(key), str) and app[key].strip() for key in ("name", "family", "category"))
                or not isinstance(storefronts, dict)
                or type(storefronts.get("ru")) is not bool):
            raise ValueError(f"Invalid or duplicate catalog entry: {app_id}")
        ids.add(app_id)
        app["storefronts"] = {"ru": storefronts["ru"]}
        if app.pop("metadataStorefront", "ru") != "ru":
            app.pop("metadataChecked", None)
    return catalog


def read_published_catalog() -> dict | None:
    try:
        return read_catalog(get(PUBLISHED_URL))
    except HTTPError as exc:
        if exc.code != 404:
            raise
        return None


def read_candidates(body: bytes) -> dict[int, dict]:
    rows = csv.DictReader(io.StringIO(body.decode("utf-8-sig"), newline=""), strict=True)
    if rows.fieldnames is None or not {"app_id", "name", "category", "src"}.issubset(rows.fieldnames):
        raise ValueError("Unexpected candidate CSV columns")

    apps = {}
    for row in rows:
        if None in row or any(value is None for value in row.values()):
            raise ValueError(f"Invalid candidate CSV row: {rows.line_num}")
        app_id = positive_integer(row["app_id"].strip())
        name = row["name"].strip()
        if app_id is None or not name:
            raise ValueError(f"Invalid candidate CSV row: {rows.line_num}")
        apps.setdefault(app_id, {
            "appId": app_id,
            "name": name,
            "family": name,
            "category": row["category"].strip() or "other",
            "appStoreUrl": f"https://apps.apple.com/app/id{app_id}",
            "evidence": row["src"].strip(),
        })
    if not 1 <= len(apps) <= MAX_APPS:
        raise ValueError("Invalid upstream candidate count")
    return apps


def merge_candidates(seed: dict, previous: dict | None, candidates: dict[int, dict]) -> dict[int, dict]:
    apps = {app_id: dict(app) for app_id, app in candidates.items()}
    prefer_previous_metadata = previous is not None and previous["lastChecked"] >= seed["lastChecked"]
    if previous is not None:
        apps.update((app["appId"], dict(app)) for app in previous["apps"])

    for curated in seed["apps"]:
        app_id = curated["appId"]
        historical = apps.get(app_id, {})
        app = {**historical, **curated}
        for key in REFRESHED_FIELDS:
            value = historical.get(key)
            if value is not None and (app.get(key) is None or prefer_previous_metadata):
                app[key] = value
        apps[app_id] = app
    if len(apps) > MAX_APPS:
        raise ValueError("Merged catalog exceeds the app limit")
    return apps


def lookup_batch(app_ids: list[int]) -> dict[int, dict]:
    requested = set(app_ids)
    query = urlencode({"id": ",".join(map(str, app_ids)), "country": "ru", "entity": "software", "limit": 200}, safe=",")
    body = json.loads(get(f"{LOOKUP_URL}?{query}"))
    results = body.get("results") if isinstance(body, dict) else None
    if not isinstance(results, list) or type(body.get("resultCount")) is not int or body["resultCount"] != len(results):
        raise ValueError("Invalid Apple lookup response for the Russian storefront")

    matches = {}
    for item in results:
        app_id = positive_integer(item.get("trackId")) if isinstance(item, dict) else None
        if app_id not in requested or app_id in matches:
            raise ValueError(f"Unexpected Apple lookup result for the Russian storefront: {app_id}")
        matches[app_id] = item
    return matches


def refresh(seed: dict, previous: dict | None, candidates: dict[int, dict], checked: str) -> dict:
    apps = merge_candidates(seed, previous, candidates)
    ids = sorted(apps)
    matches = {}
    for start in range(0, len(ids), BATCH_SIZE):
        if start:
            time.sleep(LOOKUP_INTERVAL)
        matches.update(lookup_batch(ids[start:start + BATCH_SIZE]))
    if not matches and any(app.get("storefronts", {}).get("ru") for app in apps.values()):
        raise ValueError("Apple returned no results for any previously listed candidate in Russia")

    for app_id, app in apps.items():
        item = matches.get(app_id)
        app["storefronts"] = {"ru": item is not None}
        if item is None:
            continue
        for source, field in APPLE_FIELDS.items():
            if isinstance(value := item.get(source), str) and value.strip():
                app[field] = value.strip()
        if (size := positive_integer(item.get("fileSizeBytes"))) is not None:
            app["sizeBytes"] = size
        app["metadataChecked"] = checked

    listed = len(matches)
    return {
        **seed,
        "lastChecked": checked,
        "source": {
            **seed["source"],
            "upstreamCandidates": len(candidates),
            "currentlyListedInRussia": listed,
            "notListedInRussia": len(apps) - listed,
        },
        "apps": [apps[app_id] for app_id in ids],
    }


def write_catalog(path: Path, catalog: dict) -> None:
    body = (json.dumps(catalog, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    if len(body) > MAX_RESPONSE_BYTES:
        raise ValueError("Catalog exceeds the size limit")
    path.parent.mkdir(parents=True, exist_ok=True)
    file = tempfile.NamedTemporaryFile(dir=path.parent, delete=False)
    temporary = Path(file.name)
    try:
        with file:
            file.write(body)
        temporary.chmod(0o644)
        temporary.replace(path)
    finally:
        temporary.unlink(missing_ok=True)


def update(output: Path) -> int:
    try:
        if output.resolve() == SEED.resolve():
            raise ValueError("Choose a separate output path for the refreshed catalog")
        seed = read_catalog(SEED.read_bytes())
        previous = read_published_catalog()
        write_catalog(output, previous if previous is not None else seed)
    except (OSError, ValueError) as exc:
        print(f"Cannot establish a catalog snapshot: {exc}", file=sys.stderr)
        return 2

    try:
        candidates = read_candidates(get(CANDIDATES_URL))
        checked = datetime.now(timezone.utc).date().isoformat()
        catalog = refresh(seed, previous, candidates, checked)
        write_catalog(output, catalog)
    except (OSError, ValueError, csv.Error) as exc:
        print(f"Catalog refresh failed; publishing the saved snapshot: {exc}", file=sys.stderr)
        return 1

    print(f"Checked {len(catalog['apps'])} Russian App Store candidates on {checked}.")
    return 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    sys.exit(update(parser.parse_args().output))
