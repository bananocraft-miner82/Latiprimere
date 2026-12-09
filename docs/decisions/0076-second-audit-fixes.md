# 0076: The second audit's fixes: text pages, shared address files, others' jobs, paper size digits, receipt columns, and four suspected weaknesses

- Status: Accepted
- Date: 2026-12-08

## Context

An adversarial audit of 8 December 2026 confirmed five findings, G-01 to G-05, each with a failing check, all fixed here:

- **G-01, text that makes pages without end.** A form feed is one byte and starts a page, and a page of PDF is a few hundred bytes, so text is multiplied about 300 times as it is laid out in memory. Nothing limited it: a few megabytes of form feeds made gigabytes of PDF, on every print system but CUPS, and in a preview.
- **G-02, two processes sharing an address file.** [ADR 0038](0038-remembered-addresses.md) called it last-writer-wins, harmless since every entry is checked when used. One entry isn't checked, though: `reachedOverIpps`, which [ADR 0058](0058-hardening-after-security-review.md) keeps so that a printer once reached over IPPS is never reached without it. A process that never reached the printer over IPPS wrote the file without it, and the protection was lost. A printer only the other process remembered was lost too.
- **G-03, other users' jobs with `OnlyOwnJobs`.** A printer that accepts `my-jobs` and ignores it, as some do and as the fake printer in the tests does, listed every user's jobs, names and all. Only a printer that refused `my-jobs` had its answer filtered.
- **G-04, digits of other scripts in a paper size name.** The name's pattern used `\d`, which matches any script's digits, such as `٢١٠`, and `decimal.Parse` then refused them, so a printer announcing such a name had capabilities that couldn't be read at all.
- **G-05, line breaks in receipt columns.** `EscPosReceipt.Columns` padded each text by its length and then wrote it as text, which lets a line feed through. An item name such as `Coffee\nVOID` printed `VOID` at the start of a line of its own, and the price out of line with the others.

It also raised seven suspected weaknesses, S-01 to S-07, without failing checks. Checked against the code and the specifications:

- **S-01, PDF417 capacity.** True. A symbol has at most 928 codewords, of which one gives its length, one switches to bytes, and 2<sup>level + 1</sup> correct errors; five codewords hold six bytes. The check allowed 1,108 bytes, right only at level 0: level 2, the label's default, holds 1,101, and level 8 holds 496. A symbol of fixed columns is limited to 90 rows of them too. Data that passed the check could print nothing.
- **S-02, `>` in ZPL Code 128 data.** Not settled: Zebra uses `>` for Code 128's invocation codes, but its documentation doesn't say what automatic mode does with one in the data. Left until it can be tried on a printer.
- **S-03, port 9100 printers forgotten while held.** True. Past 256 printers that aren't configured, the idle ones were forgotten even when the application still held one, and a lookup of the same address then made a second, with its own connection gate, so two jobs could connect to the printer at once.
- **S-04, the first 64 KiB sent again** after a reset, and **S-05, a refused connection reported `Unknown`:** already documented, as decided with [ADR 0073](0073-appsocket-print-system.md). A printer that is off doesn't refuse; it times out, and fails a health check.
- **S-06, credentials in traces.** True. A lookup's span recorded the printer ID as given, before any print system refused one with a user name and password in it, against [ADR 0065](0065-tracing-and-metrics.md)'s premise that an ID can't carry them.
- **S-07, an answer trickled in.** Partly true. Every request but Print-Job has a 100-second limit; Print-Job's answer, once the document is sent, had only the stall timeout for each read, so a printer sending a byte just within it held the job for as long as SharpIppNext's size limit allowed.

## Decision

Owner, 2026-12-08: "Branch created, fix", for G-01 to G-04, then "Yes, fix G-05".

1. **Text is limited to 10,000 pages,** wherever Latiprimere lays it out. The next page past that throws `PrintException`, saying to split the text or print it as a PDF. **No setting,** as with images ([ADR 0063](0063-audit-follow-ups.md)): 10,000 pages hold about 60 MB of text, and a page limit alone bounds the text read, the memory and the paper.
2. **The address file is merged when written,** under a lock file beside it (`<file>.lock`), so two processes take turns:
   - **`reachedOverIpps` stays set** for a printer the file says was reached over IPPS.
   - **Printers only the file remembers are kept,** when seen in the last 90 days, the most recently seen first, up to the 256 printers remembered in all.
   - **A file a later version wrote since it was read is left alone,** as one read at the start is.
   - **A lock that isn't free within two seconds** is gone without: the file is still replaced whole, so a reader never sees half of it.
3. **Jobs are filtered locally whenever `OnlyOwnJobs` is set.** A job naming another user is left out. A job naming no user is kept from a printer that accepted `my-jobs`, which may hide the names of the user's own jobs, and left out from one that refused it, as before.
4. **Paper size names take ASCII digits only.** A name with others is not a size, as with any other name that isn't one.

5. **Column texts on a receipt refuse every control character,** line breaks included, with `ArgumentException`, before anything is written, as `Text` refuses the others. They are refused rather than replaced with spaces, so a receipt never prints other than its builder said, and checked whole, before a text is cut to its column.
6. **PDF417 data is checked against what the symbol holds** at its error correction level and columns, counted as bytes, as a printer isn't bound to pack text and digits tighter.
7. **A port 9100 printer forgotten while the application holds it is taken back** when its address is looked up again, through a weak reference, so one address has one printer and forgotten printers no longer held are still collected.
8. **A span leaves the user name and password out of a printer ID,** wherever the ID came from.
9. **Print-Job's whole answer must come within 100 seconds of the document being sent,** the limit every other request has, or the stall timeout if that is longer. A stall timeout of `Timeout.InfiniteTimeSpan` still means no limit at all.

## Consequences

- Text over 10,000 pages, which printed before, is now refused, except on CUPS, which lays text out itself.
- Two applications sharing an address file keep each other's printers, and neither undoes the other's IPPS protection. Each write may wait up to two seconds for the other.
- `OnlyOwnJobs` lists only the requesting user's jobs, whatever the printer does with `my-jobs`. It is still only as good as the name Latiprimere gives.
- A printer announcing a paper size in other digits has readable capabilities, without that size.
- An application putting text with line breaks in receipt columns gets `ArgumentException` where a misaligned line printed before.
- PDF417 data that fit the old check but not the symbol, which printed nothing, is now refused with `ArgumentException`.
- An application holding a port 9100 printer keeps sending its jobs one at a time, however many other addresses are looked up.
- Traces carry no credentials, even from a lookup that is refused.
- A printer that answers Print-Job slowly but steadily for more than 100 seconds, after the document is sent, now fails the job with `PrintException`; raising `UploadStallTimeout` past that raises the limit too.
- Nothing changes in the public API.
