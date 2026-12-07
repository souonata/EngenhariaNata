import base64
import json
from pathlib import Path
import tempfile
import unittest

from catalog import Catalog, ImageDownloader, main, listing_url
from vision import COMPARE_SCHEMA, MODEL, analyze_gallery, compare_room_pair


PNG = base64.b64decode(
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8"
    "/x8AAwMCAO+jObsAAAAASUVORK5CYII="
)


def listing(**kwargs):
    row = {
        "id": "test-4001001001", "title": "Casa", "town": "Kriens",
        "address": "Endereço de teste", "rent": 3500, "source": "Fonte de teste",
        "url": "https://example.ch/mieten/4001001001/", "propertyType": "Casa",
        "linkStatus": "verified",
    }
    return {**row, **kwargs}


def photo_analysis(fixture="shower"):
    return {
        "description": "Ângulo interno do banheiro",
        "rooms": [{
            "type": "bathroom", "description": "Banheiro com lavatório integrado.",
            "bathFixture": fixture,
        }],
    }


def matching_bathroom(_prompt, schema, _photos):
    if schema is COMPARE_SCHEMA:
        return {"layout": "match", "fixedFittings": "match", "surfaces": "unknown",
                "evidence": "Louça e janela redonda coincidem."}
    return photo_analysis()


class RobotsTests(unittest.TestCase):
    def downloader(self, robots):
        downloader = ImageDownloader()
        downloader.request = lambda *_: robots.encode()
        return downloader

    def test_prefers_more_specific_allow_and_disallow(self):
        downloader = self.downloader(
            "User-agent: *\nDisallow: /media/\nAllow: /media/images/offers/\n"
            "Disallow: /media/images/offers/private/\n",
        )
        self.assertTrue(downloader.allowed("https://example.ch/media/images/offers/a.jpg"))
        self.assertFalse(downloader.allowed("https://example.ch/media/images/other.jpg"))
        self.assertFalse(downloader.allowed("https://example.ch/media/images/offers/private/a.jpg"))

    def test_honors_deny_all_and_selects_explicit_product(self):
        downloader = self.downloader("User-agent: *\nDisallow: /\n")
        self.assertFalse(downloader.allowed("https://example.ch/media/image.jpg"))
        self.assertFalse(downloader.allowed("https://example.ch/"))
        downloader = self.downloader(
            "User-agent: *\nAllow: /\nUser-agent: CASASUICACATALOG\nDisallow: /\n"
            "User-agent: casasuicacatalog\nAllow: /public/\n",
        )
        self.assertFalse(downloader.allowed("https://example.ch/media/image.jpg"))
        self.assertTrue(downloader.allowed("https://example.ch/public/image.jpg"))

    def test_matches_wildcards_and_equivalent_escapes(self):
        downloader = self.downloader(
            "User-agent: *\nDisallow: /*.gif$\nDisallow: /offres/%C3%A9t%C3%A9\n"
            "Allow: /offres/été/public\nDisallow: /offres/été/public\n",
        )
        self.assertFalse(downloader.allowed("https://example.ch/media/image.gif"))
        self.assertTrue(downloader.allowed("https://example.ch/media/image.gif?width=200"))
        self.assertFalse(downloader.allowed("https://example.ch/offres/%c3%a9t%c3%a9/private.jpg"))
        self.assertTrue(downloader.allowed("https://example.ch/offres/%c3%a9t%c3%a9/public.jpg"))


class CatalogTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.root = Path(self.directory.name)
        self.manifest = self.root / "sample.json"
        self.catalog = Catalog(self.root / "private")
        # A harmless ancillary suffix provides distinctive local asset bytes for the storage tests.
        for name in ("angle-1.png", "angle-2.png", "angle-3.png"):
            (self.root / name).write_bytes(PNG + name.encode())
        (self.root / "duplicate.png").write_bytes((self.root / "angle-1.png").read_bytes())

    def test_private_coverage_requires_a_valid_summary(self):
        path = self.catalog.path / "coverage.json"
        self.assertIsNone(self.catalog.coverage())
        path.write_text("invalid JSON")
        self.assertIsNone(self.catalog.coverage())
        path.write_text(json.dumps({"summary": {"organizations": 342}, "agencies": []}))
        self.assertEqual(self.catalog.coverage()["summary"]["organizations"], 342)

    def test_exact_limit_accepted_other_conditions_rejected(self):
        self.catalog.import_row(listing(), self.manifest, None)
        for fields in (
            {"rent": 3500.01}, {"rent": None}, {"rent": True}, {"rentalPeriod": "daily"},
            {"usage": "commercial"}, {"linkStatus": "unchecked"},
        ):
            with self.subTest(fields=fields), self.assertRaises(ValueError):
                self.catalog.import_row(listing(**fields), self.manifest, None)
        self.assertEqual(len(self.catalog.rows()), 1)

    def test_generic_and_expired_links_are_not_listings(self):
        for url in (
            "https://example.ch/", "https://example.ch/de", "https://example.ch/immobilien/mieten/",
            "https://example.ch/mieten/wohnung/ort-kriens/trefferliste?be=5000",
            "https://example.ch/mieten/wohnung/ort-kriens/%74refferliste",
            "https://example.ch/mieten/4001001002?expired=4001001001",
            "javascript:alert(1)",
        ):
            with self.subTest(url=url), self.assertRaises(ValueError):
                listing_url(url)

    def test_reimport_keeps_identity_and_analysis_and_filters_reference_images(self):
        photos = [
            {"path": "angle-1.png"}, {"path": "angle-2.png"}, {"path": "duplicate.png"},
            {"path": "would-fail.png", "illustrative": True},
        ]
        result = self.catalog.import_row(listing(photos=photos), self.manifest, None)
        self.assertEqual(result["photos"], 2)
        self.assertEqual(result["photoErrors"], [])
        self.assertEqual(self.catalog.rows()[0]["analysis"]["status"], "pending")
        self.catalog.analyze_row(result["id"], MODEL, matching_bathroom)
        row = self.catalog.rows()[0]
        saved = row["analysis"]
        self.assertEqual(saved["status"], "ready")
        self.assertEqual(saved["observedRoomCount"], 1)
        self.assertEqual(saved["observedBathroomCount"], 1)
        self.assertEqual(saved["rooms"][0]["bathFixture"], "shower")
        self.assertEqual(len(saved["rooms"][0]["photoIds"]), 2)
        for photo in saved["photos"]:
            self.assertTrue(photo["description"])
            self.assertTrue(self.catalog.photo(photo["url"].split("/")[-1]).is_file())
            self.assertNotIn(str(self.root), json.dumps(photo))
        self.assertIsNone(self.catalog.photo("../catalog.sqlite"))
        result = self.catalog.import_row(
            listing(id="different-id", url=row["url"] + "?utm_campaign=new"), self.manifest, None,
        )
        self.assertEqual(result["id"], row["id"])
        self.assertEqual([current["analysis"] for current in self.catalog.rows()], [saved])

        def unexpected(*args):
            self.fail(f"vision called for unchanged photo set: {args}")

        self.assertEqual(self.catalog.analyze_row(row["id"], MODEL, unexpected), "análise reaproveitada")

        with self.catalog.connect() as connection:
            item = connection.execute("SELECT payload FROM analysis WHERE listing_id=?", (row["id"],)).fetchone()
            reviewed = json.loads(item["payload"])
            reviewed["review"] = {"method": "conferência visual"}
            connection.execute("UPDATE analysis SET payload=? WHERE listing_id=?", (json.dumps(reviewed), row["id"]))
        self.assertEqual(self.catalog.analyze_row(row["id"], "new-model", unexpected), "conferência visual preservada")
        self.assertTrue(self.catalog.rows()[0]["analysis"]["reviewed"])

    def test_photo_error_preserves_previous_asset_and_photo_change_invalidates_analysis(self):
        result = self.catalog.import_row(listing(photos=[{"path": "angle-1.png"}]), self.manifest, None)
        identifier = result["id"]
        self.catalog.analyze_row(identifier, MODEL, matching_bathroom)
        self.catalog.import_row(listing(photos=[{"path": "missing.png"}]), self.manifest, None)
        self.assertEqual(self.catalog.rows()[0]["analysis"]["status"], "ready")
        result = self.catalog.add_photos(identifier, [{"path": str(self.root / "angle-2.png")}])
        self.assertEqual(result["photos"], 2)
        self.assertEqual(self.catalog.rows()[0]["analysis"]["status"], "pending")

    def test_analysis_reuses_valid_checkpoints_after_interruption(self):
        requested = [{"path": "angle-1.png"}, {"path": "angle-2.png"}]
        result = self.catalog.import_row(listing(photos=requested), self.manifest, None)
        identifier = result["id"]
        first_calls = []

        def interrupted(_, schema, photos):
            first_calls.append(photos[0]["id"])
            if len(first_calls) > 1:
                raise RuntimeError("interrupted")
            return matching_bathroom(None, schema, photos)

        with self.assertRaises(RuntimeError):
            self.catalog.analyze_row(identifier, MODEL, interrupted)
        self.assertEqual(self.catalog.rows()[0]["analysis"]["status"], "pending")
        observed_calls = []

        def retry(_, schema, photos):
            if schema is not COMPARE_SCHEMA:
                observed_calls.append(photos[0]["id"])
            return matching_bathroom(None, schema, photos)

        self.catalog.analyze_row(identifier, MODEL, retry)
        self.assertEqual(observed_calls, first_calls[1:])
        self.assertEqual(self.catalog.rows()[0]["analysis"]["status"], "ready")

    def test_cli_import_preserves_catalog_check_date(self):
        self.manifest.write_text(json.dumps({"checkedAt": "07/12/2026", "rows": [listing()]}))
        self.assertEqual(main(["--data-dir", str(self.catalog.path), "import", str(self.manifest)]), 0)
        self.assertEqual(self.catalog.rows()[0]["checkedAt"], "07/12/2026")


