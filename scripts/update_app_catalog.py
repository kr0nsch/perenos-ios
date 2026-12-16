"""Refresh the downloadable App Store candidate catalog without Apple Account access."""

import argparse
import json
import sys
import tempfile
import time
from datetime import date, datetime, timedelta, timezone
from pathlib import Path
from urllib.error import HTTPError
from urllib.parse import urlencode, urlsplit
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parents[1]
SEED = ROOT / "catalog" / "russian-app-catalog.json"
LEGACY_DISCOVERIES = ROOT / "catalog" / "legacy-auto-app-ids.json"
PUBLISHED_URL = "https://kr0nsch.github.io/perenos-ios/catalog/russian-app-catalog.json"
LOOKUP_URL = "https://itunes.apple.com/lookup"
NEW_APPS_URL = "https://itunes.apple.com/ru/rss/newapplications/limit=100/json"
TOP_FREE_APPS_URL = "https://rss.marketingtools.apple.com/api/v2/ru/apps/top-free/100/apps.json"
TOP_FREE_APPS_MIRROR_URL = "https://rss.applemarketingtools.com/api/v2/ru/apps/top-free/100/apps.json"
BATCH_SIZE = 100
# Apple documents an approximate limit of 20 calls per minute.
LOOKUP_INTERVAL = 3.2
MAX_RESPONSE_BYTES = 8 * 1024 * 1024
MAX_APPS = 5000
MAX_OBSERVED_APPS = 1000
OBSERVATION_WINDOW = timedelta(days=14)
CONFIRMATION_INTERVAL = timedelta(minutes=20)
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


def fresh_url(url: str) -> str:
    # A cached miss could otherwise be counted as a second observation.
    separator = "&" if "?" in url else "?"
    return f"{url}{separator}refresh={time.time_ns()}"


def positive_integer(value: object) -> int | None:
    if isinstance(value, str) and value.isascii() and value.isdecimal() and len(value) <= 19:
        value = int(value)
    return value if type(value) is int and 0 < value <= MAX_INTEGER else None


def read_app_ids(apps: list, minimum: int, maximum: int) -> set[int]:
    if not isinstance(apps, list) or not minimum <= len(apps) <= maximum:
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
        app.pop("evidence", None)
        if app.pop("metadataStorefront", "ru") != "ru":
            app.pop("metadataChecked", None)
    return ids


def observation_time(value: object) -> datetime:
    if not isinstance(value, str):
        raise ValueError("Missing observation timestamp")
    parsed = datetime.fromisoformat(value)
    if parsed.utcoffset() != timedelta(0):
        raise ValueError("Observation timestamp must be in UTC")
    return parsed


def read_catalog(body: bytes) -> dict:
    catalog = json.loads(body)
    if (not isinstance(catalog, dict) or type(catalog.get("schemaVersion")) is not int
            or catalog["schemaVersion"] != 1 or not isinstance(catalog.get("lastChecked"), str)):
        raise ValueError("Invalid catalog header")
    if date.fromisoformat(catalog["lastChecked"]).isoformat() != catalog["lastChecked"]:
        raise ValueError("Invalid catalog check date")
    apps = catalog.get("apps")
    ids = read_app_ids(apps, 1, MAX_APPS)
    observed = catalog.get("observedApps", [])
    if ids & read_app_ids(observed, 0, MAX_OBSERVED_APPS):
        raise ValueError("Observation already exists in the catalog")
    for app in observed:
        observation_time(app.get("lastSeenInFeed"))
        last_seen = observation_time(app.get("lastSeenInRussia"))
        first_missing = app.get("firstMissingInRussia")
        if first_missing is not None and observation_time(first_missing) <= last_seen:
            raise ValueError("Missing timestamp predates a live observation")
        if "confirmedMissingInRussia" in app and (
                first_missing is None or observation_time(app["confirmedMissingInRussia"])
                - observation_time(first_missing) < CONFIRMATION_INTERVAL):
            raise ValueError("Missing confirmation requires a separate storefront check")
    discovered = catalog.get("discoveredAppIds", [])
    if (not isinstance(discovered, list) or any(type(app_id) is not int or app_id not in ids for app_id in discovered)
            or len(discovered) != len(set(discovered))):
        raise ValueError("Invalid list of discovered IDs")
    catalog.pop("source", None)
    catalog["summary"] = summarize(apps)
    return catalog


def read_published_catalog() -> dict | None:
    try:
        return read_catalog(get(fresh_url(PUBLISHED_URL)))
    except HTTPError as exc:
        if exc.code != 404:
            raise
        return None


