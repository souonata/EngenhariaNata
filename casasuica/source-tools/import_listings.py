"""Convert local agency exports to the Casa Suíça catalog manifest."""

import argparse
from collections import Counter
from datetime import date
import hashlib
import json
import math
from pathlib import Path
import re
import sys
import unicodedata
from urllib.parse import quote, urlsplit
from xml.etree import ElementTree


MAX_RENT_CHF = 3500
MAX_FEED_BYTES = 32 * 1024 * 1024
GEOGRAPHY = json.loads(Path(__file__).with_name('luzern-localities.json').read_text(encoding='utf-8'))
OPENIMMO_TYPES = {
    'wohnung': 'Apartamento', 'haus': 'Casa', 'zimmer': 'Quarto', 'ferienimmobilie': 'Imóvel de férias',
}
OPENIMMO_SUBTYPES = {
    'MAISONETTE': 'Duplex', 'PENTHOUSE': 'Cobertura', 'LOFT_STUDIO_ATELIER': 'Loft / estúdio',
    'DACHGESCHOSS': 'Apartamento no sótão', 'ERDGESCHOSS': 'Apartamento térreo',
    'EINFAMILIENHAUS': 'Casa independente', 'DOPPELHAUSHAELFTE': 'Casa geminada',
    'REIHENHAUS': 'Casa em fileira',
}


def as_text(value):
    return value.strip() if isinstance(value, str) else ''


def key(value):
    text = unicodedata.normalize('NFKD', as_text(value).casefold())
    return ''.join(char for char in text if char.isalnum())


def town_key(name):
    return key(re.sub(r'\s+(?:\(LU\)|LU)$', '', as_text(name), flags=re.IGNORECASE))


MUNICIPALITIES = {town_key(name): name for name in GEOGRAPHY['municipalities']}
AMBIGUOUS_NAMES = {town_key(name) for name in GEOGRAPHY['ambiguousNames']}
MUNICIPALITY_ALIASES = {'lucerne': 'luzern', 'lucerna': 'luzern', 'littau': 'luzern', 'reussbuhl': 'luzern'}
CANTON_NAMES = {'lu', 'chlu', 'luzern', 'lucerne', 'lucerna', 'kantonluzern', 'cantonoflucerne'}


def municipality_for(name, postal_code='', canton=''):
    if canton and key(canton) not in CANTON_NAMES:
        return None
    explicit_luzern = bool(canton or re.search(r'\s+(?:\(LU\)|LU)$', as_text(name), re.I))
    name_key = town_key(name)
    name_key = MUNICIPALITY_ALIASES.get(name_key, name_key)
    if not name_key:
        return None
    if postal_code:
        for locality, code, municipality, outside in GEOGRAPHY['localities']:
            if code == postal_code and town_key(locality) == name_key:
                return municipality if explicit_luzern or not outside else None
        return next((municipality for _, code, municipality, outside in GEOGRAPHY['localities']
                     if code == postal_code and town_key(municipality) == name_key
                     and (explicit_luzern or not outside)), None)
    if name_key in AMBIGUOUS_NAMES and not explicit_luzern:
        return None
    if name_key in MUNICIPALITIES:
        return MUNICIPALITIES[name_key]
    candidates = {municipality for locality, _, municipality, outside in GEOGRAPHY['localities']
                  if town_key(locality) == name_key and (explicit_luzern or not outside)}
    return next(iter(candidates)) if len(candidates) == 1 else None


def number(value):
    if value is None or isinstance(value, bool):
        return None
    if isinstance(value, str):
        value = re.sub(r"[’'\s]", '', value.strip()).replace(',', '.')
    try:
        result = float(value)
    except (ValueError, TypeError, OverflowError):
        return None
    return result if math.isfinite(result) and result >= 0 else None


def https_url(value):
    value = as_text(value)
    if any(char.isspace() for char in value):
        return ''
    try:
        parsed = urlsplit(value)
        if parsed.scheme == 'https' and parsed.hostname and not parsed.username and not parsed.password:
            return value
    except ValueError:
        pass
    return ''


