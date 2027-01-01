# Scanner capture

[capture-scanner.py](capture-scanner.py) records what a network scanner answers over eSCL (AirScan). Latiprimere's scanning is built from such answers and other public sources, not from Mopria's specification ([ADR 0091](../../docs/decisions/0091-scanning-fax-and-cloud-printing.md), S7), so answers from more makers' scanners help.

It needs Python 3.9 or later, and nothing else.

```powershell
python tools/scanner-capture/capture-scanner.py
python tools/scanner-capture/capture-scanner.py --host 192.0.2.10
python tools/scanner-capture/capture-scanner.py --host 192.0.2.10 --scan platen
python tools/scanner-capture/capture-scanner.py --host 192.0.2.10 --scan feeder --duplex
```

- **Without `--host`** it looks for scanners over mDNS, on IPv4, for 6 seconds.
- **Without `--scan`** it only reads the capabilities and the status, and nothing moves in the scanner.
- **With `--scan`** it scans the page on the glass or those in the feeder, at 300 dpi in grey as JPEG unless told otherwise, and then deletes the job, also after an error or Ctrl+C.

`--help` lists the other options. It takes any TLS certificate, as it sends nothing secret; Latiprimere itself doesn't.

## What it writes

A folder for each scanner in `out/scanner-captures`, which git ignores:

- **`raw`:** each request and answer exactly as sent, scanned pages included. Keep it private.
- **`cleaned`:** the XML, the headers and what was announced, without the pages. Serial numbers, UUIDs, MAC and IP addresses, host names and the scanner's location are replaced. The model is kept.

**Read the cleaned files before sharing them:** a maker may put something private where the script doesn't look.
