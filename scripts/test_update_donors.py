import json
import tempfile
import unittest
from contextlib import redirect_stderr
from io import StringIO
from pathlib import Path
from unittest.mock import patch

import update_donors as donors


def donation(donation_id, username="Ivan", amount=100, currency="RUB",
             created_at="2026-01-05 10:00:00", message=None):
    return {"id": donation_id, "username": username, "amount": amount,
            "currency": currency, "created_at": created_at, "message": message}


def parsed(donation_id, **kwargs):
    return donors.parse_donation(donation(donation_id, **kwargs))


class ParseTests(unittest.TestCase):
    def test_valid_donation(self):
        self.assertEqual(
            {"id": 7, "name": "Ivan", "amount": 100, "currency": "RUB",
             "date": "2026-01-05", "message": None},
            parsed(7))

    def test_numeric_string_amount_and_fraction(self):
        self.assertEqual(150.5, parsed(1, amount="150.50")["amount"])
        self.assertEqual(150, parsed(1, amount=150.0)["amount"])

    def test_rejects_invalid_fields(self):
        self.assertIsNone(donors.parse_donation(donation(0)))
        self.assertIsNone(donors.parse_donation(donation("7")))
        self.assertIsNone(donors.parse_donation(donation(1, amount=0)))
        self.assertIsNone(donors.parse_donation(donation(1, amount=-5)))
        self.assertIsNone(donors.parse_donation(donation(1, amount="abc")))
        self.assertIsNone(donors.parse_donation(donation(1, amount=True)))
        self.assertIsNone(donors.parse_donation(donation(1, amount=float("inf"))))
        self.assertIsNone(donors.parse_donation(donation(1, currency="rub")))
        self.assertIsNone(donors.parse_donation(donation(1, currency="US")))
        self.assertIsNone(donors.parse_donation(donation(1, created_at="2026-13-01 00:00:00")))
        self.assertIsNone(donors.parse_donation(donation(1, created_at="2026-01-01")))
        self.assertIsNone(donors.parse_donation("not a dict"))

    def test_anonymous_and_empty_names(self):
        self.assertIsNone(parsed(1, username=None)["name"])
        self.assertIsNone(parsed(1, username="  \x00 ")["name"])

    def test_sanitize_text(self):
        self.assertEqual("a b c", donors.sanitize_text("  a\x00b\n c  ", 60))
        self.assertEqual("abc", donors.sanitize_text("abcdef", 3))


class AggregateTests(unittest.TestCase):
    def test_per_currency_totals_and_newest_message(self):
        previous = donors.aggregate(None, [parsed(1, message="old"), parsed(2, username=None, amount=50)])
        state = donors.aggregate(previous, [parsed(3, amount=200, currency="USD", message="new"),
                                            parsed(4, amount=50, message="")])
        ivan, anonymous = state["donors"]
        self.assertEqual("Ivan", ivan["name"])
        self.assertEqual(3, ivan["donations"])
        self.assertEqual({"RUB": 150, "USD": 200}, ivan["totals"])
        self.assertEqual("new", ivan["message"])
        self.assertIsNone(anonymous["name"])
        self.assertEqual(1, anonymous["donations"])
        self.assertIsNone(anonymous["message"])
        self.assertEqual(4, state["lastDonationId"])
        self.assertEqual("2026-01-05", state["lastDonationAt"])
        self.assertEqual({"donors": 2, "donations": 4, "totalsByCurrency": {"RUB": 200, "USD": 200}},
                         state["summary"])

    def test_anonymous_donations_merge_without_messages(self):
        state = donors.aggregate(None, [parsed(1, username=None, message="hi"),
                                        parsed(2, username=None, message="there")])
        self.assertEqual(1, len(state["donors"]))
        self.assertIsNone(state["donors"][0]["message"])
        self.assertEqual(2, state["donors"][0]["donations"])

    def test_deterministic_sort(self):
        state = donors.aggregate(None, [
            parsed(1, username="Bob"), parsed(2, username="Alice"),
            parsed(3, username="Bob", created_at="2026-01-06 10:00:00"),
            parsed(4, username=None),
        ])
        self.assertEqual(["Bob", None, "Alice"], [d["name"] for d in state["donors"]])
        self.assertEqual(donors.render_json(state), donors.render_json(donors.aggregate(None, [
            parsed(4, username=None), parsed(3, username="Bob", created_at="2026-01-06 10:00:00"),
            parsed(2, username="Alice"), parsed(1, username="Bob"),
        ])))

    def test_empty_state(self):
        self.assertEqual(donors.empty_state(), donors.aggregate(None, []))


