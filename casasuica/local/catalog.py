#!/usr/bin/env python3
"""Private Casa Suíça catalog, image storage, and local preview."""

import argparse
from contextlib import contextmanager
from datetime import datetime, timezone
import hashlib
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
import ipaddress
import json
import os
from pathlib import Path
import re
import socket
import sqlite3
import sys
import tempfile
import time
from urllib.error import HTTPError, URLError
from urllib.parse import parse_qsl, quote, unquote, urlencode, urljoin, urlsplit, urlunsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener
from urllib.robotparser import RobotFileParser

from vision import MODEL, analyze_gallery, ask_ollama, input_digest, request_digest, validate_response


MAX_RENT = 3500
MAX_IMAGE_BYTES = 16 * 1024 * 1024
AGENT = "CasaSuicaCatalog/1.0"
BUILD_DIR = Path(__file__).resolve().parents[2] / "local" / "dist"
PHOTO_ROUTE = "/casasuica/_photos/"
CATALOG_ROUTE = "/casasuica/_catalog.json"
COVERAGE_ROUTE = "/casasuica/_coverage.json"
PHOTO_NAME = re.compile(r"[0-9a-f]{64}\.(?:jpg|png|webp)")
LISTING_ID = re.compile(r"[A-Za-z0-9][A-Za-z0-9_-]{0,127}")
GENERIC_PATH = re.compile(
    r"(?:^|/)(?:trefferliste|result(?:s|ados)?|search|suche|suchabo|angebot(?:e)?|"
    r"homepage)(?:/|$)", re.IGNORECASE,
)
TRACKING_QUERY = re.compile(r"^(?:utm_.+|fbclid|gclid|ref|source)$", re.IGNORECASE)
PERCENT_OCTET = re.compile(r"%[0-9a-f]{2}", re.IGNORECASE)


def canonical_url(value):
    if not isinstance(value, str) or re.search(r"[\x00-\x20\\]", value):
        raise ValueError("URL inválida")
    parts = urlsplit(value)
    if parts.scheme != "https" or not parts.hostname or parts.username or parts.password:
        raise ValueError("use uma URL HTTPS sem credenciais")
    query = [(name, item) for name, item in parse_qsl(parts.query) if not TRACKING_QUERY.match(name)]
    return urlunsplit(("https", parts.netloc.lower(), parts.path.rstrip("/"),
                       urlencode(sorted(query)), ""))


def listing_url(value):
    canonical = canonical_url(value)
    parts = urlsplit(canonical)
    path = unquote(parts.path).lower()
    segments = [part for part in path.split("/") if part not in ("", "de", "en", "fr", "it")]
    query = dict(parse_qsl(parts.query))
    detail_id = any(query.get(key) for key in ("id", "objectId", "listingId"))
    if GENERIC_PATH.search(path) or re.search(r"(?:^|/)ort-[^/]+/?$", path):
        raise ValueError("link aponta para uma busca ou lista")
    if any(key.lower() in ("expired", "page", "pagenumber") for key in query):
        raise ValueError("link aponta para uma busca ou anúncio indisponível")
    if not segments or (len(segments) == 1 and not (re.search(r"[-_]\d{4,}|^\d{4,}$", segments[0]) or detail_id)):
        raise ValueError("link sem identificador de uma página individual")
    if segments[-1] in ("mieten", "rent", "immobilien", "mietobjekte", "wohnung", "freie-wohnungen", "home", "index.html"):
        raise ValueError("link sem identificador de uma página individual")
    # Keep the publisher's link exact, including a significant trailing slash.
    return value, canonical


def valid_listing(row):
    identifier = row.get("id")
    if not isinstance(identifier, str) or not LISTING_ID.fullmatch(identifier):
        raise ValueError("identificador de imóvel inválido")
    if not all(isinstance(row.get(key), str) and row[key].strip() for key in (
        "title", "town", "address", "source", "url", "propertyType",
    )):
        raise ValueError("anúncio sem os campos mínimos")
    if row.get("linkStatus") != "verified":
        raise ValueError("falta a conferência do link individual")
    if row.get("rentalPeriod", "monthly") != "monthly" or row.get("usage", "residential") != "residential":
        raise ValueError("fora do escopo de aluguéis residenciais mensais")
    rent = row.get("rent")
    if type(rent) not in (int, float) or not 0 < rent <= MAX_RENT:
        raise ValueError("aluguel mensal fora da faixa elegível")
    return listing_url(row["url"])


