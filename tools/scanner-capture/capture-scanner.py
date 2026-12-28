#!/usr/bin/env python3
"""Records what a network scanner answers over eSCL (AirScan), for ADR 0091.

It finds scanners over mDNS, or takes their addresses, and saves every answer: the capabilities, the status and, only
when asked with --scan, a scan's pages. Without --scan it reads only and nothing moves in the scanner.

For each scanner it writes two folders:
  raw      exactly what was sent and received. It may identify the scanner and holds the scanned pages: keep it private.
  cleaned  the XML answers and what was announced, with serial numbers, UUIDs, addresses and host names replaced.
           Read it before sharing it: a maker may put something private where this script doesn't look.

It needs Python 3.9 or later, and nothing else.

Examples:
  python3 capture-scanner.py
  python3 capture-scanner.py --host 192.0.2.10
  python3 capture-scanner.py --host 192.0.2.10 --scan platen
  python3 capture-scanner.py --host 192.0.2.10 --scan feeder --duplex --resolution 200
"""

import argparse
import http.client
import ipaddress
import json
import pathlib
import re
import socket
import ssl
import struct
import sys
import time
import urllib.parse
import xml.etree.ElementTree

SERVICES = ("_uscan._tcp.local", "_uscans._tcp.local")
SCAN_NAMESPACE = "http://schemas.hp.com/imaging/escl/2011/05/03"
PWG_NAMESPACE = "http://www.pwg.org/schemas/2010/12/sm"
MAX_XML_BYTES = 1024 * 1024
MAX_PAGE_BYTES = 256 * 1024 * 1024
MAX_PAGES = 100
MAX_BUSY_RETRIES = 60


class CaptureError(Exception):
    """Something that stops the capture of one scanner."""


# ---------------------------------------------------------------- Finding scanners


def read_name(data, offset):
    """Reads a DNS name, following compression pointers, and gives it with the offset after it."""
    labels = []
    after = None

    # Each pointer must go backwards, so a hostile answer can't make this loop for ever
    limit = len(data)

    while True:
        length = data[offset]

        if length == 0:
            offset += 1
            break

        if length & 0xC0 == 0xC0:
            target = struct.unpack_from("!H", data, offset)[0] & 0x3FFF

            if after is None:
                after = offset + 2

            if target >= min(limit, offset):
                raise ValueError("a DNS name points forwards")

            limit = target
            offset = target
            continue

        labels.append(data[offset + 1:offset + 1 + length].decode("utf-8", "replace"))
        offset += 1 + length

    return ".".join(labels), offset if after is None else after


def read_records(data):
    """Gives each record of a DNS answer as (name, type, value)."""
    questions, answers, authorities, additionals = struct.unpack_from("!4H", data, 4)
    offset = 12

    for _ in range(questions):
        _, offset = read_name(data, offset)
        offset += 4

    for _ in range(answers + authorities + additionals):
        name, offset = read_name(data, offset)
        kind, _, _, length = struct.unpack_from("!HHIH", data, offset)
        offset += 10
        content = data[offset:offset + length]

        if kind == 1 and length == 4:
            yield name, "A", socket.inet_ntop(socket.AF_INET, content)
        elif kind == 28 and length == 16:
            yield name, "AAAA", socket.inet_ntop(socket.AF_INET6, content)
        elif kind == 12:
            yield name, "PTR", read_name(data, offset)[0]
        elif kind == 33:
            yield name, "SRV", (struct.unpack_from("!H", data, offset + 4)[0], read_name(data, offset + 6)[0])
        elif kind == 16:
            yield name, "TXT", read_texts(content)

        offset += length


def read_texts(content):
    """Reads a TXT record's strings."""
    texts = []
    offset = 0

    while offset < len(content):
        length = content[offset]

        if length > 0:
            texts.append(content[offset + 1:offset + 1 + length].decode("utf-8", "replace"))

        offset += 1 + length

    return texts


def make_query(names):
    """Makes an mDNS query for each (name, type), asking for answers straight to this socket."""
    query = struct.pack("!6H", 0, 0, len(names), 0, 0, 0)

    for name, kind in names:
        for label in name.split("."):
            encoded = label.encode("utf-8")
            query += bytes([len(encoded)]) + encoded

        query += b"\0" + struct.pack("!2H", kind, 0x8001)

    return query


