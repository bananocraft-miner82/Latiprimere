# 0102: Both sides on a one-sided feeder, in the scan dialog

- Status: Accepted (owner, 2026-12-30: "Accept, start TS-2"), every decision as recommended
- Date: 2026-12-30

## Context

Owner, 2026-12-30, after trying the scan dialog ([ADR 0099](0099-scan-dialog-for-avalonia.md)): can both sides be scanned from the feeder, and if not, could Latiprimere do it? Then: "Write the ADR".

**Where it stands:**
- **A feeder that scans both sides is supported.** `ScanOptions.Duplex` asks for it, `ScannerCapabilities.SupportsDuplex` says whether it can, and the dialog offers "Both sides of the paper". It has only been tried on the simulated scanner.
- **The owner's Canon TS7500i has a one-sided feeder,** as it reports itself, for up to 35 sheets. So the dialog doesn't show the setting. The HP ENVY 5540 has no feeder.
- **It can be done by hand now:** scan the fronts, put the stack back, scan the backs, then drag each back into place. For 20 sheets that is up to 20 pages to move.

ADR 0099 named this as the first thing to add after the dialog.

**What makes it harder than it sounds:**
- **The backs usually come last page first.** A stack turned over as a whole starts with its last sheet. A few feeders, or a user who turns the sheets one by one, give them in the other order.
- **The backs may be upside down,** depending on the feeder and on how the stack was put back.
- **Two sheets fed as one** shift every pair after them. The scanner reports no error that we know of; the number of pages is the only sign.
- **How to put the stack back differs per scanner,** so the dialog can't say "turn it over" and be right for all.

**What the Canon did** (TS-1, tried by the owner, 2026-12-30): the backs came last page first. They were the same way up as the fronts only when the stack was put back with care, with the same edge first.

## Decision

Accepted 2026-12-30, each point as recommended.

### D1. The same setting, whatever the feeder (Q1)

- **"Both sides of the paper" is also shown for a one-sided feeder,** unless the scan is from the glass. A line below it then says: "In two passes: first the fronts, then the backs."
- **A feeder that does both sides itself is always used that way.** Two passes are only for one that can't, or can't as JPEG.
- **Both passes are from the feeder,** also with "Feeder, else the glass", as two-sided scans are now.
- **The scanner is asked for one side each time.** To the library these are two ordinary scans.
- *Alternative:* a separate setting or button. The user would then have to know what their scanner can do.

### D2. The steps

1. **Scan** scans the fronts, and shows them as they come.
2. **The dialog asks for the backs,** where it now shows messages: "Now the backs. Put the whole stack back in the feeder, so that the other side of each sheet is scanned. Keep the sheets in order, with the same edge going in first."
3. **Scan the backs** takes the place of Scan. **Leave out the backs** ends it there, with the fronts as they are.
4. **The backs are added after the fronts as they come.** When the pass has ended and the numbers match, each goes behind its front.
5. **The dialog says so:** "Both sides of 12 sheets are in order."

**Between the passes,** the scanner and its settings can't be changed, so both sides are scanned alike. Pages can be looked at and turned, but not moved or deleted, as that would undo the pairs. Done is off until the backs are scanned or left out, so they aren't forgotten.

**A stack larger than the feeder** is done in parts: both sides of the first, then both sides of the next. Pages scanned before are left alone.

### D3. The order, and putting it right (Q2)

- **The backs are taken as last page first.**
- **Two buttons stay beside the result,** until a page is moved or deleted, or something else is scanned:
  - **Reverse the backs,** if they came in the other order.
  - **Turn the backs upside down,** which turns all of them by half. As with other pages, only how they are shown and written changes, so no quality is lost.
- **Both are remembered for that scanner while the app runs,** so the next stack comes out right at once. Nothing is written to disk, as in ADR 0099.
- *Alternative:* find out from the pages themselves. That takes reading their text, which is far more than this is worth.

### D4. When the numbers differ (Q3)