class VisionTests(unittest.TestCase):
    def test_bathroom_without_visible_plumbing_keeps_caption_without_counting_a_bathroom(self):
        response = {
            "description": "Cozinha com forno e bancada escura.",
            "rooms": [{"type": "bathroom", "description": "Armários amarelos e parede clara.", "bathFixture": "unknown"}],
        }
        observed = analyze_gallery([{"id": "one"}], lambda *_: response)
        self.assertIsNone(observed["observedBathroomCount"])
        self.assertEqual(observed["photos"][0]["description"], response["description"])

    def test_missing_model_descriptions_fail_before_catalog_update(self):
        files = [{"id": "one"}, {"id": "two"}]
        for invalid in ("1", "Texto quebrado 混合文字 do modelo."):
            with self.subTest(invalid=invalid):
                bad = photo_analysis()
                bad["description"] = invalid
                with self.assertRaises(ValueError):
                    analyze_gallery(files, lambda *_: bad)

    def test_repeated_category_in_a_photo_counts_one_room(self):
        files = [{"id": "one"}]
        result = photo_analysis()
        result["rooms"].append(result["rooms"][0])
        observed = analyze_gallery(files, lambda *_: result)
        self.assertEqual(observed["observedBathroomCount"], 1)
        self.assertEqual(observed["rooms"][0]["photoIds"], ["one"])

    def test_merge_evidenced_angles_and_preserve_bath_features(self):
        files = [{"id": "one"}, {"id": "two"}, {"id": "three"}]
        same = matching_bathroom(None, COMPARE_SCHEMA, files[:2])
        responses = iter([
            photo_analysis("shower"), photo_analysis("tub"),
            same, same,
            photo_analysis("tub"),
            {"layout": "unknown", "fixedFittings": "unknown", "surfaces": "unknown",
             "evidence": "A parede não aparece nos dois ângulos."},
        ])
        result = analyze_gallery(files, lambda *_: next(responses))
        self.assertEqual(result["observedRoomCount"], 1)
        self.assertEqual(result["observedBathroomCount"], 1)
        self.assertEqual(result["rooms"][0]["bathFixture"], "both")
        self.assertEqual(result["rooms"][0]["photoIds"], ["one", "two"])
        self.assertTrue(result["rooms"][1]["possibleDuplicate"])
        self.assertEqual(len(result["photos"]), 3)

    def test_tub_and_shower_over_it_do_not_imply_a_separate_shower(self):
        files = [{"id": "one"}, {"id": "two"}]
        same = matching_bathroom(None, COMPARE_SCHEMA, files)
        responses = iter([photo_analysis("tub"), photo_analysis("shower_over_tub"), same, same])
        result = analyze_gallery(files, lambda *_: next(responses))
        self.assertEqual(result["observedBathroomCount"], 1)
        self.assertEqual(result["rooms"][0]["bathFixture"], "shower_over_tub")

    def test_conflicting_comparison_keeps_both_photos_unmerged(self):
        first, second = {"id": "one"}, {"id": "two"}
        captions = {"one": "Azulejo branco e dois lavatórios.", "two": "Madeira e lavatório redondo."}
        responses = iter([
            matching_bathroom(None, COMPARE_SCHEMA, []),
            {"layout": "unknown", "fixedFittings": "conflict", "surfaces": "conflict",
             "evidence": "Duas cubas retangulares e uma cuba redonda."},
        ])
        self.assertEqual(compare_room_pair(first, second, captions, lambda *_: next(responses))[0], "uncertain")


if __name__ == "__main__":
    unittest.main()