def read_legacy_discoveries() -> set[int]:
    ids = json.loads(LEGACY_DISCOVERIES.read_bytes())
    if (not isinstance(ids, list)
            or any(type(app_id) is not int or positive_integer(app_id) is None for app_id in ids)
            or len(ids) != len(set(ids))):
        raise ValueError("Invalid legacy discovery IDs")
    return set(ids)


def retained_discovery_ids(seed: dict, previous: dict, legacy_ids) -> set[int]:
    return ((set(previous.get("discoveredAppIds", [])) & legacy_ids)
            - {app["appId"] for app in seed["apps"]})


def merge_candidates(seed: dict, previous: dict | None, legacy_ids=frozenset()) -> dict[int, dict]:
    apps = {}
    prefer_previous_metadata = previous is not None and previous["lastChecked"] >= seed["lastChecked"]
    previous_apps = {app["appId"]: app for app in previous["apps"]} if previous is not None else {}

    for curated in seed["apps"]:
        app_id = curated["appId"]
        historical = previous_apps.get(app_id, {})
        app = dict(curated)
        for key in REFRESHED_FIELDS:
            value = historical.get(key)
            if value is not None and (app.get(key) is None or prefer_previous_metadata):
                app[key] = value
        apps[app_id] = app
    for app_id in sorted(retained_discovery_ids(seed, previous or {}, legacy_ids)):
        apps[app_id] = dict(previous_apps[app_id])
    return apps


def summarize(apps: list[dict]) -> dict:
    listed = sum(app["storefronts"]["ru"] for app in apps)
    return {"candidates": len(apps), "currentlyListedInRussia": listed, "notListedInRussia": len(apps) - listed}


def lookup_batch(app_ids: list[int]) -> dict[int, dict]:
    requested = set(app_ids)
    query = urlencode({"id": ",".join(map(str, app_ids)), "country": "ru", "entity": "software", "limit": 200}, safe=",")
    body = json.loads(get(fresh_url(f"{LOOKUP_URL}?{query}")))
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


def discover_ids() -> set[int]:
    found = set()
    for sources in ((NEW_APPS_URL,), (TOP_FREE_APPS_URL, TOP_FREE_APPS_MIRROR_URL)):
        for url in sources:
            try:
                feed = json.loads(get(fresh_url(url)))["feed"]
                if url == NEW_APPS_URL:
                    if not urlsplit(feed["id"]["label"]).path.startswith("/ru/"):
                        raise ValueError("Unexpected storefront in the new apps feed")
                    items = [item["id"]["attributes"]["im:id"] for item in feed["entry"]]
                else:
                    if feed["country"] != "ru":
                        raise ValueError("Unexpected storefront in the top free apps feed")
                    items = [item["id"] for item in feed["results"]]
                ids = {app_id for value in items if (app_id := positive_integer(value)) is not None}
                if not ids:
                    raise ValueError("The feed contains no valid app IDs")
                found.update(ids)
                print(f"Found {len(ids)} IDs in {url}.")
                break
            except (OSError, ValueError, KeyError, TypeError) as exc:
                print(f"::warning::Could not read the Russian App Store feed {url}: {exc}", file=sys.stderr)
    return found


def update_metadata(app: dict, item: dict, checked: str) -> None:
    for source, field in APPLE_FIELDS.items():
        if isinstance(value := item.get(source), str) and value.strip():
            app[field] = value.strip()
    if (size := positive_integer(item.get("fileSizeBytes"))) is not None:
        app["sizeBytes"] = size
    app["metadataChecked"] = checked