def find_scanners(seconds):
    """Finds the scanners announced over mDNS on IPv4, as a list of dictionaries."""
    records = {}
    addresses = {address[4][0] for address in socket.getaddrinfo(socket.gethostname(), None, socket.AF_INET)}
    sockets = []

    for address in addresses:
        browser = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)

        try:
            browser.bind((address, 0))
            browser.setsockopt(socket.IPPROTO_IP, socket.IP_MULTICAST_IF, socket.inet_aton(address))
            browser.settimeout(0.1)
            sockets.append(browser)
        except OSError:
            browser.close()

    end = time.monotonic() + seconds
    next_query = 0.0

    while time.monotonic() < end:
        if time.monotonic() >= next_query:
            query = make_query([(service, 12) for service in SERVICES])
            next_query = time.monotonic() + 2

            for browser in sockets:
                try:
                    browser.sendto(query, ("224.0.0.251", 5353))
                except OSError:
                    pass

        for browser in sockets:
            try:
                data, _ = browser.recvfrom(9000)

                for name, kind, value in read_records(data):
                    values = records.setdefault((name.lower(), kind), [])

                    if value not in values:
                        values.append(value)
            except (OSError, ValueError, IndexError, struct.error):
                continue

    for browser in sockets:
        browser.close()

    scanners = []

    for service in SERVICES:
        for instance in records.get((service, "PTR"), []):
            for port, target in records.get((instance.lower(), "SRV"), [])[:1]:
                scanners.append({
                    "service": service,
                    "instance": instance,
                    "host": target,
                    "port": port,
                    "addresses": records.get((target.lower(), "A"), []) + records.get((target.lower(), "AAAA"), []),
                    "txt": (records.get((instance.lower(), "TXT"), []) or [[]])[0],
                })

    return scanners


# ---------------------------------------------------------------- Talking to one scanner


class Scanner:
    """One scanner's connection, which saves everything sent and received."""

    def __init__(self, host, port, encrypted, root, folder, timeout):
        self.host = host
        self.port = port
        self.encrypted = encrypted
        self.root = "/" + root.strip("/")
        self.raw = folder / "raw"
        self.raw.mkdir(parents=True, exist_ok=True)
        self.timeout = timeout
        self.number = 0

    def request(self, method, path, body=None, limit=MAX_XML_BYTES):
        """Sends one request and gives its status, headers and body, all saved to the raw folder."""
        if self.encrypted:
            # A scanner's certificate is nearly always self-signed, and old ones know only old ciphers. This records
            # answers and sends nothing secret, so it takes any certificate; the library won't.
            context = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
            context.check_hostname = False
            context.verify_mode = ssl.CERT_NONE
            connection = http.client.HTTPSConnection(self.host, self.port, timeout=self.timeout, context=context)
        else:
            connection = http.client.HTTPConnection(self.host, self.port, timeout=self.timeout)

        headers = {"Connection": "close"}

        if body is not None:
            headers["Content-Type"] = "text/xml"

        started = time.monotonic()

        try:
            connection.request(method, path, body, headers)
            response = connection.getresponse()
            content = response.read(limit + 1)
            answer_headers = response.getheaders()
            status = response.status
            reason = response.reason
        except (OSError, http.client.HTTPException) as error:
            raise CaptureError(f"{method} {path}: {error or type(error).__name__}") from error
        finally:
            connection.close()

        if len(content) > limit:
            raise CaptureError(f"{method} {path}: the answer is larger than {limit:,} bytes")

        elapsed = time.monotonic() - started
        self.number += 1
        name = f"{self.number:03}-{method}-{re.sub(r'[^A-Za-z0-9]+', '-', path).strip('-')[-60:]}"
        lines = [f"{method} {path}", f"HTTP {status} {reason}", f"seconds: {elapsed:.3f}", f"bytes: {len(content)}", ""]
        lines += [f"{key}: {value}" for key, value in answer_headers]
        (self.raw / f"{name}.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")

        if body is not None:
            (self.raw / f"{name}.request.xml").write_bytes(body)

        if content:
            (self.raw / f"{name}{extension_of(content)}").write_bytes(content)

        print(f"  {method} {path}: {status}, {len(content):,} bytes, {elapsed:.1f} s")

        return status, {key.lower(): value for key, value in answer_headers}, content

    def job_path(self, location):
        """Gives the path of the job at a Location header, only ever on this scanner."""
        parts = urllib.parse.urlsplit(location)

        if parts.hostname not in (None, self.host):
            print(f"  The job's address names another host, {parts.hostname}; this scanner's address is used instead.")

        if not parts.path.startswith("/"):
            raise CaptureError(f"The job's address, '{location}', has no path from the root")

        return parts.path.rstrip("/")


