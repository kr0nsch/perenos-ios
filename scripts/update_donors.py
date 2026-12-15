"""Refresh the DonationAlerts thank-you wall (DONORS.md and site/donors.json)."""

import argparse
import json
import os
import re
import sys
import tempfile
import time
from datetime import date
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parents[1]
DONORS_MD = ROOT / "DONORS.md"
DONORS_JSON = ROOT / "site" / "donors.json"
API_URL = "https://www.donationalerts.com/api/v1/alerts/donations"
DONATE_URL = "https://www.donationalerts.com/r/kr0nsch"
# DonationAlerts allows 60 API requests per minute per application.
PAGE_INTERVAL = 1.0
MAX_PAGES = 100
MAX_RESPONSE_BYTES = 1024 * 1024
NAME_LIMIT = 60
MESSAGE_LIMIT = 140
MAX_DONORS = 200
DATE_PATTERN = re.compile(r"\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}")
CURRENCY_PATTERN = re.compile(r"[A-Z]{3}")
CONTROL_CHARS = re.compile(r"[\x00-\x1f\x7f-\x9f]")


def get_json(url: str, token: str) -> dict:
    request = Request(url, headers={
        "Authorization": f"Bearer {token}",
        "User-Agent": "Perenos donors refresh",
    })
    try:
        with urlopen(request, timeout=30) as response:
            body = response.read(MAX_RESPONSE_BYTES + 1)
    except HTTPError as exc:
        exc.close()
        raise
    if len(body) > MAX_RESPONSE_BYTES:
        raise ValueError(f"Response exceeds the size limit: {url}")
    return json.loads(body)


def donation_page(page: int, token: str) -> tuple[list, int]:
    payload = get_json(f"{API_URL}?page={page}", token)
    items = payload.get("data") if isinstance(payload, dict) else None
    meta = payload.get("meta") if isinstance(payload, dict) else None
    last_page = meta.get("last_page") if isinstance(meta, dict) else None
    if not isinstance(items, list) or type(last_page) is not int or last_page < 1:
        raise ValueError(f"Invalid donations response for page {page}")
    return items, last_page


def normalize_amount(value: float) -> int | float:
    rounded = round(value, 2)
    return int(rounded) if rounded == int(rounded) else rounded


def sanitize_text(value: str, limit: int) -> str:
    return " ".join(CONTROL_CHARS.sub(" ", value).split())[:limit]


def parse_donation(item: object) -> dict | None:
    if not isinstance(item, dict):
        return None
    donation_id = item.get("id")
    if type(donation_id) is not int or donation_id <= 0:
        return None
    amount = item.get("amount")
    if isinstance(amount, str):
        try:
            amount = float(amount)
        except ValueError:
            return None
    if type(amount) not in (int, float) or amount <= 0 or amount != amount or amount == float("inf"):
        return None
    currency = item.get("currency")
    if not isinstance(currency, str) or not CURRENCY_PATTERN.fullmatch(currency):
        return None
    created_at = item.get("created_at")
    if not isinstance(created_at, str) or not DATE_PATTERN.fullmatch(created_at):
        return None
    try:
        day = date.fromisoformat(created_at[:10]).isoformat()
    except ValueError:
        return None
    username = item.get("username")
    name = sanitize_text(username, NAME_LIMIT) if isinstance(username, str) else ""
    message = item.get("message")
    message = sanitize_text(message, MESSAGE_LIMIT) if isinstance(message, str) else ""
    return {
        "id": donation_id,
        "name": name or None,
        "amount": normalize_amount(amount),
        "currency": currency,
        "date": day,
        "message": message or None,
    }


def fetch_new_donations(token: str, watermark: int | None) -> list[dict]:
    first, last_page = donation_page(1, token)
    if watermark is None and last_page > MAX_PAGES:
        raise ValueError(f"Donation history exceeds {MAX_PAGES} pages")
    pages = {1: first}
    if watermark is None:
        sequence = range(1, last_page + 1)
    elif last_page == 1:
        sequence = [1]
    else:
        time.sleep(PAGE_INTERVAL)
        second, _ = donation_page(2, token)
        pages[2] = second

        def page_max(items):
            ids = [d["id"] for d in map(parse_donation, items) if d]
            return max(ids, default=0)

        newest_first = page_max(first) >= page_max(second)
        sequence = range(1, last_page + 1) if newest_first else range(last_page, 0, -1)

    donations = {}
    fetched = 0
    for page in sequence:
        if page not in pages:
            time.sleep(PAGE_INTERVAL)
            items, _ = donation_page(page, token)
            pages[page] = items
        fetched += 1
        if fetched > MAX_PAGES:
            raise ValueError(f"Donation history exceeds {MAX_PAGES} pages")
        parsed = [d for d in map(parse_donation, pages[page]) if d]
        for donation in parsed:
            if watermark is None or donation["id"] > watermark:
                donations[donation["id"]] = donation
        if watermark is not None and (not parsed or all(d["id"] <= watermark for d in parsed)):
            break
    return [donations[key] for key in sorted(donations)]


def empty_state() -> dict:
    return {
        "schemaVersion": 1,
        "lastDonationId": 0,
        "lastDonationAt": None,
        "summary": {"donors": 0, "donations": 0, "totalsByCurrency": {}},
        "donors": [],
    }


