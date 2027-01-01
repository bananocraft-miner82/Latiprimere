# Where Our eSCL Knowledge Comes From

Latiprimere's eSCL (AirScan) client is written without Mopria's specification, whose download has a licence agreement ([ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md), S7). This page records where each part was learned instead. Add a row before writing code that relies on something new.

## The rules

- **Don't download Mopria's eSCL specification** if you work on scanning here, and don't quote it. If you have read it, say so before you contribute to scanning.
- **Use only the sources below,** or a scanner's own answers. If none explains something, find it out from a scanner or leave it out.
- **Don't read these for scanning:** code that cites Mopria's specification, such as go-mfp's, and code under the GPL, LGPL or AGPL, such as sane-airscan's, AirSane's, NAPS2's and python-scan-eSCL's.
- **Clean captures** before adding them here: [tools/scanner-capture](../tools/scanner-capture/README.md) does most of it.

## Sources

| | Source | Used for |
|---|---|---|
| **A** | [stapelberg/airscan](https://github.com/stapelberg/airscan), Go, Apache 2.0, 2020. Its scan request was matched to Apple's client "character-by-character". Its code names no specification | The requests and their order; how pages are fetched |
| **B** | The captured answers in A: a Canon MF642C/643C/644C | Capabilities and status |
| **C** | [Reverse Engineering the Apple Airscan / eSCL Protocol](https://gist.github.com/markosjal/79d03cc4f1fd287016906e7ff6f07136), a description by markosjal. It points to other write-ups and says it isn't complete | What is announced over mDNS; units; job states |
| **D** | [Captured answers of an HP LaserJet MFP M426fdn and a Kyocera ECOSYS M2040dn](https://github.com/OpenPrinting/go-mfp/tree/master/internal/testutils/data), published with go-mfp (BSD 2-Clause). **Only these files:** they are what the scanners sent, not go-mfp's code | Differences between makers |
| **E** | [Debian's wiki, SaneOverNetwork](https://wiki.debian.org/SaneOverNetwork) | The name of the encrypted service |
| **F** | The owner's devices, recorded with [tools/scanner-capture](../tools/scanner-capture/README.md) | An HP ENVY 5540 (glass only) and a Canon TS7500i (glass and a one-sided feeder), 2026-12-26: what a scanner answers when something is wrong. A paper jam and an open cover weren't tried |

**How go-mfp was found to be unusable:** on 2026-12-26 its eSCL files were searched for the words "Mopria" and "specification". The search showed about 25 lines, among them comments citing the specification by section. Its code wasn't read further, and nothing here comes from it.

## What was learned

| What | From |
|---|---|
| Announced as `_uscan._tcp`, and `_uscans._tcp` with TLS | A, C; E |
| TXT keys: `rs` (the path, usually `eSCL`), `ty`, `note`, `adminurl`, `representation`, `vers`, `pdl`, `cs` (colour), `is` (`platen`, `adf`), `duplex` | C |
| `GET /eSCL/ScannerCapabilities` and `/eSCL/ScannerStatus` | A, C |
| `POST /eSCL/ScanJobs` with `ScanSettings`; `201` with the job's address in `Location` | A, C |
| `GET {job}/NextDocument`: `200` with a page, `404` when there are no more, `503` to try again | A |
| `DELETE {job}` at the end | A, C |
| Two XML namespaces, `http://schemas.hp.com/imaging/escl/2011/05/03` and `http://www.pwg.org/schemas/2010/12/sm` | A to D |
| The elements of `ScanSettings`, and their order | A |
| Sizes in 300ths of an inch, whatever the resolution | A, C |
| Sources `Platen` and `Feeder` | A |
| Colour modes `BlackAndWhite1`, `Grayscale8` and `RGB24` | A, B, D |
| Capabilities for the glass, the feeder's one side and its two sides, each apart | A, B, D |
| Scanner states `Idle`, `Processing` and `Stopped` | A, C, D |
| Feeder states `ScannerAdfLoaded`, `ScannerAdfEmpty` and `ScannerAdfProcessing` | A, B, D |
| Jobs in the status, finished ones too, with `JobState`, `JobStateReason` and `ImagesCompleted` | C, D |

## Differences between makers

Seen in B and D. The client has to take all of them:

- **The same element in either namespace:** `ContentType` is in HP's in the Canon's answer, and in the PWG's in the HP's. So elements are matched by name alone.
- **Different names for one thing:** `Intent` for the Canon and the HP, `SupportedIntent` for the Kyocera.
- **Resolutions that aren't square:** the Kyocera lists 200 by 100 dpi.
- **Different limits for each source:** the HP scans at up to 1,200 dpi on the glass and 300 in the feeder.
- **Job addresses with colons:** `/eSCL/ScanJobs/urn:uuid:...` for the Kyocera.
- **Counts that may be missing:** the Kyocera gives no `ImagesToTransfer`.
- **Two sides refused from the glass:** A's list of devices says an Epson XP-7100 needs `Duplex` false there, and a Brother MFC-L2710DN always.

## What the owner's scanners showed

From F, on 2026-12-26, over plain HTTP but where TLS is named. "Canon" and "HP" are the two models above; others may differ.

| When | The HP | The Canon |
|---|---|---|
| A second scan is asked for during the first | `503` | **`201`, but it is given up at once:** the status lists it as `Aborted`, with `JobCanceledAtDevice`, while the first goes on. Its `NextDocument` answers `410`, and its `DELETE` `404` |
| The settings aren't ones it lists | `409`, but 450 dpi, which it doesn't list, was accepted | `201`: 450 dpi, black and white and too great a width were each accepted, though it lists none. What would have come wasn't read |
| The request isn't a `ScanSettings` | `409` | `409` |
| `DELETE` of a scan going on | `200`; the job is `Canceled`, with `JobCanceledByUser`, and `NextDocument` answers `404` | `200`; the job is `Canceled`, with `JobCanceledAtDevice` |
| `DELETE` of a finished scan | `404` | `404` |
| The feeder is empty | It has none | **`201`; then `NextDocument` answers `200` with 0 bytes, then `404`.** The job is `Aborted`, with `JobCanceledAtDevice`; the scanner is `Stopped`, and the feeder `ScannerAdfJam` |
| A scan is asked for while it is stopped | `503`, as when busy, though nothing is being scanned: it had a fault in its scan unit | **`201`, with an address that then doesn't exist:** its `DELETE` answers `404`, and the status lists it as `Aborted`. (This page first said it was never listed; the first capture had been cut short) |

- **An empty feeder stops the Canon,** for at least a minute, until someone clears it at the scanner. So the client reads the feeder's state before it asks for a scan from it.
- **A page of 0 bytes isn't a page,** and a `404` after it isn't a good end: the job's state says how the scan ended.
- **`201` doesn't mean a scan started.** The status has to list the job, and not as `Aborted`.
- **The Canon's feeder gives each sheet as a page of its own,** three sheets as three JPEGs, and is `ScannerAdfEmpty` after them.
- **Its feeder's pages are as long as the area asked for,** 355.6 mm at most, not as the sheet: what was on these sheets ended by about 300 mm, and the rest was blank.
- **`JobCanceledAtDevice` doesn't say who cancelled:** the Canon gives it for its own failures and for a client's `DELETE` alike.
- **`503` doesn't mean busy.** The status says whether it is scanning or stopped.
- **`ScannerAdfJam` doesn't always mean paper is stuck.**
- **`NextDocument` waits until the page is ready,** about 8 seconds at 75 dpi on both, rather than answering `503`.
- **The scanner may still be `Processing` for 2 seconds after its last page** (the HP). A scan asked for then gets `503`, so one straight after another can be refused as busy.
- **While it starts up, the HP** gives no state it can be told by, and answers `503` to a scan.
- **`Age` can't be relied on:** it isn't in seconds, and counts at another speed on each.
- **What is announced may not be so:** the HP announces `cs=binary`, but lists no black and white.
- **Addresses:** the HP announced a self-assigned IPv4 address, `169.254...`, that this PC couldn't use, with IPv6 ones that worked. It gives its job's address with whichever host it was asked at.
- **TLS:** both take scans without it. The Canon also answers over TLS; the HP refused Python's TLS handshake, being an older model, but takes .NET's on Windows. Its certificate is self-signed, so its fingerprint has to be pinned.
- **The Canon says `mopria-certified-scan`,** in what it announces and its capabilities.

## Not known yet

The fake scanner in `tests/Latiprimere.FakeEsclScanner` has to answer something for these. Those answers are guesses, kept as settings in `FakeScannerGuesses`, and asking for a password with HTTP Basic is one too. None is a source for the client.

- **How paper stuck part way, or an open cover, is reported,** and whether it can be told from an empty feeder.
- **How passwords are asked for,** where a scanner has them.
- **Whether some scanners take scans over TLS only.**