def refresh(seed: dict, previous: dict | None, checked: str, feed_ids=(),
            now: datetime | None = None, legacy_ids=frozenset()) -> dict:
    previous = previous or {}
    now = (now or datetime.now(timezone.utc)).replace(microsecond=0)
    timestamp = now.isoformat(timespec="seconds")
    apps = merge_candidates(seed, previous or None, legacy_ids)
    discovered = retained_discovery_ids(seed, previous, legacy_ids)
    observed = {app["appId"]: dict(app) for app in previous.get("observedApps", [])
                if app["appId"] not in apps and observation_time(app["lastSeenInFeed"]) >= now - OBSERVATION_WINDOW}
    new_ids = set(feed_ids) - apps.keys()
    ids = sorted(set(apps) | set(observed) | new_ids)
    previously_listed = {app_id for app_id, app in apps.items() if app["storefronts"]["ru"]}
    observed_listed = {app_id for app_id, app in observed.items() if "firstMissingInRussia" not in app}
    matches = {}
    for start in range(0, len(ids), BATCH_SIZE):
        if start:
            time.sleep(LOOKUP_INTERVAL)
        batch = ids[start:start + BATCH_SIZE]
        batch_matches = lookup_batch(batch)
        expected = (previously_listed | observed_listed).intersection(batch)
        if len(expected) >= 5 and 2 * len(batch_matches.keys() & expected) < len(expected):
            raise ValueError(f"Apple returned too few previously listed apps for the batch starting at {batch[0]}")
        matches.update(batch_matches)
    if previously_listed and not (matches.keys() & previously_listed):
        raise ValueError("Apple returned no results for any previously listed candidate in Russia")

    for app_id, app in apps.items():
        item = matches.get(app_id)
        app["storefronts"] = {"ru": item is not None}
        if item is not None:
            update_metadata(app, item, checked)

    for app_id in sorted(new_ids | observed.keys()):
        record = observed.get(app_id)
        item = matches.get(app_id)
        if item is not None:
            if record is None:
                name = item.get("trackName")
                bundle_id = item.get("bundleId")
                if not isinstance(name, str) or not name.strip() or not isinstance(bundle_id, str) or not bundle_id.strip():
                    continue
                devices = item.get("supportedDevices")
                if isinstance(devices, list) and devices and not any(
                        isinstance(device, str) and device.startswith("iPhone") for device in devices):
                    continue
                released = item.get("releaseDate")
                if isinstance(released, str) and date.fromisoformat(released[:10]) > now.date():
                    continue
                record = {
                    "appId": app_id, "name": name.strip(), "family": name.strip(), "category": "other",
                    "appStoreUrl": f"https://apps.apple.com/ru/app/id{app_id}",
                    "storefronts": {"ru": True}, "lastSeenInFeed": timestamp,
                }
                observed[app_id] = record
            update_metadata(record, item, checked)
            record["lastSeenInRussia"] = timestamp
            record.pop("firstMissingInRussia", None)
            record.pop("confirmedMissingInRussia", None)
        elif record is not None and now > observation_time(record["lastSeenInRussia"]):
            # Store the storefront evidence, not a new public catalog entry.
            # Only the maintained seed can admit a newly reviewed app.
            first_missing = observation_time(record.setdefault("firstMissingInRussia", timestamp))
            if now - first_missing >= CONFIRMATION_INTERVAL:
                record.setdefault("confirmedMissingInRussia", timestamp)
        if record is not None and app_id in new_ids:
            record["lastSeenInFeed"] = timestamp

    refreshed = list(apps.values())
    return {
        **seed,
        "lastChecked": checked,
        "summary": summarize(refreshed),
        "apps": refreshed,
        "observedApps": sorted(observed.values(), key=lambda app: app["lastSeenInFeed"], reverse=True)[:MAX_OBSERVED_APPS],
        "discoveredAppIds": sorted(discovered),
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


def update(output: Path, discover: bool = False) -> int:
    try:
        if output.resolve() == SEED.resolve():
            raise ValueError("Choose a separate output path for the refreshed catalog")
        seed = read_catalog(SEED.read_bytes())
        previous = read_published_catalog()
        legacy_ids = read_legacy_discoveries()
        fallback = seed
        if previous is not None:
            merged = merge_candidates(seed, previous, legacy_ids)
            discovered = retained_discovery_ids(seed, previous, legacy_ids)
            apps = list(merged.values())
            fallback = {
                **seed, "lastChecked": max(seed["lastChecked"], previous["lastChecked"]),
                "apps": apps, "summary": summarize(apps),
            }
            if "discoveredAppIds" in previous:
                fallback["discoveredAppIds"] = sorted(discovered)
            if "observedApps" in previous:
                fallback["observedApps"] = [app for app in previous["observedApps"] if app["appId"] not in merged]
        write_catalog(output, fallback)
    except (OSError, ValueError) as exc:
        print(f"Cannot establish a catalog snapshot: {exc}", file=sys.stderr)
        return 2

    try:
        now = datetime.now(timezone.utc)
        checked = now.date().isoformat()
        catalog = refresh(seed, previous, checked, discover_ids() if discover else (), now, legacy_ids)
        write_catalog(output, catalog)
    except (OSError, ValueError) as exc:
        print(f"Catalog refresh failed; publishing the saved snapshot: {exc}", file=sys.stderr)
        return 1

    print(f"Checked {len(catalog['apps'])} Russian App Store candidates on {checked}.")
    print(f"Tracking {len(catalog['observedApps'])} additional Russian App Store IDs; "
          f"{len(catalog['discoveredAppIds'])} retained legacy discoveries in the published catalog.")
    return 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--discover", action="store_true", help="Follow new and popular iPhone apps in Russia")
    args = parser.parse_args()
    sys.exit(update(args.output, discover=args.discover))