def public_image_host(url):
    parts = urlsplit(url)
    canonical_url(url)
    if parts.port not in (None, 443):
        raise ValueError("fotos remotas devem usar a porta HTTPS padrão")
    addresses = socket.getaddrinfo(parts.hostname, 443, type=socket.SOCK_STREAM)
    if not addresses or any(not ipaddress.ip_address(info[4][0]).is_global for info in addresses):
        raise ValueError("endereço de imagem fora da rede pública")


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


def robots_path(value, pattern=False):
    """Compare equivalent UTF-8 percent encodings without decoding reserved escapes."""
    def normalize_escape(match):
        octet = chr(int(match.group()[1:], 16))
        if octet.isascii() and (octet.isalnum() or octet in "-._~"):
            return octet
        return match.group().upper()

    path, separator, query = value.partition("?")
    special = "*$" if pattern else ""
    encoded_path = quote(path, safe="/:@!&'()+,;=%" + special)
    encoded_query = quote(query, safe="&=%" + special)
    return PERCENT_OCTET.sub(normalize_escape, encoded_path + separator + encoded_query)


def robots_pattern_matches(pattern, path):
    # Search literal spans in order rather than running a remote wildcard regex.
    exact = pattern.endswith("$")
    spans = pattern.removesuffix("$").split("*")
    if not path.startswith(spans[0]):
        return False
    position = len(spans[0])
    if len(spans) == 1:
        return not exact or position == len(path)
    last = len(path)
    if exact:
        suffix = spans.pop()
        if not path.endswith(suffix):
            return False
        last -= len(suffix)
    for span in spans[1:]:
        match = path.find(span, position, last)
        if match == -1:
            return False
        position = match + len(span)
    return position <= last


class ImageRobotRules(RobotFileParser):
    """Use RFC 9309 precedence while retaining crawl-delay and request-rate."""
    def parse(self, lines):
        super().parse(lines)
        groups = []
        agents, rules = [], []
        for line in lines:
            key, _, value = line.partition("#")[0].partition(":")
            key, value = key.strip().lower(), value.strip()
            if key == "user-agent" and value:
                if rules:
                    groups.append((agents, rules))
                    agents, rules = [], []
                agents.append(value.lower())
            elif agents and key in ("allow", "disallow"):
                rules.append((value, key == "allow"))
        groups.append((agents, rules))
        self.groups = groups

    def can_fetch(self, useragent, url):
        if self.disallow_all or self.allow_all:
            return not self.disallow_all
        token = useragent.split("/")[0].lower()
        explicit = [rules for agents, rules in self.groups if token in agents]
        selected = explicit or [rules for agents, rules in self.groups if "*" in agents]
        parts = urlsplit(url)
        path = robots_path((parts.path or "/") + ("?" + parts.query if parts.query else ""))
        if path == "/robots.txt":
            return True
        best = (0, True)
        for group in selected:
            for value, allow in group:
                if not value.startswith(("/", "*")):
                    continue
                pattern = robots_path(value, pattern=True)
                if robots_pattern_matches(pattern, path):
                    best = max(best, (len(pattern), allow))
        return best[1]


class ImageDownloader:
    def __init__(self):
        self.robots = {}
        self.last_request = {}
        self.restricted_origins = set()
        self.opener = build_opener(NoRedirect)

    def request(self, url, accept, maximum):
        origin = urlsplit(url).netloc.lower()
        if origin in self.restricted_origins:
            raise ValueError("consulta suspensa porque a origem limitou o acesso")
        rules = self.robots.get(origin)
        spacing = 5
        if rules:
            rate = rules.request_rate(AGENT)
            spacing = max(spacing, rules.crawl_delay(AGENT) or 0, rate.seconds / rate.requests if rate and rate.requests else 0)
        previous = self.last_request.get(origin)
        if previous is not None:
            time.sleep(max(0, spacing - (time.monotonic() - previous)))
        self.last_request[origin] = time.monotonic()
        try:
            with self.opener.open(
                Request(url, headers={"User-Agent": AGENT, "Accept": accept}), timeout=20,
            ) as response:
                data = response.read(maximum + 1)
        except HTTPError as error:
            if error.code in (401, 403, 429, 451):
                self.restricted_origins.add(origin)
            raise
        if len(data) > maximum:
            raise ValueError("tamanho acima do limite de download")
        return data

    def allowed(self, url):
        parts = urlsplit(url)
        origin = parts.netloc.lower()
        if origin not in self.robots:
            rules = ImageRobotRules(f"https://{origin}/robots.txt")
            try:
                robots = self.request(rules.url, "text/plain", 512 * 1024)
                rules.parse(robots.decode("utf-8-sig", errors="replace").splitlines())
            except HTTPError as error:
                if error.code not in (404, 410):
                    raise ValueError(f"consulta de robots.txt indisponível ({error.code})") from error
                rules.allow_all = True
            self.robots[origin] = rules
        return self.robots[origin].can_fetch(AGENT, url)

    def fetch(self, url):
        for _ in range(5):
            public_image_host(url)
            if not self.allowed(url):
                raise ValueError("download da foto bloqueado por robots.txt")
            try:
                return self.request(url, "image/jpeg,image/png,image/webp", MAX_IMAGE_BYTES)
            except HTTPError as error:
                location = error.headers.get("Location")
                if error.code not in (301, 302, 303, 307, 308) or not location:
                    raise
                url = urljoin(url, location)
        raise ValueError("excesso de redirecionamentos da foto")


