import json
import tempfile
import unittest
from contextlib import redirect_stderr
from datetime import datetime, timedelta, timezone
from io import StringIO
from pathlib import Path
from unittest.mock import patch
from urllib.error import HTTPError

import update_app_catalog as updater


def snapshot(*apps, checked="2026-11-19"):
    return {"schemaVersion": 1, "lastChecked": checked, "summary": updater.summarize(apps), "apps": list(apps)}


def candidate(app_id, name, **fields):
    return {
        "appId": app_id, "name": name, "family": name, "category": "other",
        "storefronts": {"ru": False}, **fields,
    }


def response(*apps):
    return json.dumps({"resultCount": len(apps), "results": list(apps)}).encode()


class CatalogUpdateTests(unittest.TestCase):
    def test_repeated_lookups_use_distinct_uncached_requests(self):
        with (patch.object(updater, "get", return_value=response()) as get,
              patch.object(updater.time, "time_ns", side_effect=[100, 200])):
            updater.lookup_batch([1])
            updater.lookup_batch([1])
        prefix = f"{updater.LOOKUP_URL}?id=1&country=ru&entity=software&limit=200"
        self.assertEqual([f"{prefix}&refresh=100", f"{prefix}&refresh=200"],
                         [call.args[0] for call in get.call_args_list])

    def test_discovery_reads_russian_feeds_independently(self):
        new_apps = {"feed": {
            "id": {"label": updater.NEW_APPS_URL},
            "entry": [{"id": {"attributes": {"im:id": "123"}}}],
        }}
        foreign = {"feed": {"country": "us", "results": [{"id": "456"}]}}
        with (redirect_stderr(StringIO()),
              patch.object(updater, "get", side_effect=[
                  json.dumps(new_apps).encode(), json.dumps(foreign).encode(), json.dumps(foreign).encode(),
              ])):
            self.assertEqual({123}, updater.discover_ids())

    def test_discovery_uses_the_russian_top_feed_mirror_when_primary_times_out(self):
        top = json.dumps({"feed": {"country": "ru", "results": [{"id": "456"}]}}).encode()
        with (redirect_stderr(StringIO()),
              patch.object(updater, "get", side_effect=[TimeoutError(), TimeoutError(), top]) as get):
            self.assertEqual({456}, updater.discover_ids())
        self.assertTrue(get.call_args.args[0].startswith(updater.TOP_FREE_APPS_MIRROR_URL + "?"))

    def test_discovery_does_not_query_the_mirror_after_primary_success(self):
        top = json.dumps({"feed": {"country": "ru", "results": [{"id": "456"}]}}).encode()
        with (redirect_stderr(StringIO()),
              patch.object(updater, "get", side_effect=[TimeoutError(), top]) as get):
            self.assertEqual({456}, updater.discover_ids())
        self.assertEqual(2, get.call_count)

    def test_discovery_stays_in_observations_after_repeated_misses(self):
        seed = snapshot(candidate(1, "Known", storefronts={"ru": True}))
        listed = {"trackId": 1}
        new_app = {"trackId": 2, "trackName": "New app", "bundleId": "example.new", "version": "1.1"}
        unrelated = {"trackId": 3, "trackName": "iPad app", "bundleId": "example.ipad",
                     "supportedDevices": ["iPad-iPad"]}
        start = datetime(2026, 12, 3, 10, 0, tzinfo=timezone.utc)

        with patch.object(updater, "lookup_batch", return_value={1: listed, 2: new_app, 3: unrelated}):
            found = updater.refresh(seed, None, "2026-12-03", {2, 3, 4}, start)
        self.assertEqual([1], [app["appId"] for app in found["apps"]])
        self.assertEqual([2], [app["appId"] for app in found["observedApps"]])
        found = updater.read_catalog(json.dumps(found).encode())

        with patch.object(updater, "lookup_batch", return_value={1: listed}) as lookup:
            missing = updater.refresh(seed, found, "2026-12-03", set(), start + timedelta(minutes=30))
            early_retry = updater.refresh(seed, missing, "2026-12-03", set(), start + timedelta(minutes=31))
            confirmed = updater.refresh(seed, early_retry, "2026-12-03", set(), start + timedelta(minutes=60))
        lookup.assert_called_with([1, 2])
        self.assertEqual([1], [app["appId"] for app in early_retry["apps"]])
        self.assertNotIn("confirmedMissingInRussia", early_retry["observedApps"][0])
        confirmed = updater.read_catalog(json.dumps(confirmed).encode())
        self.assertEqual([1], [app["appId"] for app in confirmed["apps"]])
        self.assertEqual([], confirmed["discoveredAppIds"])
        observation = confirmed["observedApps"][0]
        self.assertEqual((2, "1.1"), (observation["appId"], observation["version"]))
        self.assertEqual("2026-12-03T10:00:00+00:00", observation["lastSeenInRussia"])
        self.assertEqual("2026-12-03T10:30:00+00:00", observation["firstMissingInRussia"])
        self.assertEqual("2026-12-03T11:00:00+00:00", observation["confirmedMissingInRussia"])

        with patch.object(updater, "lookup_batch", return_value={1: listed, 2: new_app}):
            returned = updater.refresh(seed, confirmed, "2026-12-03", set(), start + timedelta(minutes=90))
            reviewed = updater.refresh(snapshot(*seed["apps"], candidate(2, "Reviewed")), returned,
                                       "2026-12-03", {2}, start + timedelta(minutes=120))
        self.assertNotIn("firstMissingInRussia", returned["observedApps"][0])
        self.assertNotIn("confirmedMissingInRussia", returned["observedApps"][0])
        self.assertEqual([1, 2], [app["appId"] for app in reviewed["apps"]])
        self.assertEqual([], reviewed["observedApps"])
        self.assertEqual([], reviewed["discoveredAppIds"])

    def test_successful_refresh_retains_only_explicit_legacy_ids(self):
        seed = snapshot(candidate(1, "Maintained"), candidate(2, "Reviewed"))
        previous = snapshot(candidate(1, "Maintained"), candidate(2, "Former discovery"),
                            candidate(3, "Preserved legacy"), candidate(4, "Unreviewed legacy"))
        previous["discoveredAppIds"] = [2, 3, 4]
        with patch.object(updater, "lookup_batch", return_value={}) as lookup:
            updated = updater.refresh(seed, previous, "2026-12-03", legacy_ids={2, 3})
        lookup.assert_called_once_with([1, 2, 3])
        self.assertEqual([(1, "Maintained"), (2, "Reviewed"), (3, "Preserved legacy")],
                         [(app["appId"], app["name"]) for app in updated["apps"]])
        self.assertEqual([3], updated["discoveredAppIds"])

    def test_failed_refresh_retains_only_explicit_legacy_ids_and_observations(self):
        seed = snapshot(candidate(1, "Seed"), candidate(3, "New maintained ID"))
        observed = candidate(4, "Observed", storefronts={"ru": True},
                             lastSeenInFeed="2026-11-25T10:00:00+00:00", lastSeenInRussia="2026-11-25T10:00:00+00:00")
        previous = snapshot(candidate(1, "Seed", version="2.0"), candidate(2, "Preserved legacy"),
                            candidate(5, "Unreviewed legacy"), checked="2026-11-25")
        previous.update(discoveredAppIds=[2, 5], observedApps=[observed])
        with tempfile.TemporaryDirectory() as directory:
            seed_path = Path(directory) / "seed.json"
            output = Path(directory) / "catalog.json"
            updater.write_catalog(seed_path, seed)
            with (redirect_stderr(StringIO()), patch.object(updater, "SEED", seed_path),
                  patch.object(updater, "read_legacy_discoveries", return_value={2}),
                  patch.object(updater, "get", side_effect=[json.dumps(previous).encode(), b"invalid"])):
                self.assertEqual(1, updater.update(output))
            retained = updater.read_catalog(output.read_bytes())
        self.assertEqual({1, 2, 3}, {app["appId"] for app in retained["apps"]})
        self.assertEqual("2.0", next(app for app in retained["apps"] if app["appId"] == 1)["version"])
        self.assertEqual("2026-11-25", retained["lastChecked"])
        self.assertEqual([2], retained["discoveredAppIds"])
        self.assertEqual([observed], retained["observedApps"])

    def test_refresh_preserves_metadata_and_only_checks_maintained_candidates(self):
        curated = candidate(1, "Curated name", bundleId="old.app", alias="Local alias", externalVersionId="123")
        historical = candidate(1, "Old name", bundleId="old.app", version="1.2", minimumOSVersion="15.0")
        retained = candidate(2, "Historical app", developer="Historical developer")
        seed = snapshot(curated, retained, candidate(3, "New app"))
        previous = snapshot(historical, candidate(99, "Outside the maintained catalog"), checked="2026-11-25")
        listed = {"trackId": 3, "bundleId": "example.new", "trackName": "New App Store Name", "artistName": "Developer",
                     "version": "2.0", "minimumOsVersion": "16.0", "fileSizeBytes": "123456"}

        with patch.object(updater, "get", return_value=response(listed)) as get:
            updated = updater.refresh(seed, previous, "2026-12-02")

        self.assertEqual(1, get.call_count)
        self.assertRegex(get.call_args.args[0],
                         r"^https://itunes\.apple\.com/lookup\?id=1,2,3&country=ru&entity=software&limit=200&refresh=\d+$")
        first, second, third = updated["apps"]
        self.assertEqual("Curated name", first["name"])
        self.assertEqual("Local alias", first["alias"])
        self.assertEqual("123", first["externalVersionId"])
        self.assertEqual("1.2", first["version"])
        self.assertEqual("15.0", first["minimumOSVersion"])
        self.assertEqual("Historical developer", second["developer"])
        self.assertEqual({"ru": True}, third["storefronts"])
        self.assertEqual("New App Store Name", third["appStoreName"])
        self.assertEqual("16.0", third["minimumOSVersion"])
        self.assertEqual(123456, third["sizeBytes"])
        self.assertEqual("2026-12-02", third["metadataChecked"])
        self.assertEqual({"candidates": 3, "currentlyListedInRussia": 1, "notListedInRussia": 2}, updated["summary"])
        self.assertNotIn("source", updated)

    def test_failed_apple_lookup_leaves_the_published_snapshot(self):
        seed = snapshot(candidate(1, "Seed"), candidate(2, "Previous"))
        previous = snapshot(candidate(1, "Seed"), candidate(2, "Previous"), checked="2026-11-25")
        with tempfile.TemporaryDirectory() as directory:
            seed_path = Path(directory) / "seed.json"
            output = Path(directory) / "site" / "catalog.json"
            updater.write_catalog(seed_path, seed)
            with (redirect_stderr(StringIO()), patch.object(updater, "SEED", seed_path), patch.object(updater.time, "sleep"),
                  patch.object(updater, "BATCH_SIZE", 1),
                  patch.object(updater, "get", side_effect=[json.dumps(previous).encode(), response(), b"invalid"])):
                self.assertEqual(1, updater.update(output))
            self.assertEqual(previous, updater.read_catalog(output.read_bytes()))

    def test_first_deployment_uses_seed_when_apple_fails(self):
        seed = snapshot(candidate(1, "Seed"))
        missing = HTTPError(updater.PUBLISHED_URL, 404, "Not found", {}, None)
        with tempfile.TemporaryDirectory() as directory:
            seed_path = Path(directory) / "seed.json"
            output = Path(directory) / "catalog.json"
            updater.write_catalog(seed_path, seed)
            with (missing, redirect_stderr(StringIO()), patch.object(updater, "SEED", seed_path),
                  patch.object(updater, "get", side_effect=[missing, b"invalid"])):
                self.assertEqual(1, updater.update(output))
            self.assertEqual(seed, updater.read_catalog(output.read_bytes()))

    def test_invalid_published_snapshot_blocks_deployment(self):
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "catalog.json"
            output.write_text("existing output", encoding="utf-8")
            with redirect_stderr(StringIO()), patch.object(updater, "get", return_value=b"{}"):
                self.assertEqual(2, updater.update(output))
            self.assertEqual("existing output", output.read_text(encoding="utf-8"))

    def test_lookup_rejects_mismatched_response_count(self):
        with patch.object(updater, "get", return_value=b'{"resultCount":1,"results":[]}'):
            with self.assertRaisesRegex(ValueError, "Invalid Apple lookup response"):
                updater.lookup_batch([1])

    def test_lookup_rejects_an_empty_storefront_when_previous_apps_were_listed(self):
        seed = snapshot(candidate(1, "Listed", storefronts={"ru": True}))
        with patch.object(updater, "get", return_value=response()), patch.object(updater.time, "sleep"):
            with self.assertRaisesRegex(ValueError, "previously listed candidate"):
                updater.refresh(seed, None, "2026-12-02")

    def test_even_one_incomplete_batch_cannot_hide_most_previously_listed_apps(self):
        seed = snapshot(*(candidate(app_id, "Listed", storefronts={"ru": True}) for app_id in range(1, 8)))
        with (patch.object(updater, "BATCH_SIZE", 5), patch.object(updater.time, "sleep"),
              patch.object(updater, "lookup_batch", side_effect=[{}, {6: {"trackId": 6}, 7: {"trackId": 7}}])):
            with self.assertRaisesRegex(ValueError, "too few previously listed apps"):
                updater.refresh(seed, None, "2026-12-03")

    def test_legacy_snapshot_only_keeps_russian_storefront_flags(self):
        legacy = snapshot(candidate(1, "Candidate", storefronts={"ru": False, "de": True}, evidence="original record",
                                    version="1.2", metadataStorefront="de", metadataChecked="2026-11-18"))
        legacy["source"] = {"name": "historical dataset"}
        parsed = updater.read_catalog(json.dumps(legacy).encode())
        app = parsed["apps"][0]
        self.assertEqual({"ru": False}, app["storefronts"])
        self.assertEqual("1.2", app["version"])
        self.assertNotIn("metadataStorefront", app)
        self.assertNotIn("metadataChecked", app)
        self.assertNotIn("evidence", app)
        self.assertNotIn("source", parsed)

    def test_failed_refresh_does_not_restore_entries_outside_the_maintained_catalog(self):
        seed = snapshot(candidate(1, "Seed"))
        previous = snapshot(candidate(1, "Seed"), candidate(2, "Unmaintained"), checked="2026-11-25")
        with tempfile.TemporaryDirectory() as directory:
            seed_path = Path(directory) / "seed.json"
            output = Path(directory) / "catalog.json"
            updater.write_catalog(seed_path, seed)
            with (redirect_stderr(StringIO()), patch.object(updater, "SEED", seed_path),
                  patch.object(updater, "get", side_effect=[json.dumps(previous).encode(), b"invalid"]) as get):
                self.assertEqual(1, updater.update(output))
            self.assertEqual({**seed, "lastChecked": previous["lastChecked"]},
                             updater.read_catalog(output.read_bytes()))
            self.assertEqual([
                updater.PUBLISHED_URL,
                f"{updater.LOOKUP_URL}?id=1&country=ru&entity=software&limit=200",
            ], [call.args[0].rsplit("refresh=", 1)[0].rstrip("?&") for call in get.call_args_list])