def listing_date(value):
    value = as_text(value)
    try:
        return date.fromisoformat(value[:10]).strftime('%d/%m/%Y')
    except ValueError:
        return value or 'A confirmar'


def manifest_photos(photos, source_dir, output_dir):
    if not isinstance(photos, list):
        return []
    result = {}
    for photo in photos:
        if not isinstance(photo, dict):
            continue
        illustrative = photo.get('illustrative') is True
        if url := https_url(photo.get('url')):
            result[url] = {'url': url, 'illustrative': illustrative}
        elif source_dir is not None and output_dir is not None and as_text(photo.get('path')):
            relative = Path(as_text(photo['path']))
            if relative.is_absolute() or '..' in relative.parts:
                continue
            path = (source_dir / relative).resolve()
            if path.is_relative_to(source_dir) and path.is_relative_to(output_dir) and path.is_file():
                asset = path.relative_to(output_dir).as_posix()
                result[asset] = {'path': asset, 'illustrative': illustrative}
    return list(result.values())


def normalize_listing(row, source_name='', currency='CHF', url_template='', source_dir=None, output_dir=None):
    if not isinstance(row, dict):
        return None, 'registro inválido'
    if (as_text(row.get('currency')) or currency).upper() != 'CHF':
        return None, 'moeda diferente de CHF ou desconhecida'
    if row.get('rentalPeriod', 'monthly') != 'monthly' or row.get('availabilityStatus', 'ativo') != 'ativo':
        return None, 'anúncio inativo ou período diferente de mensal'
    if row.get('usage', 'residential') != 'residential':
        return None, 'uso residencial sem confirmação'
    if key(row.get('country')) not in {'', 'ch', 'che', 'schweiz', 'suisse', 'svizzera', 'switzerland'}:
        return None, 'imóvel fora da Suíça'
    address = as_text(row.get('address'))
    postcode_match = re.search(r'(?:^|[,\s])(\d{4})\s+\D[^,]*$', address)
    postal_code = str(row.get('postalCode') or (postcode_match[1] if postcode_match else ''))
    locality = as_text(row.get('town'))
    canton = as_text(row.get('canton'))
    town = municipality_for(locality, postal_code, canton)
    if not town:
        return None, 'município de Lucerna sem confirmação'
    rent, net, charges = (number(row.get(field)) for field in ('rent', 'net', 'charges'))
    total_confirmed = row.get('totalConfirmed', rent is not None) is True
    if rent is None and net is not None:
        total_confirmed = charges is not None
        rent = round(net + charges, 2) if total_confirmed else net
    minimum_total = round(net + (charges or 0), 2) if net is not None else 0
    if rent is None or rent <= 0 or max(rent, minimum_total) > MAX_RENT_CHF:
        return None, 'mensalidade acima de CHF 3.500 ou sem valor'
    source = as_text(row.get('source')) or source_name
    ref = str(row.get('id') or '').strip()
    url = https_url(row.get('url'))
    if not url and ref and url_template:
        url = https_url(url_template.replace('{id}', quote(ref, safe='')))
    title = as_text(row.get('title'))
    if not (source and url and title):
        return None, 'título, imobiliária ou link direto ausente'
    property_type = as_text(row.get('propertyType')) or 'Outro'
    stable_id = hashlib.sha256(f'{key(source)}\0{ref or url}'.encode()).hexdigest()[:20]
    result = {
        'id': f'feed-{stable_id}', 'title': title, 'town': town,
        'address': address or ' '.join(filter(None, (postal_code, locality))),
        'rent': rent, 'net': net, 'charges': charges, 'rooms': number(row.get('rooms')),
        'bedrooms': number(row.get('bedrooms')), 'bathrooms': number(row.get('bathrooms')),
        'area': number(row.get('area')), 'available': listing_date(row.get('available')),
        'source': source, 'url': url, 'notes': as_text(row.get('notes')),
        'availabilityStatus': 'ativo', 'rentalPeriod': 'monthly', 'usage': 'residential', 'totalConfirmed': total_confirmed,
        'propertyType': property_type, 'linkStatus': 'unverified', 'linkVerification': 'agency-feed',
    }
    photos = manifest_photos(row.get('photos'), source_dir, output_dir)
    if photos:
        result['photos'] = photos
    return result, None