def image_extension(content):
    if content.startswith(b"\xff\xd8\xff"):
        return "jpg"
    if content.startswith(b"\x89PNG\r\n\x1a\n"):
        return "png"
    if content.startswith(b"RIFF") and content[8:12] == b"WEBP":
        return "webp"
    raise ValueError("formato não suportado; use JPEG, PNG ou WEBP")


SCHEMA = """
CREATE TABLE IF NOT EXISTS listing (
  id TEXT PRIMARY KEY,
  canonical_url TEXT NOT NULL UNIQUE,
  payload TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS asset (
  id TEXT PRIMARY KEY,
  filename TEXT NOT NULL UNIQUE
);
CREATE TABLE IF NOT EXISTS listing_asset (
  listing_id TEXT NOT NULL REFERENCES listing(id) ON DELETE CASCADE,
  asset_id TEXT NOT NULL REFERENCES asset(id),
  position INTEGER NOT NULL,
  PRIMARY KEY (listing_id, asset_id)
);
CREATE TABLE IF NOT EXISTS analysis (
  listing_id TEXT PRIMARY KEY REFERENCES listing(id) ON DELETE CASCADE,
  input_hash TEXT NOT NULL,
  model TEXT NOT NULL,
  checked_at TEXT NOT NULL,
  payload TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS vision_response (
  request_hash TEXT PRIMARY KEY,
  payload TEXT NOT NULL
);
"""


