# 0063: The audit's remaining observations: image size, bounded memory, discovery failures

- Status: Accepted
- Date: 2026-12-01

## Context

An adversarial audit of 30 November 2026 confirmed sixteen findings, each since fixed and listed in the changelog. It also raised eight suspected weaknesses and observations, S-01 to S-08, that no failing check proved. Checked against the code:

- **S-01, mDNS discovery that can't start.** Already handled when listing printers, which catches network, file and system errors and lists the configured printers, and when matching a Windows WSD queue, which falls back to its driver. **Not handled when looking a printer up by `ipp:dnssd:` name:** a `SocketException` reached the caller instead of a `PrintException`. Also, `StartBrowse` was called outside the `try` whose `finally` stops the browser, so a start that failed partway left Tmds.MDns subscribed to the network's change events. Tmds.MDns's `StopBrowse` returns at once when nothing was started, so it is safe to call either way.
- **S-02, images read whole before any check.** True. An image was read to its end, up to 2 GB from a stream that says its length and without limit from one that doesn't, before its header was read. The header comes first: a PNG's size is in its first 33 bytes, and a JPEG's frame header usually comes within its first segments.
- **S-03, the Windows margins cache never shrinks.** True. Each paper size asked about adds an entry for as long as the printer object is kept, and an expired entry is only overwritten when the same paper is asked about again. Custom sizes make the number of papers open-ended.
- **S-04, refused certificates remembered without limit.** True. One entry per host whose certificate was refused, and hosts announced on the network can be made up.
- **S-05, announcements can point Latiprimere at any private address and port.** True, and inherent to printing to printers found by mDNS. Loopback, the metadata services and multicast are already refused ([ADR 0058](0058-hardening-after-security-review.md)). Limiting the ports to 631, 80, 443 and 8631 would break printers and print servers on others, such as `ippeveprinter`'s.
- **S-06, the address store's entries aren't held to the address rules.** True, and decided on purpose with ADR 0058: the file is the application's own, and an application may add a printer on its own machine. Anyone who can write it can do more harm than that.
- **S-07, PDFium renders one page at a time in a process.** True, as PDFium isn't thread-safe. `PdfiumOptions.RenderTimeout` and the web app guide already say so.
- **S-08, watching a printer stamps failures with the system clock.** True, and wider: the default watch members wait with the system's timers too. The default implementations in `Latiprimere.Abstractions` have no print context to take a clock from.

## Decision

Owner, 2026-12-01: "Audit items first", accepting the proposed fix for each.

1. **Looking up a printer by name on a network that can't be searched** throws a `PrintException` naming the printer, with the network's exception inside. Other exceptions pass through, as they are faults in Latiprimere. The errors counted as the network's are the ones listing printers already caught, now checked in one place. `StartBrowse` moves inside the `try`.
2. **Images are refused before they are read whole:**
   - **The first 64 KiB are read first,** and the size the header declares is checked against the pixel limit, so an image too large to print is refused before the rest is read. A JPEG whose frame header comes later, behind large colour profiles, is checked once it is read whole, as before.
   - **Image files over 512 MiB are refused,** the same as the default limit for a PDF ([ADR 0060](0060-announced-names-and-pdf-memory.md)): before anything is read from a stream that says its length, or once that much has been read from one that doesn't. **No setting:** a printable JPEG or PNG is far smaller, and a setting would be needed on `IppNetworkOptions`, `CupsOptions` and `WindowsOptions` alike.
3. **The Windows margins cache removes expired entries** each time it adds one, so it holds only the papers asked about in the last five minutes.
4. **At most 64 hosts' refused certificates are remembered.** Past that, one already remembered is forgotten before a new one is added. Only the error for the most recent failure at a host uses it, and a host's next refusal remembers it again.
5. **Announcements: documented, not restricted.** The network printers page says an announcement can point Latiprimere at another host on the network, at any port.
6. **The address store: no change.** ADR 0058's reasoning stands.
7. **PDFium: documented.** The web app guide adds that rendering many PDFs at once takes as long as rendering them one after another, and that several processes give more throughput.
8. **Status polling takes a `TimeProvider` internally,** for its waits and for the time on a status that couldn't be read. The default watch members pass the system's, as they have no other, and tests can pass their own.

## Consequences

- An application that looks up `ipp:dnssd:` printers handles a network that can't take multicast as it does any other printing failure.
- An image over 512 MiB, which printed before, is now refused. No printable image is expected to be that large.
- Memory for the Windows margins cache and the refused certificates is bounded however long a printer or print system is kept, and however many hosts announce themselves.
- Nothing changes in the public API.