def valid_donor(entry: object) -> bool:
    if not isinstance(entry, dict):
        return False
    name, message = entry.get("name"), entry.get("message")
    totals, last_at = entry.get("totals"), entry.get("lastAt")
    count, message_id = entry.get("donations"), entry.get("messageId")
    if name is not None and not isinstance(name, str):
        return False
    if message is not None and not isinstance(message, str):
        return False
    if name is None and message is not None:
        return False
    if type(count) is not int or count <= 0:
        return False
    if message_id is not None and (type(message_id) is not int or message_id <= 0):
        return False
    if not isinstance(last_at, str):
        return False
    try:
        date.fromisoformat(last_at)
    except ValueError:
        return False
    if not isinstance(totals, dict) or not totals:
        return False
    return all(isinstance(cur, str) and CURRENCY_PATTERN.fullmatch(cur)
               and type(value) in (int, float) and value > 0 for cur, value in totals.items())


def load_previous() -> dict | None:
    try:
        state = json.loads(DONORS_JSON.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return None
    if (not isinstance(state, dict) or state.get("schemaVersion") != 1
            or type(state.get("lastDonationId")) is not int or state["lastDonationId"] < 0
            or not isinstance(state.get("donors"), list)
            or not all(valid_donor(entry) for entry in state["donors"])):
        return None
    return state


def aggregate(previous: dict | None, donations: list[dict]) -> dict:
    donors = {}
    for entry in (previous or {}).get("donors", []):
        donors[entry["name"]] = {
            "name": entry["name"],
            "donations": entry["donations"],
            "totals": dict(entry["totals"]),
            "lastAt": entry["lastAt"],
            "message": entry["message"],
            "messageId": entry.get("messageId"),
        }
    last_id = (previous or {}).get("lastDonationId", 0)
    for donation in donations:
        last_id = max(last_id, donation["id"])
        name = donation["name"]
        donor = donors.setdefault(name, {
            "name": name, "donations": 0, "totals": {}, "lastAt": donation["date"],
            "message": None, "messageId": None,
        })
        donor["donations"] += 1
        currency = donation["currency"]
        donor["totals"][currency] = normalize_amount(donor["totals"].get(currency, 0) + donation["amount"])
        donor["lastAt"] = max(donor["lastAt"], donation["date"])
        if name is not None and donation["message"] and donation["id"] > (donor["messageId"] or 0):
            donor["message"] = donation["message"]
            donor["messageId"] = donation["id"]

    ordered = sorted(donors.values(), key=lambda d: (-d["donations"], [-ord(c) for c in d["lastAt"]], d["name"] or ""))
    totals = {}
    for donor in ordered:
        for currency, amount in donor["totals"].items():
            totals[currency] = normalize_amount(totals.get(currency, 0) + amount)
    return {
        "schemaVersion": 1,
        "lastDonationId": last_id,
        "lastDonationAt": max((d["lastAt"] for d in ordered), default=None),
        "summary": {
            "donors": len(ordered),
            "donations": sum(d["donations"] for d in ordered),
            "totalsByCurrency": {cur: totals[cur] for cur in sorted(totals)},
        },
        "donors": ordered[:MAX_DONORS],
    }


def format_totals(totals: dict) -> str:
    return " + ".join(f"{totals[cur]} {cur}" for cur in sorted(totals))


def markdown_cell(value: str) -> str:
    for char in ("\\", "|", "`", "[", "]"):
        value = value.replace(char, f"\\{char}")
    return value.replace("<", "&lt;")


def render_markdown(state: dict) -> str:
    summary = state["summary"]
    lines = [
        "# Доноры «Переноса»",
        "",
        "> Файл обновляется автоматически (workflow `donors.yml`). Не редактируйте вручную.",
        "",
        f"Спасибо всем, кто поддерживает проект! Поддержать: {DONATE_URL}",
        "",
    ]
    if not summary["donations"]:
        lines += ["Пока никого — станьте первым!", ""]
        return "\n".join(lines)
    lines += [
        f"Всего: доноров — {summary['donors']}, пожертвований — {summary['donations']}"
        f" · {format_totals(summary['totalsByCurrency'])}",
        "",
        "| Донор | Пожертвований | Сумма | Последнее |",
        "|---|---:|---|---|",
    ]
    for donor in state["donors"]:
        name = markdown_cell(donor["name"]) if donor["name"] is not None else "Аноним"
        lines.append(f"| {name} | {donor['donations']} | {format_totals(donor['totals'])} | {donor['lastAt']} |")
    lines.append("")
    return "\n".join(lines)


def render_json(state: dict) -> str:
    return json.dumps(state, ensure_ascii=False, indent=2) + "\n"


def write_atomic(path: Path, text: str) -> None:
    body = text.encode("utf-8")
    if path.is_file() and path.read_bytes() == body:
        return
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


def update(token: str, full: bool = False) -> int:
    if not token:
        print("::notice::DONATIONALERTS_TOKEN is not configured; skipping donors refresh.")
        return 0
    try:
        previous = load_previous()
        watermark = None if full or previous is None else previous["lastDonationId"]
        donations = fetch_new_donations(token, watermark)
        state = aggregate(previous, donations)
        write_atomic(DONORS_JSON, render_json(state))
        write_atomic(DONORS_MD, render_markdown(state))
    except (OSError, ValueError) as exc:
        print(f"::warning::Donors refresh failed; keeping the previous list: {exc}", file=sys.stderr)
        return 1
    print(f"Donors: {state['summary']['donors']} donors, {state['summary']['donations']} donations; "
          f"fetched {len(donations)} new.")
    return 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--full", action="store_true", help="Refetch the whole history (after moderating donations)")
    args = parser.parse_args()
    sys.exit(update(os.environ.get("DONATIONALERTS_TOKEN", ""), full=args.full))