def xml_text(node, path):
    return as_text(node.findtext(path))


def xml_flag(value):
    return as_text(value).lower() in {'1', 'true'}


def openimmo_rows(document):
    # UTF-16 and UTF-32 contain zero padding around the same declaration tokens.
    if b'<!DOCTYPE' in document.replace(b'\x00', b''):
        raise ValueError('O XML deve usar o formato OpenImmo sem DTD.')
    root = ElementTree.fromstring(document)
    for node in root.iter():
        node.tag = node.tag.rsplit('}', 1)[-1]
    if root.tag != 'openimmo':
        raise ValueError('Raiz OpenImmo ausente no XML.')
    for agency in root.findall('anbieter'):
        for listing in agency.findall('immobilie'):
            marketing = listing.find('objektkategorie/vermarktungsart')
            action = listing.find('verwaltung_techn/aktion')
            if marketing is None or not xml_flag(marketing.get('MIETE_PACHT')):
                yield {'rentalPeriod': 'sale'}
                continue
            if action is not None and action.get('aktionart', '').upper() == 'DELETE':
                yield {'availabilityStatus': 'removido'}
                continue
            currency = listing.find('preise/waehrung')
            category = next(iter(listing.findall('objektkategorie/objektart/*')), None)
            category_name = category.tag if category is not None else ''
            subtype = next(iter(category.attrib.values()), '') if category is not None else ''
            property_type = OPENIMMO_SUBTYPES.get(subtype.upper(), OPENIMMO_TYPES.get(category_name, 'Outro'))
            usage = listing.find('objektkategorie/nutzungsart')
            residential = xml_flag(usage.get('WOHNEN')) if usage is not None else category_name in OPENIMMO_TYPES
            street = xml_text(listing, 'geo/strasse')
            house_number = xml_text(listing, 'geo/hausnummer')
            postcode = xml_text(listing, 'geo/plz')
            locality = xml_text(listing, 'geo/ort')
            city_line = ' '.join(filter(None, (postcode, locality)))
            street_line = ' '.join(filter(None, (street, house_number)))
            country = listing.find('geo/land')
            url = xml_text(listing, 'freitexte/objekt_url') or xml_text(listing, 'verwaltung_techn/objekt_url')
            photos = []
            for attachment in listing.findall('anhaenge/anhang'):
                group = attachment.get('gruppe', '').upper()
                file_url = xml_text(attachment, 'daten/pfad')
                if group in {'BILD', 'TITELBILD', 'AUSSENANSICHTEN', 'INNENANSICHTEN'}:
                    photos.append({'path' if attachment.get('location') == 'INTERN' else 'url': file_url})
                elif not url and group in {'LINK', 'LINKS'}:
                    url = https_url(file_url)
            yield {
                'id': xml_text(listing, 'verwaltung_techn/objektnr_extern') or xml_text(listing, 'verwaltung_techn/openimmo_obid'),
                'title': xml_text(listing, 'freitexte/objekttitel'),
                'address': ', '.join(filter(None, (street_line, city_line))), 'town': locality, 'postalCode': postcode,
                'canton': xml_text(listing, 'geo/bundesland'), 'country': country.get('iso_land') if country is not None else '',
                'currency': currency.get('iso_waehrung') if currency is not None else '',
                'rent': xml_text(listing, 'preise/warmmiete') or xml_text(listing, 'preise/bruttomiete'),
                'net': xml_text(listing, 'preise/nettokaltmiete') or xml_text(listing, 'preise/kaltmiete'),
                'charges': xml_text(listing, 'preise/nebenkosten'), 'rooms': xml_text(listing, 'flaechen/anzahl_zimmer'),
                'bedrooms': xml_text(listing, 'flaechen/anzahl_schlafzimmer'),
                'bathrooms': xml_text(listing, 'flaechen/anzahl_badezimmer'),
                'area': xml_text(listing, 'flaechen/wohnflaeche') or xml_text(listing, 'flaechen/nutzflaeche'),
                'available': xml_text(listing, 'verwaltung_objekt/verfuegbar_ab'),
                'source': xml_text(agency, 'firma'), 'url': url, 'propertyType': property_type,
                'usage': 'residential' if residential else 'unknown',
                'notes': xml_text(listing, 'freitexte/objektbeschreibung'), 'photos': photos,
            }