class FetchTests(unittest.TestCase):
    def pages(self, mapping, last_page):
        def fetch(page, token):
            return mapping[page], last_page
        return fetch

    def test_incremental_newest_first_stops_at_known_page(self):
        mapping = {1: [donation(9), donation(8), donation(7)],
                   2: [donation(6), donation(5), donation(4)],
                   3: [donation(3), donation(2), donation(1)]}
        with (patch.object(donors, "donation_page", side_effect=self.pages(mapping, 3)) as fetch,
              patch.object(donors.time, "sleep") as sleep):
            result = donors.fetch_new_donations("token", 5)
        self.assertEqual([6, 7, 8, 9], [d["id"] for d in result])
        self.assertEqual([1, 2, 3], [call.args[0] for call in fetch.call_args_list])
        self.assertEqual(2, sleep.call_count)
        sleep.assert_called_with(donors.PAGE_INTERVAL)

    def test_incremental_oldest_first_walks_from_last_page(self):
        mapping = {1: [donation(1), donation(2), donation(3)],
                   2: [donation(4), donation(5), donation(6)],
                   3: [donation(7), donation(8), donation(9)]}
        with (patch.object(donors, "donation_page", side_effect=self.pages(mapping, 3)) as fetch,
              patch.object(donors.time, "sleep")):
            result = donors.fetch_new_donations("token", 5)
        self.assertEqual([6, 7, 8, 9], [d["id"] for d in result])
        self.assertEqual([1, 2, 3], [call.args[0] for call in fetch.call_args_list])

    def test_single_known_page(self):
        with (patch.object(donors, "donation_page", side_effect=self.pages({1: [donation(2)]}, 1)) as fetch,
              patch.object(donors.time, "sleep") as sleep):
            self.assertEqual([], donors.fetch_new_donations("token", 5))
        self.assertEqual(1, fetch.call_count)
        sleep.assert_not_called()

    def test_full_fetch_reads_all_pages(self):
        mapping = {1: [donation(3)], 2: [donation(2)], 3: [donation(1)]}
        with (patch.object(donors, "donation_page", side_effect=self.pages(mapping, 3)),
              patch.object(donors.time, "sleep")):
            result = donors.fetch_new_donations("token", None)
        self.assertEqual([1, 2, 3], [d["id"] for d in result])

    def test_full_fetch_over_page_cap_fails(self):
        with patch.object(donors, "donation_page", side_effect=self.pages({1: []}, donors.MAX_PAGES + 1)):
            with self.assertRaises(ValueError):
                donors.fetch_new_donations("token", None)

    def test_incremental_over_page_cap_fails(self):
        mapping = {page: [donation(page * 100 + offset) for offset in range(30)]
                   for page in range(1, donors.MAX_PAGES + 2)}
        with (patch.object(donors, "donation_page", side_effect=self.pages(mapping, donors.MAX_PAGES + 1)),
              patch.object(donors.time, "sleep")):
            with self.assertRaises(ValueError):
                donors.fetch_new_donations("token", 0)


class MarkdownTests(unittest.TestCase):
    def test_cells_escape_untrusted_text(self):
        state = donors.aggregate(None, [parsed(1, username="a|b`c[d]<script>")])
        body = donors.render_markdown(state)
        self.assertIn(r"a\|b\`c\[d\]&lt;script>", body)
        self.assertNotIn("<script>", body)

    def test_empty_state_markdown(self):
        body = donors.render_markdown(donors.empty_state())
        self.assertIn("Пока никого", body)
        self.assertNotIn("| Донор |", body)

    def test_totals_formatting(self):
        self.assertEqual("200 RUB + 20 USD", donors.format_totals({"USD": 20, "RUB": 200}))


class UpdateTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        root = Path(self.directory.name)
        self.md = root / "DONORS.md"
        self.json = root / "site" / "donors.json"
        patches = (patch.object(donors, "DONORS_MD", self.md), patch.object(donors, "DONORS_JSON", self.json))
        for item in patches:
            item.start()
            self.addCleanup(item.stop)

    def seed_previous(self, donations):
        state = donors.aggregate(None, donations)
        self.json.parent.mkdir(parents=True, exist_ok=True)
        self.json.write_text(donors.render_json(state), encoding="utf-8", newline="\n")
        self.md.write_text(donors.render_markdown(state), encoding="utf-8", newline="\n")
        return state

    def test_missing_token_is_a_noop(self):
        with patch.object(donors, "donation_page", side_effect=AssertionError("network used")):
            self.assertEqual(0, donors.update(""))
        self.assertFalse(self.md.exists())
        self.assertFalse(self.json.exists())

    def test_soft_fail_preserves_files(self):
        self.seed_previous([parsed(1)])
        before = (self.md.read_bytes(), self.json.read_bytes())
        with (redirect_stderr(StringIO()) as stderr,
              patch.object(donors, "donation_page", side_effect=OSError("boom"))):
            self.assertEqual(1, donors.update("token"))
        self.assertIn("::warning::", stderr.getvalue())
        self.assertEqual(before, (self.md.read_bytes(), self.json.read_bytes()))

    def test_incremental_uses_watermark_and_merges(self):
        self.seed_previous([parsed(1)])
        with (patch.object(donors, "donation_page",
                           side_effect=self.pages({1: [donation(2), donation(1)]}, 1)),
              patch.object(donors.time, "sleep")):
            self.assertEqual(0, donors.update("token"))
        state = json.loads(self.json.read_text(encoding="utf-8"))
        self.assertEqual(2, state["lastDonationId"])
        self.assertEqual(2, state["summary"]["donations"])
        self.assertEqual(1, state["summary"]["donors"])

    def test_corrupt_previous_triggers_full_refetch(self):
        self.json.parent.mkdir(parents=True, exist_ok=True)
        self.json.write_text("not json", encoding="utf-8")
        with patch.object(donors, "fetch_new_donations", return_value=[]) as fetch:
            self.assertEqual(0, donors.update("token"))
        fetch.assert_called_once_with("token", None)

    def test_full_ignores_watermark(self):
        self.seed_previous([parsed(5)])
        with patch.object(donors, "fetch_new_donations", return_value=[]) as fetch:
            self.assertEqual(0, donors.update("token", full=True))
        fetch.assert_called_once_with("token", None)

    def test_no_changes_keeps_bytes(self):
        self.seed_previous([parsed(1)])
        before = (self.md.read_bytes(), self.json.read_bytes())
        with (patch.object(donors, "donation_page", side_effect=self.pages({1: [donation(1)]}, 1)),
              patch.object(donors.time, "sleep")):
            self.assertEqual(0, donors.update("token"))
        self.assertEqual(before, (self.md.read_bytes(), self.json.read_bytes()))

    def pages(self, mapping, last_page):
        def fetch(page, token):
            return mapping[page], last_page
        return fetch


if __name__ == "__main__":
    unittest.main()