class Catalog:
    def __init__(self, path):
        self.path = Path(path)
        self.path.mkdir(mode=0o700, parents=True, exist_ok=True)
        self.photos = self.path / "photos"
        self.photos.mkdir(mode=0o700, exist_ok=True)
        self.database = self.path / "catalog.sqlite"
        descriptor = os.open(self.database, os.O_CREAT | os.O_WRONLY, 0o600)
        os.close(descriptor)

    @contextmanager
    def connect(self):
        connection = sqlite3.connect(self.database, timeout=15)
        try:
            connection.row_factory = sqlite3.Row
            connection.execute("PRAGMA foreign_keys=ON")
            connection.executescript(SCHEMA)
            with connection:
                yield connection
        finally:
            connection.close()

    def store_image(self, content):
        extension = image_extension(content)
        digest = hashlib.sha256(content).hexdigest()
        filename = f"{digest}.{extension}"
        target = self.photos / filename
        if not target.is_file():
            with tempfile.NamedTemporaryFile(dir=self.photos, delete=False) as temporary:
                temporary_path = Path(temporary.name)
                try:
                    temporary.write(content)
                    temporary.flush()
                    os.fsync(temporary.fileno())
                    os.replace(temporary_path, target)
                finally:
                    temporary_path.unlink(missing_ok=True)
        return digest, filename

    def read_photos(self, connection, identifier):
        entries = connection.execute(
            "SELECT asset.id, filename FROM listing_asset JOIN asset ON asset.id = asset_id"
            " WHERE listing_id = ? ORDER BY position, asset_id", (identifier,),
        )
        return [
            {"id": entry["id"], "path": self.photos / entry["filename"], "url": PHOTO_ROUTE + entry["filename"]}
            for entry in entries
        ]

    def collect_photos(self, requested_photos, base_path, downloader):
        errors, images = [], {}
        if requested_photos is not None and not isinstance(requested_photos, list):
            raise ValueError("photos precisa ser uma lista")
        for number, item in enumerate(requested_photos or [], start=1):
            try:
                if not isinstance(item, dict):
                    raise ValueError("falta a origem da foto")
                if item.get("illustrative"):
                    continue
                if item.get("path"):
                    with (base_path / item["path"]).open("rb") as photo:
                        content = photo.read(MAX_IMAGE_BYTES + 1)
                elif item.get("url") and downloader:
                    content = downloader.fetch(item["url"])
                elif item.get("url"):
                    errors.append(f"foto {number}: download não ativado")
                    continue
                else:
                    raise ValueError("falta path ou url")
                if len(content) > MAX_IMAGE_BYTES:
                    raise ValueError("arquivo de imagem acima do limite")
                digest, filename = self.store_image(content)
                images[digest] = filename
            except (OSError, ValueError, TypeError) as error:
                errors.append(f"foto {number}: {error}")
        return images, errors

    def put_photos(self, connection, identifier, images, replace):
        previous = self.read_photos(connection, identifier)
        previous_ids = [photo["id"] for photo in previous]
        if replace:
            connection.execute("DELETE FROM listing_asset WHERE listing_id = ?", (identifier,))
        else:
            images = {**{photo["id"]: photo["path"].name for photo in previous}, **images}
        for position, (digest, filename) in enumerate(images.items()):
            connection.execute("INSERT OR IGNORE INTO asset VALUES (?, ?)", (digest, filename))
            connection.execute(
                "INSERT INTO listing_asset VALUES (?, ?, ?) "
                "ON CONFLICT(listing_id,asset_id) DO UPDATE SET position=excluded.position",
                (identifier, digest, position),
            )
        if previous_ids != list(images):
            connection.execute("DELETE FROM analysis WHERE listing_id = ?", (identifier,))
        return len(images)

    def import_row(self, row, manifest_path, downloader):
        url, canonical = valid_listing(row)
        requested_photos = row.get("photos")
        images, errors = self.collect_photos(requested_photos, manifest_path.parent, downloader)
        with self.connect() as connection:
            connection.execute("BEGIN IMMEDIATE")
            # Use the existing ID if the same individual page is re-imported under a new ID.
            identity = connection.execute("SELECT id FROM listing WHERE canonical_url = ?", (canonical,)).fetchone()
            identifier = row["id"] if identity is None else identity["id"]
            payload = {key: value for key, value in row.items() if key not in ("photos", "analysis")}
            payload.update(id=identifier, url=url)
            connection.execute(
                "INSERT INTO listing VALUES (?, ?, ?) ON CONFLICT(id) DO UPDATE SET "
                "canonical_url=excluded.canonical_url, payload=excluded.payload",
                (identifier, canonical, json.dumps(payload, ensure_ascii=False)),
            )
            count = self.put_photos(connection, identifier, images, requested_photos is not None and not errors)
        return {"id": identifier, "photos": count, "photoErrors": errors}

    def add_photos(self, identifier, items, downloader=None, replace=False):
        with self.connect() as connection:
            valid = connection.execute("SELECT 1 FROM listing WHERE id = ?", (identifier,)).fetchone()
        if not valid:
            raise ValueError("imóvel ausente do catálogo")
        images, errors = self.collect_photos(items, Path.cwd(), downloader)
        with self.connect() as connection:
            connection.execute("BEGIN IMMEDIATE")
            count = self.put_photos(connection, identifier, images, replace and not errors)
        return {"id": identifier, "photos": count, "photoErrors": errors}

    def analyze_row(self, identifier, model, ask):
        with self.connect() as connection:
            photos = self.read_photos(connection, identifier)
            if not photos:
                return "sem fotos"
            digest = input_digest(photos, model)
            latest = connection.execute("SELECT input_hash, payload FROM analysis WHERE listing_id = ?", (identifier,)).fetchone()
            if latest:
                if json.loads(latest["payload"]).get("review"):
                    return "conferência visual preservada"
                if latest["input_hash"] == digest:
                    return "análise reaproveitada"

        def cached_ask(prompt, schema, input_photos):
            key = request_digest(model, prompt, schema, input_photos)
            with self.connect() as connection:
                cached = connection.execute(
                    "SELECT payload FROM vision_response WHERE request_hash = ?", (key,),
                ).fetchone()
            if cached:
                return json.loads(cached["payload"])
            response = ask(prompt, schema, input_photos)
            validate_response(response, schema, input_photos)
            with self.connect() as connection:
                connection.execute(
                    "INSERT OR IGNORE INTO vision_response VALUES (?, ?)",
                    (key, json.dumps(response, ensure_ascii=False)),
                )
            return response

        result = analyze_gallery(photos, cached_ask)
        with self.connect() as connection:
            connection.execute("BEGIN IMMEDIATE")
            if digest != input_digest(self.read_photos(connection, identifier), model):
                raise ValueError("as fotos mudaram durante a análise; execute novamente")
            connection.execute(
                "INSERT INTO analysis VALUES (?, ?, ?, ?, ?) ON CONFLICT(listing_id) DO UPDATE SET "
                "input_hash=excluded.input_hash, model=excluded.model, checked_at=excluded.checked_at, "
                "payload=excluded.payload",
                (identifier, digest, model, datetime.now(timezone.utc).isoformat(),
                 json.dumps(result, ensure_ascii=False)),
            )
        return "analisado"

    def rows(self):
        results = []
        with self.connect() as connection:
            entries = connection.execute(
                "SELECT listing.id, listing.payload, analysis.payload AS observations, model, checked_at "
                "FROM listing LEFT JOIN analysis ON listing.id = analysis.listing_id ORDER BY listing.id"
            )
            for entry in entries:
                row = json.loads(entry["payload"])
                photos = self.read_photos(connection, entry["id"])
                if photos:
                    data = json.loads(entry["observations"]) if entry["observations"] else {}
                    names = {photo["id"]: photo.get("description") for photo in data.get("photos", [])}
                    row["analysis"] = {
                        "status": "ready" if data else "pending",
                        "model": entry["model"], "checkedAt": entry["checked_at"],
                        "reviewed": bool(data.get("review")),
                        "rooms": data.get("rooms", []),
                        "observedRoomCount": data.get("observedRoomCount"),
                        "observedBathroomCount": data.get("observedBathroomCount"),
                        "photos": [
                            {"id": photo["id"], "url": photo["url"], "description": names.get(photo["id"])}
                            for photo in photos
                        ],
                    }
                results.append(row)
        return results

    def photo(self, filename):
        if PHOTO_NAME.fullmatch(filename):
            with self.connect() as connection:
                exists = connection.execute(
                    "SELECT 1 FROM asset JOIN listing_asset ON asset.id = asset_id WHERE filename = ? LIMIT 1",
                    (filename,),
                ).fetchone()
            if exists:
                return self.photos / filename
        return None

    def coverage(self):
        try:
            data = json.loads((self.path / "coverage.json").read_text())
        except (OSError, ValueError):
            return None
        return data if isinstance(data, dict) and isinstance(data.get("summary"), dict) else None