def load_rows(input_file):
    with input_file.open('rb') as feed:
        data = feed.read(MAX_FEED_BYTES + 1)
    if len(data) > MAX_FEED_BYTES:
        raise ValueError('O arquivo deve ter até 32 MiB.')
    if input_file.suffix.lower() == '.xml':
        return openimmo_rows(data)
    if input_file.suffix.lower() != '.json':
        raise ValueError('Forneça um arquivo OpenImmo .xml ou um manifesto .json.')
    payload = json.loads(data)
    rows = payload.get('rows') if isinstance(payload, dict) else payload
    if not isinstance(rows, list):
        raise ValueError('Forneça uma lista JSON de imóveis ou um objeto com a chave rows.')
    return rows


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('input', type=Path, help='Manifesto JSON ou arquivo OpenImmo XML da imobiliária')
    parser.add_argument('--output', type=Path, help='Manifesto para o catálogo. Padrão: stdout')
    parser.add_argument('--source', default='', help='Nome da imobiliária quando ausente no arquivo')
    parser.add_argument('--currency', default='CHF', help='Moeda declarada pela origem para campos sem moeda')
    parser.add_argument('--url-template', default='', help="URL direta da origem com o marcador '{id}', quando ausente no arquivo")
    parser.add_argument('--verified-links', type=Path, help='Arquivo UTF-8 com um link de anúncio já conferido por linha')
    args = parser.parse_args(argv)
    if args.url_template and ('{id}' not in args.url_template or not https_url(args.url_template)):
        parser.error('Use uma URL HTTPS com {id}.')
    if args.output and args.input.resolve() == args.output.resolve():
        parser.error('Escolha um manifesto de saída diferente do arquivo de origem.')
    rows = {}
    skipped = Counter()
    source_dir = args.input.resolve().parent
    output_dir = args.output.resolve().parent if args.output else None
    try:
        verified_links = set()
        if args.verified_links:
            for line in args.verified_links.read_text(encoding='utf-8-sig').splitlines():
                if url := https_url(line):
                    verified_links.add(url)
        for entry in load_rows(args.input):
            listing, reason = normalize_listing(entry, args.source.strip(), args.currency, args.url_template,
                                                source_dir, output_dir)
            if listing:
                if listing['url'] in verified_links:
                    listing.update(linkStatus='verified', linkVerification='reviewed-list')
                rows[listing['id']] = listing
            else:
                skipped[reason] += 1
        output = json.dumps({'rows': list(rows.values())}, ensure_ascii=False, indent=2) + '\n'
        if args.output:
            args.output.write_text(output, encoding='utf-8')
        else:
            sys.stdout.write(output)
    except (OSError, ValueError, ElementTree.ParseError) as error:
        parser.exit(1, f'{error}\n')
    print(f'Imóveis preparados — {len(rows)}', file=sys.stderr)
    pending_links = sum(row['linkStatus'] == 'unverified' for row in rows.values())
    if pending_links:
        print(f'Links pendentes de conferência — {pending_links}', file=sys.stderr)
    for reason, count in sorted(skipped.items()):
        print(f'{count} — {reason}', file=sys.stderr)


if __name__ == '__main__':
    main()