def extension_of(content):
    """Gives the file extension for a body, by its first bytes."""
    if content.startswith(b"\xff\xd8\xff"):
        return ".jpg"

    if content.startswith(b"%PDF"):
        return ".pdf"

    return ".xml" if content.lstrip(b"\xef\xbb\xbf \r\n\t").startswith(b"<") else ".bin"


def parse(content):
    """Parses a scanner's XML, which is untrusted: a DTD, and so any entity of its own, is refused."""
    if b"<!DOCTYPE" in content.replace(b"\0", b"").upper():
        raise CaptureError("The scanner's XML has a DTD, which isn't read")

    try:
        return xml.etree.ElementTree.fromstring(content)
    except xml.etree.ElementTree.ParseError as error:
        raise CaptureError(f"The scanner's XML can't be read: {error}") from error


def local_name(element):
    """Gives an element's name without its namespace, as makers put the same element in different ones."""
    return element.tag.rsplit("}", 1)[-1]


def descendants(element, name):
    """Gives the elements of this name below an element."""
    return [child for child in element.iter() if local_name(child) == name]


def number_of(element, name):
    """Gives the number in the first element of this name."""
    for child in descendants(element, name):
        return int(child.text)

    raise CaptureError(f"The capabilities don't give {name}")


# ---------------------------------------------------------------- Scanning


def make_settings(capabilities, options):
    """Makes the scan request, with its elements in the order Apple's client sends them."""
    source = "PlatenInputCaps" if options.scan == "platen" else "AdfDuplexInputCaps" if options.duplex else "AdfSimplexInputCaps"
    found = descendants(capabilities, source)

    if not found:
        raise CaptureError(f"The scanner doesn't list {source}, so it can't do this scan")

    version = next((child.text for child in capabilities if local_name(child) == "Version"), "2.0")
    duplex = f"\n  <scan:Duplex>{str(options.duplex).lower()}</scan:Duplex>" if options.scan == "feeder" else ""

    return f"""<?xml version="1.0" encoding="UTF-8"?>
<scan:ScanSettings xmlns:scan="{SCAN_NAMESPACE}" xmlns:pwg="{PWG_NAMESPACE}">
  <pwg:Version>{re.sub(r'[^0-9.]', '', version)}</pwg:Version>
  <pwg:ScanRegions pwg:MustHonor="true">
    <pwg:ScanRegion>
      <pwg:ContentRegionUnits>escl:ThreeHundredthsOfInches</pwg:ContentRegionUnits>
      <pwg:Width>{number_of(found[0], 'MaxWidth')}</pwg:Width>
      <pwg:Height>{min(number_of(found[0], 'MaxHeight'), 3508)}</pwg:Height>
      <pwg:XOffset>0</pwg:XOffset>
      <pwg:YOffset>0</pwg:YOffset>
    </pwg:ScanRegion>
  </pwg:ScanRegions>
  <pwg:DocumentFormat>{options.format}</pwg:DocumentFormat>
  <pwg:InputSource>{'Platen' if options.scan == 'platen' else 'Feeder'}</pwg:InputSource>
  <scan:ColorMode>{options.color}</scan:ColorMode>
  <scan:XResolution>{options.resolution}</scan:XResolution>
  <scan:YResolution>{options.resolution}</scan:YResolution>{duplex}
</scan:ScanSettings>
""".encode("utf-8")


def scan(scanner, capabilities, options):
    """Starts a scan, fetches its pages and deletes the job."""
    settings = make_settings(capabilities, options)
    status, headers, _ = scanner.request("POST", f"{scanner.root}/ScanJobs", settings)

    if status != 201 or "location" not in headers:
        scanner.request("GET", f"{scanner.root}/ScannerStatus")
        raise CaptureError(f"The scanner didn't start the scan: it answered {status}")

    job = scanner.job_path(headers["location"])
    pages = 0
    busy = 0

    try:
        while pages < MAX_PAGES:
            status, headers, content = scanner.request("GET", f"{job}/NextDocument", limit=MAX_PAGE_BYTES)

            if status == 200:
                pages += 1
                busy = 0
                print(f"  Page {pages}: {headers.get('content-type', 'no type')}")

                if pages == 1:
                    scanner.request("GET", f"{scanner.root}/ScannerStatus")
            elif status == 503 and busy < MAX_BUSY_RETRIES:
                busy += 1
                time.sleep(1)
            else:
                break
    finally:
        # Also after an error or Ctrl+C, so the scanner isn't left busy
        try:
            scanner.request("GET", f"{scanner.root}/ScannerStatus")
            scanner.request("DELETE", job)
            scanner.request("GET", f"{scanner.root}/ScannerStatus")
        except CaptureError as error:
            print(f"  {error}")

    print(f"  {pages} page(s) scanned; the last answer was {status}")


