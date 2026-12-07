import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest

from import_listings import GEOGRAPHY, municipality_for, normalize_listing, openimmo_rows


class SourceImportTest(unittest.TestCase):
    def test_official_municipalities_and_postal_aliases(self):
        self.assertEqual(len(GEOGRAPHY['municipalities']), 79)
        self.assertEqual(municipality_for('Obernau', '6012'), 'Kriens')
        self.assertEqual(municipality_for('Littau', '6014'), 'Luzern')
        self.assertEqual(municipality_for('Emmenbrücke', '6020'), 'Emmen')
        self.assertEqual(municipality_for('Honau', '6038'), 'Root')
        self.assertEqual(municipality_for('Kriens', '6010'), 'Kriens')
        self.assertIsNone(municipality_for('Aesch'))
        self.assertIsNone(municipality_for('Aesch', '4147'))
        self.assertIsNone(municipality_for('Kriens LU', '6010', 'NW'))
        self.assertIsNone(municipality_for('Kehrsiten', '6365'))
        self.assertEqual(municipality_for('Kehrsiten', '6365', 'CH-LU'), 'Luzern')

    def test_chf_cap_includes_confirmed_total_and_distinguishes_known_charges(self):
        sample = {
            'id': 'blue/45', 'title': 'Wohnung', 'town': 'Kriens', 'address': '6010 Kriens',
            'source': 'Agency Example', 'net': "3’200", 'charges': 300, 'propertyType': 'Duplex',
        }
        row, reason = normalize_listing(sample, url_template='https://example.ch/listing/{id}')
        self.assertIsNone(reason)
        self.assertEqual(row['rent'], 3500)
        self.assertTrue(row['totalConfirmed'])
        self.assertEqual(row['url'], 'https://example.ch/listing/blue%2F45')
        self.assertEqual(row['propertyType'], 'Duplex')
        self.assertEqual(row['linkStatus'], 'unverified')
        self.assertIsNone(normalize_listing({**sample, 'charges': 301})[0])
        self.assertIsNone(normalize_listing({**sample, 'rent': 3499, 'charges': 301})[0])
        self.assertIsNone(normalize_listing({**sample, 'usage': 'commercial'})[0])
        self.assertIsNone(normalize_listing({**sample, 'currency': 'EUR'})[0])
        pending, _ = normalize_listing({**sample, 'charges': None, 'url': 'https://example.ch/blue'})
        self.assertFalse(pending['totalConfirmed'])
        self.assertEqual(pending['rent'], 3200)
        self.assertEqual(pending['id'], row['id'])

    def test_openimmo_cli_maps_attributes_and_photos_and_excludes_sale_and_removed(self):
        xml = '''<?xml version="1.0" encoding="UTF-8"?>
        <openimmo xmlns="urn:test"><anbieter><firma>Example Real Estate</firma><immobilie>
          <objektkategorie><vermarktungsart MIETE_PACHT="true"/>
            <objektart><haus haustyp="EINFAMILIENHAUS"/></objektart></objektkategorie>
          <geo><strasse>Beispielstrasse</strasse><hausnummer>7</hausnummer><plz>6012</plz>
            <ort>Obernau</ort><land iso_land="CHE"/></geo>
          <preise><warmmiete>3500</warmmiete><nettokaltmiete>3200</nettokaltmiete>
            <nebenkosten>300</nebenkosten><waehrung iso_waehrung="CHF"/></preise>
          <flaechen><wohnflaeche>116</wohnflaeche><anzahl_zimmer>4.5</anzahl_zimmer>
            <anzahl_schlafzimmer>3</anzahl_schlafzimmer><anzahl_badezimmer>2</anzahl_badezimmer></flaechen>
          <freitexte><objekttitel>Haus am Bach</objekttitel><objektbeschreibung>Mit Garten.</objektbeschreibung></freitexte>
          <verwaltung_objekt><verfuegbar_ab>2027-01-15</verfuegbar_ab></verwaltung_objekt>
          <verwaltung_techn><objektnr_extern>12345</objektnr_extern></verwaltung_techn>
          <anhaenge>
            <anhang gruppe="LINKS"><daten><pfad>https://example.ch/listing/12345</pfad></daten></anhang>
            <anhang gruppe="TITELBILD"><daten><pfad>https://images.example.ch/house.jpg</pfad></daten></anhang>
            <anhang gruppe="BILD" location="INTERN"><daten><pfad>room.jpg</pfad></daten></anhang>
            <anhang gruppe="BILD" location="INTERN"><daten><pfad>../elsewhere.jpg</pfad></daten></anhang>
            <anhang gruppe="GRUNDRISS"><daten><pfad>https://images.example.ch/floor-plan.jpg</pfad></daten></anhang>
          </anhaenge>
          </immobilie><immobilie><objektkategorie><vermarktungsart KAUF="true"/></objektkategorie></immobilie>
          <immobilie><objektkategorie><vermarktungsart MIETE_PACHT="1"/></objektkategorie>
          <verwaltung_techn><aktion aktionart="DELETE"/></verwaltung_techn></immobilie></anbieter></openimmo>'''
        with TemporaryDirectory() as temporary:
            root = Path(temporary)
            feed = root / 'listings.xml'
            output = root / 'manifest.json'
            verified = root / 'verified.txt'
            (root / 'room.jpg').touch()
            feed.write_text(xml, encoding='utf-8')
            verified.write_text('https://example.ch/listing/12345\n', encoding='utf-8')
            result = subprocess.run([sys.executable, '-B', str(Path(__file__).with_name('import_listings.py')),
                                     str(feed), '--output', str(output), '--verified-links', str(verified)],
                                    check=True, capture_output=True, text=True)
            rows = json.loads(output.read_text(encoding='utf-8'))['rows']
        self.assertEqual(len(rows), 1)
        self.assertIn('2 — anúncio inativo', result.stderr)
        row = rows[0]
        self.assertEqual((row['town'], row['address'], row['rooms'], row['bathrooms']),
                         ('Kriens', 'Beispielstrasse 7, 6012 Obernau', 4.5, 2))
        self.assertEqual((row['rent'], row['available'], row['propertyType']), (3500, '15/01/2027', 'Casa independente'))
        self.assertEqual(row['linkStatus'], 'verified')
        self.assertEqual(row['photos'], [{'url': 'https://images.example.ch/house.jpg', 'illustrative': False},
                                         {'path': 'room.jpg', 'illustrative': False}])

    def test_openimmo_rejects_doctype(self):
        with self.assertRaisesRegex(ValueError, 'sem DTD'):
            list(openimmo_rows('<?xml version="1.0"?><!DOCTYPE openimmo><openimmo/>'.encode('utf-16')))


if __name__ == '__main__':
    unittest.main()