- **Nothing is paired.** The fronts stay first and the backs after them, as scanned. The dialog says so: "There are 12 fronts and 11 backs, so they weren't put in order. Two sheets may have gone through together."
- **The user can scan the backs again,** which replaces only the backs, or keep the pages as they are and arrange them by hand. With fewer fronts than backs, both sides can be scanned again too, as it is probably a front that is missing (since the [review](#after-the-review-2026-12-30)).
- **Never a guess:** a contract with its pages paired wrongly is worse than one that is plainly not in order yet.
- **What this can't catch:** as many sheets fed double in both passes gives equal numbers. The guide says to look through the pages.

### D5. When a pass ends early

- **A jam, a stop or a failure during the fronts:** the pages so far stay, as now. The button says **Scan the rest of the fronts**; the backs can also be scanned next, or left out.
- **During the backs:** the backs so far stay, and the button says **Scan the rest of the backs**. They are paired once the numbers match.
- **An empty feeder** is refused before anything is asked of the scanner, as now, and the dialog goes on waiting for the backs.
- **The memory limit** counts both sides. If it is reached during the backs, they are left unpaired, with the message there is now. In either pass, that ends scanning both sides, as there is no room for the rest.
- **Cancel or closing the window** asks first if there are pages, as now.

### D6. Blank backs stay

A sheet printed on one side gives a blank page, which the user can delete once the pages are in order. Leaving out blank pages by itself stays a suggestion for later: it would help every scan, not only this one.

### D7. Only in the dialog, without new public API

- **It takes a person to turn the stack,** so it belongs where there is one. `ScanOptions.Duplex` in code is still refused by a feeder that can't.
- **`ScannedPages` gives the pages in their final order,** so an app changes nothing.
- **An app that already sets `ScanDialog.Options` with `Duplex`** gets two passes where it was ignored before. The dialog isn't released yet, or if it is by then, the changelog says so.
- **The logic uses no Avalonia types,** as the rest of the dialog's, so another dialog can share it.

### D8. Language and accessibility

- **About a dozen new texts,** in English and Dutch. The Dutch has to be checked by someone fluent before release.
- **A screen reader is told** when the backs are wanted, when the pages are in order, and when the numbers differ. The keyboard goes to the button for the next step.

### D9. Tests

- **The logic:** pairs for 1, 2 and many sheets; the other order; numbers that differ; a pass that ends early and is resumed; the backs left out; two stacks after each other; the memory limit; closing between the passes.
- **The window:** the steps by keyboard only, and what a screen reader is told.
- **The simulated scanner** as one with a one-sided feeder.
- **By hand,** on the owner's Canon: done 2027-01-01, with three numbered sheets, from a Mac.

### Work packages

Each is shown to the owner before the next starts.

| | What | Size |
|---|---|---|
| **TS-1** | A trial on the Canon with the dialog as it is: three sheets numbered 1 to 6, both passes. It shows in which order the backs come, and whether they are upside down. **Done 2026-12-30:** last page first, as D3 takes them. | S |
| **TS-2** | The logic, without a window (D1 to D7). **Built 2026-12-30.** | M |
| **TS-3** | The window, texts, guide and changelog (D2, D3, D8). **Built 2026-12-30.** Still to do: trying it on the Canon | M |

TS-1 came first because D3 rests on it. It agrees with D3, and shows that **Turn the backs upside down** is needed: a stack put back the other way round is an easy mistake.

### TS-2 as built (2026-12-30)

- **`TwoPassScan`** holds one stack: its fronts, its backs, and which belong together. `ScanDialogModel` takes the steps, in a file of its own.
- **Pages can't be moved or deleted from the start of the first pass,** not only between the passes, as that would undo the pairs just as well.
- **Both passes use the settings of the first,** also if the app or the scanner's answer would change them.
- **The numbers count, not how a pass ended.** If the last back has come through when the scanner reports a jam, the pages are put in order, and the jam is still shown.
- **Backs that are scanned again replace the old ones once the first new page is there.** An empty feeder therefore costs nothing.
- **A pass that gives no pages changes nothing.** The user can still finish the fronts after trying the backs too early.
- **Backs that this scanner gives upside down are turned as they come in,** so the user sees them upright at once, and what they turn themselves stays.
- **Reversing and turning** can't be done any more once a page is moved or deleted, or another scan has given a page.
- **How many fronts were scanned is shown before the backs are asked for,** so the user can compare it with the stack.

### TS-3 as built (2026-12-30)

- **What to do next is above the button that scans,** apart from messages about what went wrong, so after a jam both are there. It scrolls if it is long, and all the buttons stay in sight on a small screen, in both languages.
- **The coloured button is the likely next step:** the one that scans while a side is still to come, and **Done** once the pages are in order.
- **The keyboard stays on the button that scans,** also once the pages are in order, as after any other scan: another stack may follow. After **Leave out the backs** it goes to **Done**, and holding Enter doesn't press that too.
- **"Go back"**, when asked whether the pages can go, returns to the next step. While that is asked, the question takes the place of what to do next.
- **An empty feeder between the passes** no longer brings up the glass, which is no way out there.
- **Pages can't be dragged** until both sides are in order. No line shows where one would go.
- **A screen reader** hears "In two passes: first the fronts, then the backs" with the setting, and what to do next as it changes.

### After the review (2026-12-30)

- **A key that is held does one thing only,** whichever button it presses, and so does Escape. Before, a held Enter on "Go back" or Cancel could press the next button as well, which scanned the backs too early or gave the app the pages.
- **The memory limit ends the two passes.** The pages stay as scanned, and **Done** works. If there are backs among them, the message says that they aren't in order.
- **A scan that gives nothing leaves the stack before it alone,** so its backs can still be reversed or turned.
- **With fewer fronts than backs,** the button says **Scan both sides again**. The new pages replace those of this stack, once the first is there. Scanning only the backs again is still possible, as a sheet too many may have been put back.
- **Reversing and turning say what they did,** in a line that a screen reader reads out.
- **All the fronts are counted** before the backs are asked for, not only those of the last scan.

## Questions for the owner

Answered 2026-12-30, each as recommended (owner: "Accept, start TS-2").

1. **Q1. The same setting for both kinds of feeder?** *Recommended: yes (D1). The user asks for both sides, and the dialog finds the way.*
2. **Q2. Take the backs as last page first, with a button to reverse them?** *Recommended: yes (D3); the Canon does so.*
3. **Q3. If the numbers differ, leave the pages as scanned and say so?** *Recommended: yes (D4).*
4. **Q4. Release the scan dialog first, and this after it?** *Recommended: yes, on a branch of its own. The dialog works without it, and the crash fix on its branch shouldn't wait.*

## Consequences

- **Both sides can be scanned with a one-sided feeder,** in two passes and without dragging pages.
- **The dialog gains a state between two scans,** which every button has to take into account. That is the main cost, and where mistakes are most likely.
- **The user still has to look through the pages,** as a sheet fed double can't always be noticed.