# ---------------------------------------------------------------- Cleaning


class Cleaner:
    """Replaces what identifies a scanner, the same way everywhere, so values that match still do."""

    PRIVATE_ELEMENTS = r"SerialNumber|DeviceId|MacAddress|NetworkName|Location|Contact"
    UUID = re.compile(r"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}")
    HEX_ADDRESS = re.compile(r"(?<![0-9A-Fa-f])(?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}(?![0-9A-Fa-f])")
    IPV4 = re.compile(r"(?<![\d.])(?:\d{1,3}\.){3}\d{1,3}(?![\d.])")
    URL_HOST = re.compile(r"(https?://)(\[[^\]]+\]|[^/:\s\"'<]+)", re.IGNORECASE)

    # The XML namespaces, which are the same for every scanner and which the answers mean nothing without
    NAMESPACE_HOSTS = ("schemas.hp.com", "www.pwg.org", "www.w3.org")

    # The end of a network address that some makers put in a scanner's name, such as "[A1B2C3]"
    NAME_SUFFIX = re.compile(r"\[[0-9A-Fa-f]{6}\]")

    def __init__(self, names):
        self.names = sorted({name for name in names if len(name) > 3}, key=len, reverse=True)
        self.uuids = {}

    def replace_uuid(self, match):
        """Gives each UUID a number of its own."""
        value = match.group().lower()
        number = self.uuids.setdefault(value, len(self.uuids) + 1)
        return f"00000000-0000-0000-0000-{number:012}"

    def replace_host(self, match):
        """Replaces a URL's host, unless it is a namespace's."""
        host = match.group()[len(match.group(1)):]
        return match.group() if host.lower() in self.NAMESPACE_HOSTS else match.group(1) + "scanner.example"

    def clean(self, text):
        """Cleans one text."""
        serials = re.findall(r"<(?:\w+:)?SerialNumber[^>]*>\s*([^<\s][^<]*?)\s*<", text)
        self.names = sorted(set(self.names) | {serial for serial in serials if len(serial) > 3}, key=len, reverse=True)
        text = re.sub(rf"(<((?:\w+:)?(?:{self.PRIVATE_ELEMENTS}))(?:\s[^>]*)?>)[^<]*(</\2>)", r"\1REMOVED\3", text)
        text = self.URL_HOST.sub(self.replace_host, text)
        text = self.NAME_SUFFIX.sub("[000000]", text)

        for name in self.names:
            text = re.sub(re.escape(name), "scanner.example", text, flags=re.IGNORECASE)

        text = self.UUID.sub(self.replace_uuid, text)
        text = self.HEX_ADDRESS.sub("00:00:00:00:00:00", text)
        return self.IPV4.sub(lambda match: "192.0.2.1" if is_address(match.group()) else match.group(), text)


def is_address(text):
    """Says whether a text is an IPv4 address."""
    try:
        ipaddress.IPv4Address(text)
        return True
    except ValueError:
        return False


def write_cleaned(folder, announced, host):
    """Writes the cleaned copies of the XML answers, their headers and the announcement."""
    names = [host]

    for record in announced:
        instance = record["instance"].rsplit("._uscan", 1)[0]
        short_name = record["host"].rstrip(".").removesuffix(".local")
        texts = {key.lower(): value for key, _, value in (text.partition("=") for text in record["txt"])}
        model = texts.get("ty", "")

        # The announced name is often the model with something of its own added, and only that is private
        if model and model in instance:
            instance = instance.replace(model, "").strip(" ()[]-_")

        # A note is where the scanner stands
        names += [instance, record["host"], short_name, texts.get("note", "")] + record["addresses"]

    cleaner = Cleaner(names)
    cleaned = folder / "cleaned"
    cleaned.mkdir(exist_ok=True)

    if announced:
        text = json.dumps(announced, indent=2, ensure_ascii=False)
        (cleaned / "announced.json").write_text(cleaner.clean(text) + "\n", encoding="utf-8")

    for path in sorted((folder / "raw").iterdir()):
        if path.suffix in (".xml", ".txt"):
            text = path.read_bytes().decode("utf-8", "replace")
            (cleaned / cleaner.clean(path.name)).write_bytes(cleaner.clean(text).encode("utf-8"))


