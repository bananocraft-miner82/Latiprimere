# 0093: Searching the network where multicast replies don't arrive

- Status: Accepted (owner, 2026-12-28: "Accept, build it here"). Built on `feature/scanning`
- Date: 2026-12-26

## Context

On 2026-12-26 this PC stopped finding the owner's Canon and HP in a network search, though both were on and answered at their addresses. The same search had found both earlier that day. Printers and scanners are affected alike, as they share the search.

**How the search works today:** `DnsSdBrowser`, over Tmds.MDns, asks from port 5353 and listens there for replies, which devices send to every machine on the network (multicast).

**What was measured,** from `dotnet`, which the firewall allows on this network. Each row ran for 6 seconds, twice, with the same result:

| How it asked | What arrived |
|---|---|
| Not at all, only listening on port 5353 | Nothing |
| For replies to everyone, from port 5353, as today | Only this PC's own questions |
| For replies to this PC only, from port 5353 | Only this PC's own questions |
| From a port of its own | Both devices, both times it asked |

So:
- **No multicast from other machines reaches this PC.** Its own does, so the sockets work.
- **A direct reply to port 5353 doesn't help,** as other programs on this PC have that port open too: Windows' own DNS client, Bonjour, a browser, TeamViewer and NVIDIA's software. [RFC 6762](https://www.rfc-editor.org/rfc/rfc6762) (section 15.1) says such a reply typically reaches only the first program to open the port.
- **A question from any other port has to be answered directly** (RFC 6762, section 6.7). It is the standard's simple way to ask (section 5.1).
- **One direct reply has everything a search needs.** Both devices gave the name, port, address and details of each service in one packet, within about 0.1 seconds.

**Not known:** why the multicast stopped. The Wi-Fi access point or router, or this PC's Wi-Fi adapter, may be dropping it. The fix doesn't depend on which, and other people's networks do the same for reasons of their own.

## Decision

**N1. Every search asks both ways.** Beside today's search, it asks from a port of its own on each network interface, over IPv4 and IPv6, at the start and again after a second. What either way finds goes into the same `AnnouncementCollector`, so everything after that stays as it is. Listing, a lookup by name, a lookup by UUID and the scanner search all gain it, as all use `DnsSdBrowser`.

**N2. A small reader of DNS messages of our own,** in `Latiprimere.Common/Discovery`. Tmds.MDns can't ask from another port, and doesn't share its reader. Ours reads only the five record types a search needs: PTR, SRV, TXT, A and AAAA. No package gains a dependency.

**N3. Replies are untrusted input.**
- A reply is read only if it repeats the search's random ID, comes from port 5353, and comes from an address on the interface's own subnet, which RFC 6762 (section 11) requires.
- A malformed reply is dropped whole. Compressed names can only point backwards, and names and packets have the standard's size limits.
- The limit of 1,000 services and the rules on which addresses may be used ([ADR 0058](0058-hardening-after-security-review.md)) apply unchanged.
- Anyone on the network can still answer a search falsely, as they can today. This neither adds to that nor fixes it.

**N4. Services in one reply are recorded together,** before a search may stop. A lookup by name stops at the first plain IPP answer, so taking them one at a time could miss the encrypted address beside it.

**N5. If a reply leaves something out,** such as the address, the search asks for it once, within the same time.

**N6. A search fails only if neither way can start.** Today it fails if port 5353 can't be used.

**N7. No new option and no change to the public API.** A search takes as long as it does now.

### Alternatives

- **Ask for direct replies from port 5353.** Tried above: nothing arrives.
- **Only ask from our own port, and drop Tmds.MDns.** One dependency fewer. But today's way also finds devices whose own address is misconfigured, which N3's subnet rule leaves out, and hears a device say it is leaving. Worth another look once this has been in use.
- **Use the operating system's search.** That is a native binding for each platform, which [ADR 0010](0010-direct-ipp-adapter-design.md) decided against.
- **Add it to Tmds.MDns.** The fix would wait for someone else's release. It can still be offered to them later.
- **Leave it, and say to add devices by address.** That works today, but a search that finds nothing looks like a fault in Latiprimere.

### Work packages

| Package | What | Size |
|---|---|---|
| **ND-1** | Writing questions and reading replies, tested with cleaned captures of both devices' replies and with malformed ones | S |
| **ND-2** | Asking from our own port on each interface, tested against a scripted device | S |
| **ND-3** | Joining it to `DnsSdBrowser`, N4 to N6 | S |
| **ND-4** | Searches on this PC, the harness, the changelog and the network guide | S |

**Done when** the CLI's `list` and `scanners` find both devices from this PC in 10 searches of 10 while its multicast is still broken, and every existing discovery test passes.

### Where to build it

**On `feature/scanning`,** as the search code moved to `Latiprimere.Common` there (SC-2) and the scanner search needs the fix too. The drawback: printing's fix then waits with scanning for ICT Recht's answers. If they take long, the fix can go to `main` first: most of it is new files, but the search code is still in `Latiprimere.Ipp` there, so joining it up would have to be done twice. (The owner lifted that wait on 2026-12-28, so nothing holds the fix back now.)

## What building found (2026-12-28)

- **The Canon needs N5.** Asked for printers and scanners together, it gives everything about its scanner but leaves out the printer's details (TXT). It gives them when asked for them alone.
- **IPv6 asks 0.2 seconds after IPv4.** Some devices give only IPv6 addresses in a reply over IPv6. If that came first, the same printer would seem to be at two addresses, and a search by UUID refuses a UUID that two hosts claim.
- **Each reply's own addresses come first,** before ones known from earlier replies. So a false reply can't lend its address to the real printer's, which would hide from a search by UUID that two hosts claim it.
- **A service is collected only once its port, details and an address are known.** One that never gives all three is left out of this way of asking; today's way still treats it as before.
- **At most 100 services are asked about again** in one search, on each interface, as each costs a question to the whole network.

**On this PC, with its multicast still broken:** the old way on its own found nothing in 6 seconds. The CLI's `scanners` and `list` each found both the Canon and the HP in 10 searches of 10.

## Consequences

- Printers and scanners are found on networks that drop multicast replies.
- Windows may find devices for a program with no firewall rule: Python, which has none for private networks here, got the direct replies too. Where someone has declined Windows' firewall prompt, which adds a rule that blocks, this hasn't been tried.
- Each search sends two more questions on each interface, and gets replies meant only for this PC.
- About one more file of code that reads what the network sends, and so has to be kept safe.
- **Not fixed by this:** with `RequireEncryption`, a lookup by name can stop at the plain announcement when the encrypted one comes in a later packet. That is a separate change.