def private_handler(catalog, build_dir):
    class Handler(SimpleHTTPRequestHandler):
        def __init__(self, *args, **kwargs):
            super().__init__(*args, directory=build_dir, **kwargs)

        def do_GET(self):
            host = self.headers.get("Host", "").split(":")[0]
            if host not in ("127.0.0.1", "localhost"):
                return self.send_error(403)
            path = urlsplit(self.path).path
            if path == CATALOG_ROUTE:
                result = {"rows": catalog.rows()}
                report = catalog.coverage()
                if report:
                    result["coverage"] = report["summary"]
                content = json.dumps(result, ensure_ascii=False).encode()
                return self.send_private(content, "application/json; charset=utf-8")
            if path == COVERAGE_ROUTE:
                report = catalog.coverage()
                if report:
                    content = json.dumps(report, ensure_ascii=False).encode()
                    return self.send_private(content, "application/json; charset=utf-8")
                return self.send_error(404)
            if path.startswith(PHOTO_ROUTE):
                file = catalog.photo(path.removeprefix(PHOTO_ROUTE))
                if file and file.is_file():
                    return self.send_private(file.read_bytes(), self.guess_type(str(file)))
                return self.send_error(404)
            return super().do_GET()

        def send_private(self, content, media_type):
            self.send_response(200)
            self.send_header("Content-Type", media_type)
            self.send_header("Content-Length", str(len(content)))
            self.send_header("Cache-Control", "no-store")
            self.send_header("Cross-Origin-Resource-Policy", "same-origin")
            self.send_header("X-Content-Type-Options", "nosniff")
            self.end_headers()
            self.wfile.write(content)

    return Handler