# ---------------------------------------------------------------- The command


def read_options():
    """Reads the command line."""
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--host", action="append", help="a scanner's address; may be given more than once. Found over mDNS if left out")
    parser.add_argument("--port", type=int, help="its port: 80, or 443 with --tls, if left out")
    parser.add_argument("--tls", action="store_true", help="connect with TLS, taking any certificate")
    parser.add_argument("--root", default="eSCL", help="the path before /ScannerCapabilities, a scanner's 'rs' key; eSCL if left out")
    parser.add_argument("--scan", choices=("platen", "feeder"), help="scan too: the page on the glass, or those in the feeder")
    parser.add_argument("--duplex", action="store_true", help="scan both sides, from the feeder")
    parser.add_argument("--resolution", type=int, default=300, help="in dots per inch; 300 if left out")
    parser.add_argument("--color", default="Grayscale8", choices=("BlackAndWhite1", "Grayscale8", "RGB24"))
    parser.add_argument("--format", default="image/jpeg", choices=("image/jpeg", "application/pdf"))
    parser.add_argument("--seconds", type=float, default=6, help="how long to look for scanners; 6 if left out")
    parser.add_argument("--timeout", type=float, default=60, help="how long to wait for each answer, in seconds; 60 if left out")
    parser.add_argument("--output", type=pathlib.Path, default=pathlib.Path("out/scanner-captures"))
    options = parser.parse_args()

    if options.duplex and options.scan != "feeder":
        parser.error("--duplex needs --scan feeder")

    return options


def capture(host, port, encrypted, root, announced, options):
    """Captures one scanner, and says whether it answered."""
    name = re.sub(r"[^A-Za-z0-9.-]+", "-", host).strip("-")
    folder = options.output / f"{name}-{port}-{time.strftime('%Y%m%d-%H%M%S')}"
    print(f"{host}, port {port}{' with TLS' if encrypted else ''}:")
    scanner = Scanner(host, port, encrypted, root, folder, options.timeout)
    succeeded = False

    if announced:
        (scanner.raw / "announced.json").write_text(json.dumps(announced, indent=2), encoding="utf-8")

    try:
        status, _, content = scanner.request("GET", f"{scanner.root}/ScannerCapabilities")

        if status != 200:
            raise CaptureError(f"The scanner answered {status} for its capabilities")

        scanner.request("GET", f"{scanner.root}/ScannerStatus")

        if options.scan is not None:
            scan(scanner, parse(content), options)

        succeeded = True
    except CaptureError as error:
        print(f"  {error}")
    finally:
        write_cleaned(folder, announced, host)

    print(f"  Saved in {folder}")
    return succeeded


def main():
    """Captures each scanner named or found, and gives the exit code."""
    options = read_options()
    print(f"Looking for scanners for {options.seconds:g} seconds...")
    found = find_scanners(options.seconds)

    for record in found:
        print(f"  {record['service']}: {record['instance']} at {', '.join(record['addresses']) or record['host']}, port {record['port']}")

    if options.host:
        targets = [
            (host, options.port or (443 if options.tls else 80), options.tls, options.root,
                [record for record in found if host in record["addresses"] or host.lower() == record["host"].lower()])
            for host in options.host]
    else:
        targets = []

        for record in found:
            encrypted = record["service"].startswith("_uscans")

            # A scan moves paper and takes time, so it's done once for a scanner announced with and without TLS
            if options.scan is not None and encrypted != options.tls:
                continue

            root = next((text[3:] for text in record["txt"] if text.lower().startswith("rs=")), options.root)
            host = (record["addresses"] or [record["host"]])[0]
            targets.append((host, record["port"], encrypted, root, [record]))

    if not targets:
        print("No scanner found. Check that it's on and on this network, or give its address with --host.")
        return 1

    # Every scanner is captured, also after one fails
    results = [capture(*target, options) for target in targets]
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