def main(argv=None):
    default_data = Path(os.getenv("XDG_DATA_HOME") or Path.home() / ".local" / "share") / "casa-suica"
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--data-dir", type=Path, default=default_data)
    commands = parser.add_subparsers(dest="command", required=True)
    ingest = commands.add_parser("import", help="importa um manifesto de anúncios conferidos")
    ingest.add_argument("manifest", type=Path)
    ingest.add_argument("--download-photos", action="store_true")
    photos = commands.add_parser("photos", help="anexa fotos de um imóvel já importado")
    photos.add_argument("id")
    photos.add_argument("files", nargs="+", help="arquivos locais ou URLs HTTPS")
    photos.add_argument("--download", action="store_true", help="permite buscar as URLs fornecidas")
    photos.add_argument("--replace", action="store_true", help="substitui o conjunto atual de fotos")
    analyze = commands.add_parser("analyze", help="analisa fotos com o Ollama")
    analyze.add_argument("--id", action="append", default=[])
    analyze.add_argument("--endpoint", default=os.getenv("CASA_SUICA_OLLAMA", "http://127.0.0.1:11434/api/chat"))
    analyze.add_argument("--model", default=os.getenv("CASA_SUICA_VISION_MODEL", MODEL))
    analyze.add_argument("--timeout", type=int, default=600)
    serve = commands.add_parser("serve", help="abre o build e o catálogo somente no computador local")
    serve.add_argument("--port", type=int, default=8770)
    serve.add_argument("--build-dir", type=Path, default=BUILD_DIR)
    export = commands.add_parser("export", help="exporta os registros do catálogo como JSON")
    export.add_argument("file", type=Path)
    settings = parser.parse_args(argv)
    catalog = Catalog(settings.data_dir)

    if settings.command == "import":
        manifest = json.loads(settings.manifest.read_text())
        if not isinstance(manifest, dict) or not isinstance(manifest.get("rows"), list):
            parser.error("manifesto precisa conter uma lista em rows")
        downloader = ImageDownloader() if settings.download_photos else None
        failures = False
        for index, row in enumerate(manifest["rows"], start=1):
            try:
                if not isinstance(row, dict):
                    raise ValueError("registro inválido")
                if manifest.get("checkedAt"):
                    row.setdefault("checkedAt", manifest["checkedAt"])
                result = catalog.import_row(row, settings.manifest, downloader)
                print(json.dumps(result, ensure_ascii=False))
            except (OSError, ValueError, sqlite3.Error) as error:
                failures = True
                print(f"Registro {index} ignorado: {error}", file=sys.stderr)
        return 1 if failures else 0

    if settings.command == "photos":
        items = [{("url" if file.startswith("https://") else "path"): file} for file in settings.files]
        downloader = ImageDownloader() if settings.download else None
        try:
            result = catalog.add_photos(settings.id, items, downloader, settings.replace)
        except (OSError, ValueError, sqlite3.Error) as error:
            parser.error(str(error))
        print(json.dumps(result, ensure_ascii=False))
        return 1 if result["photoErrors"] else 0

    if settings.command == "analyze":
        endpoint = urlsplit(settings.endpoint)
        if endpoint.scheme != "http" or endpoint.hostname not in ("127.0.0.1", "localhost", "::1"):
            parser.error("o endpoint de visão precisa ser um serviço Ollama HTTP local")

        def ask(prompt, schema, photos):
            return ask_ollama(settings.endpoint, settings.model, prompt, schema, photos, settings.timeout)

        identifiers = settings.id or [row["id"] for row in catalog.rows() if row.get("analysis")]
        failed = False
        for identifier in dict.fromkeys(identifiers):
            try:
                result = catalog.analyze_row(identifier, settings.model, ask)
                print(f"{identifier} · {result}")
            except (OSError, ValueError, TypeError, KeyError, RuntimeError) as error:
                failed = True
                print(f"{identifier} · análise pendente: {error}", file=sys.stderr)
                if isinstance(error, URLError) and isinstance(error.reason, ConnectionRefusedError):
                    break
        return 1 if failed else 0

    if settings.command == "export":
        settings.file.write_text(json.dumps({"rows": catalog.rows()}, ensure_ascii=False, indent=2) + "\n")
        return 0

    build_dir = settings.build_dir.resolve()
    if not (build_dir / "casasuica" / "index.html").is_file():
        parser.error("build do Casa Suíça ausente; rode npm run build em local/")
    with ThreadingHTTPServer(("127.0.0.1", settings.port), private_handler(catalog, build_dir)) as server:
        print(f"http://127.0.0.1:{server.server_port}/casasuica/", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            return 0


if __name__ == "__main__":
    raise SystemExit(main())
