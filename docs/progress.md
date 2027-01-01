# Progress Log

Newest entries first. Each entry records what was done, what was learned, and what's next. Milestone checkboxes live in [plan.md](plan.md).

## Current status

| Item | Value |
|---|---|
| Phase | 4: PCLm, images and text, and events, before 1.0 ([phase-4-plan.md](phase-4-plan.md), accepted 2026-11-20). P4-1 to P4-6 and P4-8 to P4-10 done ([ADR 0045](decisions/0045-pdf-writer.md) to [ADR 0049](decisions/0049-following-printers-and-jobs.md), [ADR 0054](decisions/0054-rasteriser-options.md) to [ADR 0057](decisions/0057-api-review-phase-4.md)), with printable area and borderless printing brought into 1.0 ([ADR 0061](decisions/0061-printable-area-and-borderless-printing.md), [ADR 0062](decisions/0062-api-review-printable-area.md)). P4-7, the sign-off's additions, to come. Phase 3 ([phase-3-plan.md](phase-3-plan.md)) is done but for its checks on the HP, the Mac (P3-8) and the stable switch, which wait for the sign-off |
| Released | `11.0.16-preview`, tagged 2026-12-27, with everything merged since `11.0.15-preview`: resolution and pages per sheet (#84); the designer's rework, the Panel and its flow modes (#87, #88); office and label settings and job accounting (#90); shared source in `Latiprimere.Common` (#91); Kerberos (#92); several documents in one job (#93); the outbox (#95); embedded fonts (#96); documents as ZPL and ESC/POS (#97); and typing on the designer's pages (#98). The next release is a preview, or the first stable one, 1.0, after the sign-off ([releasing.md](releasing.md#the-first-stable-release-10)) |
| State | Merged into `main` since `11.0.16-preview`, not yet released: scanning ([ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md), #101, 2026-12-28), and cloud printing, CP-1 to CP-7 ([ADR 0094](decisions/0094-cloud-printing.md), #102, 2026-12-29). Also the print dialog (#103), its Save as PDF (#104), the scan dialog (#105), and both sides in two passes (#106), and the scan dialog's page tools (#107). Not yet merged: the Mac checks and their fixes, on `feature/fix-mac-issues`. Not yet tried on paper: the ZPL and ESC/POS builders, documents as either, and AppSocket |
| Next step | The rest of the sign-off on the HP, once it has black ink, and its Windows queue ([releasing.md](releasing.md#1-the-sign-off)). The Mac's part is done (see the entry below), and so is trying both sides in two passes on the Canon ([ADR 0102](decisions/0102-both-sides-on-a-one-sided-feeder.md)). Also trying the page tools on real scans ([ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md), PT-1 to PT-4 built), then reading the text of scans (OCR), with a trial and an ADR of its own. The scan dialog is built, SD-1 to SD-4 ([ADR 0099](decisions/0099-scan-dialog-for-avalonia.md), accepted 2026-12-30), and reviewed, and its API review accepted ([ADR 0101](decisions/0101-api-review-scan-dialog.md)). Before its release: its Dutch checked by someone fluent. The crash while PDFium draws a page is fixed (see the entry below); every release since 11.0.11-preview has it. Save as PDF in the print dialog is built, SP-1 to SP-3 ([ADR 0098](decisions/0098-save-as-pdf-in-the-print-dialog.md)), and its API review accepted ([ADR 0100](decisions/0100-api-review-save-as-pdf.md)). The print dialog for Avalonia is built, PD-1 to PD-6 ([ADR 0096](decisions/0096-print-dialog-for-avalonia.md)). Its API review is accepted ([ADR 0097](decisions/0097-api-review-print-dialog.md)). Before its release: its Dutch checked by a native speaker, and printing by hand. Still open on finished work: cloud printing's trial across the internet and an independent security review before 1.0; and a PIN and an account through a Windows queue's IPP route ([ADR 0084](decisions/0084-office-and-label-settings-and-job-accounting.md)). Universal Print (CP-8) waits for a tenant |
| Blockers | The sign-off waits on black ink for the HP; 1.0 also waits on the completed licence, whose Cover Page needs the KvK number once the business is registered. Owner: delete the leftover branches `post-release/v11.0.4-preview` and `post-release/v11.0.6-preview`, and reserve the `Latiprimere.` ID prefix on nuget.org ([releasing.md](releasing.md#one-time-setup-owner)). |
---

## 2027-01-01: macOS CI on a self-hosted runner

- **Why:** GitHub's macOS runners kept builds waiting.
- **Done:** the macOS jobs of build.yml, demo.yml and designer.yml, release builds included, run on the owner's self-hosted runner when it's online, and on `macos-latest` when it isn't. A new workflow, [choose-macos-runner.yml](../.github/workflows/choose-macos-runner.yml), asks GitHub which, as GitHub has no fallback of its own. The jobs keep their names, which the branch rules require.
- **Pull requests from forks and Dependabot** use GitHub's runner, as they get no secrets.
- **Next** (owner): the approval setting, the `RUNNER_STATUS_TOKEN` secret and the VM's setup ([macos-runner.md](macos-runner.md)). Until the secret is set, everything runs on `macos-latest` as before. Not yet run in CI.

## 2027-01-01: The Mac checks finished

**Run** (owner, at the printers and the Mac), on the same MacBook:

| Check | Result |
|---|---|
| HP ENVY 5540 over IPPS, its fingerprint pinned | `manual.test-page` passed |
| Canon TS7500i through the Mac's CUPS, a driverless queue | 7 passed, 2 skipped: black and white only, and the Windows queue |
| The print dialog, from the demo: both queues, the preview, Save with selected print settings, and a landscape page on the HP | Worked |
| The scan dialog, from the demo: a page on the Canon's glass, turned and handed to the app | Worked |
| Both sides in two passes on the Canon's feeder, three numbered sheets ([ADR 0102](decisions/0102-both-sides-on-a-one-sided-feeder.md)) | Worked |
| Ink levels, nothing printed | The HP 30% colour and no black level, the Canon 50% and 40%. "About right" to the owner |
| Borderless, nothing printed | The HP lists it on 11 sizes |
| The HP's details over IPP, nothing printed | Its web page, supplies page, icons and firmware (NBP1CN2023AR); it is identified on its display |
| Identifying the HP over IPP | Its screen said "Connected to mobile devices." |
| A refused option on the HP, `ipp:print-quality=6` | It printed all three pages: the HP ignores the option, as below |

**Noticed by the owner:** in the print dialog, with Copies back at 1, Collate is switched off but still shows the last choice. That is meant: a setting switched off isn't sent, and its choice comes back with it, as for the sides of a booklet. No change made.

**An option the printer doesn't have isn't refused by either printer.** Asked with Validate-Job, so nothing printed:
- **Without `ipp-attribute-fidelity`, which Latiprimere doesn't send,** both accept print quality 6 with `successful-ok-ignored-or-substituted-attributes` and name it as unsupported. IPP allows that. Latiprimere takes it as a yes, and tells nobody. The HP does the same with a paper size it doesn't have.
- **Sending `ipp-attribute-fidelity` isn't the answer:** the HP then refuses properly, but the Canon refuses even print quality 4, which it has.
- **Nor is refusing whatever the printer names:** both name `copies` when asked for 2, yet both printed two copies on 2026-12-31, and both list 1 to 99.
- So [ADR 0033](decisions/0033-validate-job.md) and the guide on network printers, which said a printer refuses such a job, were wrong for both.
- **Changed** (owner: "Only log a warning"): the job still prints, and Latiprimere logs a warning that names the settings. The guide and the ADR are corrected.
- **Checked** against both printers, through a relay that lets no job reach them: each job with print quality 6 logs the warning. Every suite passes on .NET 10 and 11, the CUPS and end-to-end ones included.
- **The end-to-end tests no longer hang in a terminal:** the scanning example asks for another page, and waited for the keyboard. Samples are now started with no input.
- **After a Mac restarts,** run `tools/macos-test-printers/install-test-printers.sh` again before the tests: its two servers stop, and jobs then stick on the `Raw` queue.

**With this, P3-8, the Mac's part of the sign-off, is done:** Spikes 1 and 4 on 2026-12-31, and the manual checks over CUPS and direct IPP, below and above.

**Still open for the sign-off on the HP,** which has run out of black ink: two copies over direct IPP again, as collated copies became the default after that check passed; its test page; and a borderless photo. Its Windows queue checks need the PC.

---

## 2026-12-31: Paper checks from the Mac, and collated copies by default

**Run** (owner, at the printers), with the harness's `manual` mode on the same MacBook:

| Printer | Route | Result |
|---|---|---|
| HP ENVY 5540 | Network, IPP | 6 passed, 3 skipped |
| Canon TS7500i | Network, IPP | 6 passed, 3 skipped |
| HP ENVY 5540 | The Mac's CUPS, a driverless queue | 5 passed, 2 failed, 2 skipped |

Skipped on the network: landscape, which neither printer lists, black and white only, which neither has, and the Windows queue. Reverse landscape and reverse portrait came out right on both.

**Found through the Mac's CUPS:**
- **Two copies of three pages, two-sided, came out as 1, 2, 1, 2, 3, 3.** Fixed, as below.
- **Landscape cuts off the page's ends,** as on 2026-11-25. macOS's `cgpdftoraster` ignores `print-scaling`, so the `auto-fit` sent since then does nothing there. Fixed, as below.
- **A page larger than the paper chosen is cropped,** for the same reason: an A4 page on 4 x 6 inch paper. Here `fit-to-page` does shrink it. Over the network Latiprimere renders the pages and shrinks them itself. Fixed, as below.
- **A tray alone says nothing about the paper in it.** With the photo tray and no `MediaSize`, an A4 page was sent and the HP stopped. The HP listed only its main tray's paper as loaded at the time, so Latiprimere couldn't tell. The check now asks for the paper's size as well.
- **The HP's cancelled photo job was reported as completed.** The HP answered `job-canceled-by-user`, but macOS's own `ipp` backend ended without an error, so CUPS recorded the job as completed, and Latiprimere passes on what CUPS says. Not something Latiprimere can see from the queue.

**Changed** (owner: "Make it the default"): copies are collated unless `Collate` is `false` ([ADR 0056](decisions/0056-typed-options-before-1-0.md#collated-by-default-2026-12-31)). The print dialog and the demo call the setting left alone "Default (collated)".

**Fixed for a Mac's own CUPS** (owner: "Fix them all"), as set out in [ADR 0067](decisions/0067-reverse-orientations-and-more-colour-modes.md#turning-pages-for-macoss-cups-2026-12-31):
- **A PDF with an orientation** is turned and shrunk by Latiprimere with PDFium, then sent as a page that is laid out already.
- **Any other PDF** goes with `fit-to-page`. That also mends a landscape PDF printed with the defaults, which CUPS had printed upright and cropped.
- **Checked without paper:** landscape, reverse landscape and a DL envelope through the Virtual-IPP queue, and the landscape pages again through `cupsfilter` with the HP queue's PPD. The whole page was there each time.
- **Tests:** all suites pass on .NET 10 and 11 with the Mac's test queues. Eight of the new tests fail with the fix switched off.

**Fixed in the tests:** the manual checks load PDFium on every system, not only on Windows, as neither printer takes PDF; and saving a printer's attributes takes more than 5,000 of them, which the HP has.

**On paper again, with the fixes** (owner, at the HP, through the Mac's CUPS): two copies two-sided, landscape, reverse landscape and reverse portrait, and a page from a chosen tray on a chosen paper size. All 4 checks passed.

**Left for the next day:** the HP over IPPS; the Canon through CUPS; the dialogs on a Mac; and two passes on the Canon.

---

## 2026-12-31: The first tests on a Mac, and three fixes

**Run** (owner: "we need to run Mac-based tests"), on a MacBook with macOS 27.3 on Arm, its own CUPS with the test queues of `tools/macos-test-printers`, and the HP ENVY 5540 and Canon TS7500i on the network. Nothing was printed on paper.

- **Spike 1:** the queues are listed, a PDF and raw data are submitted and cancelled, and a PDF to Virtual-IPP completes. It says 0 pages, where the checklist expects 3.
- **Spike 4, part A:** a virtual printer that announces itself through Bonjour is listed, and prints by its name.
- **The HP and the Canon:** status, ink levels and capabilities are read by name. The HP's scanner says it is stopped, as before.

**Found and fixed,** on `feature/fix-mac-issues`:
- **Printers and scanners went missing from searches that had found them,** as Tmds.MDns reports a device that doesn't answer its second query as gone. Its removals are now ignored ([ADR 0010](decisions/0010-direct-ipp-adapter-design.md)). It isn't only for Macs: it needs multicast that works, which the owner's Windows PC doesn't have, so it wasn't seen there. Before, 16 listings had the HP in 6 and the Canon in 9. After, 8 listings and 8 searches for scanners had both every time.
- **A Mac without queues was listed as a CUPS that failed,** as CUPS answers `client-error-not-found`. It is now an empty list.
- **Two end-to-end scenarios failed on a Mac** for want of the CUPS-PDF queue. `samples.examples.documents-printed` now skips there, and `cups.capabilities.printable-areas` checks the Virtual-IPP queue only.

**Tested:** new tests for each fix in the library, seen to fail before it where they could be; `ipp.discovery.mdns`, which CI runs, now also searches for 4 seconds. Every suite passes on the Mac with its test queues and the end-to-end scenarios: 7,178 tests on .NET 10 and 6,666 on .NET 11, of which 157 and 153 skipped for want of Windows, the container, a realm or a person.

**Not tried:** Windows and Linux with these fixes, which CI runs.

**Next:** the checks on paper from the Mac (P3-8), its print and scan dialogs, and two passes on the Canon.

---

## 2027-01-01: Turning the odd or the even pages in the scan dialog (ADR 0104, OE-1 and OE-2)

**Built** (owner: "Accepted, proceed"), on `feature/turn-odds-evens`: with more than one page, an arrow beside **Turn left** and **Turn right** opens a menu to turn the odd or the even pages. No public API was added. [ADR 0104](decisions/0104-turning-odd-or-even-pages.md#as-built-2027-01-01) says what was settled on the way, and the guide and the changelog name it.

**Tested:** 27 new tests. Of seven rules broken on purpose, the tests catch six. The seventh, that the dialog leaves the keyboard to an open menu, only matters where a menu is a window of its own, and was seen on real windows on Windows. The dialog's suites passed on Windows on .NET 10 and 11, and the demo's on .NET 10. The rest of the solution, and Linux, weren't run. The window was looked at in light and dark, in English and Dutch, and at its smallest.

**Not tried:** a real mouse and keyboard, a screen reader, Linux, a Mac, and a real stack.

**Next:** the owner tries it on a stack. The 10 new Dutch texts have to be checked by someone fluent.

---

## 2027-01-01: Turning the odd or the even pages in the scan dialog, proposed (ADR 0104)

**Proposed** (asked for by the owner): [ADR 0104](decisions/0104-turning-odd-or-even-pages.md) gives the scan dialog's two turn buttons a menu each, to turn the odd or the even pages, once there is more than one page. No code yet.

**Learned,** from a trial without a screen: Avalonia's `SplitButton` opens its menu with Alt+Down, which moves a page in this dialog, and both would happen. Numbers inside the turned arrow can't be read at the size of a button, and beside it they can.

**Accepted** the same day (owner: "Accepted, proceed"), every decision as recommended. The owner made `feature/turn-odds-evens` for it.

---

## 2026-12-31: The mouse wheel over a page that isn't drawn yet

Three of the scan dialog's tests failed on macOS in CI, on `feature/scan-dialog-page-tools`. None is specific to macOS; the run was only slow enough to show them.

- **Fixed in the dialog:** the wheel did nothing over the large page while that was still being decoded, or if it couldn't be shown, as only what is drawn is under the pointer. The part of the window with the pages now has a transparent background, so the wheel works all over it.
- **Fixed in the tests:** three gave a control the keyboard before the dialog had moved it itself, after a scan. One had failed on macOS, one failed on Linux while this was checked, and one hadn't failed. The other, about an adjusted page not showing as scanned first, could count the finished picture as an earlier one.

## 2026-12-31: The mouse wheel and icons in the scan dialog (ADR 0103)

**Added** (asked for by the owner), on `feature/scan-dialog-page-tools`: the mouse wheel goes from page to page in the scan dialog, and the buttons under a page are icons with tooltips. An app can have words instead, with the new `ScanDialog.PageButtons`, and the demo's Scan page has a tick box for it. [ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md#asked-for-by-the-owner-2026-12-31) has the details.

**Tested:** 12 new tests. Twelve rules were undone on purpose, and every time a test failed. The window was looked at in light and dark, in English and Dutch, and at its smallest.

Every suite passed on Windows (14,378 tests, 450 of them skipped for want of a printer) and on Linux (in WSL).

**Not tried:** a real mouse wheel or touchpad.

---

## 2026-12-31: Adjusted pages no longer flash as scanned (ADR 0103)

**Fixed** (reported by the owner, who then said "Make the fix"), on `feature/scan-dialog-page-tools`: when an adjusted page was chosen in the scan dialog, it was shown as scanned for a moment. Its outline is now shown until it is ready, for 0.2 to 0.3 seconds. The page the app gets was always right. [ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md#found-by-the-owner-2026-12-31) has the details.

**Tested:** two new tests, which look at every frame from when the page is chosen, also for a page that can't be adjusted. Each part of the fix was undone on purpose, and a test failed.

Every suite passed on Windows (14,354 tests, 450 of them skipped for want of a printer) and on Linux (in WSL).

---

## 2026-12-31: Review of the page tools (ADR 0103)

**Fixed** (owner: "Fix all three"), on `feature/scan-dialog-page-tools`, after a review of the whole branch: a second finger on the crop frame made it jump; changing the shades of every page took hundreds of megabytes for a moment, and now about 70; and the number fields of both dialogs refused decimals written as in Persian or Arabic. [ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md#review-2026-12-31) has the details.

**Tested:** 18 new tests. Each part of the fixes was undone on purpose, ten in all, and every time a test failed. The memory was measured in the real dialog on Windows, before and after.

Every suite passed on Windows (14,350 tests, 450 of them skipped for want of a printer) and on Linux (in WSL).

**Not tried:** a real finger; the touches in the tests are simulated.

**Next:** as below, the owner's trial on real scans.

---

## 2026-12-31: Page tools in the scan dialog, guide and trying it out (ADR 0103, PT-4)

**Built** (owner: "Start PT-4"), on `feature/scan-dialog-page-tools`: the guide, the changelog, the packages' descriptions and the demo's texts say what the page tools do. The API review found nothing to change, as nothing public was added. [ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md#pt-4-as-built-2026-12-31) has the details.

**Fixed on the way:** faint print vanished on the screen when its contrast was raised, though the page the app gets had it, and darker. The tests of PT-3 used large blocks of colour, which don't show this; it came out on a page with small print. Its shades are now changed before it is made smaller.

**Tested:** 12 new tests; those for the fault failed before the fix. All of the 12 rules broken on purpose were caught, one only once its test was sharper. Tried on made-up A4 pages with print of 7 to 12 points, one of them crooked and one faint: on Windows, with Native AOT too, and on a Linux desktop (in WSL) with a mouse and keyboard driven by a program. On Windows, the fields and sliders were also read and set as a screen reader does.

Every suite passed on Windows (14,314 tests, 450 of them skipped for want of a printer) and on Linux (in WSL).

**Not tried:** a real scan, a finger, a screen reader itself, a Mac, and a Linux desktop outside WSL.

**Next:** the owner's trial: three or four scans from the Canon in `private/scans`, with small print at 300 and 600 dpi, a crooked page and a faint one, and the result on paper. The Dutch texts have to be checked by someone fluent.

---

## 2026-12-31: Page tools in the scan dialog, straightening and tones (ADR 0103, PT-3)

**Built** (owner: "Start PT-3"), on `feature/scan-dialog-page-tools`: besides cropping, the scan dialog can straighten a page by up to 10 degrees, and change its brightness and contrast, each with a number and a slider. The page on the screen follows at once, made by the same code as the page the app gets. No public API was added. [ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md#pt-3-as-built-2026-12-31) says what was settled on the way.

**Learned:** in Avalonia's number field, the first press of an arrow key only drops the selection, and the second one changes the number. The page tools' fields now change at the first. The print dialog's number fields are the same kind, and not changed.

**Tested:** 40 new tests, 11 of them with Avalonia's real decoder, which compare the page on the screen with the page that is made. Of 39 rules broken on purpose, 36 were caught, three of them only once the tests or the code were improved; the other three turned out to do nothing and were taken out. The dialog was also looked at in real windows on Windows, in light and dark, English and Dutch, and as small as a 200% screen leaves it.

Every suite passed on Windows (14,290 tests, 450 of them skipped for want of a printer) and on Linux (in WSL).

**Not tried:** a real scan, moving a slider by hand or with a finger, a screen reader, a Linux or Mac desktop, and Native AOT, which PT-4 has.

**Next:** PT-4: the guide, the demo, the changelog, the API review, Native AOT, Linux, and trying it by hand. The trial on scans of the owner's is still to do. Six new Dutch texts and five that changed have to be checked by someone fluent.

---

## 2026-12-31: Number fields in the print dialog

**Fixed** (owner: "Fix the number fields"), on `feature/scan-dialog-page-tools`: every number field in the print dialog now reads a decimal point and a decimal comma alike: copies, a paper size of one's own, priority, darkness, speed, and the printer's own settings. Before, "12.5" typed with Dutch settings became 125, or the most the field takes: 12.5 copies became 99 on the test printer. Now it stays 12.5, which the dialog refuses for a whole number such as copies. The print dialog isn't released yet, so the changelog doesn't mention it.

**Learned:** Thousands can no longer be grouped, so "1.000" is 1. The field shows what it read once the user leaves it.

**Tested:** one new test types into all seven boxes, with both separators and both cultures; it failed before the fix. The print dialog's suite (420 tests), the demo's and the Designer's passed on Windows and on Linux (in WSL). The other suites weren't run again, as nothing they use changed.

**Not done:** the demo's own number fields, on its Print tab and its Settings page, are the same kind and not changed.

---

## 2026-12-31: Page tools in the scan dialog, cropping (ADR 0103, PT-2)

**Built** (owner: "Start PT-2"), on `feature/scan-dialog-page-tools`: the scan dialog can crop a page, or every page alike, by dragging a frame or typing millimetres. After Done, the cropped pages are made again, with progress and a Stop button. No public API was added. [ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md#pt-2-as-built-2026-12-31) says what was settled on the way.

**Learned:** Avalonia's number field reads "12.5" as 125 with Dutch settings. The scan dialog now takes a point or a comma. The print dialog's number fields, such as those for a paper size of one's own, are the same kind without that. They had the fault too, since fixed (see the entry above).

**Fixed on the way:** a long status text in the scan dialog was cut off, and now wraps.

**Tested:** 90 new tests, 11 of them with Avalonia's real decoder. Of 55 rules broken on purpose, 53 were caught, eight only once the tests were improved; one change made no difference to the result, and one rule turned out to do nothing and was taken out. The dialog was also looked at in real windows on Windows, in light and dark, English and Dutch, and as small as a 200% screen leaves it.

In the full runs, on Windows (14,202 tests, 450 of them skipped for want of a printer) and on Linux (in WSL), every suite passed but the scan dialog's two, which failed on .NET 11 only. There, a `decimal` made from a `double` keeps every stray digit, so the most that could be cut off came out a tenth of a millimetre less; it is now rounded first. And one test could start before Avalonia was ready. Both are fixed, and those two suites and the demo's then passed on both systems.

**Not tried:** a real scan, dragging the frame by hand or with a finger, a screen reader, a Linux or Mac desktop, and Native AOT, which PT-4 has.

**Next:** PT-3, straighten, and brightness and contrast. The trial on scans of the owner's is still to do. The 25 new Dutch texts have to be checked by someone fluent.

---

## 2026-12-31: Page tools in the scan dialog, making a page again (ADR 0103, PT-1)

**Built** (owner: "Start PT-1"), on `feature/scan-dialog-page-tools`: the code that straightens, crops and brightens a page and makes it again as a new JPEG. The dialog doesn't use it yet, so nothing changes for users, and no public API was added. [ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md#pt-1-as-built-2026-12-31) says what was settled on the way.

**Learned:** Avalonia's headless platform decodes nothing, so these tests have a project of their own, with Avalonia's real decoder. It found at once that a greyscale page couldn't be adjusted, since fixed.

**Tested:** 93 new tests, 23 of them with Avalonia's real decoder, and 26 rules broken on purpose, each caught; four only once the tests were improved. Every suite passed on Windows (14,022 tests, 450 of them skipped for want of a printer) and on Linux (in WSL, 55 runs).

**Not tried:** a real scan, a Mac, and Native AOT, which PT-4 has.

**Next:** the trial on three or four scans of the owner's, in `private/scans`: small print at 300 and 600 dpi, a crooked page and a faint one. Then PT-2, cropping in the window. The one new Dutch text has to be checked by someone fluent.

---

## 2026-12-30: Both sides on a one-sided feeder, the review's findings fixed (ADR 0102)

**Fixed** (owner: "Fix all six"), on `feature/scan-duplex-manually`: a held key presses one button only, the memory limit ends the two passes, a scan that gives nothing leaves the buttons for the backs, a screen reader hears what those buttons did, both sides can be scanned again when a front is missing, and all the fronts are counted. [ADR 0102](decisions/0102-both-sides-on-a-one-sided-feeder.md#after-the-review-2026-12-30) has the details. No public API was added.

**Tested:** 15 more tests, and 12 rules broken on purpose, each caught. Every suite passed on Windows (13,836 tests, 450 of them skipped for want of a printer). On Linux (in WSL) one of the new tests failed once under load: it waited between a held key's release and its next press, which come at the same moment on Linux. The test is corrected, and the dialog's suite then passed there three times at once. Every other suite passed.

**Not tried:** two passes on the Canon, a screen reader, and a Linux or Mac desktop.

**Next:** the owner tries three numbered sheets on the Canon. The 7 new Dutch texts, with the 19 from TS-2, have to be checked by someone fluent.

---

## 2026-12-30: Page tools in the scan dialog, proposed (ADR 0103)

**Proposed** (owner: "Write the ADR for the page tools"): [ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md) lets the user crop, straighten and brighten a page in the scan dialog. An adjusted page is made again as a new JPEG, so what is cut off is gone. No code yet.

**Learned:** Avalonia 12 saves JPEGs itself, so no new package is needed. On made-up A4 pages, making one again took about a quarter of a second at 300 dpi and three quarters at 600 dpi. Whether small text stays sharp enough has to be tried on real scans.

**Accepted** the same day (owner: "Accept ADR 0103"), every decision as recommended. The owner made `feature/scan-dialog-page-tools` for it.

**Next:** PT-1, making a page again, with a trial on real scans of the owner's.

---

## 2026-12-30: Both sides on a one-sided feeder, the window (ADR 0102, TS-3)

**Built** (owner: "Start TS-3"), on `feature/scan-duplex-manually`: the scan dialog's window says what to do between the two passes, and has the buttons to scan or leave out the backs, to reverse them and to turn them upside down. The keyboard goes to the next step, and a screen reader is told. [ADR 0102](decisions/0102-both-sides-on-a-one-sided-feeder.md#ts-3-as-built-2026-12-30) says what was settled on the way. The guide has a section on it, and the changelog names it. With this, what the TS-2 entry held back from release is complete.

**Tested:** 7 new window tests, and 18 rules broken on purpose, each caught. In the full runs, every suite passed on Linux (in WSL, 53 runs). On Windows 60 of 61 runs passed; tests that need a printer were skipped. The other was `GivenJobsLeftTooLongWhenCleanedUpThenEachEndsAsItShould` in the cloud printing server's suite, which this change doesn't touch: a document was still there after the clean-up. That suite then passed all 6 times it was run again. The cause isn't known.

**Reviewed** the same day (owner: "run a review of the changes made in this branch"): six findings, since fixed (see the entry above). They are about a held Enter key, the memory limit between passes, a failed scan that takes the buttons for the backs away, a screen reader that hears nothing when the backs are reversed or turned, advice that can't help when a front is missing, and the number of fronts shown after a jam.

**Not tried:** two passes on the Canon, a screen reader, and a Linux or Mac desktop.

**Next:** the owner tries three numbered sheets on the Canon. The 19 Dutch texts from TS-2 have to be checked by someone fluent. The page tools are proposed in an ADR (see the entry above).

---

## 2026-12-30: Both sides on a one-sided feeder, the logic (ADR 0102, TS-2)

**Built** (owner: "Accept, start TS-2"), on `feature/scan-duplex-manually`: the scan dialog's logic scans the fronts, waits for the stack to be put back, scans the backs and puts each behind its front. The backs can be reversed or turned, and that is remembered for the scanner while the app runs. When the numbers differ, nothing is paired. [ADR 0102](decisions/0102-both-sides-on-a-one-sided-feeder.md#ts-2-as-built-2026-12-30) says what was settled on the way. No public API was added.

**Tested:** 30 new tests, one of them over eSCL with the simulated scanner. Of 26 rules broken on purpose, the tests catch every one. Every suite in the solution passes on Windows and on Linux (in WSL); tests that need a printer were skipped.

**Not to be released yet:** the window shows "Both sides of the paper" for a one-sided feeder, but not yet what to do between the passes.

**Next:** TS-3, the window, once the owner has seen this. The 19 new Dutch texts have to be checked by someone fluent.

---

## 2026-12-30: Both sides on a one-sided feeder, proposed (ADR 0102)

**Proposed** (owner: "Write the ADR"): [ADR 0102](decisions/0102-both-sides-on-a-one-sided-feeder.md) lets the scan dialog scan both sides with a feeder that only does one, in two passes, and puts the pages in order. No code yet. The Canon TS7500i was asked what it can do, and reports a one-sided feeder for up to 35 sheets.

**Tried by the owner on the Canon** (TS-1): the backs came last page first, as the ADR takes them, and the same way up only when the stack was put back with the same edge first.

**Accepted** the same day (owner: "Accept, start TS-2"), every decision as recommended. The owner also asked for page tools, such as cropping, and for OCR later; each needs an ADR ([ADR 0099](decisions/0099-scan-dialog-for-avalonia.md#suggestions-not-in-this-adr)).

---

## 2026-12-30: Review of the scan dialog's branch

**Reviewed** (owner: "Review the changes made in the branch"), and all seven findings **fixed** (owner: "Fix all seven"), on `feature/scan-dialog-avalonia`. None had been released. [ADR 0099](decisions/0099-scan-dialog-for-avalonia.md#changed-after-a-review) lists them: memory for progressive JPEGs, the window on a small screen, holding Delete, the list jumping back, a setting lost while a scanner is read, scanners of one name to a screen reader, and long messages from the keyboard. The last two are fixed in the print dialog too, and so is the window on a small screen (owner: "Fix the print dialog"): its printer and settings now scroll together, and Print, Cancel and Save as PDF stay in sight.

**Fixed on the way:** the JPEG reader took the bytes FF 00 for a marker, which could hide the size a decoder goes by. It now passes over them, as decoders do.

**Tested:** a test for each, which fails without its fix, and every suite in the solution on Windows and on Linux (in WSL). The largest progressive page still shown took 298 MB. In a real window on Windows, at 150%, both dialogs' buttons stay in sight with the room a 1920 by 1080 screen has at 200%.

**Not tried:** a real screen at 200%, a held key on a Linux desktop, and a screen reader.

---

## 2026-12-30: The crash while PDFium draws a page

**Fixed** (owner: "Fix it on this branch"), on `feature/scan-dialog-avalonia`: now and then the whole process ended with "Invalid Program: attempted to call a UnmanagedCallersOnly method from managed code". It was released in 11.0.11-preview to 11.0.16-preview, and hits Windows and Linux, .NET 10 and 11, and Native AOT.

**The cause,** read from two crash dumps: PDFium calls `PdfiumPause.IsPastDeadline` while it draws ([ADR 0058](decisions/0058-hardening-after-security-review.md)), which read the clock and returned in one step. After reading the clock, .NET checks whether a garbage collection is waiting. Here it did so after the thread was handed back to PDFium, and that left the thread marked as running .NET code, which PDFium's next call isn't allowed from. It looks like a fault in .NET; no report of it was found, and none has been made.

**The fix:** the clock is read in a method of its own, `HasPassed`, which .NET may not merge into the callback. A method that native code calls must not read the clock itself. The library's two other callbacks don't, and what .NET makes of `WriteBlock` was checked.

**Tested:** a new test draws a busy page during constant collections. With the library as it was, it ended the process in 19 of 20 runs on .NET 10, on Windows and Linux, and an earlier form of it did so on .NET 11 too. It needs a Release build, as CI uses: a Debug build never had the fault. Every suite in the solution passes, 53 runs each on Windows and on Linux (in WSL).

---

## 2026-12-30: The scan dialog in the demo and guide, and on a real scanner (ADR 0099, SD-4)

**Built** (owner: "Start SD-4"), on `feature/scan-dialog-avalonia`: a "Scan with the dialog…" button in the demo, the guide "A scan dialog in Avalonia" with its code in the Examples sample, and the API review, which also covers `ScanPdfWriter` ([ADR 0101](decisions/0101-api-review-scan-dialog.md), accepted the same day). [ADR 0099](decisions/0099-scan-dialog-for-avalonia.md#sd-4-as-built) says what it settled, and what was tried.

**Fixed on the way,** none of it released yet:

- **A page whose JPEG says it is stored on its side** looked turned in the dialog, but not in the PDF.
- **The demo's Refresh and Save addresses buttons stayed usable during a scan,** though pressing them did nothing.

**Tried:** the Canon TS7500i, from its glass, stopped halfway, and with an empty feeder. The HP ENVY 5540 reported itself as stopped, so nothing could be scanned with it. Native AOT builds of the demo, the Designer and the dialog on its own start on Windows.

**Tested:** every suite in the solution, on Windows and on Linux (in WSL), on .NET 10 and .NET 11 where it targets it: 53 runs on each, with no failures. The end-to-end tests and some others skip without their printers.

**Found: a rare crash while PDFium draws,** first seen on Linux. The entry above has its cause and the fix.

**Not done yet:** paper in a real feeder, a Linux or Mac desktop, and a screen reader. The Dutch texts are a draft, to be checked by someone fluent.

**Next:** merging the branch, as ADR 0101 is accepted.

---

## 2026-12-30: The scan dialog's window (ADR 0099, SD-3)

**Built** (owner: "Start SD-3"), on `feature/scan-dialog-avalonia`: the window, and the public `ScanDialog` that an app opens. It shows the pages small and large beside the scanner's settings. Pages can be turned, moved and deleted with buttons, keys or, for moving, the mouse. [ADR 0099](decisions/0099-scan-dialog-for-avalonia.md#sd-3-as-built) says what building it settled.

**The package can now be published.** It is in the API reference, on the installation page and in the changelog.

**Tested:** every suite in the solution. On Windows all 53 runs passed. On Linux (in WSL) one run crashed, in code this didn't touch (see SD-4). The window was also drawn off-screen with A4 pages at 300 dpi, in English, Dutch and dark, at its usual and smallest size. With 23 of the window's rules broken on purpose, one at a time, a test failed for each, two of them after the tests were improved.

**Not done yet:** the window on a real desktop, with a real scanner or a screen reader, and Native AOT, which SD-4 tries. The Dutch texts are a draft, to be checked by someone fluent.

**Next:** SD-4, once the owner has seen this.

---

## 2026-12-30: The scan dialog's logic (ADR 0099, SD-2)

**Built** (owner: "Start SD-2"), on `feature/scan-dialog-avalonia`: the package `Latiprimere.Scanning.Dialogs.Avalonia` with everything the dialog does, but no window yet. It finds the scanners, offers each one's settings, scans as often as wanted, and turns, deletes and moves pages. It keeps the pages when a scan fails, is cancelled or reaches the memory limit. `ScannedPages`, which the app gets, saves them as one PDF. [ADR 0099](decisions/0099-scan-dialog-for-avalonia.md#sd-2-as-built) says what building it settled.

**The package can't be published yet,** so scanning can be released before the dialog has its window. That is why the changelog and the website don't mention it.

**Also:** `Choice`, `DialogMessage` and the usual paper sizes moved from the print dialog to `Latiprimere.Common`, for both dialogs.

**Tested:** every suite in the solution, on Windows and on Linux (in WSL), on .NET 10 and .NET 11 where it targets it, with no failures; the end-to-end tests and some others skip without their printers. The simulated scanner was used for three scans from the glass, a jam, a busy scanner and a cancelled page. With 30 rules broken on purpose, one at a time, a test failed for 29; the other, ignoring a scanner's late answer, is guarded twice.

**Not done yet:** a real scanner, and Native AOT, which SD-4 tries. The Dutch texts are a draft, to be checked by someone fluent.

**Next:** SD-3, the window, once the owner has seen this.

---

## 2026-12-30: Several scans in one PDF (ADR 0099, SD-1)

**Built** (owner: "Make a start on the scan dialog"), on `feature/scan-dialog-avalonia`: the public `ScanPdfWriter` in `Latiprimere.Scanning`. It puts any number of scans in one PDF, and single JPEGs, turned if wanted. `job.SaveAsPdfAsync` now uses it, and does what it did. [ADR 0099](decisions/0099-scan-dialog-for-avalonia.md#sd-1-as-built) says what building it settled.

**Also:** a section in the guide "Scanning documents" and its code in the Examples sample, the changelog and the API reference.

**Tested:** every suite in the solution, on Windows and on Linux (in WSL), on .NET 10 and .NET 11 where it targets it, with no failures; the end-to-end tests and some others skip without their printers. PDFium reads the PDFs back: page sizes, order, and which way a page is turned. Three sheets, one by one, from the simulated scanner's glass become one PDF. With 15 rules broken on purpose, one at a time, a test failed for each.

**Not done yet:** several sheets on a real scanner's glass, which SD-4 tries.

**Next:** SD-2, once the owner has seen this.

---

## 2026-12-30: Save as PDF reviewed (ADR 0098)

**Reviewed,** at the owner's request, before the scan dialog is begun: everything on `feature/print-dialog-save-as-pdf`.

**Fixed** (owner: "Fix all seven"), none of it released yet:

- **Saving with print settings removed a PDF's protection** against changes and copying. Such a PDF is now refused.
- **On Linux, an existing PDF could be replaced without asking,** when its name was typed without `.pdf`.
- **A form field on a visible layer was left blank** when several documents were combined.
- **Combining or saving a long PDF with layers took up to a minute.** Pages are now compared only when a layer may be hidden.
- **A cancel hid that a file was left incomplete.**
- **A screen reader gave the wrong reason** on the Save as PDF button.
- **A suggested file name could be too long for Linux.**

Details are in [ADR 0098](decisions/0098-save-as-pdf-in-the-print-dialog.md#after-the-review-2026-12-30).

**Tested:** every suite in the solution, on Windows and on Linux (in WSL), on .NET 10 and .NET 11 where it targets it, with no failures; the end-to-end tests and some others skip without their printers. With the fixes undone on purpose, each one's own test failed. Native AOT wasn't tried again.

**Not done yet:** the save window on a Linux desktop, where the second fix was only tried with a stand-in for it. Two more Dutch texts need checking. The rest is as in the entry below.

**Next:** SD-1, `ScanPdfWriter`, on a branch of its own.

---

## 2026-12-30: Hidden layers, form fields, and Save as PDF finished (ADR 0098, SP-3; ADR 0100)

**Fixed** (owner: "Fix them, then SP-3"), on `feature/print-dialog-save-as-pdf`, both in code already released:

- **Several documents in one job** are refused when one is a PDF with a hidden layer, which would have been printed. The message names the document and page.
- **Filled-in form fields** are drawn in the preview, in raster jobs and on Windows. They were left out, so a filled-in form came out empty.

**Changed:** a file saved with two pages per sheet has them upright. The preview and the printout stay as they were.

**Built:** SP-3. The demo says where the file is; the guide, the Examples sample, the API reference and the changelog cover Save as PDF; and the API review, [ADR 0100](decisions/0100-api-review-save-as-pdf.md), was accepted the same day (owner: "Accept ADR 0100"). Details are in [ADR 0098](decisions/0098-save-as-pdf-in-the-print-dialog.md#sp-3-as-built-2026-12-30).

**Tested:** every suite in the solution, on Windows and on Linux (in WSL), on .NET 10 and .NET 11 where it targets it, with no failures; the end-to-end tests and some others skip without their printers. Eight rules broken on purpose each failed a test, one of them only after a test was added for it. The demo and Latiprimere Designer were published with Native AOT for Windows, and their start-up checks passed. On Windows, a grey file of two pages per sheet was saved through the dialog's menu and the system's save window. A grey file with colours in it is grey in Firefox and in Windows' own PDF engine.

**Known limits,** as before these changes: a form field on a layer of its own is never drawn, and another annotation on a hidden layer, such as a stamp, always is, as PDFium doesn't say whether an annotation's layer is hidden.

**Not done yet:** a Mac, the dialog on a Linux desktop, a real screen reader, a grey file in Adobe Acrobat, and a filled-in form on paper. Its Dutch still needs checking.

**Accepted** (owner: "Accept ADR 0099"): the scan dialog, [ADR 0099](decisions/0099-scan-dialog-for-avalonia.md), every decision as recommended.

**Next:** SD-1, `ScanPdfWriter`, on a branch of its own.

---

## 2026-12-30: Saving with the print settings, and the usual paper on Windows (ADR 0098, SP-2)

**Built** (owner: "Start SP-2"), on `feature/print-dialog-save-as-pdf`: Save as PDF is now a split button, whose menu has **Save with selected print settings…**. The file is what the preview shows, and text stays text. New in the public API: `IPdfComposer`, `PdfSheet`, `PdfPlacement` and `PdfComposeOptions`, which `PdfiumRasterizer` implements. How it works, and what was left open, is in [the ADR](decisions/0098-save-as-pdf-in-the-print-dialog.md#sp-2-as-built-2026-12-30).

**Fixed** (owner: "For the bug, apply the new country check to fix it"): when a Windows printer gives no default paper, an image or text goes on Letter in every country that uses it, Canada and Mexico among them, with `UsualPaper`. Windows gets it through `Latiprimere.Ipp`.

**Tested:** every suite in the solution, on .NET 10 and .NET 11 where it targets it, with no failures; the end-to-end tests and some others skip without their printers. New are 13 tests of the dialog, and those of the composer and the preview's PDF. Eight rules broken on purpose each failed a test, two of them only after their tests were made stricter. On Windows, in a throwaway app, a file of two pages per sheet in grey was saved through the menu and the system's save window, driven by UI Automation as a screen reader would. The footer was looked at in Dutch at the narrowest width.

**Found, in code already released,** and fixed the same day, at the owner's request (entry above):

- **Several documents in one job show a PDF's hidden layers.** `IPdfCombiner` copies pages with PDFium, which forgets which layers are hidden. In a trial, something hidden was printed.
- **A form's filled-in fields are missing where Latiprimere draws the page itself,** in the preview and in raster jobs, as PDFium's page drawing leaves them out unless asked.

**Not done yet:** Linux and a Mac, a real screen reader, and a grey file in other PDF viewers. Five more new texts are for the Dutch checker.

**Next:** the owner looks at SP-2 and decides on the two bugs, then SP-3.

---

## 2026-12-30: Save as PDF in the print dialog (ADR 0098, SP-1)

**Built** (owner: "Accept and start SP-1"), on `feature/print-dialog-save-as-pdf`: the button **Save as PDF…** in the dialog's footer, which needs no printer and no PDFium. A PDF is saved byte for byte; an image or text on the paper shown. `PrintAsync` gives a finished job, with the file in `SavedPdf`, and `OffersSaveAsPdf` turns the button off. What was left open is settled in [the ADR](decisions/0098-save-as-pdf-in-the-print-dialog.md#sp-1-as-built-2026-12-30). `Latiprimere.Common` gained `UsualPaper` and `SafeFileName`.

**Tested:** the suites of the dialog (386 tests), Common (332) and Preview (103), on .NET 10 and .NET 11, the Designer (53, 1 skipped), the demo (432, 1 skipped), the Examples and the API reference's. Twelve rules broken on purpose each failed a test. On Windows, in a throwaway app, a file was saved through the system's save window, and another replaced after it asked. The footer was looked at in English and Dutch.

**Not done yet:** Linux and a Mac, and a real screen reader. Eight new texts are for the Dutch checker too.

**Found:** for an image on a Windows queue that gives no paper, `WindowsPrinter` takes Letter only where the country isn't metric, so Canada and Mexico get A4. Fixed the same day, at the owner's request (entry above).

**Next:** the owner looks at SP-1, then SP-2.

---

## 2026-12-30: Save as PDF and a scan dialog, proposed (ADR 0098, ADR 0099)

**Proposed** (owner: "Let's do the Save as PDF in the print dialog first … The ADR for the scan dialog can still be written now"), on `feature/print-dialog-save-as-pdf`: [ADR 0098](decisions/0098-save-as-pdf-in-the-print-dialog.md) and [ADR 0099](decisions/0099-scan-dialog-for-avalonia.md). Nothing is built yet. Save as PDF was first proposed as an entry in the list of printers; the owner asked for a split button in the footer instead.

**Learned:** PDFium can lay a PDF's pages out anew, several to a sheet and in grey, and keep the text as text; links, bookmarks, the title, the form and accessibility tags are lost. So **Save as PDF** saves a PDF unchanged, and its menu has **Save with selected print settings** for the rest. Tried in throwaway code outside the repository.

**Corrected:** the plan and this page still said cloud printing was in review. It was merged as #102 on 2026-12-29.

**Next:** the owner's answers, then SP-1.

---

## 2026-12-29: A review of the print dialog's changes, and its fixes (ADR 0096)

**Reviewed** (owner: "Run a sweep for potential bugs introduced, vulnerabilities, accessibility/performance/security issues, deviations from architecture or standards etc in the changed files"), and all eight findings fixed (owner: "Fix all 8"), on `feature/print-dialog-avalonia`. What changed is in [ADR 0096](decisions/0096-print-dialog-for-avalonia.md#pd-6-as-built-2026-12-29). The driver's settings are no longer remembered from one job to the next, as they can hold a PIN.

**Tested:** the suites of the dialog (346 tests), Common (304) and Windows (708, 14 skipped), on .NET 10 and .NET 11, the Designer (53, 1 skipped), the demo (432, 1 skipped), the Examples and the API reference's. Sixteen rules broken on purpose each failed a test, one of them only after a test was added for it. The findings were tried again in a running dialog, with simulated printers. Going back to a driver's default was checked on eight of this computer's drivers, without printing.

**Two new texts,** in English and Dutch, are for the Dutch checker too.

---

## 2026-12-29: The print dialog's API review, guide and Dutch text (ADR 0096, PD-6; ADR 0097)

**Built** (owner: "Delete, start PD-6"), on `feature/print-dialog-avalonia`: the API review, [ADR 0097](decisions/0097-api-review-print-dialog.md), accepted the same day (owner: "Accept"); the guide "A print dialog in Avalonia", with its code in the Examples sample; the API reference; the package lists; and the Dutch text. Details are in [ADR 0096](decisions/0096-print-dialog-for-avalonia.md#pd-6-as-built-2026-12-29).

**Fixed by the review:** an app that printed the document itself after `ChooseAsync` would have sent an empty job, as the preview had read its stream to the end. `PrintChoice.OpenDocumentAsync` opens it again. And a binding without options no longer breaks the preview.

**Tested:** the suites of the dialog (333 tests) and Common (303), on .NET 10 and .NET 11, the Designer (53, 1 skipped), the demo (432, 1 skipped), the Examples and the API reference's. Nine rules broken on purpose each failed a test; one had made its test wait without end, so the tests that wait now have a limit. The packed package was tried in an app published with Native AOT, on .NET 10 and .NET 11, in Dutch and English. Two pages were printed through the dialog to a PDF file with Microsoft Print to PDF.

**Removed** (owner: "Delete"): the Designer's own print dialog, with its tests and texts, and a record the demo no longer used.

**Not done yet:** the Dutch is a draft until a native speaker has checked it, and isn't to be released before. A page on paper, cancelling on a real printer, a real screen reader, Linux, a Mac and the Simple theme.

**Next:** those checks, with the owner. Then the pull request, after cloud printing's.

---

## 2026-12-29: Latiprimere Designer and the demo use the print dialog (ADR 0096, PD-5)

**Built** (owner: "Start PD-5"), on `feature/print-dialog-avalonia`: Latiprimere Designer prints with `PrintDialog` in place of its own dialog, and the demo has **Print with the dialog…** and uses `PrintPreviewView` on its Print tab. What each does with it is in [the ADR](decisions/0096-print-dialog-for-avalonia.md#pd-5-as-built-2026-12-29).

**Tested:** the suites of the Designer (80 tests, 1 skipped), the demo (432, 1 skipped), the dialog (325, on .NET 10 and .NET 11), Preview, the Examples and the API reference's. In both apps a test prints through the real dialog in a window without a screen. Thirteen rules broken on purpose each failed a test. Both apps were published with Native AOT for `win-x64`, without a trimming or AOT warning, and passed their start-up checks; the Designer's now opens the dialog. Looked at both with this computer's printers, without printing. Not tried yet: a page on paper, a real screen reader, Linux and a Mac.

**Fixed on the way:** `PrintDialog`'s documentation named an exception for a job name that it never throws.

**Next:** PD-6, the API review, the guide and its sample, the Dutch text and its check, printing by hand and packaging.

---

## 2026-12-29: The driver's settings window on Windows (ADR 0096, PD-4)

**Built** (owner: "Start PD-4"), on `feature/print-dialog-avalonia`, after a trial with six drivers: the dialog's **Printer settings…** button, over the new `IPrinterSettingsWindow` in `Latiprimere.Abstractions`, which `Latiprimere.Windows` implements. The trial's results, what was left open and the known limits are in [the ADR](decisions/0096-print-dialog-for-avalonia.md#pd-4-as-built-2026-12-29). `Latiprimere.Common` gained `PrintOptionComparer`, which finds the settings that differ; the catalog uses it too, in place of its own list. It and `PrintOptionCopier` are in a new area, `Options`.

**Tested:** the suites of Windows (704 tests, 14 skipped), the dialog (325), Common (300), Abstractions, the catalog, Preview and Outbox, on .NET 10 and .NET 11, and the API reference's. One of the 14, closing a real driver's window by cancelling, was then run on its own and passed. Fifteen rules broken on purpose each failed a test. Opened with the finished dialog, without printing, on an HP ENVY 5540 and Microsoft Print to PDF: landscape, chosen in the driver's window, came back into the dialog and its preview. Not tried yet: a page on paper with a driver's own settings, a real screen reader and Native AOT.

**Next:** PD-5, Latiprimere Designer and the demo use the dialog.

---

## 2026-12-29: The print dialog (ADR 0096, PD-3)

**Built** (owner: "Start PD-3"), on `feature/print-dialog-avalonia`: `PrintDialog`, which finds the printers, shows each one's settings and the preview, and prints, or only gives what was chosen. What was left open, and what cancelling leaves in each print system, is in [the ADR](decisions/0096-print-dialog-for-avalonia.md#pd-3-as-built-2026-12-29). `Latiprimere.Common` gained `PrintOptionCopier`, which copies chosen settings from one `PrintOptions` to another.

**Tested:** the package's 314 tests and Common's 300, on .NET 10 and .NET 11, the dialog's in a window without a screen, with the keyboard. Eight rules broken on purpose each failed a test, two of them only after their test was made stricter. Opened, without printing, on 8 of the 12 printers this computer has: the first could be used after about 0.6 seconds. Looked at in the Fluent theme, light and dark. Not tried yet: a page on paper, cancelling on a real printer, a real screen reader, Linux, a Mac, the Simple theme and Native AOT.

**Fixed on the way:** collating was offered on printers that make no copies; the text box inside a number box had no name for a screen reader; and the dialog could take the keyboard from a setting just clicked.

**Next:** PD-4, the driver's settings on Windows.

---

## 2026-12-29: The print preview control, and general helpers in one place (ADR 0096, PD-2; ADR 0085)

**General helpers moved to `Latiprimere.Common`** (owner: helpers such as `SetOrNull` and `GetValueOr` "can be placed in the Common project so they're re-usable, unless there's a very good reason to keep them as private static"). The print dialog's were private, and several repeated code that other libraries had too. Common now has them, with tests: reading and checking whole numbers, values that fall back to a default, the prefixes of printer ids, the paper sizes and pages per sheet a printer offers, page ranges as text, content made from a stream, and an exception's message for the user. The print dialog, Abstractions, Ipp, Cups, Windows, Outbox, Scanning.Escl and CloudPrinting.Proxy use them in place of their own. The rule is in [Common's README](../src/Latiprimere.Common/README.md), CONTRIBUTING.md and [ADR 0085](decisions/0085-shared-source-in-latiprimere-common.md).

**Built,** on `feature/print-dialog-avalonia`: `PrintSource`, which opens the document for each preview and again to print, and `PrintPreviewView`, which shows it a page at a time. What D4 and D6 left open is settled in [the ADR](decisions/0096-print-dialog-for-avalonia.md#pd-2-as-built-2026-12-29).

**Tested:** the print dialog's 268 tests on .NET 10 and .NET 11, the preview's in a window without a screen. Seven rules broken on purpose each failed a test, two of them only after their tests were made stricter. Looked at with PDFium and real PDFs, in the Fluent theme, light and dark. Not tried with a printer, on Linux, with the Simple theme or under Native AOT yet.

**Next:** PD-3, the dialog.

---

## 2026-12-29: What the print dialog offers, and the options it makes (ADR 0096, PD-1)

**Built** (owner: "Start PD-1"), on `feature/print-dialog-avalonia`: the package `Latiprimere.Dialogs.Avalonia`, with no window and nothing public yet. For one printer, it works out which settings to offer from its capabilities and what the app asks for, checks what is typed, keeps apart choices that exclude each other, and makes the `PrintOptions`. What D5 left open is settled in [the ADR](decisions/0096-print-dialog-for-avalonia.md#pd-1-as-built-2026-12-29).

**Tested:** 268 tests on .NET 10 and .NET 11, with each of the 28 settings on a printer that has it, one whose print system doesn't apply it, and one that doesn't say. Six rules broken on purpose each failed a test. One test fails when `PrintOptions` gains a setting the dialog doesn't know. Not tried on real printers' capabilities yet, nor under Native AOT.

**Fixed on the way:** [THIRD-PARTY-NOTICES.txt](../THIRD-PARTY-NOTICES.txt) didn't name Avalonia, MicroCom.Runtime or CommunityToolkit.Mvvm, which `Latiprimere.Documents.Designer` has brought in since its first release. CONTRIBUTING.md still said the demo was the only place that uses Avalonia.

**Next:** PD-2, `PrintSource` and `PrintPreviewView`.

---

## 2026-12-29: A print dialog for Avalonia proposed and accepted (ADR 0096)

**Drafted** (owner: "Update the plan and put together a new ADR for the avalonia print dialog"), on `feature/print-dialog-avalonia`: [ADR 0096](decisions/0096-print-dialog-for-avalonia.md), in work packages PD-1 to PD-6. No code has been changed.

**Accepted the same day,** every decision as recommended, with Dutch beside English (owner: "Accept, add Dutch"). Who checks the Dutch is to be settled by PD-6.

**Also:** [plan.md](plan.md) and the table above are brought up to date. Embedded fonts, documents as ZPL and ESC/POS, the designer and the shared source were still open there, though released in `11.0.16-preview`, and the plan's package table lacked every package since the health checks.

**Learned:** Avalonia 12.2.2 has no printing in its documented API.

**Next:** PD-1, the package and what it offers, with no window yet.

---

## 2026-12-29: Cloud printing reviewed, and ten bugs fixed (ADR 0094)

**Reviewed** (owner: "please also add your own review"), then **fixed** (owner: "Fix all 10"), on `feature/cloud-printing`: ten bugs in the cloud packages and the outbox, each with a test that fails without its fix. The worst three let a signed-in client block a printer for everyone, fill the server's memory, or send a printer commands that the office hadn't allowed. [ADR 0094](decisions/0094-cloud-printing.md#what-the-code-review-found-2026-12-29) lists them all.

**API changes:** `ICloudPrintStore.AddJobAsync` can return `null`, `CloudPrintServerOptions.MaxFinishedJobsPerPrinter`, and `PrintAuthenticationException.IsCredentialUnavailable`.

**Checks:** every suite this could affect passes on .NET 10 and 11, the CUPS tests against the container too; both cloud packages (240 tests) and the outbox also pass on Linux. The harness, on packed packages with the CUPS container (.NET 11): 143 passed, 13 skipped. Native AOT (.NET 10), this time with the container: no warnings, 32 passed, 3 skipped. A real CUPS raw queue refused a PDF from the cloud until it was in `RawPrinters`. The website builds.

**Learned:** SharpIppNext reads values that are longer than IPP allows, but refuses to write them. Whatever is passed on has to be checked as it comes in.

**Next:** as before, a trial across the internet. The reviewer wrote the code, so an independent security review is still recommended before 1.0.

---

## 2026-12-29: CP-7, samples, guide and packaging (ADR 0094, ADR 0095)

**Built** (owner: "Accept on all five, proceed"), on `feature/cloud-printing`: the five accepted API changes ([ADR 0095](decisions/0095-api-review-cloud-printing.md)), a sample for each end, four harness scenarios, the guide, the API reference, and the packaging. The owner confirmed that both of the trial's pages printed.

**Published with the next preview** (owner: "Switch on publishing"): both packages. An independent security review of the server is still recommended before 1.0.

**Checks:** every suite this could affect passes on .NET 10 and 11; both cloud packages also pass on Linux. The harness, on packed packages with the CUPS container (.NET 11): 143 passed, 13 skipped. Native AOT (.NET 10): no warnings, 30 passed, 5 skipped. The website builds with the new pages.

**Found on the way:** with both samples in containers, a job waited for a printer the office end couldn't reach, and only the `Debug` log said so. It now warns once when a printer stops answering, and says when it is back.

**Next:** a trial across the internet, which needs a server outside the owner's network. CP-8, Universal Print, waits for a tenant.

---

## 2026-12-29: CP-7 started, the API review and the first real printers (ADR 0094)

**Tried** (owner: "Start CP-7"), on `feature/cloud-printing`: one page through the cloud to each of the owner's printers, a Canon and an HP. Both reported it as printed. The cloud end and the office end ran on one computer, so the internet is still to be tried. No code was changed.

**Reviewed:** the public API of both cloud packages, in [api-review-cloud-printing.md](api-review-cloud-printing.md). The shape holds, with five decisions for the owner.

**Next:** the accepted changes, then the samples, guides, harness and Native AOT check, a trial over the internet, and making the packages publishable.

---

## 2026-12-28: CP-6, printing to the cloud from any IPP client (ADR 0094)

**Built** (owner: "Start CP-6"), on `feature/cloud-printing`: other programs can now print to the cloud's printers with IPP, so a print service can be separate from the web application. It is off until the application asks for it. Each program signs in, can use only the printers named for it, and sees only its own jobs. [ADR 0094](decisions/0094-cloud-printing.md#what-building-found-cp-6) says how it behaves.

**Also:** `CloudOfficeSecret` is now `CloudPrintSecret`, as clients have one too. The package isn't published, so nobody is affected.

**Found and fixed:** a job from CUPS with a driver was refused in the office, as it names the paper's margins. Three refusals ended in a server error, two of them for offices since CP-3. The conformance tests found four details of the standard that were missing.

**Checked:**

- **The cloud suites, .NET 10 and 11, and .NET 11 on Linux:** Server 108 and Proxy 101, all passed.
- **Suites, .NET 10 and 11:** Outbox (111), IPP (1,658, 19 skipped), CUPS (133, 33 skipped), Windows (688, 13 skipped), Preview (90), Common (214), eSCL (100) and Examples (18), none failed.
- **Software we didn't write:** the IPP/1.1 conformance tests of CUPS and ippsample, all passed; ippsample's for IPP/2.0, 39 passed and 2 failed, for details the stand-in printer didn't give; printing from CUPS 2.4.2, over HTTPS, through nginx, and with a driver; and ippsample's proxy again.
- **End-to-end harness, .NET 11, with the container:** 139 passed, 13 skipped. **Native AOT, .NET 10:** no warnings; 28 passed, 5 skipped. Neither covers cloud printing until CP-7; both ends were also compiled with Native AOT and tried by hand.
- **Not tried:** Windows' and macOS's own IPP clients, a real printer and the internet.

**Next:** CP-7, once the owner has seen this: the API review, samples, guides, harness and AOT check, and a trial on the owner's printers.

---

## 2026-12-28: CP-5, failure and security testing of cloud printing (ADR 0094)

**Done** (owner: "Start CP-5"), on `feature/cloud-printing`: both ends attacked along ADR 0094's threat table, and killed, cut off, stalled and left without disk space partway through jobs. [ADR 0094](decisions/0094-cloud-printing.md#what-testing-found-cp-5) has the results.

**Found and fixed:** nine weaknesses, four in the office end and five in the server. The most serious: a cloud end that was taken over could send a shared printer any command. Raw documents now need the new option `CloudPrintProxyOptions.RawPrinters`, which label printers that take only their own language have to be in. No job was lost or printed twice in any trial.

**Checked:**

- **Kills, with real processes on Windows:** 136 cases, one for each step, moment and end, and 172 kills at random times. Stalled connections at 5 steps. Full disks in a Linux container.
- **Attack tests, kept in the suites:** 9 for the server (`HostileOfficeTests`) and 17 for the office end (`HostileCloudTests`). Four of the office end's fixes were undone for a moment, and its tests failed as they should.
- **The cloud suites, .NET 10 and 11, and .NET 11 on Linux:** Proxy 96 and Server 87, all passed. One older test failed once, as it didn't wait for a file to be deleted, and was mended.
- **Suites, .NET 10 and 11:** Outbox (111), IPP (1,658), CUPS (133), Windows (688, 13 skipped), Preview (90), Common (214), eSCL (100) and Examples (18), none failed. With the test container, on .NET 10, all of IPP's ran, and all but 6 of CUPS's.
- **ippsample's server:** three documents, up to 20 MB, and a cancelled job, also with Native AOT.
- **End-to-end harness, .NET 11, with the container:** 139 passed, 13 skipped. **Native AOT, .NET 10:** no warnings; 28 passed, 5 skipped. Neither covers cloud printing until CP-7.
- **Not tried:** a power cut, a real printer, the internet, macOS, and an independent review.

**Next:** CP-6, printing to the server from any IPP client, once the owner has seen this.

---

## 2026-12-28: CP-4, the office end of cloud printing (ADR 0094)

**Built** (owner: "Start CP-4"), on `feature/cloud-printing`: `Latiprimere.CloudPrinting.Proxy`, which shares an office's printers with the cloud end, collects their jobs over HTTPS, prints them through the outbox and reports how they went. The package isn't published until CP-7. [ADR 0094](decisions/0094-cloud-printing.md#what-building-found-cp-4) says how it behaves.

**Also:** the outbox can keep a reference with a job, internally, so a job is recognised after a restart; and the code that reads and writes raw IPP attributes moved from the server to `Latiprimere.Ipp`, as both ends need it.

**Testing found and fixed:** a landscape PDF was refused, for a scaling that Latiprimere itself asks for; trays with a number or an accent in their identifier couldn't be chosen properly from the cloud; a job for a printer that had been off waited up to 5 minutes after it was back; and a job cancelled on ippsample's server went on printing, as that server announces it with another event.

**Checked:**

- **The new package, .NET 10 and 11, and .NET 11 on Linux:** 79 tests on each, against our own server. The connection is broken at each step of a job, with and without restarting the office end, and the job prints once each time.
- **ippsample's server:** three documents, up to 20 MB, arrived unchanged with their settings, and a cancelled job was cancelled on the printer; also with Native AOT, which gave no warnings. The printer was a stand-in.
- **Suites, .NET 10 and 11:** CloudPrinting.Server (78), Outbox (111), IPP (1,658), CUPS (133), Windows (688, 13 skipped), Preview (90), Common (214) and eSCL (100), none failed. CloudPrinting.Server and Outbox passed on Linux as well. With the test container, on .NET 10, all of IPP's ran, and all but 6 of CUPS's.
- **End-to-end harness, .NET 11, with the container:** 139 passed, 13 skipped. It doesn't cover cloud printing until CP-7.
- **Native AOT, .NET 10:** no warnings; 28 passed, 5 skipped.
- **Not tried:** a real printer, the internet, macOS, and either end killed outright rather than stopped (CP-5, CP-7).

**Next:** CP-5, failure and security testing, once the owner has seen this.

---

## 2026-12-28: CP-3, the cloud end of cloud printing (ADR 0094)

**Built** (owner: "Start CP-3"), on `feature/cloud-printing`: `Latiprimere.CloudPrinting.Server`, which holds an application's print jobs, encrypted, until an office collects them over HTTPS. Offices' printers are in the catalog as `cloud:` printers. The package isn't published until CP-7. [ADR 0094](decisions/0094-cloud-printing.md#what-building-found-cp-3) says how it behaves.

**Also:** the outbox's code for folders and files only the current user can use moved to `Latiprimere.Common`, as both need it.

**Testing found and fixed:** a printer described with nonsense made the whole `cloud:` list fail, for every office; a request over the size limit, or with a negative number, was answered with HTTP 500, and in the second case after it had been acted on; and a connected office's printer was shown with the wrong state.

**Checked:**

- **The new package, .NET 10 and 11:** 77 tests on each, over HTTP, with two offices kept apart for every operation, and 600 requests with random bytes changed.
- **ippsample's proxy:** collected and printed two small jobs and one of 40 MB, and left a cancelled one, from the server on .NET 10 and from the same compiled with Native AOT, which gave no warnings.
- **Suites, .NET 10 and 11:** Common (214), Outbox (111), IPP (1,658), CUPS (133), Windows (688, 13 skipped), Preview (90) and eSCL (100), none failed. With the test container, on .NET 10, all of IPP's ran, and all but 6 of CUPS's.
- **End-to-end harness, .NET 11, with the container:** 139 passed, 13 skipped. It doesn't cover cloud printing until CP-7.
- **Native AOT, .NET 10:** no warnings; 28 passed, 5 skipped.
- **Not tried:** TLS of its own or the internet, Linux and macOS, a crash part way through a request, and a store other than the files (CP-5, CP-7).

**Next:** CP-4, the office end, once the owner has seen this.

---

## 2026-12-28: CP-2, the cloud printing trial (ADR 0094)

**Tried** (owner: "Start CP-2"), in throwaway code outside the repository: SharpIppNext's server inside ASP.NET Core is fit for the cloud end, so CP-3 can go ahead as designed. Jobs passed both ways between our trial and ippsample's server and proxy. [ADR 0094](decisions/0094-cloud-printing.md#what-the-trial-found-cp-2) has the results, and what CP-3 and CP-4 have to do because of them.

**Learned:** SharpIppNext reads documents into memory unless told not to, refuses two valid requests in its typed form, and can't write back a collection it has read without its names being blanked first.

**Next:** CP-3, the server, once the owner has seen this.

---

## 2026-12-28: CP-1, access tokens for network printers (ADR 0094)

**Built** (owner: "Accept, no tenant yet"), on `feature/cloud-printing`: `IppNetworkOptions.AccessTokenProvider`, which sends an application's OAuth access token over IPPS to the printers in `PrinterUris`. [ADR 0094](decisions/0094-cloud-printing.md#what-building-found-cp-1) says how it behaves.

**Also:** the changelog's first section is `Unreleased` again, after the merge had renamed it.

**Checked:**

- **Suites, .NET 10 and 11:** IPP (1,657 tests on each, 19 skipped), CUPS (133, 33 skipped), Windows (688, 13 skipped), Outbox (111), Preview (90) and the examples (18), none failed. On .NET 10, the demo's and API reference's.
- **End-to-end harness, .NET 11:** 119 passed, 33 skipped, with two new scenarios: a token over IPPS that expires before a job, and none over plain IPP. Docker was off, so the container's scenarios skipped.
- **Native AOT, .NET 10:** no warnings; 28 passed, 5 skipped, the token over IPPS among them.
- **Not tried:** a real printer or print server that asks for OAuth.

---

## 2026-12-28: Cloud printing planned (ADR 0094)

**Proposed, and accepted the same day** with every recommendation, on `feature/cloud-printing`: [ADR 0094](decisions/0094-cloud-printing.md), in work packages CP-1 to CP-8. A package in the customer's web application holds jobs, and one in the office connects out, fetches them and prints them, over the PWG's standard protocol. Universal Print follows when there is a tenant to test against.

**Learned:** SharpIppNext 5.0.3 lacks the attributes for waiting on notifications and for OAuth, which ADR 0091 had taken to be there.

**Universal Print (CP-8) waits:** the owner has no tenant to test it with yet.

---

## 2026-12-28: Scanning is to be published (ADR 0091)

**Decided** (owner: "Lift the hold"): `Latiprimere.Scanning` and `Latiprimere.Scanning.Escl` go out with the next release ([ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md#what-building-found-sc-6)).

**Done:** both projects are packable, the guide is on the website as [Scanning documents](site/guides/scanning-documents.md), and both are in the API reference, the package lists, the notices, the README and the changelog.

**When `main` is merged in:** `11.0.16-preview` was released from it on 2026-12-27, without scanning. Both projects now leave out the comparison with an earlier release for that baseline too, and the changelog's entries from this branch are in an Unreleased section above it. Git turns that section's heading into a second `## 11.0.16-preview - 2026-12-27`, without a conflict, so the first one has to be changed back to `## Unreleased`.

**Checked:**

- **Packages:** both pack for .NET 10 and 11 as a release packs them, and pass package validation. Each carries the licence, the notices and the readme, and has only the dependencies intended.
- **Suites:** Scanning (73), Scanning.Escl (100) and the examples (18) passed on .NET 10 and 11, and the API reference's (19) on .NET 10. The committed reference matches the code.
- **End-to-end harness against the packed packages, .NET 11:** 117 passed, 33 skipped. Docker was off, so the container's scenarios skipped, and no printer's name was given for `ipp.discovery.mdns`, which passed against the Canon earlier the same day.

---

## 2026-12-28: Finding devices whose replies to everyone don't arrive (ADR 0093)

**Built** (owner: "Accept, build it here"), on `feature/scanning`: every search for printers or scanners now also asks from a port of its own, so devices answer this computer directly. ND-1 to ND-4 are done. [ADR 0093](decisions/0093-searching-without-multicast-replies.md#what-building-found-2026-12-28) says what building found.

**On this PC, its multicast still broken:** the old way on its own found nothing. The CLI's `scanners` and `list` each found both the Canon and the HP in 10 searches of 10.

**Checked:**

- **Windows, .NET 10 and 11:** the Common, IPP, Windows, CUPS, Preview, Scanning, Scanning.Escl and examples suites passed on both, and the demo's and API reference's on .NET 10. `Latiprimere.Common.Tests` has 212 tests on each.
- **End-to-end harness, .NET 11:** 118 passed, 32 skipped. Docker was off, so the container's scenarios skipped. `ipp.discovery.mdns` ran against the Canon.
- **Native AOT, .NET 10:** no warnings; 27 passed, 5 skipped.
- **Linux, in WSL:** the Common, IPP and Scanning.Escl suites passed, and the CLI found a stand-in device that only answers directly.
- **Not tried:** macOS, and a computer where Windows' firewall prompt was declined.

---

## 2026-12-26: Why the network search finds nothing on this PC (ADR 0093, proposed)

**Found** (owner: "Write up the fix"): no multicast from other machines reaches this PC, which is all the search listens for. The firewall isn't the cause, as it allows `dotnet` and the CLI here. Asked from a port of its own, both the Canon and the HP answered this PC directly every time, in about 0.1 seconds. Why the multicast stopped isn't known.

**Proposed:** [ADR 0093](decisions/0093-searching-without-multicast-replies.md), that every search also asks this way. No code has been changed.

---

## 2026-12-26: SC-6, scanning in the CLI, the demo and the harness (ADR 0091)

**Built** (owner: "Start SC-6 when you're ready"), on `feature/scanning`: the CLI's `scanners`, `scan-caps` and `scan`; the demo's Scan page; an example with a copier; the guide; and five scenarios. That is the last of scanning's work packages. [ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md#what-building-found-sc-6) says how they behave.

**Not published:** ICT Recht's answers on patents, names and how the client was built come first. The steps to publish are written down in [ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md), and the guide is kept outside the website, until then. This repository is public, so pushing the branch shows the source.

**Checked:**
- **Tests:** scanning's, the fake scanner's, the demo's, the examples', the shared code's, the catalog's and the API reference's suites, none failed.
- **With the CUPS container,** skipped until now as Docker was off: 254 of `Latiprimere.Cups.Tests`' 266 passed and 12 were skipped, all Kerberos ones that need Linux; all 3,270 of `Latiprimere.Ipp.Tests` passed. Run before SC-6's code, which changes neither.
- **End-to-end harness** on Windows, .NET 11, with the container: 137 scenarios passed, none failed, 13 skipped. From packages, only the three scanning scenarios were run; they passed.
- **Native AOT** on .NET 10: no warnings; 27 passed, none failed, 5 skipped. The demo was published with it too, and its start-up check opened every page.
- **Real scanners:** the CLI scanned the HP's glass to a PDF. The demo's Scan page was only tried with the fake scanner.
- **A trial of the API reference** with both packages in it was generated without errors.
- **Not run again:** the Windows, AppSocket, Outbox, Preview, health check, Documents, designer and PDFium suites, as SC-6 changed only samples, scenarios and packaging. Not checked on a real scanner: a jam, an open cover, and both sides.

**Next:** ICT Recht's answers, then publishing. Network search finds nothing from this PC, as the entry below says.

---

## 2026-12-26: The scanning API review's decisions, and the Canon (ADR 0092)

**Built** (owner: "Accept all six"), on `feature/scanning`: the six decisions of [ADR 0092](decisions/0092-api-review-scanning.md).

**Scanned from both real scanners through the package.** Three sheets from the Canon TS7500i's feeder became one PDF of three pages. The glass of each gave a JPEG and a PDF of the scanner's own, a second scan was refused as busy, and one was cancelled. The HP ENVY 5540 first had to be restarted by the owner, to clear the fault in its scan unit; until then each scan was refused as `ScannerStopped`. [scanning-sources.md](scanning-sources.md#what-the-owners-scanners-showed) has what it answers.

**Fixed:** a second scan asked for while the Canon was busy looked started, and then failed. It is now refused as busy, on the real scanner too. The fake scanner does what the Canon does.

**Found:**
- **Pages from the Canon's feeder are 355.6 mm long** unless `ScanOptions.MediaSize` is given. The documentation says to give it.
- **Neither scanner nor printer is found on the network from this PC today.** They answer: replies sent straight to the PC arrive, but multicast ones, which Latiprimere listens for, don't. So the scans above went to the Canon's address. Printing's search is affected too. Nothing has been changed for it.

**Checked:**
- **Tests:** 73 for `Latiprimere.Scanning`, 100 for `Latiprimere.Scanning.Escl` and 28 for the fake scanner, on .NET 10 and .NET 11. The shared code's, catalog's and contracts' suites gave the same counts as before. Not run again: the printing adapters' and Documents' suites, as only scanning's code changed.
- **End-to-end harness** on Windows, .NET 11: 112 scenarios passed, none failed, 33 skipped; and **Native AOT** on .NET 10: no warnings, 25 passed, none failed, 5 skipped. Both as before; neither covers scanning until SC-6. Docker was off, so what needs the CUPS container was skipped.
- **Not checked:** a jam, an open cover, and both sides.

**Next:** SC-6: the CLI, the demo's Scan page, the harness and the guides.

---

## 2026-12-26: SC-5, scan to PDF and the API review (ADR 0091)

**Built** (owner: "Start SC-5"), on `feature/scanning`: `job.SaveAsPdfAsync(stream)` in `Latiprimere.Scanning`, which puts a scan's pages in one PDF as they come. [ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md#what-building-found-sc-5) says how it behaves when a scan fails partway.

**Reviewed:** the public API of both scanning packages, in [api-review-scanning.md](api-review-scanning.md). The shape holds, with six decisions for the owner.

**Checked:**
- **Tests:** 72 for `Latiprimere.Scanning`, 16 of them new, and 98 for `Latiprimere.Scanning.Escl`, 3 of them new, on .NET 10 and .NET 11. PDFium read the PDFs back: page counts, sizes and shades. The shared code's, catalog's and contracts' suites gave the same counts as before. Not run again: the printing adapters' and Documents' suites, as only scanning's code changed.
- **A trial package** of `Latiprimere.Scanning` has no dependency it hadn't before.
- **End-to-end harness** on Windows, .NET 11: 112 scenarios passed, none failed, 33 skipped; and **Native AOT** on .NET 10: no warnings, 25 passed, none failed, 5 skipped. Both as before, and neither covers scanning yet: that is SC-6. Docker was off, so what needs the CUPS container was skipped.
- **Not checked then:** a PDF from a real scanner's pages. The entry above has it.

---

## 2026-12-26: SC-4, the eSCL scanner client (ADR 0091)

**Built** (owner: "Start SC-4 without it", the Canon), on `feature/scanning`: `Latiprimere.Scanning.Escl`, which finds eSCL scanners, reads what they can do, scans, and says what went wrong. [ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md#what-building-found-sc-4) lists what was decided on the way. The fake scanner now does what the Canon does with an empty feeder and while stopped. Like `Latiprimere.Scanning`, the package isn't published until SC-6.

**Fixed for printing too:** a printer announcing an address it made up, `169.254...`, beside IPv6 addresses is now reached over IPv6. It is in the changelog.

**Checked:**
- **Tests:** 95 for the package and 28 for the fake scanner, and 4 new for the shared addresses, on .NET 10 and .NET 11. The other suites that could be affected gave the same counts as before, with none failed. Not run again: those of Documents, the designer and the rasteriser, which use nothing that changed.
- **End-to-end harness** on Windows, .NET 11: 112 scenarios passed, none failed, 33 skipped, as before.
- **Native AOT check** on Windows, .NET 10: no warnings; 25 scenarios passed, none failed, 5 skipped, as before. The scanning packages were only checked by the AOT analysers as they built.
- **A trial package** has both frameworks and only the dependencies meant.
- **The owner's scanners:** both were found, and gave their capabilities and status. The HP also answered over TLS with its certificate pinned.
- **Not run:** Docker was off, so what needs the CUPS container was skipped.

**Not checked: a page from a real scanner through the package.** The HP reports a fault in its scan unit (`scannerError`), which was there before the trial asked it for anything, and refuses every scan. The Canon says it is idle again, but wasn't scanned from.

**Noticed, not changed:** a search for a printer by name ends at its plain IPP announcement, even with `RequireEncryption`. By the code, an IPPS announcement that arrives just after would be missed and the printer refused. Not reproduced yet.

**Next:** a page from a real scanner, then SC-5, scan to PDF and the API review.

---

## 2026-12-26: SC-1's captures, the HP done and the Canon partly (ADR 0091)

**Captured** (owner: "The scanners are on"): the HP ENVY 5540 and Canon TS7500i both speak eSCL. Pages were scanned from the glass of each, and as PDF from the HP. [scanning-sources.md](scanning-sources.md#what-the-owners-scanners-showed) has what they answer.

**Learned:**
- **The HP confirms the fake scanner's guesses:** `503` when busy and `409` for settings refused.
- **The Canon doesn't:** with an empty feeder it accepts the scan, gives a page of 0 bytes, reports a jam and stops until someone clears it. While stopped it answers `201` to scans it never starts. The fake scanner is to learn this before SC-4 is built on it.

**Fixed:** the capture tool's cleaned copies had lost their XML namespaces, and kept the end of a network address that the HP puts in its name.

**Waiting:** the Canon has to be cleared at its panel, with paper in its feeder, for the rest: several pages, a busy scanner, cancelling, refusals, PDF, and paper stuck or a cover open if the owner can make them happen.

---

## 2026-12-26: SC-3, the scanner catalog and a fake scanner (ADR 0091)

**Built** (owner: "Start SC-3"), on `feature/scanning`: `Latiprimere.Scanning`, with its contracts, exceptions, catalog, registration and telemetry, and `tests/Latiprimere.FakeEsclScanner`, a scripted scanner to test SC-4 against. [ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md#what-building-found-sc-3) lists what was decided on the way. Nothing can be scanned until SC-4.

**Held back:** the project isn't packable until SC-6, so no release publishes it by accident. It isn't in the changelog, the website or the API reference yet either.

**Checked:**
- **Tests:** 56 for the package, 26 for the fake scanner and 11 for the code both catalogs share, on .NET 10 and .NET 11. The other suites run again, those of the catalog, adapters, samples and extensions, give the same counts as before. Not run again: those of Documents, the designer and the rasteriser, which use nothing that changed.
- **The fake scanner with other software:** SC-1's capture tool scanned from the glass, from both sides of the feeder and to PDF; Pillow read its JPEGs, and PDFium its PDF.
- **End-to-end harness** on Windows, .NET 11: 112 scenarios passed, none failed, 33 skipped, as before.
- **A trial package** has both frameworks and only the dependencies meant.
- **Native AOT check** on Windows, .NET 10: no trimming or AOT warnings; 25 scenarios passed, none failed, 5 skipped, as before. It covers the shared code through printing; `Latiprimere.Scanning` itself was only checked by the AOT analysers as it built. .NET 11 is left to CI.
- **Not run:** Docker was off, so what needs the CUPS container was skipped.

**Not known yet:** what a scanner answers when it is busy, jams or has its cover open. The fake scanner's answers are guesses until the owner's HP and Canon have been captured.

**Next:** those captures, then SC-4, `Latiprimere.Scanning.Escl`.

---

## 2026-12-26: SC-2, the shared code (ADR 0091)

**Moved** (owner: "Start SC-2"), on `feature/scanning`: the connection and discovery code scanning needs went from `Latiprimere.Ipp` to two new areas of `Latiprimere.Common`, `Http` and `Discovery`, with no change in behaviour. [ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md#what-building-found-sc-2) lists what moved and two things for SC-4 to deal with. An area of Common may now need a package, which amends ADR 0085.

**Checked:**
- **Tests:** every test project passes on both frameworks. The six that use the moved code give the same counts as before the move, apart from `Latiprimere.Common.Tests`, which gained tests.
- **Discovery for real:** the CLI found a made-up printer announced over multicast DNS on this PC only.
- **Not run:** Docker was off, so the tests and scenarios that need the CUPS container were skipped, as they were before the move. CI runs them.
- **End-to-end harness** on Windows, .NET 11: 112 scenarios passed, none failed, 33 skipped.
- **Native AOT check** on Windows, .NET 10: no trimming or AOT warnings; 25 scenarios passed, none failed, 5 skipped. .NET 11 is left to CI.

**Next:** SC-3, the fake scanner and `Latiprimere.Scanning`. SC-1's captures still wait for the owner's scanners to be on.

---

## 2026-12-26: scanning accepted, SC-1 started (ADR 0091)

**Accepted** (owner: "Accept scanning plan"), on `feature/scanning`: the scanning part of [ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md), in six work packages, SC-1 to SC-6. Fax and cloud printing are still proposed. The eSCL client is written without Mopria's specification, whose download has a licence agreement.

**SC-1, the trial, partly done:**
- **The sources:** [scanning-sources.md](scanning-sources.md) records where each part of eSCL was learned. Published captures of a Canon, an HP and a Kyocera already differ in ways the client has to take.
- **The capture tool:** [tools/scanner-capture](../tools/scanner-capture/README.md) finds scanners, records their answers and makes cleaned copies.
- **Tested:** the tool against a fake scanner only, with a busy scanner, a refused scan, a job address on another host, a DTD and broken mDNS answers.
- **Waiting:** the owner's HP and Canon were off, so nothing has been captured from a real scanner yet.

**Next:** the owner turns the scanners on, and their answers are captured. Then SC-2, the shared code.

---

## 2026-12-26: designer extras, VD-9, planned, tried and started (ADR 0081)

**Planned and accepted** (owner: "Go ahead"), on `feature/designer-extras`: [ADR 0081's amendment](decisions/0081-visual-document-designer.md#amendment-2026-12-26-typing-on-the-pages-choosing-several-aligning-and-blocks), in seven steps after a trial, each shown before the next.

**Step 0, the trial, passed:** Avalonia's text box can show several styles and embedded fonts, through its public API. Input methods and Native AOT are still to be checked, in step 5.

**Step 1, choosing several elements, built:** by Ctrl or Shift and a click, a rectangle, a range in the outline and Ctrl+A; and moved, copied, pasted, duplicated and deleted together, each one step to undo.
- **Changed from the plan:** a rectangle chooses what it touches, and Shift and a click in the outline chooses a range. Pictures of the designer showed that the rectangle as planned missed texts, whose boxes are as wide as their panel.
- **Tested:** the designer's 463 tests on .NET 10 and .NET 11, 48 of them new; and Latiprimere Designer's 69 and the demo's 397 on .NET 10. Not tried by hand in the app, or on macOS or Linux.

**Step 2, the properties they share, built** (owner: "Start step 2"): the panel shows what all the chosen elements have, with **Several values** where they differ, and a change goes to all of them or none.
- **Changed from the plan:** what each element says, such as a text's words, isn't among them.
- **Added:** up and down step each element from its own number, and Delete in a box of several values takes them away.
- **Tested:** the designer's 481 tests on .NET 10 and .NET 11, 18 of them new. Not tried by hand in the app, or on macOS or Linux.

**Step 3, aligning and spacing, built** (owner: "Start step 3"): toolbar buttons and the right-click menu align placed items to each other or one to its panel, space them evenly and make them the same size, and set the alignment of elements that flow. Guide lines show what a dragged item lines up with, and its outline snaps as it will land.
- **Decided while building:** the same size is the widest's or the tallest's, and the menu's **Alignment** does what the buttons do.
- **Fixed:** dragging the side of a placed item with no height gave it one of a millimetre.
- **Tested:** the designer's 510 tests on .NET 10 and .NET 11, 29 of them new. Not tried by hand in the app, or on macOS or Linux.

**Step 4, dragging into and out of absolute positioning, built** (owner: "Start step 4"): an element dropped on such a panel lands where it's let go, with guide lines, and a placed item dragged off its panel goes where the drop line shows. Placed and stacked elements can be dragged together, and **Move to…** does it from the keyboard.
- **Changed from the plan:** text with no width of its own becomes as wide as its words, and a panel only as tall as its items grows when one is dragged a little below it.
- **Added:** Ctrl copies placed items.
- **Tested:** the designer's 531 tests on .NET 10 and .NET 11, 21 of them new, and Latiprimere Designer's and the demo's on .NET 10. Not tried by hand in the app, or on macOS or Linux.

**Step 5, typing on the pages, built** (owner: "Start step 5"): a double-click, Enter or F2 types in a text where it is, with a bar and the usual keys to style part of it, the model's properties after `{{`, and Tab to the next text or cell. Esc or a click elsewhere finishes, as one step to undo. An image or a barcode opens on a double-click too, and the properties panel edits text in several styles.
- **Fixed on the way:** a double-click near an element's edge fell on its size handle and did nothing when there was no size to take away; now it opens the element.
- **Known limit:** while typing, a line may break or sit slightly differently from the page, for the standard fonts and for lines in several sizes.
- **Measured:** a letter takes about 11 ms with 20 texts in the document and 30 ms with 400, in a debug build.
- **Tested:** the designer's 576 tests on .NET 10 and .NET 11, 45 of them new, and Latiprimere Designer's and the demo's on .NET 10. The app publishes with Native AOT for Windows with no warnings; that build wasn't run. Not tried by hand in the app, with a real input method, or on macOS or Linux.

**Step 6, ready-made blocks, built** (owner: "Start step 6"): a **Blocks** group in the toolbox and the right-click menu, with a heading, a label and value, an address, a total, a letterhead, two columns and a signature line. Once one is placed, its first words are typed over on the page, with Tab to the next, and a value from the model dropped on sample text takes its place.
- **Fixed on the way:** starting to type in right-aligned text on a page wider than the view scrolled to its box, but could leave its words out of sight.
- **Tested:** the designer's 628 tests on .NET 10 and .NET 11, 52 of them new, and Latiprimere Designer's and the demo's on .NET 10. Each block fits on A4 and on rolls 80, 58 and 50 mm wide. Not tried by hand in the app, or on macOS or Linux.

**Step 7, your own blocks, built** (owner: "Accept all recommendations except 5; let's add the read only mode now too. Proceed."), after its [API review](api-review-saved-blocks.md): **Save as block…** keeps what's chosen in the toolbox under **Your blocks**, where it's renamed and deleted. `DocumentDesigner` gains `SavedBlocks` and `SavedBlocksChanged`, with `SavedBlock` and its `IsReadOnly`. Latiprimere Designer and the demo keep them as `.lpdt` files in a `Blocks` folder.
- **Tested:** the designer's 656 tests on .NET 10 and .NET 11, 28 of them new, and Latiprimere Designer's and the demo's on .NET 10, with files that can't be read, replaced or named. Not tried by hand in the app, or on macOS or Linux.

**Reviewed** (owner: "Review the changes made…"), and the nine problems found fixed (owner: "Fix all 9"), each with a test that fails without its fix:
- **A damaged template no longer stops Latiprimere Designer from starting:** `DocumentTemplate.Load` threw `InvalidOperationException` for text that isn't UTF-8.
- **A block's old file that can't be deleted** after a rename is tried again with the next change, so the block doesn't come back.
- **Typing on the pages:** undo and Delete in the bar, a brace before a placeholder, a slow paste, a text on a later page, the list after `{{` for screen readers, and a double-click interrupted, as [ADR 0081](decisions/0081-visual-document-designer.md#what-reviewing-found-typing-on-the-pages-2026-12-26) has them.
- **Tested:** the designer's 676 tests on .NET 10 and .NET 11, 20 of them new; the Documents library's 734 on both; and Latiprimere Designer's 73 and the demo's 413 on .NET 10. A toolbox test failed once in a full run on .NET 11 and not in 80 repeats, nearly all on .NET 10; it now waits until the pages can take a drop. Not tried by hand in the app, with a real screen reader or input method, or on macOS or Linux.

**Next:** VD-9's seven steps are all built. The owner tries them by hand in Latiprimere Designer, then commits.

---

## 2026-12-25: Documents stage 3 proposed and accepted (ADR 0090)

**Drafted** (owner: "Put together a plan for the change"), on `feature/docs-rendered-zpl-esc-pos`: [ADR 0090](decisions/0090-documents-as-zpl-and-esc-pos.md), documents as ZPL and ESC/POS, in a new package, `Latiprimere.Documents.Rendering`, in five work packages, RD-1 to RD-5.

**Found,** before writing it: PDFium rounds a rectangle's edges outwards, so bars placed exactly on a printer's dots came out wrong, 250 of 250 at 203 dpi; drawn a little inside their dots, all were exact. And `ZplLabel.Image` can write a graphic larger than the 99,999 bytes Zebra documents, for RD-2.

**Accepted,** the five questions as recommended (owner: "Accepted, as recommended. Proceed.").

**RD-1, pages as dots, built** ([ADR 0090's "What building found"](decisions/0090-documents-as-zpl-and-esc-pos.md#what-building-found-rd-1-pages-as-dots-2026-12-25)):
- **The package,** with the rendering internal until RD-2 gives it a public method, and `DocumentRasterOptions`.
- **The layout at a printer's resolution:** barcode modules of whole dots, and a barcode as one draw command.
- **Lines, borders, areas and barcodes on whole dots,** colours black or white, and pages rendered in bands.
- **Tested** dot for dot: every symbology at 203, 300 and 600 dpi, upright and turned, and scanned. PDFs are byte for byte as before.

**RD-2, ZPL, built** (owner: "Start RD-2"; [ADR 0090's "What building found"](decisions/0090-documents-as-zpl-and-esc-pos.md#what-building-found-rd-2-zpl-2026-12-25)):
- **`document.ToZplLabels(rasterizer, settings, options)`:** a `ZplLabel` for each page, its white margins left out and a landscape page turned.
- **`ZplLabel.Image` splits a graphic** over 99,999 bytes, and **`ZplLabel.Combine` takes copies.**
- **Tested** by reading the ZPL back and comparing it with the page dot for dot, and by a new end-to-end scenario, `appsocket.submission.document-as-labels`, which the Native AOT check runs too.

**RD-3, rolls and ESC/POS, built** (owner: "Start RD-3"; [ADR 0090's "What building found"](decisions/0090-documents-as-zpl-and-esc-pos.md#what-building-found-rd-3-rolls-and-escpos-2026-12-25)):
- **`PageSettings.ForRoll(width)`:** pages as long as their header, content, footer and margins, in PDFs, in labels, and in `PrintAsync`, which asks for paper of that length.
- **`document.ToEscPosReceipt(rasterizer, settings, options)`:** the middle of each page, as wide as the printer prints; anything outside it is refused.
- **Tested** by reading the ESC/POS back and comparing it with the page dot for dot, and by a new end-to-end scenario, `ipp.submission.document-on-a-roll`, which the Native AOT check runs too. PDFs of fixed pages are byte for byte as before stage 3.

**RD-4, rolls in templates and the designer, built** (owner: "Start RD-4"; [ADR 0090's "What building found"](decisions/0090-documents-as-zpl-and-esc-pos.md#what-building-found-rd-4-rolls-in-templates-and-the-designer-2026-12-25)):
- **Templates** save `"roll": true` with the page, in format version 1.
- **The designer** offers rolls 80, 58 and 102 mm wide, or any width typed.
- **`document.GetPaper()`** gives the paper to print on, which the CLI's `print-template` and Latiprimere Designer's print dialog now use.

**RD-5, docs and samples, built** (owner: "Fix the bug, then start RD-5"; [ADR 0090's "What building found"](decisions/0090-documents-as-zpl-and-esc-pos.md#what-building-found-rd-5-docs-and-samples-2026-12-25)):
- **Fixed first:** Latiprimere Designer and the CLI's `print-template` give the reason a document can't be laid out, rather than ending with an unhandled error.
- **Guides:** documents on label and receipt printers in "Labels and receipts", and a receipt on a roll in "Making documents".
- **Samples:** the Examples print a document as ZPL and as ESC/POS; the demo sends any document as PDF, ZPL or ESC/POS, and has a receipt on a roll.
- **The [API review](api-review-documents-rendering.md),** its four recommendations accepted (owner: "Accept all four"), which changed no code.
- **The full end-to-end set** on Windows with the CUPS container, on .NET 10 and 11: 132 passed, none failed, and 13 skipped, which need a person, a Kerberos realm or a printer on mDNS.

**Next:** the PR. Printing on a Zebra and a receipt printer waits for the hardware.

---

## 2026-12-25: Documents stage 2b proposed and accepted (ADR 0089)

**Drafted** (owner: "Put together a plan for implementing the next item in the list: Documents: stage 2b"), on `feature/embedded-truetype-opentype-fonts`: [ADR 0089](decisions/0089-embedded-truetype-and-opentype-fonts.md), embedded TrueType and OpenType fonts:
- **TrueType, OpenType CFF and collections,** read in `Latiprimere.Documents` with no new dependencies, as untrusted input with limits; WOFF, CFF2 and Type 1 refused. Each font's `fsType` honoured.
- **Subset and embedded as Type0 fonts,** `Identity-H`, with `W`, a descriptor and `ToUnicode`; codes handed out in the order glyphs are first used, so pages still stream. Type0 fonts in the shared PDF writer, `Latiprimere.Ipp`'s output unchanged.
- **Kerning from GPOS and kern; no GSUB or shaping.** Code points rather than `char`s, NFC, CJK line breaking with its punctuation rules, and justified text through `TJ`.
- **`FontFace` and `FontFamily.Create`,** compared by contents; bold and italic made from the regular face where missing; `WithFallback`.
- **Fonts as template assets,** a `fonts` list in `document.json`, format version 1 kept; the system's fonts in the designer, found by the designer itself.
- **Six work packages,** EF-1 to EF-6, each shown before the next, in one PR.

**Found,** from the code: `IDocumentFont.TryEncode` takes a `char` and the shaper replaces every surrogate pair; `TextDrawer` throws for any font but the standard 14; justified text uses `Tw`, which does nothing for two-byte codes; lines break only at spaces and hyphens; `FontFamily` is compared by name; and the PDF writer already writes its fonts at the document's end, which suits subsetting.

**Accepted,** with the five questions as recommended (owner: "Accept all five"): Noto fonts under the OFL in the tests, the samples and the demo; missing faces made by stroking and slanting; fallback families; the designer's system fonts in this stage; `PrintContent.FromText` in other scripts left for its own decision. Open, for EF-6: the CJK face the samples and the demo ship with their Chinese text. The questions for the lawyer are on the owner's private list.

**EF-1, reading fonts, built** ([ADR 0089's "What building found"](decisions/0089-embedded-truetype-and-opentype-fonts.md#what-building-found-ef-1-reading-fonts-2026-12-25)), owner: "Start EF-1":
- **`OpenTypeFont`,** internal: the table directory and collections, character maps of formats 4 and 12, metrics from `head`, `hhea`, `hmtx`, OS/2 and `post`, names, the `fsType` licence, and kerning from GPOS's pair adjustments and the `kern` table; every read checked against its table's bounds.
- **`IDocumentFont` on `Rune`s,** and the shaper by code point; the standard fonts' output unchanged.
- **Tested** with fonts the tests build, cut short at every length and changed at random; 517 Documents tests pass on .NET 10 and 11, and the designer's 388.

**Found,** trying Windows's fonts: 378 faces read, and only the 11 symbol fonts refused; 13 faces gave the same glyphs, widths, heights and licences as WPF's `GlyphTypeface`, and the same kerning as WPF's shaping for every Latin pair of Arial and Segoe UI, whose old `kern` table differs from its GPOS in 225 pairs. `TextLayout.Ellipsize` compares codes with a space, right only for the standard fonts: for EF-4.

**EF-2, TrueType in the PDF, built** ([ADR 0089's "What building found"](decisions/0089-embedded-truetype-and-opentype-fonts.md#what-building-found-ef-2-truetype-in-the-pdf-2026-12-25)), owner: "Start EF-2":
- **The TrueType subsetter:** the glyphs used and their composites' components, renumbered, with the hints kept and every checksum worked out again; a font whose licence forbids subsetting embedded whole.
- **Type0 fonts in the shared PDF writer:** `IPdfEmbeddedFont`, the `W` array, the descriptor, the subset tag and `ToUnicode`; the writer hands out each glyph's code, so one face can be in several documents at once.
- **The text drawer** sets embedded fonts, justified text widening its spaces through `TJ`; fragments carry their characters, so the ellipsis drops spaces by character.
- **Composite glyphs checked:** at most 16 deep, no cycles; a damaged glyph's character is missing, not a failed PDF.
- **Noto Sans Regular and Bold** in the tests, under the OFL, unchanged.
- **Tested** through PDFium: text read back, positions, justification, kerning, letter spacing, a character beyond the BMP, whole fonts. 544 Documents tests on .NET 10 and 11, the designer's 388, and Ipp's 304 PDF tests pass.

**Found:** the standard fonts' PDFs are the same bytes as the last commit's, checked by writing four documents with both. Subsets keep an empty `cmap`, which D4 left out, so strict readers and the reader itself can read them. PDFium leaves a line with no area out of its text.

**EF-3, CFF, built** ([ADR 0089's "What building found"](decisions/0089-embedded-truetype-and-opentype-fonts.md#what-building-found-ef-3-cff-2026-12-25)), owner: "Start EF-3":
- **The CFF reader:** the INDEXes and DICTs, name-keyed and CID-keyed fonts, FDSelect, and each glyph's Type 2 charstring run to check it and find its bounds, at most 10 subroutines deep, 48 operands and 100,000 steps.
- **The CFF subsetter:** CID-keyed `Adobe-Identity-0` subsets, each glyph's CID its code, with the font dictionaries used and the subroutines called; the others left as a lone `return`, so the charstrings are copied unchanged. A font whose licence forbids subsetting written whole.
- **CFF fonts in the PDF** as `CIDFontType0` with `FontFile3`.
- **A subset of Noto Sans SC** in the tests, made by `tools/test-fonts` with fontTools; 151,796 bytes.
- **Tested** with CFF fonts the tests write, and through PDFium with Chinese and Japanese text. 583 Documents tests on .NET 10 and 11, the designer's 388, and Ipp's 304 PDF tests pass.

**Found:** fontTools reads the subsets and draws every glyph as the original font does. `seac` accented characters and `random` are refused, so a glyph using them is missing. Subroutines are emptied rather than renumbered, which D4 had. The standard fonts' PDFs are still the same bytes.

**EF-4, the public API and layout, built** ([ADR 0089's "What building found"](decisions/0089-embedded-truetype-and-opentype-fonts.md#what-building-found-ef-4-the-public-api-and-layout-2026-12-25)), owner: "Start EF-4":
- **`FontFace`** from a file, a stream or bytes, refused if its licence forbids embedding; **`FontFamily.Create`**, with `Regular`, `Bold`, `Italic`, `BoldItalic`, `IsEmbedded` and `Fallbacks`.
- **Made faces:** bold stroked a thirtieth of the size and widened by it, italic slanted 12°, checked against Noto Sans Bold through PDFium.
- **`WithFallback`:** each character in the first font that has it, in the same bold and italic; no kerning across fonts.
- **Composition** of letters with combining marks only; **CJK line breaks** between ideographs and kana, never before closing punctuation and small kana nor after opening punctuation.
- **The changelog entry, the PublicAPI file, and the [API review](api-review-embedded-fonts.md),** with its questions for the owner.
- **Tested:** 653 Documents tests on .NET 10 and 11, the designer's 388, and Ipp's 304 PDF tests pass; the standard fonts' PDFs are the same bytes.

**Found:** justified Chinese and Japanese lines don't fill the width, as only spaces widen. `FontFamily` gives its faces as four properties rather than D8's list. Form C is applied only to letters with combining marks, so CJK compatibility ideographs print as written.

**The API review decided** (owner: "Accept all five"): faces stay four properties; `WithFallback` renamed `WithFallbacks`; `FontFace.FromStreamAsync` added; `FontFamily.Create` refuses the standard families' names; what a face says about itself waits for EF-5. 661 Documents tests on .NET 10 and 11, the designer's 388, and Ipp's 304 PDF tests pass.

**EF-5, templates and the designer, built** ([ADR 0089's "What building found"](decisions/0089-embedded-truetype-and-opentype-fonts.md#what-building-found-ef-5-templates-and-the-designer-2026-12-25)), owner: "Start EF-5":
- **Templates:** fonts as compressed assets named by their hash; a `fonts` list with faces, collections' numbers and fallbacks; a standard family with fallbacks listed by its name; every problem refused when loaded; two families of one name refused when saved; the schema updated.
- **The designer:** the computer's fonts found in the background and listed after the standard ones, greyed where their licence forbids embedding; chosen ones embedded; **Add font from file…**; **Fallback font**; a family changed everywhere it's used.
- **Tested:** 685 Documents tests on .NET 10 and 11, the designer's 406, the generator's 48, and Ipp's 304 PDF tests pass; the standard fonts' PDFs are the same bytes.

**Found:** the computer's faces are grouped by their family name, not the typographic one, so each weight can be chosen. No public API was needed for the designer.

**EF-6, the guides, the samples and the demo, built** ([ADR 0089's "What building found"](decisions/0089-embedded-truetype-and-opentype-fonts.md#what-building-found-ef-6-docs-and-samples-2026-12-25)), owner: "Start EF-6":
- **Samples:** a thank-you note in English, Greek, Russian and Chinese, in the Examples sample and as the demo's fourth document, in Noto Sans and the Noto Sans SC subset from `samples/Fonts`; the OFL in the demo's notices.
- **Guides:** fonts in "Making documents", the template format, the templates guide and "Designing documents"; the API reference generated again.
- **The Native AOT check:** a new scenario, `ipp.submission.embedded-fonts`.
- **Tested:** every suite passes, the samples' included, and the new scenario on .NET 10 and 11.

**Next:** the owner's review of `feature/embedded-truetype-opentype-fonts`: stage 2b, EF-1 to EF-6, is built.

**The review's six findings fixed** ([ADR 0089's "What the review found"](decisions/0089-embedded-truetype-and-opentype-fonts.md#what-the-review-found-2026-12-25)), owner: "Fix all six":
- **Untrusted fonts and templates:** kerning read within limits, CFF ranges out of order refused, fallbacks at most 32 and 8 families deep, a template's families counted with its elements, and a new `DocumentTemplateLimits.MaxFontFaces`.
- **Layout and the designer:** an ellipsis stays in its own font, and **Fallback font** doesn't offer a family that falls back to the one being edited.
- **Tested:** every suite passes; one placing test in the designer, which the change doesn't touch, fails now and then on .NET 10.

---

## 2026-12-24: A durable outbox proposed and accepted (ADR 0088)

**Drafted** (owner: "Put together a plan for the item below, asking any questions needed"), on `feature/durable-outbox-package`: [ADR 0088](decisions/0088-durable-outbox.md), for [plan.md](plan.md)'s tier 2, item 10:
- **A new package, `Latiprimere.Outbox`,** over the catalog, for any printer, with jobs queued by printer ID, as a printer that is off can't be looked up.
- **On disk before anything is sent,** one folder per job, written atomically, in a versioned format of its own; one process per folder, held by a lock file.
- **One job at a time per printer, in order,** retried for 24 hours, with waits from 30 seconds to 5 minutes.
- **Only failures where nothing reached the printer are retried,** told apart by a new public `PrinterUnreachableException`. A job interrupted mid-send is marked `Unknown`, not sent again.
- **Jobs with secrets refused for now:** a PDF's password, a release PIN and account codes.
- **Six work packages,** DO-1 to DO-6, test first, starting with a spike.

**Found,** from the code: direct IPP reads a printer's attributes when it is looked up, so one that is off can't be looked up; and telling a failure to connect from others is internal to `Latiprimere.Ipp` (`IppConnectionErrors`).

Nine questions for the owner: which printers, what is retried, how failures are told apart, the timing, secrets, a crash mid-send, several processes, keeping files, and test first.

**Accepted,** every decision as recommended (owner: "Accept all").

**DO-1, the spike, done** ([ADR 0088's "What the spike found"](decisions/0088-durable-outbox.md#what-the-spike-found-do-1-2026-12-24)), with a throwaway console app on Windows against the virtual printers' container (owner: "Start DO-1"):
- **An off printer isn't "not found"** for direct IPP by URI, CUPS, AppSocket or Windows: the lookup or the submit throws a connect failure, and `PrinterNotFoundException` means the ID is wrong. Only DNS-SD names give "not found" for an off printer.
- **The catalog passes connect failures through unchanged,** in a catalog of one print system or of all four.
- **Direct IPP and CUPS fail in the shapes `IppConnectionErrors` knows; AppSocket in shapes of its own,** which DO-2's `PrinterUnreachableException` covers too.
- **The Windows IPP route falls back to the spooler** for an off printer whenever the stream can seek, as the outbox's files can, so the spooler holds Windows jobs.
- **The same `IPrinter` prints again** once its printer is back.

**Not tried:** busy and not-accepting-jobs answers, a real Windows queue whose printer is off, Linux and macOS clients, and a lost upload.

Q10 for the owner: fail at once on `PrinterNotFoundException`, except for DNS-SD names (recommended).

**Q10 answered** (owner: "Yes, as recommended"): a job whose printer isn't found fails at once, except for a DNS-SD name, which is retried until `RetryFor` runs out.

**DO-2 built** (owner: "Start DO-2"), test first ([ADR 0088's "What building found (DO-2)"](decisions/0088-durable-outbox.md#what-building-found-do-2-2026-12-24)):
- **`PrinterUnreachableException`,** a sealed `PrintException`, in `Latiprimere.Abstractions`.
- **Thrown by direct IPP and CUPS** for a connection that never opened or the connect timeout, and **by AppSocket** for refused, unresolved and timed-out connections, when sending or reading the status. A response timeout, a lost connection, a TLS failure and an AppSocket reset once connected stay `PrintException`.
- **Windows** falls back to the spooler for it, as for the shapes it knew, and passes it through for a stream that can't seek.
- **Documented** on `SubmitAsync`, `FindPrinterAsync` and `GetPrinterAsync`, in the errors guide, its example and the changelog; the API reference regenerated.
- **17 tests,** red first. Every suite of the five projects passes on .NET 10 and .NET 11, with the other unit suites and the IPP, CUPS and Windows integration tests against the container.

**DO-3 built** (owner: "Start DO-3"), test first ([ADR 0088's "What building found (DO-3)"](decisions/0088-durable-outbox.md#what-building-found-do-3-2026-12-24)):
- **`Latiprimere.Outbox`** and `Latiprimere.Outbox.Tests` added to the solution and to CONTRIBUTING; not packed until DO-5 gives it a public API.
- **The store,** internal: one folder for each job, written into a `.partial` folder and renamed, states replaced through a temporary file, a lock file for one outbox per folder, a new folder readable by the current user only, and what a crash leaves removed when it opens.
- **The job file,** in a versioned format of its own written by hand for Native AOT: later versions and unknown options refused, damaged jobs logged and left.
- **Secrets refused by the store,** naming the setting, as it is what writes to the disk; finished jobs' documents deleted, and their records purged after the time kept.
- **28 tests,** red first; all pass on .NET 10 and .NET 11, and the solution builds.

**DO-4 built** (owner: "Start DO-4"), test first ([ADR 0088's "What building found (DO-4)"](decisions/0088-durable-outbox.md#what-building-found-do-4-2026-12-24)):
- **The sender,** internal: a loop for each printer with jobs waiting, one job at a time and in order, other printers not held up.
- **Retried** only when nothing reached the printer: unreachable, busy or not accepting jobs, or a DNS-SD name not found; waits from 30 seconds doubling to 5 minutes, with jitter, the last at the deadline, then expiry.
- **Saved as `Sending` before anything is sent,** so a restart leaves it `Unknown`, or sends it again with `ResendUnknown`; stopping lets a send finish, or, cancelled, leaves it `Unknown`, or `Waiting` if nothing was sent.
- **Cancelling, `RetryNowAsync`, a change event** for DO-5, and old records deleted as jobs finish.
- **48 tests,** red first; the package's 76 pass on .NET 10 and .NET 11, repeatedly and under load, and the solution builds. Two faults found while building, each fixed with a test: a job seen finished before its documents were deleted, and a print system's own timeout leaving a job `Sending`.

**DO-5 built** (owner: "Start DO-5"), test first ([ADR 0088's "What building found (DO-5)"](decisions/0088-durable-outbox.md#what-building-found-do-5-2026-12-24) and its API review):
- **The public API:** `PrintOutbox`, `PrintOutboxOptions`, `OutboxJob`, `OutboxJobStatus` and `OutboxJobState`, and `AddLatiprimereOutbox`, with a hosted service that starts and stops the outbox with the host.
- **`WatchStatusAsync`** follows a job by the sender's changes, which the sender now reports inside its gate, so in order.
- **Telemetry:** a span for each attempt and four metrics, by printer.
- **Packed:** in the package lists, the notices, the installation page and the API reference; a new dependency on `Microsoft.Extensions.Hosting.Abstractions`, MIT.
- **API review** against the sketch: options as a settable class, as the other options are; no default token on the list overload; `QueuedAt` on the job; `Canceled` spelled as `PrintJobState`'s; `IDisposable` too, which a container disposed without `await` needs.
- **21 tests,** red first; the package's 97 pass on .NET 10 and .NET 11, repeatedly and under load; it packs, and the solution builds.

**DO-6 built** (owner: "Start DO-6"; [ADR 0088's "What building found (DO-6)"](decisions/0088-durable-outbox.md#what-building-found-do-6-2026-12-24)):
- **A fix found by the CLI:** looking jobs up before the outbox started showed none, and didn't meet another process's lock. Opening the folder now loads its jobs, and every use opens it; an outbox never started counts its jobs out again as it is disposed. Three tests, red first; the package's 100 pass on .NET 10 and .NET 11, ten times on each and 20 more as four copies at once.
- **The harness:** `outbox.printer-off-then-on`, also run natively by `tools/aot-check`, `samples.cli.outbox` and `samples.examples.outbox`, all passing.
- **The CLI:** `outbox print`, `run`, `list` and `cancel`, the folder in `LATIPRIMERE_OUTBOX`.
- **The demo:** **Through the outbox** on the Print tab, a hint when a printer can't be reached, and the outbox's jobs on the Jobs page, with **Cancel** and **Try now**; ten tests, and the demo's 389 pass.
- **The example and the guide:** `JobsForPrintersThatAreOff.cs` and "Jobs for printers that are off", linked from the installation page, the errors guide and the port 9100 guide.
- **Native AOT:** the CLI and the harness publish with no trimming or AOT warning, and the outbox scenario passes natively.

**Fixed after review** (owner: "Fix them here"; [ADR 0088's "Fixed after review"](decisions/0088-durable-outbox.md#fixed-after-review-2026-12-24)), each test first: a job of several documents no longer reported as sent nothing once the printer has taken one of them; vendor options carrying a PIN or an account refused; busy codes retried only for IPP and CUPS printers; and the tests' clock firing timers on the thread pool, which ends an intermittent hang. The IPP, CUPS, outbox and demo suites pass, and the outbox, CLI, example and several-document harness scenarios.

**Item 10 is built,** waiting on the owner's review, nothing committed.

## 2026-12-24: Kerberos in the CLI, demo, guides and changelog (ADR 0086, KB-5)

**Built** (owner: "Start KB-5"), on `feature/kerberos-authentication` ([ADR 0086's "What building found (KB-5)"](decisions/0086-kerberos-authentication.md#what-building-found-kb-5-2026-12-24)):
- **The CLI's `LATIPRIMERE_KERBEROS`:** 1 for the process's ticket, or a server's principal.
- **The demo's Sign in with Kerberos,** with a principal, for CUPS and for network printers.
- **The guides:** the CUPS and secure printer pages, and errors and troubleshooting. Their code is in `Latiprimere.Examples`.
- **`cups.security.kerberos-queue`,** a CUPS scenario through the container's `Kerberos` queue. It is in CI's Native AOT check, and `run.sh` sets the realm up on Linux.
- **The changelog.**

**Found:** the CLI couldn't trust a CUPS server's own certificate, so with Kerberos, which turns TLS on, it couldn't print to the container's CUPS. Fixed the same day (owner: "Add the setting"): `LATIPRIMERE_CUPS_FINGERPRINTS` lists the thumbprints to trust, and a refusal gives the thumbprint. The new scenario is `samples.cli.cups-thumbprint`. A token failure named the request's `https://` address rather than the `ipp://` one every other message gives. That was fixed the same day too (owner: "Fix the message"). A review of the branch then found that Kerberos with `CUPS_SERVER` at an IP address stopped the application. It also found that credentials stopped going through the local socket, and that a printer sent no token was told to set an option already set. These were fixed the same day too (owner: "Fix those findings"). A password was found to cost two KDC round trips with every request; that is now documented. The smaller findings were fixed too (owner: "Fix the smaller findings too"). Only the macOS port 88 risk is left, untried.

**Checked:**
- **Builds and unit tests:** the solution builds. Demo 370, Examples 28 and API reference 19 pass.
- **Scenarios:** 93 pass on Windows. The CUPS Kerberos scenario passes on Linux against the container.

**Not tried:** Native AOT and CI until the branch is pushed, the demo's settings in its window, and a real domain.

**Next:** the owner's review of the branch. Item 8 is built.

## 2026-12-24: Kerberos for direct IPP (ADR 0086, KB-4)

**Built** (owner: "Start KB-4"), on `feature/kerberos-authentication` ([ADR 0086's "What building found (KB-4)"](decisions/0086-kerberos-authentication.md#what-building-found-kb-4-2026-12-24)):
- **`IppNetworkOptions.Kerberos` and `PrinterKerberos`.** A printer's own Kerberos comes first, then its own password, then the shared Kerberos, then the shared password, which is for tickets instead when shared Kerberos is on. Tokens go only over IPPS.
- **The checks at creation** for `PrinterKerberos`, as for `PrinterCredentials`, plus a principal for an IP address or `.local` name.
- **The `negotiate` hint** names the option to set, or the printer's `ipps://` address. A server that asks only for Kerberos is told apart from one that wants a password, for CUPS too, so KB-3's queue lookup now says to set `CupsOptions.Kerberos`.
- **The scripted printer** can ask for `negotiate`, with three scenarios. Two run in CI's Native AOT check.
- **The API reference pages,** which KB-3 had missed, regenerated.

**Found:**
- **Shared Kerberos skips printers it can't name,** rather than being refused at creation, as discovered printers are mostly at `.local` names or addresses.
- **A shared principal goes only to the printers in `PrinterUris`,** and shared Kerberos leaves the system's trust in certificates as it is. The ADR says why.

**Checked:**
- **Unit tests:** IPP 3,136, CUPS 186, Windows 1,324, core 202 and API reference 19 pass.
- **The scripted printer's scenarios:** 93 pass on Windows, with the realm one skipped. On Linux against the container's KDC, the three Kerberos scenarios and `password-over-ipps` pass.

**Not tried:** the Native AOT run, a real printer that asks for Kerberos, and CI until the branch is pushed.

**Next:** KB-5, the CLI and demo options, the guides, a CUPS harness scenario and the changelog.

## 2026-12-24: Kerberos for CUPS (ADR 0086, KB-3)

**Built** (owner: "Start KB-3"), on `feature/kerberos-authentication` ([ADR 0086's "What building found (KB-3)"](decisions/0086-kerberos-authentication.md#what-building-found-kb-3-2026-12-24)):
- **`KerberosOptions`,** with `ServicePrincipalName`, and **`CupsOptions.Kerberos`.** With it set, a fresh token goes with every request over TCP, over TLS by default. `Credentials`, if set, get the ticket and are never sent.
- **The checks at creation:** a server given by IP address or `.local` name needs the principal named.
- **The messages** for each way a token can't be made, and for a 401 after one was sent.
- **CI:** `krb5-user`, `kinit` and the variables for the Kerberos tests on Linux. `CONTRIBUTING.md` says how to run them.

**Found:**
- **CUPS records a Kerberos job's owner as `name@REALM`,** so the own-jobs filter now accepts that form when Kerberos is on.
- **Without `libgssapi_krb5`,** only the first token throws. Later ones answer `Unsupported`, which is now reported as the missing library too.
- **The library is checked on each request,** not at creation as KB-1 proposed, and a token the server sends back isn't checked. The ADR says why.

**Checked:**
- **Unit tests:** the IPP project's 3,064 and the CUPS project's 182 pass, over .NET 10 and 11.
- **On Linux:** the CUPS integration tests, 122 of 122 including the six Kerberos ones, pass on .NET 11.
- **From Windows:** 232 pass, with the Kerberos ones skipped.
- **The workflow:** `actionlint` passes.

**Not tried:** Windows and macOS against a real realm, and CI until the branch is pushed.

**Next:** KB-4, direct IPP.

## 2026-12-24: Kerberos authentication proposed and accepted (ADR 0086)

**Drafted** (owner: "Put together a plan for Kerberos authentication (item 8) for us to review, asking any questions needed"), on `feature/kerberos-authentication`: [ADR 0086](decisions/0086-kerberos-authentication.md), for [plan.md](plan.md)'s tier 2, item 8:
- **The way round ADR 0020's problem:** `NegotiateAuthentication` makes a Kerberos token before the server asks, and one token is enough. So a fresh token goes with every request, as Basic does, and no document is sent twice.
- **Kerberos only, never NTLM:** NTLM needs a challenge first.
- **For CUPS and direct IPP,** through a new `KerberosOptions`. The Windows route keeps falling back to the driver.
- **The process's own identity by default,** or a ticket got with `Credentials`' password, which is never sent.
- **The same TLS rules as passwords,** delegation offered but off by default, and `HTTP/<host>` as the principal, as CUPS and IIS expect.
- **A realm in the virtual printers' container,** so CI can try it on Linux.
- **Five work packages,** KB-1 to KB-5, starting with a spike.

**Found,** from the code, the earlier ADRs and the docs: CUPS's `GSSServiceName` defaults to `http`. .NET loads `libgssapi_krb5.so.2` on Linux only when a token is first made.

**Not checked:** whether cupsd accepts a token it didn't ask for. That's KB-1's first point.

Eight questions for the owner: where it goes, NTLM, whose identity, delegation, TLS, the API, a domain to try it in, and when to start.

**Answered** (2026-12-24): Kerberos only, with NTLM for IIS later; delegation offered, off by default; the container's realm only; and "Start KB-1 now". Questions 1, 3, 5 and 6 stay open.

**KB-1, the spike, done** ([ADR 0086's "What the spike found"](decisions/0086-kerberos-authentication.md#what-the-spike-found-kb-1-2026-12-24)), with a throwaway client against cupsd 2.4.2 and MIT Kerberos in containers:
- **A token sent up front prints,** with `Expect: 100-continue`, and an 8 MiB document from a stream that can't seek was read once.
- **A password works on Linux** with no ticket cache, and so does Native AOT, with no warnings.
- **A token reused is refused,** so each request makes its own.
- **A token for a queue is checked against the `<Location>`'s AuthType,** not the policy's. A per-queue `<Location>` works beside Basic, so the test container keeps one cupsd.
- **cupsd sends no token back,** so mutual authentication isn't required. It also lets Kerberos through without TLS, so Latiprimere's own TLS rule matters.
- **Delegation does nothing with CUPS 2.4:** cupsd throws delegated tickets away, and won't share `AuthInfoRequired negotiate` queues. Question 4 is reopened, with leaving it out recommended.
- **A missing `libgssapi_krb5`** breaks the type for the life of the process, so KB-3 checks it when the print system is created.

**Not tried:** Windows and macOS clients, IIS, clock skew, expired tickets and client keytabs.

**Accepted,** every decision as recommended, with delegation left out (owner: "Accept all").

**KB-2, the realm, built** ([ADR 0086's "What building found (KB-2)"](decisions/0086-kerberos-authentication.md#what-building-found-kb-2-2026-12-24)), in `tools/virtual-printers` (owner: "Start KB-2"):
- **One image,** with the KDC beside the other daemons, the realm `LATIPRIMERE.TEST` made at build time, and the KDC published on `127.0.0.1:88`.
- **The `Kerberos` queue,** under a `<Location>` of its own with `AuthType Negotiate`, so `Secure` keeps Basic. The principal `latiprimere@LATIPRIMERE.TEST` uses `test-password`.
- **`krb5.client.conf`** for hosts, through `KRB5_CONFIG`, and the README's Kerberos section.

**Checked:** from a container reaching the host's published ports, a ticket from `kinit` or a password printed through `127.0.0.1:631` with the principal named. A held job was cancelled by its owner. Without a token, printing and cancelling got 401. The CUPS integration tests, 214 over .NET 10 and 11, pass against the new container.

**Found:** libcups's `lp` sends no Kerberos to the same machine, so it can't try the queue from inside the container.

**Not tried:** host-network mode, which runs only on Linux; and CI, until KB-3 sets `KRB5_CONFIG` there with the tests.

**Next:** KB-3, the handler, `KerberosOptions` and `CupsOptions.Kerberos`.

## 2026-12-24: the plan and this log brought up to date

**Updated** (owner: "Update both"): the current status above, and [plan.md](plan.md)'s milestones, which still had the designer's work, P2 and resolution and pages per sheet as to be reviewed, though they were merged as #84, #87 and #88. Items 14 and 15 are marked built, and ADR 0085 has its own section in the plan.

**Next:** the owner's review of `feature/code-deduplication-and-tidy`.

## 2026-12-23: shared source in Latiprimere.Common (ADR 0085)

**Accepted,** all three decisions as recommended (owner: "Accept the ADR"), after a survey of `src/` found ADR 0084's small helpers written again where they already existed: 11 hand-written enum checks, three sets of control-character rules, millimetres per inch declared 11 times, and `StatusPolling.HasChanged` copied into `WindowsStatusWatch`. The owner asked for them in a project of their own: "At least then it's clear what's meant for that project and what should be contained in it."

**[ADR 0085](decisions/0085-shared-source-in-latiprimere-common.md):** `src/Latiprimere.Common`, source compiled into the libraries that link it by area, never referenced and never shipped, built and tested once in `tests/Latiprimere.Common.Tests`.

**Built, CO-1 to CO-6,** on `feature/code-deduplication-and-tidy`:
- **CO-1, the spike:** C# 14 extension members pass StyleCop, the public-API analyzer and Native AOT on both frameworks, so the checks are extension members on the exception types, with no `Guard` class.
- **CO-2, the project:** `src/Directory.Build.targets` links the areas a library names in `LatiprimereCommon`. A missing area, a library that would see two copies (CS0436) and a reference to Common each fail the build, each tried on purpose.
- **CO-3, `Checks`:** undefined enums, non-finite numbers and control characters, used in place of every copy listed. Every exception keeps its type, parameter name and message.
- **CO-4, `Units` and `Status`:** one set of conversions and one status comparison. Millimetres become points as the raster encoder and the preview did, `mm / 25.4 * 72`, so `Length` and Ipp's layout can move in the last digit; the changelog says so, and the starter templates were made again (owner: "Regenerate them").
- **CO-5, in `Latiprimere.Ipp`:** ADR 0084's copies in the IPP and Windows printers, each written once.
- **CO-6, the files already shared:** the 47 links, 39 files, moved into six areas, `Connections`, `Images`, `Pdf`, `Barcodes`, `Text` and `PrinterIds`, with their messages. No `Compile Include="..\..."` is left outside Common's linking.
- **Three more checks** from the PDF writer, at the owner's request: `ThrowIfNotPositive`, `ThrowIfNotComponent` and `ThrowIfAnyNotFinite`.

**Found:** see the ADR's "What the spike found" and "What building found" sections. The worst was a review's: resource names made by turning `\` into `.` would have broken every message in a package packed on Linux, as release packages are. Both separators are turned now, and the packages were packed and checked in the .NET 11.0.101 SDK container.

**Removed,** with the owner's agreement ("Delete them"): Documents.Commands' unused `Resources/ImageMessages.cs` and the empty `Barcodes` folder.

**Next:** the owner's review, with OL-2 to OL-6.

## 2026-12-23: office and label settings, and job accounting, proposed (ADR 0084)

**Drafted** (owner: "Write the ADR"), after a review of what is left to build in the core: [ADR 0084](decisions/0084-office-and-label-settings-and-job-accounting.md), Proposed, for [plan.md](plan.md)'s items 14 and 15:
- **typed options** for a PIN released at the printer, an account and an accounting user, banner pages, what the pages hold, booklets, and a label printer's darkness, speed and media tracking, with the capabilities that say what a printer takes;
- **job counts** on `PrintJobStatus`: sides and sheets printed, and sides in colour and in black, kept for a job the printer no longer lists;
- **booklets laid out by Latiprimere** where the printer doesn't make them, with `SheetDocument`, as pages per sheet are;
- **six work packages,** OL-1 to OL-6, starting with a spike on SharpIppNext and `media-col`.

**Found:** SharpIppNext 5.0.3 models the office attributes and the job counts, but none of the label attributes. A vendor option can't reach `media-tracking`, a member of `media-col`. `PrintOptions` is a record, so a typed PIN needs its own `PrintMembers` to stay out of `ToString`.

Six questions for the owner: Windows, the PIN, booklets, label printers, `PagesCompleted` and the names.

**Accepted,** every decision as recommended (owner: "Accept and start").

**OL-1, the spike, done** ([ADR 0084's "What the spike found"](decisions/0084-office-and-label-settings-and-job-accounting.md#what-the-spike-found-2026-12-23)), with a throwaway program on SharpIppNext 5.0.3, the IANA registry, PWG 5100.7 and the source of PAPPL and LPrint:
- **`media-tracking` fits in `media-col`,** encoded as RFC 8010 says, so `MediaTracking` stays;
- **`print-speed` is in hundredths of a millimetre per second,** and printers list speeds and ranges, so `PrintSpeeds` becomes a list;
- **banner pages and booklets have two spellings each,** `job-both-sheets` and `job-both-sheet`, `booklet` and `signature`, sent as the printer lists them;
- **the PIN is checked** against `job-password-repertoire-configured`, so a job never waits for a PIN no one can type;
- **the colour split** is summed by whichever reading matches `job-impressions-completed`, as the text that would say isn't in PWG 5100.7-2019;
- **on Windows** the refusal goes after the queue's IPP route, which hands jobs back to the queue.

**Not tried:** anything on a printer. Docker wasn't running and WSL has no `ippeveprinter`, so OL-2 and OL-4 try the routes with the virtual printers.

**OL-2, the API and the office settings, built** ([ADR 0084's "What building found"](decisions/0084-office-and-label-settings-and-job-accounting.md#what-building-found-ol-2-2026-12-23)): `ReleasePin`, `AccountId`, `AccountingUserId`, `BannerPages` and `OptimizeFor`, with their capabilities and flags, on IPP, CUPS and Windows.
- **Found:**
  - SharpIppNext writes its typed PIN in the job group, where PWG 5100.11 has an operation attribute, so it goes raw.
  - The HP Envy 5640 capture spells `graphics` and `text-and-graphics` in the plural, so both spellings are taken.
  - The CUPS captures list banners as names.
  - The two IDs need a flag each.
- **Tests:** new tests for the abstractions, IPP, CUPS and Windows, written to fail first where the behaviour was new. Two existing tests expected `print-content-optimize` in the vendor listing and were changed.
- **Not tried:** a PIN and an account through a real Windows queue's IPP route, which needs the virtual printers' container and so Docker.

**OL-3, booklets, built** ([ADR 0084's "What building found (OL-3)"](decisions/0084-office-and-label-settings-and-job-accounting.md#what-building-found-ol-3-2026-12-23)): `PrintOptions.Booklet`, `PrinterCapabilities.SupportsBooklet` and `PrintOptionKinds.Booklet`.
- **Laid out** by the printer where it makes booklets, and otherwise by Latiprimere as raster, on every Windows queue's GDI path and in the preview, which matches the printout pixel for pixel.
- **Found:** CUPS queues don't list `imposition-template`, and Latiprimere doesn't render for CUPS, so a booklet to CUPS is refused unless the queue makes booklets.
- **Not tried:** a booklet on a printer.

**OL-4, the label settings, built** ([ADR 0084's "What building found (OL-4)"](decisions/0084-office-and-label-settings-and-job-accounting.md#what-building-found-ol-4-2026-12-23)): `PrintOptions.Darkness`, `PrintSpeed` and `MediaTracking`, with `PrinterCapabilities.DarknessLevels`, `PrintSpeeds` and `MediaTrackings`, and a flag each.
- **Sent** as `print-darkness`, `print-speed` in hundredths, and `media-tracking` inside `media-col`, encoded and read back with SharpIppNext's protocol.
- **Not tried:** a label printer, LPrint, or CUPS's PPD label drivers.

**OL-5, the job counts, built** ([ADR 0084's "What building found (OL-5)"](decisions/0084-office-and-label-settings-and-job-accounting.md#what-building-found-ol-5-2026-12-23)): `PrintJobStatus.ImpressionsCompleted`, `SheetsCompleted`, `ColorImpressionsCompleted` and `MonochromeImpressionsCompleted`.
- **Kept** for a job no longer listed, on IPP, CUPS and Windows, and **watched** by `StatusPolling` and the Windows watch.
- **Not tried:** which printers report them.

**OL-6, the samples, guides and harness, built** ([ADR 0084's "What building found (OL-6)"](decisions/0084-office-and-label-settings-and-job-accounting.md#what-building-found-ol-6-2026-12-23)): the CLI's options and `LATIPRIMERE_RELEASE_PIN`, the demo's Print, Capabilities and Jobs tabs, three Examples, the guides, and the `windows.output.booklet`, `cups.output.banner-and-account`, `samples.cli.office-and-label-settings` and `samples.examples.charged-and-booklet` scenarios.
- **Fixed:** IPP capabilities never asked for the office settings or booklets, so a real printer reported none.
- **Fixed:** `ipp.vendor-options.listed-and-sent`, broken by OL-2, now reads `ipp:print-rendering-intent`.
- **Not tried:** the CUPS scenarios and real printers, which need Docker.

**Next:** the owner's review of OL-2 to OL-6, then the CUPS and real-printer checks with the virtual printers' container.

## 2026-12-22: P2 built, panels that flow

**Built,** on `feature/p2-flow-stack-modes`, from [ADR 0078](decisions/0078-documents-page-model-and-pdf.md)'s amendment of 2026-12-20 (owner: "Start P2"):
- **Flow horizontally,** along lines that wrap, and **Flow vertically,** down columns, in the layout, the validator, the builders, the templates and their schema. An item is never split.
- **In the designer,** both in the Panel's **Mode**, with **Line spacing**, the items' placements converted, and drops that find their place along wrapped lines.
- **A card's blank space takes a drop,** as a panel's box now covers the space it's stretched to.
- **Docs:** a page of cards in the guide on making documents, with `MakingDocuments.ShelfCards` in the samples; cards from a list in the designer's guide; the template format; the API reference.

**Tests:** the library's 822, over both frameworks, 28 of them new; the designer's 388 on each of .NET 10 and 11, 13 of them new; the examples' 28, 4 of them new; the generator's 92, the API reference's 17, the app's 60 and the demo's 359, in Release; the Release build has no warnings. The designer was drawn to pictures with both flows, and the guide's steps for cards from a list were followed in the app's window with a simulated mouse, in light, then filled in dark. The app publishes with Native AOT for Windows x64 and passes its start-up check. Not tried by hand in the running app.

**Found:** see "What building found: P2, the flows" in ADR 0078 and "VD-7g's flows" in [ADR 0081](decisions/0081-visual-document-designer.md). A length typed with a decimal point was refused where the computer uses a comma: every number box now reads both (owner: "Accept both").

**Next:** the owner's review.

## 2026-12-22: VD-7g built, the Panel in the designer

**Built,** on `feature/designer-toolbox-drag-drop`, from [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-20 (owner: "Start VD-7g"):
- **One Panel** in the toolbox, the outline and the messages, in place of the column, the row, layers and placed items; "column" and "row" are said only of tables.
- **Its Mode,** first in its properties, converting its items in one step to undo, or refused with the reason.
- **Placement by mode,** with **Fill the panel**, and one size for a placed item.
- **Drawing order:** Bring to front, Bring forward, Send backward and Send to back, on the right-click menu and with Ctrl and the square brackets.
- **Placed items with decorations** dragged and sized as any other, and kept in place when moved up or down.

**Tests:** the designer's 375 on each of .NET 10 and 11, 13 of them new, with 3 fewer for the kinds of element that are gone: 12 in `PanelModeTests`, and the mode chosen from its list in a window, with the keys, in `PropertiesPanelTests`. The library's 794, the generator's 92, the API reference's 17, the app's 60, the examples' 24 and the demo's 359, in Release; the Release build has no warnings. The app's window was driven with a simulated mouse, a panel put on the page, filled and its mode changed, and drawn to pictures, in light and dark. The app publishes with Native AOT for Windows x64 and passes its start-up check. Not tried by hand in the running app.

**Found:** see the ADR's "What building found: VD-7g".

**Next:** the owner's review, then P2, the flow modes.

## 2026-12-22: VD-8 step 6 built, printing an object

**Built,** on `feature/designer-toolbox-drag-drop`, from [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-21 (owner: "Start step 6"):
- **The guide,** [Print an invoice from your own class](site/guides/print-an-invoice-from-your-own-class.md): the class and its totals, its model, sample data, the page made by eye, and one call that prints it.
- **Its code,** `PrintingInvoices` in `samples/Latiprimere.Examples`, with the commands `invoice-sample`, `invoice-pdf` and `print-invoice`.
- **What the first try by hand found in the way, fixed in the designer:** arrows that didn't open, values dropped where there was no text, stock text kept beside a value, page numbers, no button to open a model, and texts of several lines in the outline.

**Tried:** the invoice, from a blank page, in the app published with Native AOT for Windows x64, twice, the second time by the guide. The saved template was then filled by the guide's code to a PDF of one page, which matches the design. Not sent to a printer.

**Tests:** the designer's 365 on each of .NET 10 and 11; the examples' 24, over both, 4 of them new, in `PrintingInvoicesTests`: one PDF sent on the template's paper, and the PDF and sample data saved. The library's 794, the generator's 92, the API reference's 17, the app's 60 and the demo's 359, in Release; the Release build has no warnings. The published app passes its start-up check.

**Found:** see the ADR's "What building found: VD-8 step 6", with what's left for later.

**Next:** the owner's review, then VD-7g, the panel in the designer.

## 2026-12-22: VD-8 step 5 built, examples to start from

**Built,** on `feature/designer-toolbox-drag-drop`, from [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-21 (owner: "Start step 5"):
- **New…** in the app asks what to start from, with a picture of each: Blank, Invoice, Packing slip and Label.
- **The examples** in `samples/Latiprimere.Examples`: `Invoice`, which works out its totals, and `Shipment`, with their model contexts, beside `Order`; `StarterTemplates` makes the templates and writes them, with their descriptions, sample data and pictures, to `Templates`, which the app embeds.
- **`DocumentDesigner.ClearModel()`,** so an example's model goes when another document is opened.

**Tests:** the app's 60, 6 of them new, in `StarterTests`: each example opened filled, on one page, unchanged and with no path its model hasn't; an example's model gone and the user's own kept; New cancelled; and the window from the keyboard. The examples' 20, over .NET 10 and 11, 8 of them new, in `StarterTemplatesTests`: the files kept are what the code makes, and the invoice's totals. The designer's 352 on each of .NET 10 and 11, 1 of them new. The library's 794, the generator's 92, the API reference's 17 and the demo's 359, in Release; the Release build has no warnings, which also checks each example's placeholders against its model. The window and the examples were drawn to pictures, the window in light and dark. The app publishes with Native AOT for Windows x64 with no warnings, and passes its start-up check, which now opens and fills each example too.

**Found:** see the ADR's "What building found: VD-8 step 5".

**Next:** VD-8 step 6, printing an object, with a guide tried by hand.

## 2026-12-22: VD-8 step 4 built, tables an invoice is made of

**Built,** on `feature/designer-toolbox-drag-drop`, from [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-21, with VD-7h's of 2026-12-20 folded in (owner: "Start step 4"):
- **A new table's look:** a bold header, and lines around it and under the header, set in the table's properties with its column and row counts.
- **Columns and cells** in the outline, chosen and outlined on the pages, with their properties.
- **The table's commands from anywhere in it,** on the toolbar, the right-click menu and the keyboard, minding cells that span.
- **Drops in a cell,** in place of empty text or below what's there.
- **A table from a model's list,** its values ticked in a flyout.

**Tests:** the designer's 351 on each of .NET 10 and 11, 26 of them new: `TableEditsTests`, each command against spans and widths, a new table's look and elements put in cells; `TableFromListTests`; `TableCommandsTests`, the commands from a cell and from the table, Esc's way out and a list dropped; and `TableDesignerTests`, in a headless window, a column inserted from a cell's menu and by key, and a table made from a list. Older tests changed for the new outline, places, drops and commands, and one went with the text form of columns' widths, which nothing used any more. The library's 794, the generator's 92, the examples' 12, the API reference's 17, the app's 54 and the demo's 359, in Release; the Release build has no warnings. The designer was drawn to pictures, in light and dark. The app publishes with Native AOT for Windows x64 with no warnings, and passes its start-up check, which doesn't open a window.

**Found:** see the ADR's "What building found: VD-8 step 4".

**Next:** VD-8 step 5, examples to start from.

## 2026-12-22: VD-8 step 3 built, toolbars with icons

**Built,** on `feature/designer-toolbox-drag-drop`, from [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-21 (owner: "Start step 3"):
- **The designer's toolbar** in vector icons, in place of Unicode signs, with Cut, Copy and Paste, Design and Filled, and the table's commands while a table or one of its rows is chosen.
- **The app's toolbar,** under its menu: New, Open, Save, Save as, Export as PDF, now on Ctrl+E, and Print.
- **From the keyboard:** F6 to the toolbars and back, the arrow keys, Home and End across them, and one Tab stop each.

**Tests:** the designer's 326 on each of .NET 10 and 11, 4 of them new, in `DesignerToolbarTests`: every button named, with a tooltip; F6, the arrows and Esc; the focus kept when Undo can't be used any more; and Design, Filled and the table's commands. The app's 54, 2 of them new, in `MainWindowToolbarTests`, its first in a headless window: the menu's commands with their keys, and F6 round both toolbars. The library's 794, the generator's 92, the examples' 12, the API reference's 17 and the demo's 359, in Release; the Release build has no warnings. The window was drawn to pictures, in light, dark and at its narrowest. The app publishes with Native AOT for Windows x64 with no warnings, and passes its start-up check, which doesn't open a window.

**Found:** see the ADR's "What building found: VD-8 step 3".

**Next:** VD-8 step 4, tables an invoice is made of.

## 2026-12-22: VD-8 step 2 built, an editor for each kind of value

**Built,** on `feature/designer-toolbox-drag-drop`, from [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-21 (owner: "Start step 2"):
- **Editors by kind** in the properties panel, each made for its property's `PropertyInput`: numbers and lengths with up and down, their unit and limits; edges, one box or four; colours, with a picker and the colours used before; paths, listing the model's properties that fit; a placeholder's format, by example; and fonts in their own faces.
- **Checked as it's typed,** outlined with the reason, and put back with Esc; a size with no room refused; a held key or button one step to undo; and the panel's editors kept through a change, so the focus stays.
- **Sample dates and times** read as such when the pages are filled, so their formats show.
- **A new dependency,** `Avalonia.Controls.ColorPicker` 12.2.2, MIT, added to the app's and the demo's third-party notices.

**Tests:** the designer's 322 on each of .NET 10 and 11, 34 of them new: `PropertyInputTests`, what each kind takes and how it steps; `PropertyEditorsTests`, the editors; and `PropertiesPanelTests`, in a headless window, a number stepped by keys and by its button, a value refused and put back, a colour picked, and a path chosen. Four older tests changed: two expected the panel to be made afresh and the focus put back, and two found a box or a measure by its old shape. The library's 794, the generator's 92, the examples' 12, the API reference's 17, the app's 52 and the demo's 359, in Release; the Release build has no warnings. The panel was also drawn to pictures, in light and dark, which showed the sides' boxes too narrow for their numbers; they're slimmer now. The app publishes with Native AOT for Windows x64 with no warnings, and passes its start-up check, which doesn't open a window.

**Found:** see the ADR's "What building found: VD-8 step 2".

**Next:** VD-8 step 3, toolbars with icons.

## 2026-12-21: VD-8 step 1 built, widths in a row kept as they're seen

**Built,** on `feature/designer-toolbox-drag-drop`, from [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-21 (owner: "Start step 1"):
- **A test of the owner's report first,** which failed as reported: every shared item narrowed when an element came into the row.
- **`Panels.Arrive` and `Panels.Leave`,** which every insert, drop, paste, duplicate, copy, move and delete in a row goes through, so the other items keep their widths; a move across its own row keeps the item's width.
- **Slot width** in the properties panel: Share, Fit content or Fixed, with the share or width, and **On the page**, the item's width in millimetres from the canvas.

**Tests:** the designer's 576 on .NET 10 and 11, 6 of them new, in `RowWidthsTests`: the owner's report, a split beside shares dragged apart, a delete and a duplicate, an element with a size arriving, one beside no share, and the slot width with its width on the page. Three older tests changed: two now build their row directly, or expect a new item beside a fixed one to fit its content, and the placement test uses the slot width. The library's 794, the generator's 92, the examples' 12, the app's 52 and the demo's 359 in Release; the Release build has no warnings.

**Found:** see the ADR's "What building found: VD-8 step 1".

**Next:** VD-8 step 2, an editor for each kind of value.

## 2026-12-21: table lines, column alignment and PrintAsync built

**Built,** on `feature/designer-toolbox-drag-drop`, from [ADR 0078](decisions/0078-documents-page-model-and-pdf.md)'s amendment of 2026-12-21, accepted (owner: "Accept and start"):
- **`TableColumn`,** a width and an alignment, in place of a table's `ItemWidth`s; **`TableLines`,** around the table, between rows and columns and under the header; and **`HeaderBackground`**: through the layout, the validator, the builders, the template reader and writer, the schema and the guides. The designer keeps each column's alignment when its widths are typed or dragged, until VD-8 step 4 shows them.
- **`printer.PrintAsync(document)` and `printer.PrintAsync(template, model)`,** with overloads taking options and a cancellation token; the guides and samples print with them.
- **Breaking,** recorded in the changelog, and `packing-slip-v1.lpdt` rewritten with the new columns.

**Tests:** the library's 794 on .NET 10 and 11, new ones for a column aligned right with text keeping its own centring, every line drawn once, the line under the header alone, no line across a spanning cell, lines closed on each page of a table across two, the header background, lines and columns out of range, the template of every element with alignments, lines and a header background saved, reloaded and checked against the schema, and `PrintAsync` for a document, with options, and for a template; the designer's 564; the generator's 92; the API reference's 17; the examples' 12; the app's 52 and the demo's 359, in Release. The Release build has no warnings; the API reference is regenerated.

**Found:** see the ADR's "What building found: table lines, column alignment and printing".

**Next:** VD-8 step 1, widths in a row kept as they're seen.

## 2026-12-21: VD-8 proposed, a designer an invoice can be made in

**Proposed,** for the owner to accept, after the owner found making an invoice template "was not straightforward to use", and listed bold table headers, row widths changing as elements move, a toolbar with icons, the system's fonts, and number and colour editors:
- **[ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-21, VD-8:** widths in a row kept as they're seen; an editor for each kind of value; toolbars with icons; tables an invoice is made of, with VD-7h folded in; examples to start from, an invoice among them; and printing an object, with a guide tried by hand. Totals stay in the model. Typing on the pages, the system's fonts (stage 2b) and choosing several elements come later.
- **[ADR 0078](decisions/0078-documents-page-model-and-pdf.md)'s amendment of 2026-12-21:** `TableColumn` with an alignment, `TableLines`, `HeaderBackground`, and `PrintAsync` for a document and a template.

**Found:** the row widths change because an arriving element brings a share of 1, or another row's share, and a leaving one spreads its room over the rest; the system's fonts need stage 2b, which isn't built.

**Accepted** (owner: "Accept and start").

**Next:** ADR 0078's amendment, then VD-8's steps, each shown before the next.

## 2026-12-20: P1 built, one panel in the library

**Built,** on `feature/designer-toolbox-drag-drop`, from [ADR 0078](decisions/0078-documents-page-model-and-pdf.md)'s amendment of 2026-12-20, accepted (owner: "Accept and start"):
- **`PanelElement`, `PanelItem` and `PanelMode`,** stacked vertically, stacked horizontally and absolute, in place of the column, row, layers and absolute elements and their items, through the layout, the validator, the builders (`StackVertically`, `StackHorizontally`, `Absolute` with `Fill()`), the template reader, writer, checker, filler and source generator, the schema, the samples and the guides.
- **The designer moved onto panels as it stands,** its names and tiles unchanged until VD-7g.
- **Breaking,** recorded in the changelog: the package is a preview no one uses (owner).

**Tests:** the library's 383 on .NET 10 and 11, with new ones for drawing order, filling items, automatic widths when placed, placements refused, and repeated items stacked and placed; the generator's 92; the designer's 564; the app's 52 and the demo's 359, in Release; the API reference's 17. The Release build has no warnings.

**Found:** see the ADR's "What building found: P1". The sample file kept from format version 1 was rewritten once with panels.

**Then:** the old types' files deleted with the owner's go-ahead ("Delete them"), their 90 members listed as removed in `PublicAPI.Unshipped.txt`, and the API reference regenerated (21 pages changed); the library's 766 and the API reference's 17 tests pass after it.

**Next:** VD-8, proposed on 2026-12-21.

## 2026-12-20: the Panel proposed, and tables that hold columns and rows

**Proposed**, not yet accepted, after the owner found "column" and "row" confusing beside the table, and a table's columns hard to add:
- **[ADR 0078](decisions/0078-documents-page-model-and-pdf.md)'s amendment, one Panel, with modes:** `PanelElement` in the library in place of the column, row, layers and absolute elements, with five modes, stacked vertically and horizontally, absolute positioning, and flowing horizontally and vertically, items that fill it in place of layers, and drawing order for overlap; a breaking change, as the package is a preview no one uses yet (owner).
- **[ADR 0081](decisions/0081-visual-document-designer.md)'s amendment, the Panel and tables:** VD-7g, one Panel in the designer with its Mode converting its items, and VD-7h, a table's columns and cells chosen and given properties, with its commands from anywhere inside it.

**Found:** a new table was right; a click in a cell chose its text, so **Add a column** couldn't run, and the toolbox's Column, dropped on the text, put the two in a column, which the outline showed as the first cell's element.

**The order:** P1, the panel in the library; VD-7g; P2, the flows; VD-7h. Each shown before the next.

**Next:** the owner's acceptance of the two amendments.

## 2026-12-20: VD-7c built, cut, copy and paste

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: VD-7c ([ADR 0081](decisions/0081-visual-document-designer.md), D7 as amended, the clipboard "In-app"):
- **Cut, Copy and Paste,** Ctrl+X, Ctrl+C and Ctrl+V and on the element's menu, of elements with their decorations, kept in the designer only; the status line says what was cut or copied.
- **A paste goes where Insert would put a new element,** as a copy of its own, one step to undo.
- **Copies share nothing with the original** now, for Duplicate and copying by dragging with Ctrl too.

**Checked:** the solution builds in Release with no warnings. The designer's 282 tests pass on .NET 10 and 11, 6 of them new: what can run before anything's copied; two pastes after the chosen text, each its own; an element pasted with its decorations, sharing nothing; cut, paste and undo as single steps; a paste as the element was when copied; and, in a window, Ctrl+C and Ctrl+V on the canvas, but not from a text box, with the menu's three commands. The app's 52, in Release, and the demo's 359 pass.

**Not checked:** by hand.

**Next:** the owner's review of VD-7b to VD-7f and VD-7c, then committing them.

## 2026-12-20: VD-7f step 3 built, decorations under Layout, Appearance and Behaviour

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 3, the last, of VD-7f ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-20, decorations as properties):
- **The panel's headings:** Layout (width, height, least height, alignment, margin, padding), Appearance (border, its colour, background, text style for what's inside) and Behaviour (keep together, show once), each added in its place when given a value and taken away when cleared, with the panel shown afresh and focus kept.
- **Repeat, When and Unless** on the outermost decoration, or where they already are, with a note when they're in more than one place; a note for a run out of order.
- **Wrap in and Unwrap** taken away from the toolbar, the menu, the view model and the edits; **Size around it** is part of Layout.

**Checked:** the solution builds in Release with no warnings. The designer's 276 tests pass on .NET 10 and 11, 10 of them new: each heading's properties; padding, border and margin in their places; decorations cleared away; behaviour and background in order; a row's text style; conditions on the outermost and further in, with the note; the note for a run out of order; focus kept after padding; and, in a window, an image in a size in a border with one outline item and padding given in the panel. Tests that used Wrap and Unwrap decorate by hand, and two that did nothing else were taken away. The app's 52, in Release, and the demo's 359 pass.

**Not checked:** by hand, or with a screen reader.

**Next:** the owner's review of VD-7f; then VD-7c, the clipboard. `WrapKind.cs`, left unused, was deleted with the owner's agreement.

## 2026-12-20: VD-7f step 2 built, only elements chosen

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 2 of VD-7f ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-20, decorations as properties):
- **The outline shows only elements;** conditions on an element's decorations are in its summary.
- **A decoration is never chosen:** a click on one on the pages, an edit or a model problem chooses the element in it, and Esc goes past them.
- **Delete, Duplicate, Move up and down, inserting beside and outline drops** act on the element with its decorations; **Move to…** starts after them and names places by element.
- **Unwrap**, until step 3, takes away the decoration directly around the chosen element.

**Checked:** the solution builds in Release with no warnings. The designer's 267 tests pass on .NET 10 and 11, 8 of them new: the outline's one item and its summary; a decoration chosen; Esc past decorations; Wrap keeping the element chosen; delete, duplicate and move with the run; inserting beside it; an outline drop beside it; and Move to…'s start and words. Two tests changed: Unwrap after a move, and Esc after sizing. The app's 52, in Release, and the demo's 359 pass.

**Not checked:** by hand.

**Next:** the owner's review of step 2; then step 3, the panel's Layout, Appearance and Behaviour headings, with Wrap and Unwrap taken away.

## 2026-12-20: VD-7f step 1 built, decorations read and written as properties

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 1 of VD-7f ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-20, decorations as properties), with no change to the UI:
- **`Editing/Decorations`** reads an element's run of decorations into nine slots, in the order shown once, kept together, align, size, margin, border, background, padding, text style, and writes one back in its place, taking it away when it's left doing nothing.
- **Runs out of order** are kept as they are; each slot has the nearest decoration of its kind.
- **Repeat, When and Unless** stay on the outermost decoration; taking one away from around something with conditions of its own is refused.
- **The size and alignment edits** use it, so a new size goes outside a border or padding, in its slot.

**Checked:** the solution builds in Release with no warnings. The designer's 259 tests pass on .NET 10 and 11, 10 of them new: a run of every kind in order; padding as a margin or a padding; a run out of order; decorations added in their slots, changed and taken away; conditions kept outermost, and refused in two places; adding to a run out of order; a part's top that's a decoration; and a size made outside a border. One test now expects a new size outside a barcode's padding. The app's 52, in Release, and the demo's 359 pass.

**Not checked:** by hand.

**Next:** the owner's review of step 1; then step 2, only elements chosen.

## 2026-12-20: VD-7f accepted, decorations as properties

**Accepted** (owner: "Accept and start"): [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-20, decorations as properties of the elements they decorate. The owner asked why alignment and size elements can be chosen in the outline, when they should be properties of the elements.

**Found:** the outline shows the element tree as it is, as D7 decided, and ADR 0078 builds layout from decorations, each an element of its own. The designer has since hidden them everywhere but the outline, Wrap and Unwrap, and Esc. Wrap's kinds are all decorations, so taking it away leaves no structural wrapping behind. Repeat, When and Unless can be on any element, decorations too.

**The plan:** VD-7f, before VD-7c, in three steps: decorations read and written as properties, in one order, keeping runs in another; only elements chosen; and the panel's Layout, Appearance and Behaviour headings, with conditions on the outermost decoration, and Wrap and Unwrap gone. The tree, the template file and the library don't change.

**Next:** step 1.

## 2026-12-20: VD-7e step 4 built, choosing an image to embed

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 4 of VD-7e ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-20), which finishes it:
- **Choose image…** and **Remove image** in an image's properties, a new kind of property, a button. The picture is picked with the system's file picker through Avalonia's storage provider and embedded; choosing takes the placeholder away, removing puts the "Image" placeholder back.
- **A new element is chosen inside its decorations,** so a new image shows its own properties, with focus on **Choose image…**.
- **A PNG or JPEG dropped on the pages** from the file manager becomes a new image there, the drop line showing where while it's over them.

**Checked:** the solution builds in Release with no warnings. The designer's 249 tests pass on .NET 10 and 11, 7 of them new: the image's buttons; a picture chosen, embedded and saved in the template's file; the picker cancelled and a bad file; a picture removed; a new image made with a picture; and, in headless windows, Enter on the image tile putting focus on **Choose image…**, and a PNG dropped on the pages. The app's 52, in Release, and the demo's 359 pass.

**Not checked:** by hand, the system's file picker, or a drop from a real file manager.

**Next:** the owner's review of VD-7e; then VD-7c, the clipboard.

## 2026-12-20: VD-7e step 3 built, handles on every edge

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 3 of VD-7e ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-20):
- **Eight handles** on every chosen element that sizes, its four corners and four edges, and four corners on a fit-inside image.
- **A placed item** moves from its left and top handles, in the same edit, its far edges staying put.
- **An element that flows** keeps to its alignment: its left edge stays put aligned left or filling, its right aligned right, its middle centred, with the width changing twice as fast there.
- **A handle over something inside** the chosen element reaches only outwards, so clicks inside still choose it.

**Checked:** the solution builds in Release with no warnings. The designer's 242 tests pass on .NET 10 and 11, 5 of them new: what stays put for each side and anchor; a placed item sized from its left and top with snapping; what stays put for each kind of element; and, in headless windows, a placed item's left edge dragged and a right-aligned image's bottom left corner dragged out. The app's 52, in Release, and the demo's 359 pass.

**Not checked:** by hand.

**Next:** the owner's review of step 3; then step 4, choosing an image to embed.

## 2026-12-20: VD-7e step 2 built, alignment and Fill

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 2 of VD-7e ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-20):
- **Alignment** (Left, Centre, Right, Fill) and **Vertical alignment** (Top, Middle, Bottom) under "Placement" in the chosen element's properties, and an **Alignment** submenu on the right-click menu (`Editing/Alignments.cs`, `ElementAlignment`).
- The align element goes around the element and its decorations, one only, taken away when it aligns nothing; Fill takes the size's width away.
- The element stays chosen, the panel is shown afresh and focus goes back on the choice.

**Checked:** the solution builds in Release with no warnings. The designer's 237 tests pass on .NET 10 and 11, 8 of them new: aligning across and filling, reading with no align, aligning down and back, what can't be aligned, the panel's choice and the menu's commands, and, in a headless window, Right chosen in the panel's combo box with focus coming back. The app's 52, in Release, and the demo's 359 pass.

**Not checked:** by hand.

**Next:** the owner's review of step 2; then step 3, handles on every edge.

## 2026-12-20: VD-7e step 1 built, images in proportion

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 1 of VD-7e ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-20):
- **A fit-inside image with a picture** has only its corner handle (`CanvasHandles.Proportional`), which keeps its proportions, and its size, or its placed item, keeps only a width, so its box is the picture drawn.
- **Ctrl+Shift with Up and Down** size it by its height, its width following; Left and Right by its width.
- **Shift no longer frees a corner,** as no image whose proportions are kept may be stretched.

**Checked:** the solution builds in Release with no warnings. The designer's 229 tests pass on .NET 10 and 11, 3 of them new: which images are sized in proportion; an image with a width and a height, and a placed one, keeping only a width when sized; and, in a headless window, Ctrl+Shift with Down sizing an image in proportion. The corner test that stretched an image with Shift now checks a corner with no proportions. The app's 52, in Release as Latiprimere Designer held its Debug build, and the demo's 359 pass.

**Not checked:** by hand.

**Next:** the owner's review of step 1; then step 2, alignment and Fill.

## 2026-12-20: VD-7e accepted, handles on every edge, alignment and images

**Accepted** (owner: "Record and proceed"): [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-20, after the owner found the designer still clunky: handles only on the right and bottom, no alignment in a cell, images leaving white space when sized, and no way to choose an image. The owner decided a fit-inside image is sized only from its corners, in proportion.

**Found:** a fit-inside image is drawn as wide as its box unless the box's height runs out first; an image given a height, then widened by its right edge, keeps to its height and leaves white space on the right. Templates already embed their images, in `assets/` in the template's file; what's missing is choosing one.

**The plan:** four steps on `feature/designer-toolbox-drag-drop`: images in proportion first, as that's what's wrong now; then alignment and Fill; eight handles; and choosing an image, with files dropped on the pages.

## 2026-12-19: edges and handles stop where there's no more room

**Fixed**, not committed, on `feature/designer-toolbox-drag-drop`, after the owner found a row's edge dragged past a 40 mm image showed an error on the pages instead of stopping:
- **Least widths** (`WidthLimits`), from what's fixed in the document, stop a row's and a table's edges, and the line drawn while dragging, before either side is too narrow for what's in it.
- **Size handles and Ctrl+Shift with the arrow keys** stop at the space the element is in, and at what's in its size needs; the keys say so on the status line.
- **An edit on the pages that wouldn't lay out is refused** (`EditOnPages`), with the reason on the status line, unless the pages didn't lay out before it either.

**Checked:** the solution builds in Release with no warnings. The designer's 226 tests pass on .NET 10 and 11, 6 of them new: least widths; the owner's steps, as an edit and dragged in a headless window; the edge's line and a handle stopping; the keyboard stopping and saying so; and an edit on the pages refused, or made when the pages already didn't lay out. Step 3's test of an edge kept to a millimetre now expects it half a point inside. The app's 52, run in Release as Latiprimere Designer was open and held its Debug build, and the demo's 359 pass.

**Not checked:** by hand.

**Next:** the owner trying it again; then committing VD-7b and VD-7d.

## 2026-12-19: VD-7d step 4 built, sizes shown, typed and stepped

**Built**, not committed, on `feature/designer-toolbox-drag-drop`, finishing VD-7d ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-19):
- **While a handle is dragged,** the size it gives, and what it changes, show beside the pointer and on the status line (`CanvasViewModel.DescribeSize`).
- **Ctrl+Shift with the arrow keys** size the chosen element by a millimetre, or a tenth with Alt, and say the size on the status line. Sizes not snapped are now kept to a tenth of a millimetre.
- **The panel** shows the size around the chosen element, in a "Size around it" group, and its width in a row through decorations.
- **Esc chooses what holds the chosen element,** as the menu's **Choose what holds it** does, which now shows the key.

**Checked:** the solution builds in Release with no warnings. The designer's 220 tests pass on .NET 10 and 11, 2 of them new and one extended: the panel's size around and row width; and, in a headless window, Ctrl+Shift with the arrow keys stepping a text's size three times and a tenth before the pages were drawn again, then Esc choosing the new size; and the size said on the status line while a handle is dragged. The app's 52 and the demo's 359 pass.

**Found and fixed:** steps from the keyboard after the first were lost, as making the size element moved the chosen element a level down and the size kept was under its old path. The rest is in ADR 0081's "What building found: step 4, 2026-12-19".

**Not checked:** by hand, and with a screen reader.

**Next:** the owner's review of VD-7b and VD-7d, then committing them; then VD-7c, the clipboard.

## 2026-12-19: VD-7d step 3 built, a row's widths and height

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 3 of VD-7d ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-19):
- **The edges between a row's items** are drawn and dragged as a table's column edges are (`RowItems`, `EditCommands.MoveItemEdge`). Each item keeps its kind of width: two shares split what they had, a fixed width changes in millimetres and an automatic one becomes fixed.
- **A row's bottom edge** sets `MinHeight` on the size element around it, or a new one, so what's in it is never cut off. A double-click on a bottom handle takes a least height away too.

**Checked:** the solution builds in Release with no warnings. The designer's 218 tests pass on .NET 10 and 11, 4 of them new: the edges moved for each kind of width and kept to a millimetre; the items found on a page; a row's least height set and taken away; and, in a headless window, a row's edge dragged. The app's 52 and the demo's 359 pass.

**Found:** a row is hard to choose on the pages, as a click chooses what's innermost; a click between its items, or the outline, does it. The rest is in ADR 0081's "What building found: step 3, 2026-12-19".

**Not checked:** by hand.

**Next:** the owner's review of step 3; then step 4, sizes shown while dragging, typed in the panel and changed from the keyboard.

## 2026-12-19: VD-7d step 2 built, size handles on any element

**Built**, not committed, on `feature/designer-toolbox-drag-drop`, as the owner asked: step 2 of VD-7d ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-19):
- **Handles on any chosen element** but a part's top and a page break. They size the size element around it (`EditCommands.SizedBy`, `SizeAround`), or wrap it in a new one, by as much as the element's own box is dragged.
- **An image's corner** keeps its picture's proportions; Shift stretches it.
- **A double-click on a handle** takes that size away (`EditCommands.Unsize`), and a size element left with nothing goes.

**Checked:** the solution builds in Release with no warnings. The designer's 214 tests pass on .NET 10 and 11, 6 of them new: making, changing and taking away sizes, through decorations too; which elements have handles; the designer's sizing; an image's corner keeping its proportions; and, in a headless window, text inside padding inside a size sized by its right edge and then double-clicked. Two earlier tests now expect a table and a text to have size handles too. The app's 52 and the demo's 359 pass.

**Found and fixed:** with handles on every element, a press in the middle of a single line of text started sizing it, as its bottom handle reached that far; a handle now reaches only a quarter of the way into a small box. The rest is in ADR 0081's "What building found: step 2, 2026-12-19".

**Not checked:** by hand.

**Next:** the owner's review of step 2; then step 3, a row's item widths and least height.

## 2026-12-19: VD-7d step 1 built, an element moves with its decorations

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 1 of VD-7d ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-19), fixing what VD-7b's drag brought:
- **`EditCommands.Move` and `CopyTo`** take the element with its unbroken run of decorations (`EditCommands.Wrapped`), and leave the element itself chosen inside them. A row item keeps its width moved to another row; a fixed width moved out of a row is kept in a size element.
- **What can be dragged, the drop places on the pages and in the outline, and the keyboard's places** are worked out from the wrapped element. An element whose decorations reach a part's top, or a placed item, can't be dragged.

**Checked:** the solution builds in Release with no warnings. The designer's 208 tests pass on .NET 10 and 11, 5 of them new: an image moved with its size, by the edit, from the keyboard and dragged on the pages in a headless window; a row item's width kept across rows; and what can't be dragged. One earlier test, which expected a barcode to come out of its padding when moved, now expects it to go with its padding, and with the row's 40 mm in a size element. The app's 52 and the demo's 359 pass.

**Found and fixed:** the keyboard's Move to… chose the size element after the move, not the image; it now keeps the element chosen. The rest is in ADR 0081's "What building found: step 1, 2026-12-19".

**Not checked:** by hand.

**Next:** the owner's review of step 1; then step 2, size handles on any chosen element, which is new work and may go on its own branch.

## 2026-12-19: VD-7d accepted, sizing elements on the canvas

**Accepted** (owner: "Accept and start"): [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-19, after the owner tried VD-7b and found sizes changing as elements were moved, with no way to put them right on the pages.

**Found:** VD-7b's drag moves only the element chosen, the innermost, so an image, box or ellipse leaves its size element behind, which is then deleted, and the image fills its column. Any decoration around a dragged element is lost the same way, in the outline and from the keyboard too. A row gives an item moved into it an equal share, and one moved out loses its width. Size handles show only on a chosen size element, which a click on the pages never chooses.

**The plan:** VD-7d before VD-7c, in four steps: the move fixed first, so an element goes with its decorations and keeps its row width; size handles on any chosen element, wrapping it in a size element when it has none; a row's item widths and least height; and sizes shown, typed in the panel and changed from the keyboard.

**Next:** the owner's acceptance; then step 1, the fix, which also belongs on `feature/designer-toolbox-drag-drop`, as VD-7b's drag brought the fault.

## 2026-12-19: VD-7b step 3 built, placing from the toolbox

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 3 of VD-7b ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-18):
- **Tiles dragged** onto the pages, with the drop line, or onto the outline, before, into or after an item. On placed items a new element goes where it's dropped, snapped unless Alt is held, and on layers on top (`DropFinder.FindNew`, `EditCommands.InsertInto` and `InsertPlaced`).
- **Two clicks:** a click picks a tile up, outlined, and a click on the pages puts its element there; Esc or a right-click puts it down.
- **The keyboard:** Ctrl+Enter on a tile, or **Move to…** (Ctrl+M, also in the right-click menu) on the chosen element, steps through every place with the arrow keys, Home and End, drawn and scrolled to; Enter puts it there, Esc or Tab stops (`DropPlaces`).
- **The status line** under the pages, a polite live region, says where an element would go or why it can't: a moved element already there, a part's only element, or why the edit would be refused.
- **Focus** goes to a new element's main property however it was placed.

**Checked:** the solution builds in Release with no warnings. The designer's 199 tests pass on .NET 10 and 11, 23 of them new: 5 for new drops, 4 for the places, 10 for the view model's placing and 4 in a headless window (Ctrl+Enter and the arrows; a tile clicked then the pages clicked; a tile dragged onto the pages; Esc and the live region). The app's 52 and the demo's 359 pass. The API reference is unchanged by this step.

**Found and fixed:** asking where to draw a place in an element that holds no list gave a line; it now gives none. The rest is in ADR 0081's "What building found: step 3".

**Not checked:** any of it by hand, with a screen reader, or in dark and high-contrast themes.

**Next:** the owner's review of VD-7b, then the PR, after the resolution branch.

**Then, the same day: a blank page refused every drop.** The owner found that a tile dragged onto a new document's page only showed the no-drop pointer. The content's column was laid out zero high on an empty document, and only as tall as its elements otherwise, so the page's blank space belonged to no element. At the owner's suggestion, an invisible element for the document, the canvas now gives the content's box all the space the content has on each page (`CanvasLayout.FillContent`); the pages print as before. 4 new tests: an empty document's content filling the page and taking a drop; a drop below the last element, new and moved; the content stopping at a header and a footer; and, in a headless window, a tile dragged and a tile clicked onto an empty document's page, which fails without the change. A step-1 test that pointed exactly at the line between the header and the content now points just inside the content. The designer's 203 tests pass on .NET 10 and 11, the app's 52 and the demo's 359, and the solution builds in Release with no warnings.

## 2026-12-18: VD-7b step 2 built, the toolbox

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 2 of VD-7b ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-18):
- **The toolbox,** a strip docked to the left of the pages: a tile for each of the 13 kinds of element, with a vector icon and its name, in four groups (content, shapes, layout and flow). A box above it filters the tiles by name, by what they are or by group. A button shows icons only, at 52 pixels wide.
- **Icons** as path data, `ToolboxIcons`, drawn as `PathIcon`s in the theme's text colour.
- **Keys and screen readers:** one Tab stop, with the arrow keys, Home, End and letters; Enter or a double-click inserts. Each tile has a screen-reader name, help saying what it is and what the keys do, and a tooltip that also opens when the keyboard reaches it. After an insert, the focus is on the new element's first property that can be typed in.
- **The toolbar:** the Insert menu is gone, and Header and Footer are in their own menu, **Header and footer**. The two strings only the Insert menu used are removed.
- **`DocumentDesigner.IsToolboxCompact`,** public, in `PublicAPI.Unshipped.txt` and the API reference. Latiprimere Designer remembers it in `settings.txt` in its application data folder (`AppSettings`), except during the start-up check.
- **The guide, the app's README and the changelog.**

**Checked:** the solution builds in Release with no warnings. The designer's 176 tests pass on .NET 10 and 11, 14 of them new: 10 for the toolbox's view model and 4 in a headless window (names and help on every tile; the keys, Enter and the focus on a barcode's data; a double-click; icons only). The app's 52 tests pass, 7 of them new for its settings, and so do the demo's 359. The API reference was regenerated, and only `DocumentDesigner`'s page changed.

**Not checked:** the toolbox by hand, with a screen reader, and in dark and high-contrast themes.

**Found:** ADR 0081's "What building found: step 2": a double-click inserts until step 3 gives the single click its meaning, and icons only needs a public property for the host to remember it.

**Next:** the owner's review of step 2, then step 3: placing from the toolbox by dragging, by two clicks and by keyboard, with the status line.

## 2026-12-18: VD-7b step 1 built, flowing elements dragged on the canvas

**Built**, not committed, on `feature/designer-toolbox-drag-drop`: step 1 of VD-7b ([ADR 0081](decisions/0081-visual-document-designer.md), amendment of 2026-12-18):
- **`DropFinder`,** with no UI: from a point on a page, the column or row and the index a drop goes to, and the line to draw. It goes along a column or a row, and outwards near an element's edge. It never goes into placed items, layers, a table or the element dragged, and a move to the element's own place is no drop.
- **The canvas:** a press on the chosen element, when it flows, starts a drag. The drag draws the line, with marks across its ends, and outlines the column or row. It shows the no-drop pointer where it can't go, scrolls near the space's edge, and stops with Esc. A click with no drag still chooses what's innermost.
- **Copying:** `EditCommands.CopyTo`, by Ctrl, or Cmd on macOS, on the pages and in the outline.
- **`CanvasHandles.Reorder`** on every element but a part's top one and a placed item; `ICanvasEditor.Reorder`.
- **The guide and the changelog,** under a new `## Unreleased`.

**Checked:** the solution builds in Release with no warnings. The designer's 162 tests pass on .NET 10 and 11, 15 of them new: 8 for the drop finder, 1 for the copy command, 2 for the canvas's view model, and 4 in a headless window for a move, a copy, Esc and a click on a chosen row. The app's 45 tests and the demo's 359 pass.

**Not checked:** dragging by hand in the running app, and auto-scrolling, which the headless tests don't reach.

**Found:** ADR 0081's "What building found: step 1" lists where the build differs from the amendment. A table's cell, and a header or footer that is text alone, take no drop into them, and the message for a refused drop waits for step 3. The resolution branch's changelog entries were under `11.0.15-preview`, though that release came before them; moved to `## Unreleased` (owner).

**Next:** the owner's review of step 1, then step 2, the toolbox.

## 2026-12-18: VD-7b planned, the toolbox and placing by drag

**Planned** (owner: "Pick the next item … VD-7b"; then "a decent toolbox with graphical options, fully accessible and with drag-drop placement onto the canvas"). Recorded as [ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-18, proposed:
- **VD-7b and the palette as one part,** as both need where a drop on the canvas lands in the tree; the clipboard becomes VD-7c.
- **Three steps,** each shown before the next: a drop finder, and flowing elements dragged on the canvas; a toolbox of tiles with vector icons, in four groups, replacing the toolbar's Insert menu; and tiles dragged, clicked then clicked, or placed by keyboard onto the canvas or the outline.
- **Accessible:** the toolbox one tab stop with arrow keys and letters, placing and moving by keyboard through every valid place, announced through a live region after a spike on Avalonia 12, and a drop line that isn't colour alone.
- **Added,** as suggested: new elements placed where dropped in absolute and layers elements, Ctrl to copy while dragging, refused drops that say why, and focus on a new element's main property. Ready-made blocks left for later.

**Found** while choosing: plan.md still had VD-1 to VD-4 and VD-7a unticked, though merged and released in `11.0.15-preview`; ticked now, and this log's status brought up to date. No code was in the designer for the palette, dragging flowing elements on the canvas or the clipboard.

Amendment accepted (owner: "Accept and start").

**Next:** step 1 on `feature/designer-toolbox-drag-drop`: the drop finder, and flowing elements dragged on the canvas.

## 2026-12-17: Resolution and pages per sheet built

**Built**, not committed, on `feature/resolution-pages-per-sheet`: item 6 of the tier 2 gaps, as [ADR 0083](decisions/0083-resolution-and-pages-per-sheet.md) decides, accepted the same day:
- **API:** `PrintOptions.Resolution` (`PrintResolution`, in dots per inch) and `PagesPerSheet` (1 to 100); `PrinterCapabilities.Resolutions`, `DefaultResolution`, `PagesPerSheet` and `MaxPagesPerSheet`; `PrintOptionKinds.Resolution` and `PagesPerSheet`; `WindowsOptions.QualityWithResolution`.
- **The layout,** one for raster, the GDI path and the preview: `SheetLayout` chooses the grid, and `SheetDocument` is a document of sheets.
- **IPP and CUPS:** `printer-resolution` and `number-up`, sent or placed here as the ADR says; the capabilities read; the vendor keys refused with the typed options and no longer listed.
- **Windows:** `dmPrintQuality` and `dmYResolution`, `DC_ENUMRESOLUTIONS`, quality and resolution together, the render cap on the raster route, sheets placed in the GDI path, `psk:DocumentNUp` refused with the typed option, and the IPP route's fallback.
- **The preview, the CLI** (`--resolution`, `--pages-per-sheet`, and both in `caps`), **the examples** (`handout`), **the demo's Print and Capabilities tabs, the guides and the changelog.** The vendor options guide's two-per-sheet example now optimises for text.
- **ADR 0083's "What building found"** records where the code differs from the decision: the whole paper divided, pages shrunk to fit rather than scaled, text sheets in the laid-out page's orientation, and the driver's feature name.

**Checked:** the solution builds with no warnings; 7,451 tests on both target frameworks, none failing, 366 skipped. The preview matches the PWG raster printout pixel for pixel at two, three and four per sheet. The harness passes `windows.output.pages-per-sheet` (three pages at four per sheet to Microsoft Print to PDF come out as one portrait page with text) and the CLI scenarios.

**Not checked:** paper. The sign-off gains four and six per sheet, and a resolution other than the default, over IPP and through the HP's Windows queue.

**Next:** the owner's review, then the commit.

## 2026-12-12: VD-6 of the visual designer written

**Written**, not committed, on `feature/visual-designer`, after VD-5. This finishes the visual designer's work packages ([ADR 0081](decisions/0081-visual-document-designer.md)):
- **A guide, [Designing documents](site/guides/designing-documents.md):** Latiprimere Designer and its menu; the outline, pages, toolbar and keys; placing a model's properties, Design and Filled, and where the model comes from; `LatiprimereWriteDocumentModels`; and the control in your own Avalonia app, with each public member. It ends with what the designer doesn't do yet.
- **The `.lpdm` format:** a "Model descriptions" section in [The template file format](site/guides/template-file-format.md), with an example, each field, the schema `docs/schemas/document-model-1.json`, and the reader's limits.
- **The app's README,** [apps/Latiprimere.Designer/README.md](../apps/Latiprimere.Designer/README.md), after the demo's: running it, the CI builds and starting them on each platform, publishing one, models and sample data, printing, and Avalonia's telemetry.
- **The API reference** has the designer's package, `DocumentDesigner`'s page, and the pages for VD-4's additions: `DocumentModelDescription`, and `DocumentModelProperty.ValueType` and `Summary`. `DocumentDesigner`'s summary now names the pages, the model panel and `ToDocument`.
- **Links:** the site's index, the installation page's table of packages, the Document templates guide, the root README and the demo's README.
- **The changelog** names the guide.
- **The schema's model limit** raised from 256 to 4,096, the reader's, so a description the reader takes also passes the schema.

**Checked:** the solution builds in Release with no warnings, and every test suite passes, the API reference's included. The generator rewrote the reference's pages with LF line endings: 84 of them differ from the working copy only in line endings, which git normalises.

**Not checked:** the site built with the new guide. The site's build is outside this repository.

**Next:** the owner's review of VD-1 to VD-6.

## 2026-12-12: VD-5 of the visual designer built

**Built**, not committed, on `feature/visual-designer`, after VD-4 ([ADR 0081](decisions/0081-visual-document-designer.md), D1, D11 and D13):
- **The control:** `DocumentDesigner.ToDocument(filled)` gives the document as the pages show it, filled or with its placeholders, and `IsFilled` gets or sets which is shown. Both are in the designer's public API.
- **The app's File menu:**
  - *Export as PDF…* writes the document as it is shown, with `Document.WritePdf`.
  - *Print…* (Ctrl+P) opens a print dialog with the printer, its paper, the copies (1 to 999) and the pages, such as `1-3, 5`. The dialog lists every printer Latiprimere's catalog finds, the default first. The catalog covers Windows, CUPS and IPP, and is set up the first time the user prints. The paper offered is the printer's own, or the common sizes when it gives none, and the size the document was designed on is chosen where the printer has it. A printer that refuses the job, or pages or copies that can't be printed, are reported in the dialog.
- **The demo's Designer page,** third after Printers and Jobs:
  - It opens the packing slip as a template with its sample data, or the invoice or shipping label as templates without placeholders, or a template file.
  - *Print…* saves the design as `designed.lpdt` in the demo's data folder, and opens the Printers page. The next printer opened goes to its Print tab, which takes the file to preview and print, once.
  - The demo's start-up check opens the page, as it does every page.
- **Publishing the app:**
  - `tools/designer-publishing/publish-designer.sh` publishes the app with Native AOT, fails on trimming or AOT warnings, checks every native library is named in its third-party notices, and packs a zip, a tar.gz or a signed "Latiprimere Designer.app".
  - With `--startup-check`, it then starts what it packed. The app's check opens a template with placeholders and a repeated table, shows it filled, writes it as PDF filled and designed, draws a page with PDFium, sets up the printer catalog, and exits with 0, or with 1 and why.
  - `.github/workflows/designer.yml` runs it for win-x64, win-arm64, linux-x64, linux-arm64, osx-arm64 and osx-x64, as `demo.yml` does the demo, and keeps the downloads for 7 days.
  - The app carries a readme, Latiprimere's licence and its own third-party notices, `apps/Latiprimere.Designer/Publishing`.
- **Tests:**
  - App: 45, 36 of them new. They cover reading the pages, the print dialog with a fake printing (the first printer, the paper matched, the job's options, refusals and a printer that fails), export and print from the window, filled or not, with data that doesn't fill, printing set up once, and the start-up check's switch and template.
  - Designer: 270, 2 new on .NET 10 and 11, for `ToDocument` filled and designed in a headless window.
  - Demo: 357, 7 new, for the page's samples, a bad template file, saving and offering, the Print tab taking the template, and the window opening the Printers page. Four tests updated for the new page.

**Checked here:**
- The solution builds in Release with no warnings, and every test suite passes.
- The app published for win-x64 with Native AOT had no trimming or AOT warnings, and its packed build passed the start-up check.
- The demo, now with the designer, published for win-x64 the same way, and its packed build opened every page, the Designer page included.

**Not checked:**
- The other five targets: they run in CI, as `designer.yml` has never run yet.
- The print dialog on a real printer, and the Designer page's hand-off in the running demo. The view models behind both are tested.

**Next:** the owner's review of VD-1 to VD-5; then VD-6.

## 2026-12-12: VD-4 of the visual designer built

**Built**, not committed, on `feature/visual-designer`, after VD-3 ([ADR 0081](decisions/0081-visual-document-designer.md), D9, D10 and D11):
- **The generator's model description:** with `<LatiprimereWriteDocumentModels>true</LatiprimereWriteDocumentModels>`, each `DocumentModelContext` is described in `<context>.lpdm`, written to the output folder or `LatiprimereDocumentModelsPath`: its models, and each type's properties with their kind, type and, for a value, its sort (text, number, date, time or boolean). A generator can't write files, so the JSON goes in a comment of a generated file, and the build targets turn on `EmitCompilerGeneratedFiles` and copy it out. Its schema is `docs/schemas/document-model-1.json`. Tried on `samples/Latiprimere.Examples`.
- **`DocumentTemplate.WithModelName(string?)`,** so a template designed without its model's type names the model, and `Load` checks it.
- **The model panel,** under the outline: where the model came from, a tree of its properties with their kinds and sorts, a choice of models when a description has several, a format (common .NET formats offered, any typed), and the template's paths not in the model, each choosing where it's used when clicked. The model comes from a description (`OpenModelDescription`), an application's own `DocumentModelType` (`UseModel`), sample data (`OpenSampleData`), or else the template's own placeholders and repeats, kept in step as it changes. A description or a type names the document's model, as an edit that can be undone.
- **Using a property:** dragged onto the outline or the pages, or with Use on what's chosen. A value goes into text as a placeholder, in the last run's style, or into a barcode's data; an image into an image; a collection repeats a column or a table's row (dropped in a cell, the cell's row). Paths are relative inside the matching repeat, `$root.` for the root's properties there; an item's property outside its repeat is refused, saying where to use it.
- **Design and filled views:** designed, a placeholder is shown as itself in blue, and in red and underlined when the model hasn't its path (ADR 0079's checks); repeated and conditional elements carry a badge, ↻ and ?. Filled, the pages are the template built from the sample data, or from values made up from the model (names, numbers, dates and times, a stand-in picture, three items for each collection), and a click still chooses the element it came from. Handles are off while filled.
- **The app:** File, Open model description… and Open sample data….
- **API review:** [api-review-designer-models.md](api-review-designer-models.md), decided by the owner the same day, as recorded in [ADR 0082](decisions/0082-api-review-designer-models.md). All six were accepted, and decision 6's additions were made now rather than after 1.0:
  - `DocumentModelProperty.ValueType`, which the generator sets with `typeof` for every value the context can name, and which the designer takes a value's sort from;
  - `DocumentModelProperty.Summary`, which the generator writes into the description from each property's documentation summary, and which the designer shows as a tooltip;
  - `DocumentModelDescription`, the `.lpdm` reader, now public in `Latiprimere.Documents`, with the designer's reader a wrapper over it.
- **Tests:** 268 for the designer (46 new, on .NET 10 and 11: guessing the model from a template and from data, made-up values, each use and refusal, the paths not in a model, the filled view's mapping, the colours and marks, and the view model's panel, undo, commands, value types and summaries); in the Documents tests, the description's reader, refusing 17 kinds of bad file and an endless stream, `ValueType` from the generated context, and `WithModelName`; the generator's description checked against the schema, with summaries and `typeof` value types; and the app's two commands. The solution builds in Release with no warnings; the Documents (686), generator (92), designer (268), Commands (252), Preview (156) and app (9) tests pass.

**Deviations from the ADR:** a placeholder is shown in colour rather than as a chip, as `TextStyle` has no background.

**Not checked by hand:** the model panel's drags onto the outline and the pages, the filled view's switch, and the menu's dialogs. The commands behind them are tested.

**Next:** the owner's review of VD-1 to VD-4; then VD-5.

## 2026-12-12: VD-3 of the visual designer built

**Built**, not committed, on `feature/visual-designer`, after VD-2 ([ADR 0081](decisions/0081-visual-document-designer.md), D5, D7 and D12):
- **Edits as commands** on the immutable tree, each giving the new document and what's chosen after it: insert, add a header or footer, delete, duplicate, move (to any list, and up or down), wrap in a decoration and unwrap, add and delete a table's rows, add and remove its last column (a cell spanning it spans one less), place and size a placed item, size a size element, and move the edge between two table columns (relative widths stay relative; fixed and automatic ones become fixed). Each edit is checked as before; one that can't be made, or couldn't print, is refused with a reason above the panels.
- **Undo and redo** of up to 200 steps, with what was chosen in each; the document is unmodified again when undone back to where it was saved.
- **The toolbar:** undo and redo; Insert, of the 13 kinds of element and a header or footer, after what's chosen or into it when it holds a list (a column, layers, a row, placed items), or with what's chosen in a new column when it's in no list; Wrap in, of the eight decorations; unwrap, move up and down, duplicate, delete; and a table's rows and columns. Keys: Ctrl+Z, Ctrl+Y and Ctrl+Shift+Z, Delete, Ctrl+D, Alt+Up and Alt+Down; a text box keeps its own.
- **The outline's drag and drop:** an element dragged onto another goes before it, after it, or into it when it holds a list; a line or a highlight shows where, and only where it can go.
- **The canvas's drags:** a placed item moves, and sizes from its corner and edges; a size element sizes from its edges; the edge between two table columns moves. Moves and sizes snap to 1 mm and to the other items' edges within 1.5 mm, unless Alt is held; an outline shows where it will go, and the document changes once, when it's let go. The arrow keys move a placed item 0.5 mm, or 0.1 mm with Shift.
- **In `Latiprimere.Documents`:** a size element with a width is recorded with that width on the designer's pages, not the space it's given; printing is unchanged.
- **Tests:** 222 for the package (110 new: every command and its selection, every kind and decoration printing, undo's limit, snapping, the table's columns from the page, the view model's commands, drops, drags and nudges), on .NET 10 and 11. The solution builds in Release with no warnings; the Documents (640), Commands (252), Preview (156) and app (7) tests pass. The app starts with the toolbar, its commands disabled where they can't run.

**Not checked by hand:** the toolbar's menus, the drags on the canvas and in the outline, and the keys, as the window came to the front and the check works only in the background. The commands behind them are tested; the gestures themselves, such as where a drop lands between two rows of the outline, need a try.

**Next:** the owner's review of VD-1 to VD-3; then VD-4.

## 2026-12-12: VD-2 of the visual designer built

**Built**, not committed, on `feature/visual-designer`, after VD-1 ([ADR 0081](decisions/0081-visual-document-designer.md), D6):
- **The canvas** shows the pages as they print, one after another: laid out by `Latiprimere.Documents`'s own layout and drawn with PDFium. Zoom from 25% to 800%, in steps or with Ctrl and the mouse wheel, or fitted to the width (the default) or to the page; the pages are drawn at the screen's resolution, within 48 million pixels for all of them.
- **Choosing by a click:** the innermost element under the pointer is chosen, in the outline and the properties panel too; the chosen element is outlined on every page it's on, and the one under the pointer faintly. A table row chosen in the outline outlines its table.
- **A template without a model:** a placeholder is shown as itself, such as `{{Customer.Name}}`; an image from the model as a stand-in picture; a barcode from the model with its default, the placeholder, or a sample its kind can encode; repetitions and conditions dropped, so each element shows once.
- **Drawn again** about 100 ms after a change, off the UI thread, a drawing in progress giving way to the next; a design that can't be laid out says why above the pages.
- **The internals it needs:** `Latiprimere.Documents`'s layout records where each element landed, as an internal `ElementMark` among a page's draw commands, only when the designer asks (`DocumentPaginator.Paginate(document, marksElements: true)`); printing records none and writes the same PDF as before. The designer package now references `Latiprimere.Rendering.Pdfium`.
- **Tests:** 112 for the package (34 new: the design view, the layout's boxes, drawing, zoom, hit testing, choosing from the canvas), on .NET 10 and 11. The solution builds in Release with no warnings; the Documents (640), Preview (156) and app (7) tests pass. The app was started on the packing slip: the pages draw, with the placeholders and the stand-in picture.

**Differs from the ADR:** D6 says the pages are drawn "through `Latiprimere.Preview`"; they're drawn with `Latiprimere.Rendering.Pdfium` directly, as the preview's printer margins need a printer, which the designer doesn't choose yet. The preview comes in when it does.

**Not checked by hand:** clicking on the canvas in the app, as the window came to the front and the check works only in the background; the tests cover it.

**Next:** the owner's review of VD-1 and VD-2; then VD-3.

## 2026-12-12: VD-1 of the visual designer built

**Built**, not committed, on `feature/visual-designer` ([ADR 0081](decisions/0081-visual-document-designer.md)):
- `src/Latiprimere.Documents.Designer`, a new package: the `DocumentDesigner` control, with `Open`, `ToTemplate`, `IsModified`, `MarkSaved` and `DocumentChanged` as its only public API. It shows the outline of the header, content and footer, with a table's rows between it and its cells, and a properties panel for the item chosen: the element's own properties, its place in its parent (a row item's width, an absolute item's position and size, a cell's spans), and its repetition and conditions; a table row's; and the document's page, paper, margins, details, culture and default text style. A change applies at once and is checked as a template is, so one that couldn't print is refused beside its field. Editing is written per element type, with no reflection, so the package stays AOT-compatible.
- `apps/Latiprimere.Designer`, the app: New, Open, Save and Save As for `.lpdt` files, saved through a temporary file so a failed save leaves the old one; a `•` in the title for changes not saved, and a question before they're lost; a file given on the command line opened at start.
- `DocumentTemplate` gained an internal `FromDocument(document, modelName, culture)`, reached by the designer through `InternalsVisibleTo`, so saving keeps a template's model and culture. A file opened and saved unchanged is the same, byte for byte.
- Tests: 78 for the package, on .NET 10 and 11, the control among them in Avalonia's headless platform; 7 for the app. The solution builds in Release with no warnings, and the Documents (640) and demo (350) tests pass. The app was started on the packing slip and looked at: the outline, the properties and the title's mark work.

**Not in VD-1:** the canvas (VD-2); undo, adding, moving and deleting elements (VD-3); choosing a model (VD-4). Until then a table's header style, an image's picture, text styled run by run and the model are shown but not editable. The designer isn't yet in the API reference pages, which come with its guide in VD-6.

**Next:** the owner's review of VD-1; plan.md's VD-1 is ticked when it's merged.

## 2026-12-12: The visual designer accepted (ADR 0081)

**Decided** (owner: "Accept all five"): [ADR 0081](decisions/0081-visual-document-designer.md) accepted, D1 to D14 as recommended:
- the control as a package, `Latiprimere.Documents.Designer`, and the app, "Latiprimere Designer", in `apps/Latiprimere.Designer`, both under the split licence;
- the app as CI artifacts, as the demo is;
- models from a `.lpdm` description the source generator writes, with sample JSON beside it;
- text edited in the properties panel, not yet typed on the canvas.

plan.md lists VD-1 to VD-6 under the visual designer.

**Next:** VD-1, on `feature/visual-designer`, when the owner says.

## 2026-12-12: The visual designer proposed (ADR 0081)

**Drafted** (owner: "Draft the visual designer ADR"): [ADR 0081](decisions/0081-visual-document-designer.md), Proposed, with fourteen decisions:
- an Avalonia control, `Latiprimere.Documents.Designer`, hosted by a standalone app, "Latiprimere Designer", in a new `apps/` folder, and by a Designer page in the demo;
- the element tree edited as it is, saving `.lpdt` files with nothing added to the format;
- edits as commands on the immutable tree, with undo;
- a canvas drawn by PDFium as printed, with selection from the layout through `Latiprimere.Documents`' internals;
- structure edited in an outline, and dragging on the canvas only where the layout is absolute;
- models for the standalone app from a `.lpdm` description the source generator writes, from sample JSON, or from the template's own paths;
- design and filled views;
- one API addition, `DocumentTemplate.WithModelName`;
- six work packages, VD-1 to VD-6.

Five questions for the owner: the licence and folder, how the app is distributed, the `.lpdm` format, text typed on the canvas, and the names.

**Next:** the owner's answers, then VD-1 on `feature/visual-designer`.

## 2026-12-12: the build-time licence reminder built

**Decided:** ICT Recht answered the three questions: a warning in a lapsed buyer's security-update builds is fine, the Commercial terms mention the check, and NuSeal's notice goes in `THIRD-PARTY-NOTICES.txt`. The owner: "Proceed with recommendations". [ADR 0080](decisions/0080-build-time-licence-reminder.md) is accepted, and built on `feature/build-time-licence-reminder`, uncommitted:
- **`Latiprimere.Abstractions`** references NuSeal 0.8.0, pinned, with the production public key in `Licensing/latiprimere-licence.pem`, `Warning` mode, `Transitive` scope, `Community` allowed and a two-line banner. Applications built without a licence file or a `Community` declaration get NUSEAL101; class libraries get nothing.
- **COMMERCIAL-TERMS.md** gains change 25, the licence file and build check, for the owner to check; COMMERCIAL.md mentions the licence file and has a section on the reminder.
- **`THIRD-PARTY-NOTICES.txt`** lists NuSeal's validator under MIT. The SBOM script marks NuSeal `required`, not `excluded`. CI's pack step fails if the validator or its targets are missing.
- **Packaged mode** declares `Community` in `tests/Directory.Build.props`.
- **Docs:** a "Your licence" section in the installation guide; a sentence in the README and the package README; the changelog.
- **The website** (its own repository, uncommitted): licence files signed with RSA (`src/lib/licence-file.ts`), stored by a new migration, emailed, and downloaded from `/buy/success/` and `/account/`; sandbox keys of their own, `LICENCE_FILE_SANDBOX_KEY` and, for the licence keys, `LICENCE_SIGNING_SANDBOX_KEY` (owner: "Yes, split it"); the licensing page's answer on licence checks; its README and proposal.

**Learned:** MSBuild's warnings-as-errors (`-warnaserror`, `MSBuildTreatWarningsAsErrors`) fails a build on NuSeal's warnings, though the compiler's `TreatWarningsAsErrors` doesn't; NuSeal makes each line of the banner a warning of its own; CycloneDX lists NuSeal as excluded, as a build tool. The ADR's "What building found" has the results.

**Checked:** packed packages, in a console app outside the repository, for no licence, `Community` (in the project, `Directory.Build.props` and the environment), a valid file and its text in the variable, a file in its grace period, an expired one, warnings as errors and a class library. The solution builds in Release with no warnings; Abstractions' tests pass (382); packaged mode passes on Windows; the website's unit tests (257), type check, build and smoke tests (43) pass.

**Next:** the owner checks change 25 and whether the terms' version goes up, sets `LICENCE_FILE_KEY`, `LICENCE_FILE_SANDBOX_KEY` and `LICENCE_SIGNING_SANDBOX_KEY` as Worker secrets, applies migration 0004 to both databases, and branches and commits both repositories. A preview release carries the reminder to real projects before 1.0.

## 2026-12-12: the licences signed off, and a build-time licence reminder proposed

**The licences:** ICT Recht signed off Community Licence 1.1, the Commercial terms 1.0 and the CLA on 2026-12-11. Since then, on `feature/licence-corrections` (committed in cf3884f):
- **`LICENSE`:** the patent paragraph moved below conditions a to c; "Software" leaves out the whole `samples` folder (MIT-0); wrapped at 80 columns.
- **COMMERCIAL-TERMS.md:** the Cover Page's addresses point to latiprimere.com; the definitions use "Customer"; wrapped at 80 columns, with the tables unpadded.
- **COMMERCIAL.md:** rewritten with business use only, shipping in products and SDKs, third-party components, warranty and liability, the terms' law and language, who grants the licence, and a draft of renewal consent and reminders for the owner's review.
- **The owner's answers** to the lawyer's questions are recorded on the owner's private list.

**The website** (its own repository, uncommitted): `/legal/commercial-licence/` and `/legal/commercial-terms/`, built from COMMERCIAL.md and COMMERCIAL-TERMS.md at the same version as `LICENSE`, and the terms of sale rewritten to match the signed-off terms.

**Proposed:** [ADR 0080](decisions/0080-build-time-licence-reminder.md), a licence reminder at build time with NuSeal: warnings only, one check in `Latiprimere.Abstractions` for every executable, a `Community` declaration, and a licence file from the website. Three questions for ICT Recht on the owner's private list.

**Next:** the owner decides ADR 0080, and reviews the renewal wording in COMMERCIAL.md and the terms of sale.

## 2026-12-12: Documents stage 2 merged, `11.0.14-preview` released, and the plan brought up to date

**Merged** into `main`: Documents stage 2 (#71, 2026-12-11), with DS-1 to DS-6 and the API review's changes; the licences updated with the commercial terms and licence ICT Recht reviewed (#73), then reformatted for reading, with the CLA's draft notice removed (#74); and PDFium's packages updated (#72). A guide and sample for printing later, on a schedule, came in the same release.

**Released:** `11.0.14-preview`, tagged 2026-12-11, and its post-release update (#76).

**Answered** in the legal review log, 2026-12-11: the stage 0 guide's naming of other libraries, Adobe's font metrics and ZXing.Net's PDF417 table.

**Updated:** [plan.md](plan.md) ticks stage 2, and notes that the visual designer's ADR can start now that templates exist.

**Next:** the visual designer's ADR, then stage 3 and stage 2b. The Mac checks wait on access to a Mac, and 1.0's licence on the KvK registration.

## 2026-12-10: the documents' API review decided and built

**Decided** (owner: "Accept all four") and built, on `feature/docs-stage-two`, uncommitted, recorded in [the review](api-review-documents.md) and in amendments to [ADR 0078](decisions/0078-documents-page-model-and-pdf.md) and [ADR 0079](decisions/0079-document-templates.md):

- **One `QrErrorCorrection`,** now `Latiprimere.QrErrorCorrection` in `Latiprimere.Abstractions`, used by `Latiprimere.Documents` and `Latiprimere.Documents.Commands`, whose own copies are gone. Neither package had shipped one.
- **`Document.WritePdfAsync(stream, cancellationToken)` and `DocumentTemplate.LoadAsync`,** with `Load`'s four overloads, for streams that refuse synchronous writes and reads, such as ASP.NET Core's bodies. The package reader now copies the file into memory, within `MaxSize`, in one place for both. The two `LoadAsync` overloads that take limits need a token, as the API analyzer allows one default per name; the two others have one, with the analyzer's rule suppressed and the reason given, as the package's builders do. The guides say which to use where.
- **The generator's codes** are `LPDT001` to `LPDT004` and `LPDT010` to `LPDT012`, in the generator, its tests, the templates guide and the changelog.
- **The names UI frameworks also use** are kept.
- **Checked:** the solution builds with no warnings; 3,527 tests pass on .NET 10 (182 skipped), five of them new for the async methods, with a stream that refuses synchronous reads and writes; on .NET 11 the Abstractions, Documents, Commands, generator and IPP tests pass. The three document scenarios pass on .NET 10 and 11, the Native AOT check passes (20 passed, 3 skipped), and packaged mode passes. The reference is regenerated, 181 pages, with `QrErrorCorrection` under Abstractions.

## 2026-12-10: DS-6 built: the guides, the format and its schema, the reference, the samples and the demo

**Built** (owner: "Start DS-6"), on `feature/docs-stage-two`, uncommitted, for the owner to review with the rest of stage 2 ([ADR 0078](decisions/0078-documents-page-model-and-pdf.md), D13, and [ADR 0079](decisions/0079-document-templates.md), T10):
- **Three guides,** in `docs/site/guides`, their code copied from the Examples sample, which the build compiles:
  - "Making documents": the packing slip, invoice and shipping label; how a page is laid out; barcodes, images, fonts and characters; and what the package doesn't do, with reports pointed to "Printing PDFs from other libraries".
  - "Document templates": the model described, the packing slip saved as a template, filled from an `Order` and from JSON, the CLI's `print-template`, the build's checks and their codes, and templates from others with their limits.
  - "The template file format": the ZIP, `manifest.json`, `document.json`, its values, elements, placeholders, repetition and conditions, for tools that write templates. In the guides, as the reference is generated afresh each time. The guides after "Labels and receipts" moved down three.
- **The JSON Schema,** `docs/schemas/document-template-1.json`, draft-07, generated from the reader's rules: every element and its properties, nothing else allowed. `Latiprimere.Documents.Tests` checks against it, with NJsonSchema 10.7.2 from the local cache (test-only, with Newtonsoft.Json 13.0.4 named so its vulnerable 9.0.1 isn't), every element saved, a typed template, and the format version 1 file; and that it refuses an unknown type and an unknown property, as the reader does. The website has to serve it at `https://latiprimere.com/schemas/document-template-1.json`.
- **The API reference** has `Latiprimere.Documents` (76 pages). Its generator now leaves out "(ADR …)" references, which were on 54 of them; a test covers it.
- **Pages updated:** installation's package table, how it works, "Printing PDFs from other libraries" (which said Latiprimere makes no PDFs), "Labels and receipts", the docs' home page, the demo's README.
- **The Examples sample:** `documents`, `packing-slip`, `shipping-label`, `save-template`, `fill-template`, `fill-template-json`, `print-template` and `load-upload`, with `Order`, a generated `OrderModels` and `order.json`. Harness scenarios `samples.examples.documents` (the three PDFs, the template's PDFs from an order and from JSON byte for byte the slip in code, an upload refused with its problem listed) and `samples.examples.documents-printed` (to CUPS-PDF; needs the CUPS test server).
- **The CLI sample:** `print-template <printer-id> <file.lpdt> <data.json>` with `print`'s options, on the template's paper unless `--paper`; a template that can't be filled, or JSON that isn't, exits 64 listing the problems. `print`'s submit-and-follow is shared. Scenario `samples.cli.print-template`: the fake IPP printer gets A4 and the PDF built in code, byte for byte; `{}` exits 64 naming `Number`.
- **The demo:** a Document kind on the Print tab, rather than a page of its own, so every option and the preview apply: the packing slip from a template filled from JSON, the invoice and the shipping label; a `.lpdt` opened, its placeholders listed, filled from the sample order or a JSON file, its problems shown; and the sample saved as a template. Its third-party notices now name Adobe's metrics and ZXing.Net's PDF417 table, which its executable carries.
- **ADR amendments** (for the owner to confirm): 0079's T2, JSON read and written by hand rather than by source generation, and the schema; T3, the culture given with `WithCulture`; T10, the format page and the demo's kind. 0078's D13: the demo, the CLI, the reference, and a barcode in an `AutoItem` taking the whole row.
- **The API review,** [api-review-documents.md](api-review-documents.md), for the owner's decisions: one `QrErrorCorrection` in the abstractions, as the two packages' enums clash; `WritePdfAsync` and `LoadAsync`, as ASP.NET Core refuses synchronous bodies (the guide, D9 and `WritePdf`'s comment said it wrote to an HTTP response; corrected); `LPDT` codes rather than `LPD`; and the plain names kept.
- **The changelog** and plan.md.
- **Checked:** the solution builds with no warnings. Every test passes: 3,522 on .NET 10 (182 skipped, for printers and servers this machine lacks), and each project on .NET 11 (the demo's and the reference's tests are .NET 10 only), among them `Latiprimere.Documents.Tests` 315, `Latiprimere.Demo.Tests` 350 with six for the Document kind, and `Latiprimere.ApiReference.Tests` 15. The scenarios `samples.examples.documents`, `samples.cli.print-template` and `ipp.submission.built-document` pass on .NET 10 and 11; `samples.examples.documents-printed` is skipped without a CUPS test server. The Native AOT check passes (20 passed, 3 skipped), publishing the CLI with `print-template` with no trimming or AOT warning, and its native `print-template` loads and fills a template; packaged mode passes. Every `/docs/` link in the pages resolves, headings included. The demo was built and its view models tested, not opened on screen.

**Next:** the owner reviews stage 2 and decides the API review; then the PR.

## 2026-12-10: DS-5's second half built: the source generator and build-time template checks

**Built** (owner: "Start second half"), on `feature/docs-stage-two`, uncommitted, for the owner to see before DS-6 ([ADR 0079](decisions/0079-document-templates.md), T4 and T7):
- **`Latiprimere.Documents.Generators`**, an incremental source generator for .NET Standard 2.0 on Roslyn 4.5, so it runs in every compiler .NET 10 ships with. It isn't a package: `Latiprimere.Documents` carries it in `analyzers/dotnet/cs`.
- **`[DocumentModel(typeof(Order))]` on a `partial class OrderModels : DocumentModelContext`** gets a `Default` instance and a `DocumentModelType<T>` property for `Order` and every type reachable from it, reading each property through a compiled lambda, with no reflection, so Native AOT is safe. The context may be nested in partial types.
  - Properties: public instance properties with a public getter, base classes' and interfaces' included.
  - Classified as a value (strings, numbers, dates, enums, and anything from `System` or `Microsoft` namespaces or `IFormattable`), an image (`byte[]`, `ReadOnlyMemory<byte>`, `Memory<byte>`, `Stream`), a collection of objects (arrays and `IEnumerable<T>`), or an object.
  - A property templates can't use, such as a collection of values, is left out, with an info message (LPD003) at its declaration when it is in the project's own code.
  - Errors: a context that can't be completed (LPD001), a model type that is a value or a collection (LPD002), and two types with one name in a context (LPD004).
- **`.lpdt` files checked as the project builds.** Each template listed as an `AdditionalFiles` item is checked against the project's contexts.
  - A compiler gives analyzers only text files and a template is a ZIP, so the package's targets (`build/` and `buildTransitive/Latiprimere.Documents.targets`) unpack its `manifest.json` and `document.json` into `obj/lpdt/`. The generator reads them with its own small JSON reader and checks them by the rules `DocumentTemplate.Load` uses for a typed model, with its messages.
  - Results are warnings on the `.lpdt` file itself:
    - LPD010: a path not in the model, or the wrong kind for its use, e.g. `document.json: content.children[4].rows[0].cells[0].content.runs[0]: Prodcut isn't in the model: it has no Prodcut.`;
    - LPD011: a template that can't be read;
    - LPD012: a model no context describes.
  - A template for untyped data isn't checked.
- **The tests:**
  - `Latiprimere.Documents.Generators.Tests` (42) runs the generator in memory. It checks that the generated code compiles without warnings and reads an order's values when loaded, for nesting, records, an interface, base classes, collections, images, keywords as names, a model from another assembly and a nested context. It also checks each diagnostic and the template checks, one case for each kind of path problem and unreadable file.
  - `Latiprimere.Documents.Tests` (312) now uses a generated context in place of hand-written model types. It keeps `Templates/Files/packing-slip-v1.lpdt`, saved in format version 1 and never saved again, which must load and build its document in every later release (T9). As an `AdditionalFiles` item, it is checked on every build; a misspelt copy made the build fail on the copy.
  - The package was packed and checked: generator, targets, and no new dependency.
  - The scenario `ipp.submission.built-document` also fills the template from a record described by a generated context, writing the PDF built in code, on .NET 10 and 11 and in the Native AOT check (20 passed, 3 skipped) and in packaged mode, against the packed `.nupkg`. The generator project turns off `PublishAot` and `PublishTrimmed` for itself, which a publish would otherwise pass down to it.

**Next:** the owner sees DS-5's second half; then DS-6, the docs.

## 2026-12-10: DS-5's first half built: templates, their file, placeholders and limits

**Built** (owner: "Start DS-5"), on `feature/docs-stage-two`, uncommitted, for the owner to see before the second half, the source generator ([ADR 0079](decisions/0079-document-templates.md), T1 to T6 and T12):
- **Placeholders, repetition and conditions in the tree:** `Placeholder.For(path, format, default)`; `PlaceholderRun` in text, `BarcodeElement.DataPlaceholder` and `ImageElement.ImagePlaceholder`; `Repeat`, `When` and `Unless` on every element and every table row. Paths are names joined by dots, with `$index` (from 1) inside a repeat and `$root.` to start at the model. A barcode's data is text or one placeholder; an image's placeholder has no default, an image the model doesn't give being left out. A document refuses all of these, naming the element and pointing to `DocumentTemplate`.
- **Builders:** `content.Text(placeholder, style, alignment)`, `Image(placeholder, fit)`, `Barcode(kind, placeholder, ...)`, `text.Value(placeholder, style)`, `Repeat(path)`, `When(path)` and `Unless(path)` as decorations, `table.RowsFor(path, row => ...)` and `row.Cells(placeholders)`.
- **`DocumentTemplate`:** `Create(page, build)` for untyped data, `Create(modelType, page, build)` giving a `DocumentTemplate<TModel>` whose paths are checked against the type when it is made, every problem listed in one `DocumentTemplateException` with each path and where it is; `FromDocument(document)`; `Paths`; `WithCulture`; `Build(model)`, which checks the document as `Document.Create` does; `Save(stream)`; `Load(stream)` and `Load(stream, modelType)`, each with or without `DocumentTemplateLimits`. A typed load checks the file's model name and every path.
- **Models:** `DocumentModelType<T>` and `DocumentModelProperty`, what the generator will write, with values, objects, collections and images (bytes, memory or a stream); `DocumentModel.From`, `FromJson` and `FromDictionary` for untyped data, whose paths are checked as they're used. A condition shows its element unless the value is missing, `false`, empty text or an empty collection. Values are formatted in the template's culture, invariant unless given.
- **The file, `.lpdt`:** a ZIP of `manifest.json` (format version 1, model, culture, the package that saved it, and the page with the printer's margins), `document.json` (the tree, indented, readable and diffable, every element with a `type`, lengths in points, defaults left out) and `assets/<sha256>.png|.jpg`, each image once. Saved the same, byte for byte, each time. Read by hand-written code over `JsonDocument`, not the serialiser, so it is AOT safe and every problem names its place, such as `document.json: content.children[2].runs[0]`. Lengths may also be written with units (`"15mm"`, `"2cm"`, `"1in"`, `"12pt"`), a paragraph as one `text`, and `{{{{` for a literal `{{`.
- **Limits for files from others:** nothing outside the file is read and no code runs; a type, property or value this release doesn't know, a later format version, an entry that isn't the manifest, the document or an image named by its hash, or an image whose bytes aren't its name, is refused. `DocumentTemplateLimits`: 1,000 entries, 64 MiB unpacked (counted as read, an entry never read past the size it declares), a compression ratio of 1,000 for entries over a mebibyte, JSON 64 deep, 100,000 elements.
- **Runs in equal styles are now joined** as runs sharing one style were, so a document loaded from a template lays out exactly as the one saved (`TextLayout`, from DS-1).
- **The tests:** `Latiprimere.Documents.Tests` now 311. A typed template, an untyped one filled from JSON and one from a dictionary each build, byte for byte, the PDF of the document built in code with the same values; a document with every kind of element and option, saved and loaded, builds the same PDF, and is saved the same each time; a file written by hand loads; wrong paths are each listed; and hostile files are refused: not a ZIP, unknown and missing entries, a later version, an unknown element, property or value, JSON too deep, a compression bomb, too large, too many entries or elements, an image's hash wrong, another model. All pass on .NET 10 and 11, as does `Latiprimere.Documents.Commands.Tests` (126). The scenario `ipp.submission.built-document` now also saves its document as a template, loads it and builds the same PDF, and fills a template from JSON, on both frameworks and in the Native AOT check (20 passed, 3 skipped).

**Next:** the owner sees DS-5's first half; then its second, the source generator and its build-time checks.

## 2026-12-10: DS-4 built: barcodes, linear and two-dimensional

**Built** (owner: "Start DS-4", ZXing.Net allowed as a test-only reader, PDF417's table taken from ZXing.Net's source), on `feature/docs-stage-two`, uncommitted, for the owner to see before DS-5 ([ADR 0078](decisions/0078-documents-page-model-and-pdf.md), D8 and D14):
- **Every symbology stage 1 prints:** Code 128 (switching between code sets B and C for the fewest characters), Code 39, EAN-13, EAN-8, UPC-A, Interleaved 2 of 5, QR codes (model 2, versions 1 to 40, numeric, alphanumeric or byte mode chosen for the data, all four error correction levels, the mask chosen by the standard's penalty rules), Data Matrix (ECC 200, the 24 square sizes) and PDF417 (byte compaction, error correction levels 0 to 8, the level recommended for the data's length unless given, columns for a symbol about three times as wide as it is tall unless given). The encoders are internal, in `Barcodes/`, and make modules only, so stage 3 can draw them as raster. Text beyond ASCII is encoded as UTF-8 and declared so by an ECI in QR codes, Data Matrix and PDF417, so readers don't take it as Latin-1.
- **The same data checks as stage 1:** `Latiprimere.Documents.Commands`' `BarcodeData` is compiled into the Documents package, with its messages, which moved to their own `BarcodeMessages.resx` word for word, so both packages refuse the same data with the same message. Data is checked when the document is made.
- **Drawn as filled rectangles** in whole multiples of the module width, each run of dark modules one rectangle, with each symbology's quiet zone kept clear inside the barcode's space: 10 modules for Code 128, Code 39 and Interleaved 2 of 5, 11 and 7 for EAN-13, 7 for EAN-8, 9 for UPC-A, 4 for QR, 1 for Data Matrix, 2 for PDF417. Without a module width the symbol and its quiet zone are fitted to the space's width; a module width that makes it wider than its space throws `DocumentLayoutException`. Linear bars are 15 mm tall unless given, with the human-readable line centred under them in the surrounding text style, turned off with `showText: false`; PDF417's rows are three modules tall.
- **The API:** `BarcodeElement`, `BarcodeKind` and `QrErrorCorrection`; `content.Barcode(kind, data, height, moduleWidth, showText)`, `QrCode(data, errorCorrection, moduleWidth)`, `DataMatrix(data, moduleWidth)` and `Pdf417(data, errorCorrectionLevel, columns, moduleWidth)`.
- **PDF417's patterns,** the 929 codewords of each cluster, are generated from ZXing.Net's encoder (Apache-2.0) by `tools/barcode-tables/generate-pdf417-patterns.py`, which checks each pattern's shape and cluster, with a README giving the source. The notice is in the generated file and in `THIRD-PARTY-NOTICES.txt`; the lawyer's view on it is asked for.
- **The tests:** `Latiprimere.Documents.Tests` now 264. Every symbology is written as PDF, rendered by PDFium and scanned by ZXing.Net, a reader written apart from the encoders, referenced by the test project only: Code 128 in each code set, Code 39, EAN-13, EAN-8, UPC-A and Interleaved 2 of 5; QR codes at every level and in sizes from 21 to 177 modules, version information included, and text beyond ASCII; Data Matrix from 10 to 132 modules; PDF417 at levels 0 to 8 and with its columns given. ZXing.Net's reader can't read a 144 by 144 Data Matrix, even its own, so that size, and others, are compared module for module with ZXing.Net's encoder. Also where barcodes are laid out, their quiet zones, the QR capacity matching `BarcodeData`'s, and data refused as stage 1 refuses it. All pass on .NET 10 and 11, as does `Latiprimere.Documents.Commands.Tests` (126). The end-to-end scenario `ipp.submission.built-document` now has a row of five barcodes, and passes on both frameworks and in the Native AOT check (20 passed, 3 skipped).

**Next:** the owner sees DS-4; then DS-5, templates.

## 2026-12-10: DS-3 built: images, lines, boxes, ellipses and tables

**Built** (owner: "Start DS-3"), on `feature/docs-stage-two`, uncommitted, for the owner to see before DS-4 ([ADR 0078](decisions/0078-documents-page-model-and-pdf.md), D14):
- **Images** (D7): `DocumentImage.FromBytes`, `FromStream` and `FromFile`, JPEG or PNG, read by `Latiprimere.Ipp`'s own readers compiled in: JPEGs passed through, PNGs decoded, laid over white, and their data checked when the image is made, so damage is found then; EXIF orientation followed. An image is as wide as its space and as tall as its shape makes it, made smaller to fit a space of fixed height; it can cover that space, cut at its edges, or be stretched over it. An image drawn on many pages, such as a logo in the header, is written into the PDF once: the writer gained `AddImage` and a `DrawImage` for an image already written, and its output for `Latiprimere.Ipp` is unchanged, which the pinned hashes confirm. The JPEG reader's messages moved from `Latiprimere.Ipp`'s `ExceptionMessages` to the shared `ImageMessages`, word for word, and the orientation matrix to a shared `ImageOrientation`.
- **Lines, boxes and ellipses** (D5): lines across or down their space, any thickness and colour, solid, dashed or dotted, with butt, round or square ends; boxes with rounded corners and ellipses, filled, outlined inside their edges, or both, drawn as Bézier curves. A shape fills its space as tall as it is made, by a height, a row or a placed item's size.
- **Tables** (D6): columns fixed, relative or as wide as their widest cell; cells holding any element, across columns and down rows, placed in the next free column; rows as tall as their tallest cell; rows linked by a cell spanning down kept together; the header repeated on every page the table continues on, in its own text style if given; the footer at the end, with the last rows moved to keep it company; alternate row backgrounds and padding in every cell. A row taller than a page throws `DocumentLayoutException`; a table inside something that doesn't split is cut at its last whole row. Cells that don't fit their columns, or span past their part's rows, are refused when the document is made.
- **Renamed:** `RowItemWidth` and `RowItemSizing` became `ItemWidth` and `ItemSizing`, shared by row items and table columns, before either shipped.
- **The tests:** `Latiprimere.Documents.Tests` now 209: where images, lines, shapes and tables are laid out, the header repeated and the footer kept with the last rows, spans, the errors; and rendered by PDFium: an image's quadrants, a JPEG turned by its orientation, an image cut at its box, one copy of a logo on every page, rounded corners, an ellipse, dashes, a shaded table header. All pass on .NET 10 and 11, as do `Latiprimere.Ipp.Tests` (1,331, 19 skipped) and `Latiprimere.Documents.Commands.Tests` (126). The end-to-end scenario `ipp.submission.built-document` now has a PNG and a JPEG, a table of 150 rows over three pages, a rounded box and a dashed line.

**Next:** the owner sees DS-3; then DS-4, barcodes.

## 2026-12-10: DS-2 built: the page model, layout and pagination

**Built** (owner: "Start DS-2"), on `feature/docs-stage-two`, uncommitted, for the owner to see before DS-3 ([ADR 0078](decisions/0078-documents-page-model-and-pdf.md), D14):
- **The element tree** (`Latiprimere.Documents.Elements`, D15): immutable records, not callbacks: columns, rows (fixed, relative and automatic widths), layers, absolutely placed areas, text of plain and page-number runs, spacers and page breaks; and the decorations: padding, border, background, alignment, size (width, height and their least and most), keep together, show once and a default text style. Each type ends in `Element`. Every element and builder is public, so a document can be built either way and lay out the same.
- **The builders:** `Document.Create(PageSettings, builder)` with a header, content, footer, default text style and the document's information; containers take decorations in a chain (`content.Padding(…).Border(…).Background(…).Text(…)`), each place holding one element, a second refused.
- **`PageSettings`** (D2): from a paper size, or `ForPrinter` from a printer's capabilities, its margins at least 10 mm and never narrower than the printer's own (5 mm when the printer lists none); landscape, which takes the printer's widest margin on every side; borderless only where the printer can print to the edge. A margin narrower than the printer's is refused, naming the side.
- **Layout and pagination** (D4, D9): content flows over pages between the header and footer; paragraphs split between lines, keeping at least two lines on each side of a break by default; rows, layers, placed areas and boxes of fixed height don't split, and text in a box of fixed height or limited lines is cut at its last whole line, with an ellipsis if asked; keep-together moves an element whole to the next page unless it is taller than a page; show-once hides an element in the header and footer after the first page; "Page {0} of {1}" laid out again until the count holds. What fits on no page throws `DocumentLayoutException` naming the element and its size, as do a header and footer leaving no room, a width wider than the space, and more than 10,000 pages. Invalid elements, and characters no font has, are refused when the document is made.
- **Output:** `WritePdf`, `ToPdf`, `CountPages` and `ToPrintContent`, the PDF the same bytes each time, with the title, author and subject.
- **The tests:** `Latiprimere.Documents.Tests` now 163, among them pagination, widows and orphans, headers, footers and page numbers, every element's placement read back from the laid-out pages, page settings, and whole documents rendered by PDFium; all pass on .NET 10 and 11. A new end-to-end scenario, `ipp.submission.built-document`, sends a three-page document to the scripted printer, which receives it byte for byte; it is in the Native AOT check's list.

**Next:** the owner sees DS-2; then DS-3, images, lines, boxes, ellipses and tables.

## 2026-12-10: DS-1 built: the PDF writer's new abilities, the standard 14 fonts, and text measured and wrapped

**Built** (owner: "Start DS-1"), on `feature/docs-stage-two`, uncommitted, for the owner to see before DS-2 ([ADR 0078](decisions/0078-documents-page-model-and-pdf.md), D14):
- **The PDF writer** (`Latiprimere.Ipp/Documents`, D10) gained the standard 14 fonts, each a font resource named in the order first used, WinAnsiEncoding for the 12 text fonts; text as `TJ` arrays with kerning, and character and word spacing; colour as DeviceGray or DeviceRGB, for fill and stroke; paths with lines, Bézier curves, rectangles, fill (non-zero or even-odd), stroke, clip; line width, caps, joins and dashes; the graphics state saved, restored and transformed; and the document's title, author, subject and creator, in UTF-16 where they aren't ASCII. Every number is checked before anything is written, and a page can't end with a state saved or a path open. The writer's messages moved to their own `PdfMessages.resx`, so the new package can carry them.
- **Its output is unchanged for what it already wrote:** a new test pins the hashes of five documents' canonical form, streams inflated, so zlib's differences between runtimes don't count, captured before the change. They match on .NET 10 and 11.
- **A new package, `Latiprimere.Documents`,** referencing only `Latiprimere.Abstractions` and compiling the PDF writer from `Latiprimere.Ipp`'s source, as `Latiprimere.Documents.Commands` does the PNG decoder. Its public API so far: `Length` (in points, from millimetres, centimetres and inches), `Color` (from RGB, grey or hexadecimal), `FontFamily` (the five families), `TextAlignment`, and `TextStyle`, an immutable record with `With…` methods: size, bold, italic, colour, underline, strikethrough, line height, letter spacing, kerning, and a missing character to print in place of one a font lacks.
- **The standard 14 fonts' metrics,** generated from Adobe's Core 14 AFM files and the Adobe Glyph List by `tools/font-metrics/generate-standard-font-metrics.py`, with a README giving the sources. Widths and kerning pairs by the byte that shows each glyph; Symbol and ZapfDingbats map Unicode to their own encodings. The notices Adobe's terms ask for are in the generated file and in `THIRD-PARTY-NOTICES.txt`, which now says the Documents package holds data derived from Adobe's files; CONTRIBUTING's dependency rule says such data is named there too. The lawyer's view on the notice and the font names is asked for.
- **Text measured, wrapped and drawn,** internal for now, for DS-2's layout: each character encoded in its font, with kerning and letter spacing; a character a font lacks, or a control character, refused naming it and where it is, a surrogate pair as one code point, or replaced by the style's missing character; lines broken at spaces, after hyphens and dashes, at soft hyphens (shown as a hyphen when broken there) and at line breaks, and between characters for a word wider than the line; spaces at a line's end left hanging. Lines are drawn left, centred, right or justified, with colour, underline and strikethrough at the font's own position and thickness.
- **The tests:** `Latiprimere.Documents.Tests`, 109, among them widths and kerning checked against values read from the AFM files, every WinAnsi character in every text font, line breaking, and text rendered by PDFium to check where the ink lands for each alignment, justification, kerning and letter spacing; and 18 for the writer's new drawing in `Latiprimere.Ipp.Tests`, rendered by PDFium or read back from the content stream. All pass on .NET 10 and 11, as does all of `Latiprimere.Ipp.Tests` (1,331, 19 integration tests skipped).

**Next:** the owner sees DS-1; then DS-2, the page model and layout.

## 2026-12-10: Templates accepted (ADR 0079), as .lpdt files, and a visual designer planned

**Accepted** (owner, to ADR 0079's questions: "1. A zip 2. Yes, allow for untyped data 3. Yes, a build warning for misspelt placeholders 4. Ok, let's go with .lpdt 5. A visual designer is absolutely what I'd like and can be its own ADR as it'll be bigger. It should be both standalone as an app and also showcased in the demo app"): [ADR 0079](decisions/0079-document-templates.md), T1 to T12 as recommended. So:
- templates are ZIPs of `manifest.json`, `document.json` and `assets/`;
- `DocumentModel.FromJson` and `FromDictionary` fill them without a type, checked when built;
- the source generator warns at build time of placeholders a project's templates misspell;
- the extension is `.lpdt`, not `.lpd`, so it can't be taken for the LPD printing protocol, with the media type `application/vnd.latiprimere.document-template+zip`. ADR 0078's D15 says so.

**Planned:** a visual designer for documents and templates, standalone as an app and shown in the demo app, added to plan.md under the Documents companion, with its own ADR once templates exist.

**Next:** DS-1.

## 2026-12-10: Documents stage 2 accepted (ADR 0078), and templates proposed (ADR 0079)

**Accepted** (owner: "Accept as recommended, with the addition that it would be good to explore the opportunity to be able to save documents as templates with placeholders. We could have our own template format and extension (.lpd) for this and expect a specific type to build the document from using the template and an object"): [ADR 0078](decisions/0078-documents-page-model-and-pdf.md), D1 to D14 as recommended. So:
- flowing elements with absolute placement beside them;
- Data Matrix and PDF417 in this stage, after QR;
- ZXing.Net in the tests only, to scan rendered barcodes;
- Adobe's font metrics compiled in now, with the question on the lawyer's list;
- the work packages in one PR, each shown before the next.

ADR 0078's D15 records the addition: the element tree is public data, so a document can be saved, and templates get a work package before the docs.

**Drafted:** [ADR 0079](decisions/0079-document-templates.md), Proposed:
- `DocumentTemplate<TModel>`, made in code with `Placeholder.For(path)` or loaded from a file, and `Build(model)` giving a `Document`;
- an `.lpd` file as a ZIP of `manifest.json`, `document.json` and `assets/`, with fixed names in the format and a published JSON Schema;
- placeholders with .NET formats, repetition over collections and conditions, but no expressions;
- a source generator, `DocumentModelContext`, as System.Text.Json's is, so binding is AOT safe and every path is checked when a template is loaded;
- versions that keep loading, nothing unknown ignored, and limits that make templates from others safe to load;
- DS-5, in two halves, before the docs, which become DS-6.

**Questions for the owner:** a ZIP or one JSON file; models without a type, from JSON or a dictionary; checking `.lpd` files at compile time; `.lpd` beside the LPD printing protocol's name; and a visual designer as a later item.

**Next:** DS-1. ADR 0079's answers before DS-5.

## 2026-12-10: Documents stage 2 proposed (ADR 0078)

**Chosen** (owner: "Documents stage 2 ADR"), on `feature/docs-stage-two`, from a list of what can proceed while the licence is with the lawyers.

**Drafted:** [ADR 0078](decisions/0078-documents-page-model-and-pdf.md), Proposed, with fourteen decisions:
- a tree of elements, laid out then written: columns, rows, layers, tables and absolute placement, with text, images, barcodes, lines, boxes and ellipses, and decorations such as padding, borders and keeping together;
- `Length` and `PageSettings`, with `PageSettings.ForPrinter` taking the printer's printable area as the least margins;
- the standard 14 fonts, not embedded, with Adobe's widths and kerning compiled in, Windows-1252 only, behind an internal font interface stage 2b extends;
- text with spans, wrapping, alignment, widows and orphans, and page numbers with the total;
- simple tables: header rows repeated, rows never split;
- JPEG and PNG images through the PDF writer's readers, each written once;
- Code 128, Code 39, EAN-13, EAN-8, UPC-A, Interleaved 2 of 5 and QR codes encoded here and drawn as rectangles, to be shared with stage 3;
- `ToPrintContent()` and `WritePdf(Stream)`, laid out whole and written as it goes, with a 10,000-page limit;
- the PDF writer extended where it is and compiled into the new package, with `Latiprimere.Ipp`'s output unchanged;
- the package, tests, docs, samples and a demo page;
- five work packages, DS-1 to DS-5.

**Questions for the owner:** the API's shape; Data Matrix and PDF417 in this stage; ZXing.Net as a test-only barcode reader; Adobe's font metrics before the lawyer's view; and one PR or one per work package. The font metrics question is in the legal review log.

**Learned:**
- Nothing in the repository turns barcode data into bars or modules yet: stage 1 has the printer draw them, so `BarcodeData` only checks the data. Stage 2 writes the encoders.
- The PDF writer has Courier, filled RGB rectangles, lines and images, but no font metrics, curves, stroke colours or clipping, which stage 2 adds.

**Next:** the owner's answers, then DS-1.

## 2026-12-09: ADR 0077 audited, and its findings fixed

**Audited** (owner: an adversarial audit of the branch): eleven findings, two of them Medium and confirmed. Fixed (owner: "Yes, fix them"):
- **One priority level was taken as ordering jobs.** `job-priority-supported` is the number of levels (RFC 8011 section 5.2.2.1), and `ippeveprinter` and many IPP Everywhere printers give 1. Such a printer was said to support `Priority`, was sent jobs with one that it then ignored, and on Windows was sent a prioritised PDF the queue would have ordered. A printer now orders jobs only when it gives more than one level.
- **The tests couldn't catch a held job printing at once.** The fake IPP printer held any job sent with `job-hold-until`, even when it listed no way to release it. With `SupportsJobControl` off it now ignores the attribute, as a printer that doesn't know it does, prints the job and answers `successful-ok-ignored-or-substituted-attributes`. This is the profile D8 asked for.
- **The tests:** unit tests for 0, 1, 2 and 100 levels, on IPP and on the Windows route; `ipp.jobs.priority` now orders jobs on a printer with a hundred levels, refuses them on `ippeveprinter`'s one, and shows that a hold sent to that printer directly is ignored.

- **The `ipp:job-hold-until` vendor option skipped D2's check** (Low; owner: "Yes, fix H-04"). It's now checked as `Hold` is: refused before anything is sent unless the printer lists its value, and, for `indefinite`, lists Release-Job. Times of day don't need Release-Job. The fake printer gained `SupportsReleasingJobs`, a printer that holds such a job but can't release it, and `ipp.jobs.hold-release` shows both ways of asking refused on it, and the job held for good when sent to it directly. On Windows, a PDF sent over IPP whose printer refuses the key is refused too (owner: "Yes, close it"), rather than left to the queue, which ignores `ipp:` keys.

**Fixed** (owner: "Pick up the remaining issues and put together fixes for them one-by-one"), the other Low findings:
- **The jobs guide's "It prints next."** was printed for any `true` from `SetPriorityAsync`, which only means the printer took the new priority. The example is now `MoveAheadAsync`, and says so.
- **The CLI's `hold`, `release`, `restart` and `priority` exited 0 when nothing changed.** They now exit 3, as the usage text says; the CLI scenario releases a held job twice to show 0, then 3.
- **"Nothing was sent"** on `IPrintJob`'s four `NotSupportedException`s wasn't so for a CUPS queue, or for most network printers' priority: the printer refused the request. The docs and the guide now say so.
- **The demo's priority and copies boxes** showed a rounded value but sent a truncated one: 50.7 showed 51 and sent 50. Both now round, away from zero.
- **A restart could forget a cancel made while it was on its way,** and a final state read before a restart could be counted as the restart's end. A cancel now takes a mark the restart clears only if it saw it, and the catalog counts one end for each print, by the restarts made when the status was asked for. Each has a test that interleaves the two.
- **Every held or prioritised job asked the printer what it lists first.** That's kept five minutes now, as the default paper is, and taken from a capabilities read or the Windows route's own question when there was one.
- **The fake IPP printer** prints one job at a time, highest priority first, so `ipp.jobs.priority` shows a later job at 100 printing before an earlier one at 50.

- **`Hold` on a Windows queue set to print directly blocked `SubmitAsync`** (owner: "Yes, add it", for a throwaway queue). On a temporary Generic / Text Only queue with the Direct attribute and a file port, a held raw job was still submitting after 30 seconds; unheld, it returned at once. One on `FILE:` held and released normally. `Hold` on a direct queue is now refused before anything is spooled, as with `OutputFile`, and its `SupportsHoldingJobs` is `false`. Rerun on the queue, the held job was refused at once. Both temporary queues and their port were removed.

- **CUPS held a job that was printing, and printed it again from the start once released** (owner: "Return false if printing"). Confirmed in the test container with a throwaway slow queue: `HoldAsync` gave `true`, and a 12-line job came out as 3 + 12 lines. `HoldAsync` on IPP and CUPS now reads the job's state first and gives `false` for a printing job, as the docs said; rerun, the job kept printing.
- **The CUPS integration tests crashed the test container.** Its workaround for Debian's crash on "Require user" covered Cancel-Job only, so the first hold, release, restart or priority test stopped cupsd, and 23 of 100 tests failed. `tools/virtual-printers/cupsd.conf` exempts the four operations too. With it, `Latiprimere.Cups.Tests` and `Latiprimere.Ipp.Tests` passed in full with every integration variable set: 100 and 1,308, none skipped.

**Checked:** the solution builds in Release with no warnings. With the CUPS container and the Windows test queues: Ipp.Tests 1,308, Windows.Tests 572, Cups.Tests 100, Abstractions.Tests 191, Latiprimere.Tests 100 and Demo.Tests 344, none failed or skipped. The end-to-end harness: 110 passed, 0 failed, and 10 skipped, which need mDNS or a person.

**Left:** nothing from the audit. One held sheet on the HP's queue when the owner says (D9).

## 2026-12-09: Holding, releasing and restarting jobs built (ADR 0077), and the stage 0 guide

**Built** (owner: "Yes, build", which also accepted refusing `Hold` with `OutputFile` on Windows), on `feature/hold-and-release-jobs`:
- **The API:** `HoldAsync`, `ReleaseAsync`, `RestartAsync` and `SetPriorityAsync` on `IPrintJob`; `PrintOptions.Hold` and `Priority`; `PrintOptionKinds.Hold` and `Priority`; `PrinterCapabilities.SupportsHoldingJobs`, `SupportsJobPriority` and `SupportsRestartingJobs`; `PrintJobInfo.Priority`.
- **IPP and CUPS:** Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes, with `job-hold-until=indefinite` and `job-priority` at submission. `ipp:job-priority` is no longer a vendor option.
- **Windows:** the job paused and its priority set straight after it starts, on the raw and GDI routes, and `SetJob` for each member. A queue printing PDFs over IPP leaves a job to the spooler when its printer can't hold or order it.
- **AppSocket:** `false` for the three capabilities.
- **The catalog:** four spans, and a restarted job's end counted again.
- **The fake IPP printer** learnt the four operations.
- **Tests:**
  - unit tests for each package;
  - two end-to-end scenarios, `ipp.jobs.hold-release` and `ipp.jobs.priority`;
  - Windows integration tests on the test queues;
  - CUPS and `ippeveprinter` integration tests, which run in CI.
- **Samples:**
  - **the CLI:** `hold`, `release`, `restart` and `priority`, `--hold` and `--priority` on `print`, and the priority in `jobs`;
  - **the Examples sample:** `held`;
  - **the demo:** Hold, Release, Restart and Set priority on the Jobs page, hold and priority on the Print tab, and the three capabilities.
- **Docs:**
  - a section in the jobs guide, with a table of what each print system does;
  - the changelog, the API reference, plan.md and ADR 0068's coverage;
  - [ADR 0077's "What building found"](decisions/0077-holding-releasing-and-restarting-jobs.md#what-building-found-2026-12-09).

**Learned:**
- `IppPrinter` used the interface's `AppliedOptions`, which leaves out the new flags, so the catalog refused them for every IPP printer until it listed them itself. The end-to-end scenarios found it.
- SharpIppNext doesn't read `job-priority` from a job, so the client fills `job-priority-actual` from it.
- Set-Job-Attributes is sent without reading `job-settable-attributes-supported`, which CUPS doesn't list. A refusal gives the same `NotSupportedException`.

**Written** (owner: "Snippets only … for examples only"): [Printing PDFs from other libraries](site/guides/printing-pdfs-from-other-libraries.md), Documents stage 0. It has QuestPDF, PDFsharp, MigraDoc, PuppeteerSharp and Playwright snippets, each sized to the printer's paper and margins. A caution at the top, and a line in each section, say they're examples only and the reader must establish whether the licensing is right for them. The website's start page notes that this guide's code isn't in the Examples sample and doesn't change the libraries' licences. Questions on its wording are in the legal review log.

**Checked:** the solution builds in Debug and Release with no warnings. 5,832 tests: 5,500 passed, none failed, and 332 skipped, mostly those needing Docker, a printer or the end-to-end switch. The Windows integration tests ran on the local test queues. The two new end-to-end scenarios passed when run on their own.

**Next:** the owner reviews and commits the branch; CI runs the CUPS and `ippeveprinter` tests. One held sheet on the HP's queue when the owner says.

## 2026-12-09: ADR 0077's Windows spike

**Done** (owner: "Start the spike"), with a throwaway program outside the repository, on the local test queues and the Microsoft, XPS and ZDesigner drivers printing to files.

**Learned** (in full in [ADR 0077's "What the spike found"](decisions/0077-holding-releasing-and-restarting-jobs.md#what-the-spike-found-2026-12-09)):
- **A job paused straight after it starts stays held** when it goes to the queue's port. This held on the raw and GDI routes, and on 21 raw jobs, none of which reached the port until resumed. A priority set at the same point reads back as set.
- **With an output file, `EndDoc` and `EndDocPrinter` block until the job is released,** on both routes and on v3 and v4 drivers. So Windows must refuse `Hold` with `OutputFile`, or `SubmitAsync` would never return.
- **The queue's "print while spooling" didn't send an unpaused job early either,** so the race the spike was for wasn't seen.
- **A v4 driver to its own port is untried:** only the HP's queue has one.

**Next:** the owner decides on refusing `Hold` with `OutputFile` on Windows, and whether to try one held sheet on the HP's queue. Then the build.

## 2026-12-09: Holding, releasing and restarting jobs accepted (ADR 0077), and stage 0 planned

**Chosen** (owner: "Let's do both the documents stage 0 and Holding and releasing jobs (tier 2, item 7): hold, release, restart, print later and job priority. Put together a plan for review first"), on `feature/hold-and-release-jobs`. Owner's answers to the plan's questions:
- **Stage 0:** "Snippets only, any references to third party PDF options should state that it's for examples only and that they will need to establish whether the licencing is right for them." So the guide's code isn't compiled in the Examples sample, and the guide adds no package references.
- **Print later:** "Hold indefinitely and release."
- **Restart:** "Yes, include restart."
- **Changing a queued job's priority:** "Yes, include it."

**Drafted** (owner: "Draft ADR0077"): [ADR 0077](decisions/0077-holding-releasing-and-restarting-jobs.md), Proposed, with nine decisions:
- `HoldAsync`, `ReleaseAsync`, `RestartAsync` and `SetPriorityAsync` on `IPrintJob`, each giving `bool` as `CancelAsync` does;
- `PrintOptions.Hold`, refused unless the printer can release what it holds;
- `PrintOptions.Priority`, 1 to 100 on IPP's scale;
- restart under the same ID, where the print system still has the document;
- three `PrinterCapabilities` properties;
- `ipp:job-priority` no longer a vendor option, and `ipp:job-hold-until` kept for its times of day;
- spans in the catalog;
- tests, samples and docs;
- a Windows spike first, to show that a job paused straight after it starts never reaches the printer.

**Learned:**
- SharpIppNext 5.0.3 models Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes; `IIppClient` has none yet.
- IPP printers already show `ipp:job-hold-until` and `ipp:job-priority` as vendor options.
- `IppPrinter` already reads `operations-supported`, for Validate-Job.
- Windows declares `SetJob` and `JOB_INFO_1.Priority`, and maps a paused job to `Held`.
- A queue sending PDFs over IPP already hands the queue a job its IPP printer can't do (`FindUnsupported`), which held and prioritised jobs can use.
- RFC 8011 deprecates Restart-Job, but CUPS supports it while it keeps a job's files.
- The spooler's default priority is usually 1, the lowest, where IPP's is 50, so the guide must say so.

**Accepted** (owner: "Accept ADR 0077"), with D1 to D9 as recommended.

**Next:** ADR 0077's Windows spike on `feature/hold-and-release-jobs`: a job paused straight after `StartDocPrinter` and `StartDoc`, on a queue that starts printing immediately, must not reach the port's file until released. Then the build. Stage 0's guide, written as snippets, with each library's licence left to the reader to check.

## 2026-12-08: The samples under MIT-0 (ADR 0075)

**Done** (owner: "Accept, use MIT-0", then "Branch created, build"), on `feature/samples-licence`, as [ADR 0075](decisions/0075-mit-0-licence-for-the-samples.md) decided:
- **`samples/LICENSE`:** the MIT No Attribution licence, after a note on what it covers: the samples, and the guides' code, which is from the Examples. It says Latiprimere's packages stay under Latiprimere's licence, and that the logo in `samples/Latiprimere.Demo/Assets` and the name aren't covered.
- **A copy in each of the five sample projects' folders.** `samples/Directory.Build.props` fails a sample's build when its copy is missing or differs, so a new sample project can't be added without one. Checked both ways on the CLI sample.
- **The demo's builds** carry the demo's licence as `LICENSE-DEMO.txt` beside `LICENSE.txt`, and `README.txt` says which covers what. `publish-demo.sh` knows the new file.
- **Docs:** the README's Licence section, CONTRIBUTING, the demo's README, the website's start page, the changelog, ADR 0015, and the legal review log.

**Next:** the owner reviews and commits. The questions on marking, the implied licence, the demo's builds and the logo go to the lawyer with the rest of the log.

## 2026-12-08: Third-party notices in every package

**Done** (owner: "add in a THIRD-PARTY-NOTICES file so that the third party packages such as PDFium and ippsharp have their licences properly distributed with the Latiprimere packages"), on `feature/preview-without-ui-framework`:
- **`THIRD-PARTY-NOTICES.txt`** at the repository root, packed beside `LICENSE` in every package (`src/Directory.Build.props`). It names:
  - the Microsoft.Extensions packages, SharpIppNext and Tmds.MDns, under MIT, with their copyright lines;
  - PDFium, with the texts its release ships.
- **PDFium's texts** are copied by `tools/releasing/update-pdfium-notices.sh` from the pdfium-binaries release that the PDFium packages are built from, `chromium/8193`.
  - It reads the archives for Windows, Linux and macOS and stops if their licences differ.
  - It writes the texts into the packages' notices and into the demo's, which only linked to them before, at an older release, `chromium/8179`.
  - It was checked to change nothing when run a second time.
- **CI** fails if the notices aren't for the PDFium version in `Directory.Packages.props`, so a Dependabot update of PDFium waits for the texts to be copied again. It also fails if a package lacks `LICENSE` or the notices.
- **Docs:** the README, the package readme, CONTRIBUTING's dependency rule, the changelog, the Dependabot config, and questions in the legal review log.

**Learned:**
- The PDFium packages carry no licence text. Their release's archives do, in `licenses/`: PDFium's, the build's own (MIT, although the packages say Apache-2.0), and those of 15 libraries built into PDFium. The archives for the three platforms hold the same set. The Windows DLL in the release is byte for byte the one in the package.
- Latiprimere's own packages contain no third-party code. They only reference these packages.

**Next:** the owner reviews and commits with the preview's work. The questions go to the lawyer with the rest of the log.

## 2026-12-08: Preview without a UI framework built (ADR 0074)

**Built** (owner: "Branch created, build"), on `feature/preview-without-ui-framework`, as ADR 0074 decided:
- **The package,** `Latiprimere.Preview`: `PrintPreview.OpenAsync` with a printer or capabilities, `PreviewDocument` as an `IRasterDocument` with `RenderPage`, `IsPrinted` and `GetPrinterMargins`, `PreviewImage` with its own PNG writer, `AddLatiprimerePreview`, and a span for opening. `Latiprimere.Ipp`'s `RasterDocumentEncoder.Layout` became `PagePlacement`, which both use.
- **Tests:** 156, 78 on each of .NET 10 and 11, among them twelve jobs compared pixel for pixel with the PWG raster `Latiprimere.Ipp` writes.
- **Wiring:** the solution, the packaged-mode versions, the Native AOT check, the API reference, the package readme, the installation page and CONTRIBUTING.md.
- **End-to-end:** `preview.pages.match-the-printout`, a PDF, text and a PNG previewed and printed to the scripted printer as PWG raster at 600 dpi, every pixel the same; `samples.examples.previewing-a-print`; and `samples.cli.ipp-printer` with the CLI's `preview` command.
- **Samples:** the CLI's `preview <printer-id> <file> <folder>`, tried by hand on Microsoft Print to PDF; the Examples sample's PDF, text, bands and web endpoint; the demo's Print tab previewing with the package, `TextPreviewLayout` and the copied image rule removed, and ADR 0068's coverage table; 332 demo tests passing, fewer than 339 as the tests of the removed layout went with it.
- **Docs:** the new guide, [Previewing a print](site/guides/previewing-a-print.md); the API reference; the changelog; plan.md; and ADR 0074's "What building found".

**Learned** (in full in the ADR):
- PDFium smooths text a hair differently depending on where a band starts, so a whole page and the same page in bands differ in under 0.02% of pixels at 600 dpi, along text edges. Drawn in the bands printing uses, the preview is the printout to the pixel.
- The public API analysers allow no optional parameters on two overloads, so both `OpenAsync` overloads take options and a token.
- The printer's margins are per page, as pages may be shown on paper lying different ways. The demo had turned them the wrong way for landscape.
- Windows' `PageLayout.Fit` stays: it doesn't turn pages, as the driver does, so `PagePlacement` isn't a drop-in. The arithmetic is the same.
- The demo's preview of an image or text now needs PDFium.

**Next:** the owner reviews and commits; the API is reviewed in the PR.

## 2026-12-08: Preview without a UI framework accepted (ADR 0074)

**Chosen** as the next item (owner: "Let's take a look at what else we can develop while we're waiting for the law firm", then "Preview, draft the ADR"): plan.md's "Preview without a UI framework". The plan puts it before the UI add-ons, which use it; it needs no HP, Mac or lawyer; and its API is best reviewed before 1.0.

**Drafted:** [ADR 0074](decisions/0074-preview-without-a-ui-framework.md), Proposed, with twelve decisions: a `Latiprimere.Preview` package that uses `Latiprimere.Ipp`'s layout through its internals, as `Latiprimere.Windows` does, rather than a copy; the preview public and the converter to PDF kept internal; `PrintPreview.OpenAsync` with capabilities or a printer, needing PDFium for every format; each page the paper with the document placed by printing's own rules, shown upright, every page with `IsPrinted` for the ranges, in grey or black and white as the job prints; the documentation saying where it is exact and where close, with no flag; `PreviewDocument` as an `IRasterDocument`, with whole pages up to 64 MiB and PNG output; raw content refused; PDFium's limits and one-at-a-time rendering noted for servers; a span for opening; a test comparing the preview with the PWG raster pixel for pixel; a guide, the CLI's `preview` command, the Examples sample and the demo's Print tab; built now.

**Learned:**
- PDF pages are placed on paper by the same rule in two places, `RasterDocumentEncoder.Layout` and Windows' `PageLayout.Fit`; the ADR moves the first into a class of its own for the preview.
- Images and text reach a page only through a PDF, and Latiprimere has no JPEG decoder or font rasteriser, so even their preview needs PDFium.
- Who lays a document out differs by print system: Latiprimere on Windows and for what direct IPP converts; CUPS, or the printer, otherwise. So the preview is exact for the first and close for the rest.
- The demo's preview copies Latiprimere's rules, and ADR 0068 said it would use this preview once it exists.

**Accepted** (owner: "Accept ADR 0074"), with D1 to D12 as recommended.

**Next:** built on a branch the owner creates.

## 2026-12-08: A print system for printers on port 9100 built (ADR 0073)

**Built** (owner: "Branch created, build"), on `feature/app-socket`, as ADR 0073 decided:
- **The package,** `Latiprimere.AppSocket`: `AddLatiprimereAppSocket` and `AppSocketPrintSystemFactory.Create`, `AppSocketOptions` and `AppSocketPrinterSettings`, with direct IPP's connection code compiled in. Printers by `socket://` address; one connection per printer at a time; refused connections retried for `BusyRetryDuration`; a stall guard; a clean close; jobs `Completed` once sent, the last 100 finished kept in memory; status from a connection check.
- **The scripted socket printer** in `Latiprimere.Testing`, and 154 tests, 77 on each of .NET 10 and 11, passing three runs in a row.
- **Wiring:** the solution, the packaged-mode versions, the Native AOT check, the API reference, the package readme, the installation page and CONTRIBUTING.md.
- **End-to-end:** three `appsocket.*` scenarios (a built label and receipt byte for byte, a busy printer, one job at a time) and `samples.examples.printers-on-port-9100`, passing on net10.0 and net11.0.
- **Samples:** the CLI sample's `LATIPRIMERE_SOCKET_PRINTERS`, tried by hand against a listener; the Examples sample's `socket-label`; the demo's Settings page, with every AppSocket option, and ADR 0068's coverage table; 339 demo tests passing.
- **Docs:** the new guide, [Printers on port 9100](site/guides/printers-on-port-9100.md); the labels and receipts guide pointing to it; the changelog; plan.md; and ADR 0073's "What building found".

**Learned** (in full in the ADR):
- Status throws `PrintException` for a printer that can't be reached, as IPP's does; the default watch turns that into `Unknown` with why, and the health check into unhealthy. A refusal, which may be a printer busy with another computer, is `Unknown`, as D7 decided, so the health check says degraded.
- Reviewed (owner: "Review the changes … and report back", then "Yes, fix them"): the status check now waits its turn behind jobs, so it can't take a printer's one connection from a job of ours; a refusal is `Unknown` rather than an error; a test that could cancel before its connection was recorded, and failed once in a full run, now waits for the connection; `UploadStallTimeout` takes `Timeout.InfiniteTimeSpan`, as IPP's does; the guide no longer promises a job is never printed twice, or that a slow printer is never cut short. Left as found: printers that never close the connection hold it for `CloseTimeout` after each job, to be seen on paper; and at 256 printers looked up by address, every idle one is dropped at once.
- A small job reset straight after the connection is accepted can't be told from one sent and closed, so only refusals are retried in the tests.
- How a cancelled job's connection ends, reset or close, depends on the platform.
- The options take IPP's names, `BusyRetryDuration` and `UploadStallTimeout`, and the CLI an environment variable, as it does for IPP.

**Next:** the owner reviews and commits; the API is reviewed in the PR. Tried on paper when a Zebra and a receipt printer are on hand.

## 2026-12-08: A print system for printers on port 9100 accepted (ADR 0073)

**Chosen** as the next item (owner: "Look at the plan and progress and let's pick the next item on the roadmap"): the capability review's "Raw connections without IPP". It completes the ZPL and ESC/POS builders, merged as #63, as many label and receipt printers take raw data on port 9100 and nothing else; it is a new package, so the core's API waits for the sign-off untouched; and it can be tested with a TCP listener, needing no HP or Mac.

**Drafted** (owner: "Draft the ADR"): [ADR 0073](decisions/0073-appsocket-print-system.md), Proposed, with eleven decisions: a `Latiprimere.AppSocket` package referencing only the abstractions, with direct IPP's connection code compiled in; printers configured by `socket://` address, which is also their identifier, and no discovery; raw content only; `JobName` the only option applied; one connection per printer at a time, refused connections retried for 2 minutes, a stall timeout, and a clean close as CUPS's `socket` backend does; jobs `Completed` once sent, remembered in memory; status from a connection opened and closed, so the health check works; a scripted socket printer for tests; docs, samples and the demo's Settings page; built now.

**Learned:**
- The protocol has no status, queue, cancel or capabilities, and many printers take one connection at a time.
- Closing with a reset can lose bytes the printer hasn't read; CUPS shuts down sending and waits for the printer to close.
- `_pdl-datastream._tcp` discovery would mostly list printers direct IPP already lists, and miss the label and receipt printers this is for.
- The health check needs `Idle` or `Processing`, so a print system that never connects for status would always be degraded.
- progress.md and plan.md still had ADR 0072's builders as uncommitted; they were merged as #63.
- A question about naming "JetDirect" is added to the legal review log.

**Accepted** (owner: "Accept ADR 0073"), with D1 to D11 as recommended.

**Next:** ADR 0073 built, on a branch the owner creates: the package, the scripted socket printer and their tests first, then the docs, samples and the demo's Settings page.

## 2026-12-07: ZPL and ESC/POS builders built (ADR 0072)

**Built** (owner: "Branch created, build"), on `feature/zpl-esc-pos-builders`: a new package, `Latiprimere.Documents.Commands`, with `ZplLabel`, `EscPosReceipt`, `MonochromeImage` and their settings and options, its PublicAPI files and its tests. `Latiprimere.Ipp`'s PNG decoder is split so its row decoding, in a new `PngRows`, compiles into the package too, and the decoder's messages moved to `ImageMessages.resx`. The package is registered in the solution, the packaged-mode versions, CONTRIBUTING.md, the installation page, the package readme, the API reference and the Native AOT check. Docs: the labels and receipts guide rewritten with the builders first and the hand-written commands under "Without the builders"; the API reference; the changelog; plan.md. Samples: the Examples print a built label, a built receipt and a receipt with a logo, keeping the hand-written two as `hand-label` and `hand-receipt`; the demo's raw samples are built with the package.

**Tested:** no warnings in Debug and Release. 5,258 tests, 4,949 pass and 308 are skipped (each run on both frameworks); 218 of them the package's own, one the demo's. One failed: `GivenRawDataWhenPrintedToFilePortPrinterThenFileReceivesTheSameBytes`, a Windows spooler test this branch doesn't touch, whose job sometimes ends Canceled; run alone three times it passed twice. A new end-to-end scenario, `ipp.submission.built-label-and-receipt`, passes against the scripted printer.

**Learned:** in [ADR 0072's "What building found"](decisions/0072-zpl-and-esc-pos-builders.md#what-building-found-2026-12-07). Mainly: the PNG decoder is shared by splitting it rather than making it public; the code page provider is part of the runtime, so no extra package; and the demo's existing raw samples became the builders' page, rather than a new one.

**Fixed** (owner: "Just fix it in the current branch"): the full run's one failure, `GivenRawDataWhenPrintedToFilePortPrinterThenFileReceivesTheSameBytes`, was a bug in the library. The spooler marks a finished job printed and being deleted (`0x0094`, then `0x0084`) for up to about 60 ms as it removes it, and `WindowsJobStatusMapper` checked deleting before printed, so a poll in that moment reported `Canceled`. Found by polling the Raw queue with `EnumJobs` about 6,000 times a second through 16 jobs, all of which passed through that state, and 7 were reported `Canceled`. Printed and complete are now checked first; four flag combinations are added to the mapper's tests. All 1,056 Windows tests pass, and the flaky test 20 times out of 20 on both frameworks.

**Next:** the owner reviews and commits the branch, with the API reviewed in its PR.

## 2026-12-07: ZPL and ESC/POS builders accepted (ADR 0072)

**Chosen** as the next item (owner: "Update the progress and plan docs and identify the next item to build"): ADR 0053's stage 1. It answers the developer behind ADR 0071, as raw ZPL is still the best route for a Zebra; ADR 0053 puts it first; it needs no HP or Mac; and it is a separate package, so the core's API waits for the sign-off untouched.

**Drafted** (owner: "Draft the ADR"): [ADR 0072](decisions/0072-zpl-and-esc-pos-builders.md), Proposed, with nine decisions: `ZplLabel` and `EscPosReceipt` builders, placing things in dots and ending as `PrintContent`; what each language's builder has, and leaves for later; `MonochromeImage` from PNGs, grey pixels or packed rows, thresholded or dithered; barcode and text data checked when a method is called; one package, `Latiprimere.Documents.Commands`, released with the core; tests byte for byte against the manuals, with images decoded apart from the encoder; docs, samples and a demo page; built now.

**Learned:**
- In ZPL, `^` and `~` in a field's data start commands, so every field is escaped with `^FH`; UTF-8 needs `^CI28`.
- Most ESC/POS printers have no UTF-8, so text is encoded in the code page chosen with `ESC t`, and a character outside it is an error rather than a `?`.
- `Latiprimere.Ipp` already has a PNG decoder and 1-bit packing; there's no JPEG decoder, so images come from PNGs.
- No printer on hand speaks either language, so paper checks wait for a Zebra and a receipt printer.
- A question about naming other makers' marks (ZPL, ESC/POS) is added to the legal review log.

**Accepted** (owner: "Accept ADR 0072"), with D1 to D9 as recommended.

**Next:** ADR 0072 built, on a branch the owner creates: the package and its tests first, then the guide, samples and the demo page.

## 2026-12-07: A review of ADR 0070's and ADR 0071's code

**Reviewed** (owner: "Run a sweep for potential bugs, security, performance issues etc introduced"), the branch's committed queue listing and the uncommitted vector route; six findings. **Fixed** (owner: "Yes, fix them"), on the same branch:
- **IPP's job listing could list a job twice,** when it finished between the two Get-Jobs requests. It is now listed once, as unfinished.
- **A printer that ignores `limit` could lose its newest finished jobs:** the list was cut in the printer's order before it was sorted. Finished jobs are now sorted newest first, then cut.
- **A printer that refuses `my-jobs` was asked with it twice,** once for each kind of job. The second request goes without it.
- **The vector route left colour to the driver** for monochrome and bi-level jobs, though some drivers ignore it (ADR 0054). `IPdfPageDrawer.DrawPage` takes a `grayscale` argument, PDFium's `FPDF_GRAYSCALE`, set whenever the page's pixels would have been grey.
- **A page drawn as vectors can't be stopped, and holds PDFium's lock meanwhile,** so one crafted PDF holds up every PDF in the process. No check can tell beforehand how long a page takes, so the option, the interface, the guide and the changelog say to use `Vector` for trusted PDFs and keep `Raster` for uploads.
- **`FPDF_RenderPage` reports no errors;** the interface's docs say content PDFium can't draw is left out.

**Tested:** no warnings in Debug and Release; 4,731 tests pass, none fail, seven of them new (each run on both frameworks).

**Learned:** in both ADRs' "What building found". Mainly: PDFium's `FPDF_GRAYSCALE` works when drawing onto a device context, as a test in memory shows.

**Next:** the owner reviews and commits the branch. Then [ADR 0053](decisions/0053-document-generation-companion.md)'s stage 1, the ZPL and ESC/POS builders, as the next item: an ADR for the builders' API first.

## 2026-12-07: Vector PDF printing on Windows built (ADR 0071)

**Built** (owner: "Build it"), on `feature/vector-pdf-printing-on-windows`: `IPdfPageDrawer` in the abstractions, which PDFium's documents implement through `FPDF_RenderPage` in its EMF print mode; `WindowsOptions.PdfRendering` with `WindowsPdfRendering.Raster`, the default, and `Vector`; the GDI printer drawing each page through the document when it is set, and logging once when the rasteriser can't. The demo's Settings page has the option; the Examples sample registers it. Docs: a "Drawing pages as vectors" section in "CUPS servers and the Windows spooler", a note in the labels guide, the changelog, the API reference and plan.md.

**Learned:** in [ADR 0071's "What building found"](decisions/0071-vector-pdf-printing-on-windows.md#what-building-found-2026-12-07). Mainly: the route fits inside the existing GDI printer; PDFium's render timeout can't apply to drawing onto a device context.

**Next:** the owner reviews and commits the branch.

## 2026-12-07: ADR 0071's spike

**Done** (owner: "Branch created and driver installed, start the spike"), on `feature/vector-pdf-printing-on-windows`, with a throwaway program outside the repository: the same PDFs printed through the raster route and through PDFium drawing to the printer's device context, on Microsoft Print to PDF, the HP ENVY's class driver (to files, then on paper by the owner: "Those prints for the HP printed absolutely fine and clear") and the ZDesigner ZD421 203 dpi driver on a FILE: port.

**Learned:** in [ADR 0071's "What the spike found"](decisions/0071-vector-pdf-printing-on-windows.md#what-the-spike-found-2026-12-07). Mainly:
- The vector route is faster and uses a quarter of the memory, but draws text as outlines, so Microsoft Print to PDF still gives no searchable text, and text-heavy jobs grow.
- The Zebra driver sends one bitmap whatever it is given. Bars came out the same on every route; small type was best on the raster route with `BiLevel`, and broken on the vector route. A vector route wouldn't have helped the developer who asked.
- `BiLevel` turns half grey white; the labels guide now says so.

**Next:** ADR 0071 built on the same branch, with raster the default.

## 2026-12-07: Why labels print as dots, and vector printing on Windows accepted (ADR 0071)

**Asked** (owner, passing on a developer's question after the announcement): why PDFs print as bitmaps on Windows, with no vectors. A PDF they printed to a Zebra looked poor as a bitmap, so they moved to ZPL. Owner: "Do both", the guide section and the ADR.

**Written:** a "Why a PDF label is printed as dots" section in the labels guide: only the Windows spooler path is always raster; a thermal printer prints dots whatever it is sent; Latiprimere renders at the printer's resolution, with `BiLevel` for no dithering and no scaling of a page that fits; raw ZPL is still best where it can be generated. Drafted [ADR 0071](decisions/0071-vector-pdf-printing-on-windows.md), Proposed: a vector route through PDFium's `FPDF_RenderPage`, chosen by `WindowsOptions.PdfRendering`, with raster the default and a spike first.

**Learned:**
- The PDFium build Latiprimere ships exports `FPDF_RenderPage` and `FPDF_SetPrintMode` on Windows, so a vector route needs no other renderer.
- The Windows adapter knows PDFium only through band rendering, so drawing to a device context needs a new contract (ADR 0071, D3).
- `BiLevel`'s promise of no dithering needs pixels, so it holds only on the raster route.

**Accepted** (owner: "Accept ADR 0071"), with D1 to D7 as recommended.

**Next:** ADR 0071's spike, on a branch the owner creates, with the ZDesigner driver installed on a FILE: port.

## 2026-12-07: A printer's queue of jobs built (ADR 0070)

**Built** (owner: "Branch created, build") on `feature/printer-job-queue`: `IPrinter.GetJobsAsync`, `PrintJobInfo` and `PrintJobQuery` in the abstractions; Get-Jobs for CUPS and network printers; `EnumJobs` for Windows, with the IPP printer's jobs added when `PrintPdfOverIpp` is on; the catalog's `latiprimere.printer.get_jobs` span; the CLI sample's `jobs` command, the Examples sample's `queue`, and a queue on the demo's Jobs page. Docs: a "List a printer's queue" section in the Print options guide, the changelog, ADR 0068's coverage, the API reference and plan.md.

**Tested:** the solution builds with no warnings in Debug and Release; 4,657 tests pass, none fail. The Windows integration tests, two of them new, pass on the local test queues; the CUPS and IPP Everywhere ones, three new, need the containers, so run only in CI.

**Learned:** in [ADR 0070's "What building found"](decisions/0070-a-printers-queue-of-jobs.md#what-building-found-2026-12-07). Mainly: printers don't sort finished jobs, so Latiprimere reads up to 1,000 and sorts them itself; a refused `my-jobs` is filtered locally; and the reference generator writes LF, which shows every page as changed on Windows.

**Next:** the owner reviews and commits the branch, and CI runs the CUPS and IPP tests.

## 2026-12-07: A printer's queue of jobs accepted (ADR 0070)

**Decided** (owner: "Draft the ADR"), as the next item while the licence is with the lawyers: the capability review's "A printer's queue of jobs", chosen as it is a small addition to the core API, which can be reviewed with the rest before 1.0, fills a gap the demo's Jobs page shows, and needs no HP.

**Drafted, then accepted** (owner: "Accept ADR 0070"): [ADR 0070](decisions/0070-a-printers-queue-of-jobs.md), with all eight decisions as recommended: `IPrinter.GetJobsAsync` giving `PrintJobInfo` descriptions, each with the same `PrintJobStatus` a job's own read gives; everyone's jobs by default, with only what the print system shows; unfinished jobs in the order they'll print, and finished ones on request; at most 100 by default, and 1,000; a Windows queue's IPP printer's jobs merged in with `PrintPdfOverIpp` on; a span in the catalog's layer; built now.

**Learned:**
- SharpIppNext 5.0.3 models Get-Jobs, with `which-jobs`, `my-jobs` and `first-index`; `IIppClient` doesn't have it yet.
- `which-jobs` takes one value, so unfinished and finished jobs take two requests.
- `JOB_INFO_1`, already read for one Windows job, has the owner, document name, time submitted and position a listing needs.
- PDFs a Windows queue sends over IPP never reach the spooler, so the spooler alone wouldn't list them.
- progress.md still had DA-7 as uncommitted; it was merged as #58.

**Next:** ADR 0070 built, on a branch the owner creates.

---

## 2026-12-03: The demo app's publishing built (DA-7)

**Decided** (owner: "Build DA-7").

**Built** (uncommitted, on `feature/da-7-publishing-native-aot-docs`):
- **Native AOT in the demo's project,** with the symbols and XML documentation left out of a published build, and a readme, Latiprimere's licence and `THIRD-PARTY-NOTICES.txt` put in.
- **The start-up check:** `--startup-check` starts the demo with its settings in a temporary folder, opens each page, and exits with 0, or with 1 and the reason.
- **`tools/demo-publishing/publish-demo.sh <rid> [--startup-check]`:** publishes one target, fails on any trimming or AOT warning or a native library the notices don't name, packs it (a zip on Windows, a `.tar.gz` on Linux, an ad hoc signed `Latiprimere Demo.app` in a zip on macOS), and starts it with the check.
- **CI:** `demo.yml` builds the six targets on their own runners from `main`, by hand, and in a pull request that changes how the demo is published, keeping them 7 days; `build.yml` checks each runner's own target in every pull request, and ShellCheck covers the script.
- **The notices,** from the packages' own licence and notice files, with the Inter typeface and PDFium linked to where their licences are.
- **Docs:** the demo's README (the downloads, starting each, publishing one), CONTRIBUTING, the root README, the changelog and plan.md.
- **Tests:** 328 in the demo's tests, 4 more than DA-6, for the check opening every page, a page that fails, and an exception nothing handled.

**Found:** see ADR 0068's "What building found":
- A publish carried about 260 MB of symbols and documentation.
- Clearing the selected page has the tabs choose the first again, so the check closes the last page instead.
- The script's time limit held its output open for five minutes.
- The macOS bundle's libraries need signing one by one.
- GitHub zips each artifact again.
- The Inter typeface is under the OFL, and the PDFium packages carry no licence file: both added to the private question about ready-built copies.

**Checked:**
- The whole solution builds with no warnings in Release, and the demo's tests pass three runs in a row in Debug and Release.
- The `win-x64` build published, packed and started by the script, every page opening: 68 MB, a 27.8 MB zip.
- The notices check failed when `pdfium.dll` was taken out of the notices.
- Not tried here: the Linux, macOS and arm64 builds, which only CI can build.

**Next:** the owner commits, and opens the pull request, whose Demo app run is the first try of the other five targets.

---

## 2026-12-03: The demo app's publishing designed (DA-7)

**Decided** (owner: "Use recommendations"): DA-7's design, written into ADR 0068 as "DA-7 in detail". The demo is built with Native AOT for all six targets, by a workflow of its own on each target's own runner, and started there by itself. Each download carries its licences, and the docs say where the builds are and how to start them.

**Learned:**
- The demo publishes with Native AOT on `win-x64` with no trimming or AOT warning, and runs natively: listing, capabilities, settings and a health check. It is about 71 MB without the PDBs and XML documentation.
- Publishing needs `--framework net10.0`, as the demo's one framework is set in `TargetFrameworks`.
- `actions/upload-artifact` drops the executable bit, so Linux and macOS builds are packed before they are uploaded.
- The repository is public, so GitHub's arm64 runners are free.
- The Windows build carries ANGLE (`av_libglesv2.dll`), which the private question about ready-built copies didn't list; it does now.

**Decided on the six questions:**
1. Native AOT for all six targets, failing on any trimming or AOT warning.
2. `demo.yml` on pushes to `main` and by hand, a runner for each target, with the artifacts kept 7 days. In pull requests, each build job publishes the demo for its own runner and starts it.
3. A zip on Windows, a `.tar.gz` on Linux, and an ad hoc signed `.app` on macOS.
4. `LICENSE`, `THIRD-PARTY-NOTICES.txt` and a short readme in each download, with CI checking that every native library is named in the notices.
5. A `--startup-check` switch that opens each page and exits, run on every target.
6. The demo's README, CONTRIBUTING, the root README and the changelog; no website page until the builds are attached to releases.

**Next:** DA-7 built, once the owner says, on `feature/da-7-publishing-native-aot-docs`.

---

## 2026-12-03: The demo app's Diagnostics page built (DA-6)

**Decided** (owner: "Build DA-6").

**Built** (uncommitted, on `feature/da-6-diagnostics`):
- **The Diagnostics page,** with four tabs:
  - **Logs:** filtered by the lowest level, by category and by text.
  - **Traces:** a list of spans, with the chosen one's tags and events beside it.
  - **Metrics:** a row for each instrument and set of tags.
  - **Health:** Latiprimere's health check for a printer picked on the page.
  - Each tab but Health has Clear, and each has Copy and, but Health, "Copy all shown". The page reads what was collected every quarter of a second while it is open.
- **The collectors,** registered in the demo's host from start-up:
  - A log provider, with Debug and up kept for `Latiprimere` categories and Warning and up for the rest.
  - An `ActivityListener` and a `MeterListener` on `LatiprimereTelemetry.Name`.
  - The last 1,000 entries and 500 spans are kept, with the dropped ones counted.
- **The health check** runs in a throwaway container, through `HealthCheckService` and `AddLatiprimerePrinter`, with a 10-second timeout, without disposing the catalog.
- **Removed:** the placeholder page, which Diagnostics was the last to use.
- **Tests:** 324 in the demo's tests, 35 more than DA-5. They include a job printed through Latiprimere's own catalog over fake print systems showing as its logs, spans, metrics and health, and the demo signed in to CUPS and IPP at dead addresses with no password in anything collected.

**Found:** see ADR 0068's "What building found":
- Metrics are a list, not a grid.
- Health has no filter.
- A health result stayed when another printer was picked; it is now cleared.
- The Health tab's listing is traced too.
- An instrument shows once the library has created it, so IPP's busy retries didn't show.
- A submit to Microsoft Print to PDF lasts while its save dialog is open.
- The chosen tab isn't kept between visits, as on the Printers page.

**Checked:**
- The demo and its tests build with no warnings in Debug and Release, and pass three runs in a row.
- By hand, logs, spans, metrics and health for jobs printed to "Latiprimere Raw", to ippeveprinter in Docker (with the format it was sent in, `application/pdf`, and IPP's own log) and to Microsoft Print to PDF.
- A failed submit's span, with its exception.
- The filter and Clear.
- Nothing went to the HP.

**Next:** the owner commits, then DA-7's review.

---

## 2026-12-03: The demo app's Diagnostics page designed (DA-6)

**Decided** (owner: "Use recommendations"): DA-6's design, written into ADR 0068 as "DA-6 in detail": a Diagnostics page with tabs for Logs, Traces, Metrics and Health, collected from start-up through the demo's own log provider, an `ActivityListener` and a `MeterListener` on `LatiprimereTelemetry.Name`, with no OpenTelemetry dependency; the health check run on request for a printer picked on the page.

**Learned:** the library traces five operations (listing, finding a printer, capabilities, submitting and cancelling), not status reads, details, identifying or `GetJobAsync`, so the page says which are traced. The demo's host has no log provider, so Latiprimere's logs went nowhere until now, and the default lowest level, Information, would drop its 12 Debug messages. `AddLatiprimerePrinter` fixes its printer ID when the services are built, so the demo builds a throwaway container for each check.

**Decided on the five questions:** collected from start-up, always, the last 1,000 log entries and 500 spans; Debug and up for `Latiprimere` categories, Warning and up for the rest; the health check for a printer picked on the page, starting at the Printers page's, through a throwaway container with a 10-second timeout; metrics as a table of totals and the submit duration's count, latest, average and longest; a text filter on each tab, with no link from the Jobs page.

**Next:** DA-6 built, once the owner says, on `feature/da-6-diagnostics`.

---

## 2026-12-02: The demo app's Settings page built (DA-5)

**Decided** (owner: "Build DA-5").

**Built** (uncommitted, on `feature/DA-5-settings-page`):
- **The Settings page:** a section for the print systems and the demo, then one each for CUPS, Windows, network printers (IPP) and PDFium, with every option of each, "Restore defaults" for each section, and one Apply and Revert. Apply checks the edits with the same configure code the print systems are built with. Only if every value is accepted does it save them and build the print systems again; otherwise each refusal is shown beside its field. Afterwards it lists printers once, to show which print systems are skipped and why.
- **The prompts,** over the main window:
  - **Trust a certificate,** at the printer's address or at any address, offered by a refused certificate on any page. For CUPS, it works through the demo's own callback, which records the fingerprint it refused.
  - **Sign in,** setting the print system's credentials. The password is kept for the session only.
  - **Add a printer,** by URI, from the Printers page.
- **Around it:** `SettingsChanges` (check, save, apply), the print systems' configure code callable on its own, the skipped print systems remembered from the last listing, and about 145 strings.
- **Tests:** 289 in the demo's tests, 65 more than DA-4, the Settings page and the prompts in the headless window test among them.

**Found:** see ADR 0068's "What building found":
- The sections are stacked on one page, not chosen from a list.
- The library's options aren't services, so the check runs the configure code on throwaway service collections.
- The page now shows the library's refusals and its own together.
- A refused certificate's fingerprint was given twice.
- The Settings page couldn't say what was skipped after Apply until the Printers page listed printers again.
- The HP speaks IPPS on port 443, not 631.
- A DA-4 test checked a moment too soon.

**Checked:**
- The demo and its tests build with no warnings in Debug and Release, and pass three runs in a row.
- By hand, with the virtual printers in Docker:
  - CUPS with encryption always, trusted from the prompt with the container's own fingerprint.
  - The Secure queue signed in to from the prompt, and its label received byte for byte.
  - `ippeveprinter` added by URI and chosen.
- By hand, on the HP over IPPS: its certificate trusted at its address, then its Overview and Capabilities read. Nothing went to the HP.

**Next:** the owner commits, then DA-6's review.

---

## 2026-12-02: The demo app's Settings page designed (DA-5)

**Decided** (owner: "Use recommendations"): DA-5's design, written into ADR 0068 as "DA-5 in detail": a Settings page with every option of CUPS, Windows, network printers and PDFium, and the demo's own poll interval, checked against the library's own options objects and applied by rebuilding the print systems; prompts over the main window to trust a printer's certificate, at its address or at any, and to sign in, with passwords kept for the session only; "Add a printer…" on the Printers page.

**Learned:** `CupsOptions` has no list of trusted fingerprints, only a callback, and a refused CUPS certificate comes back without its fingerprint, so trusting one needs the demo's own callback (decision 1). `PrintAuthenticationException` doesn't say which printer refused, so a password from the prompt sets the print system's credentials, not one printer's (decision 2). The CUPS print system works on Windows when a server is named, so the virtual printers' password-protected queue can be tried here, through Docker.

**Decided on the five questions:** a CUPS server's self-signed certificate trusted through the demo's own callback, which moves `CupsOptions.ServerCertificateValidationCallback` into the coverage table; a password from the prompt setting its print system's credentials, one printer's set on the Settings page by URI; trusting or signing in rebuilding the print systems, with no job sent again by itself; "Add a printer…" on the Printers page; one Apply and Revert for the whole page.

**Next:** DA-5 built, once the owner says, on `feature/DA-5-settings-page`.

---

## 2026-12-02: The demo app's Jobs page built (DA-4)

**Decided** (owner: "Build DA-4").

**Built** (uncommitted, on `feature/DA-4-jobs-page`):
- **The list:** the jobs printed from the Print tab, jobs found by their IDs and jobs from earlier runs, newest first, each marked by where it came from, with its printer, when, its state and pages printed; "Clear finished" removes and forgets the printed, cancelled, failed and no-longer-known.
- **Following:** every unfinished job followed with `PrintJobExtensions.WatchStatusAsync` while the page is open, stopped when it closes; a finished one isn't followed.
- **The job chosen:** its IDs, printer, state, the print system's message, reasons as keywords or, on Windows, that the spooler gives none, pages and when read; every status read, with what changed; Cancel (`CancelAsync`), Read again (`GetStatusAsync`), and what `GetFeature<IPrintJob>()` gives.
- **Find a job:** a printer from the catalog's listing and an ID, `GetPrinterAsync` then `GetJobAsync`; a job not known, a printer gone and a print system failing each explained.
- **Reconnecting:** after the print systems are rebuilt, every job looked up again by its printer and job IDs, shown as "Reconnecting…" meanwhile and as no longer known if it isn't found; at start-up, the last 20 jobs remembered in the settings listed and looked up the same way.
- **Tests:** 224 in the demo's tests, 36 more than DA-3, the Jobs page in the headless window test among them.

**Found:** in ADR 0068's "What building found": `IPrintJob` already carries its printer's ID, so `SessionJob` gains the print system's name instead, to say a Windows job gives no reasons; settings holding a list compare by reference, so the settings tests compare them by their contents; `GetFeature<IPrintJob>()` gives the catalog's own wrapper, `CatalogPrintJob`.

**Checked:** the demo and its tests build with no warnings in Debug and Release, and pass three runs in a row; on this machine, a job on the paused test queue found by its ID, followed, and cancelled from the page, leaving the queue empty; a printed job kept by "Latiprimere Retained" found as printed; an ID no queue knows explained; after a restart, both looked up again, the cancelled one as no longer known; "Clear finished" then emptied the list and the saved jobs. Nothing went to the HP.

**Next:** the owner commits, then DA-5's review.

---

## 2026-12-02: The demo app's Jobs page designed (DA-4)

**Decided** (owner: "Use recommendations except for third - call GetFeature for show"): DA-4's design, written into ADR 0068 as "DA-4 in detail": every unfinished job followed while the Jobs page is open; the last 20 jobs' IDs remembered between runs and looked up again at start-up with `GetJobAsync`; `IPrintJob.GetFeature<T>()` called for show, giving the job itself, as no print system offers a job feature yet; the Print tab keeping its last job.

**Learned:** since ADR 0043, a job's `StateMessage` already explains its most telling reason, so the page shows the job's own message rather than wording reason keywords itself. Jobs are polled every 500 ms by default where the print system can't say when they change.

**Next:** DA-4 built, once the owner says, on `feature/DA-4-jobs-page`.

---

## 2026-12-02: The demo app's Print tab built (DA-3)

**Decided** (owner: "Build DA-3").

**Built** (uncommitted, on `feature/da-three-print-tab`):
- **Content:** a PDF with its password, a JPEG, a PNG, text from a file in UTF-8, UTF-16, Windows-1252 or ISO-8859-1 or typed, and raw data from a file or a built-in ZPL label or ESC/POS receipt (embedded resources); picked or dropped; opened when printing, disposed once submitted; a warning for raw data and for a format the printer doesn't list.
- **Options:** every `PrintOptions` setting, each starting at the printer's default; lists the printer doesn't report offered in full and marked; settings the print system doesn't apply disabled with why; page ranges checked as typed; custom sizes against the ranges; borderless only where the paper's printable area allows it, asked of the printer where the capabilities don't say; vendor options edited by kind; print to file through a save dialog.
- **Preview:** PDF pages rendered by Latiprimere's own `IPdfRasterizer`, in grey for monochrome and thresholded without smoothing for black and white only; images placed by Latiprimere's rule; text laid out as Latiprimere lays it out; raw data as text with its other bytes in angle brackets; pages outside the ranges dimmed.
- **Printing:** `SubmitAsync` and `PrintTestPageAsync`; failures explained; the last job followed with `IPrintJob.WatchStatusAsync` until it ends, with Cancel; every job recorded in the session's list for DA-4.
- **Around it:** the print services hand out the rasteriser; `ISessionJobs`; file dialogs through Avalonia's storage provider; display names for `ScalingMode` and `PrintJobState`.
- **Tests:** 188 in the demo's tests, 79 more than DA-2, the Print tab in the headless window test among them.

**Found:** in ADR 0068's "What building found": two columns rather than three, so the preview has room; a document that would have been disposed while being submitted, caught in review; DA-2's Status tab saying it had a status before filling it in. And from Windows: text to a "Generic / Text Only" queue refused before anything is sent, Microsoft Print to PDF's own save dialog without a file to print to, and Windows moving its default printer to the one printed to last.

**Checked:** the solution builds with no warnings and its tests pass; on this machine, the ZPL sample printed to the raw test queue byte for byte, typed text to Microsoft Print to PDF, a three-page PDF previewed through PDFium, and a job on the paused test queue cancelled from the tab. Nothing went to the HP.

**Next:** the owner commits, then DA-4's review.

---

## 2026-12-02: The demo app's Print tab designed (DA-3)

**Decided** (owner: "Use recommendations"): DA-3's design, written into ADR 0068 as "DA-3 in detail": the print services hand out Latiprimere's own `IPdfRasterizer` for the preview, or none without PDFium; the last job stays on the Print tab, followed with Cancel, and goes into a list of the session's jobs for DA-4; a list the printer doesn't report offers every value Latiprimere knows, marked as not listed; files can be dropped as well as picked; a ZPL label and an ESC/POS receipt are built in as raw samples.

**Learned:** the catalog counts an option as set when it differs from `PrintOptions.Default`, so a form that starts every control at the printer's default never trips the refusal of settings a print system doesn't apply, and need disable only those in `AppliedOptions`.

**Next:** DA-3 built, once the owner says, on `feature/da-three-print-tab`.

---

## 2026-12-02: The demo app's Printers page built (DA-2)

**Decided** (owner: "Build DA-2").

**Built** (uncommitted, on `feature/demo-app-overview-status-capabilities`):
- **The list:** printers grouped by `PrintSystemName`, the default starred, each with its state; skipped print systems as banners; "No printers found", "No print system is available" and failures explained; the printer chosen last remembered (`LastPrinterId`), else the catalog's default, else the first; a printer gone since listing said so, and the list read again, once; the list read again when the print systems are rebuilt.
- **The printer:** a header with its state and whether it takes jobs, from `GetStatusAsync`, then following the Status tab; tabs for Overview, Status, Capabilities and Print (a placeholder until DA-3), each with its work cancelled when closed.
- **Overview:** the info with its ID to copy and print system; details, with web pages opened only as `http` and `https`, firmware, the 128-pixel icon fetched within limits (`HttpIconLoader`: no redirects, 1 MB, 5 seconds, decoded at 128 pixels wide), and Identify with the message's 127-byte limit checked as typed.
- **Status:** `WatchStatusAsync` at the default interval while open; reasons with their severity and plain words for the common ones; supplies as bars in their colours; the last 20 statuses with what changed.
- **Capabilities:** every list with defaults marked; paper sizes with margins and a drawing to scale, asking `GetPrintableAreaAsync` for a size the capabilities give no area for; custom ranges; "Check a size"; vendor options; the settings the print system applies; on Windows the queue and its driver's documents.
- **Shared:** `ActivatableViewModel`, `ICurrentSettings`, display names for every enum value, `ErrorPresenter`, `StateReasons`, the link opener and clipboard.
- **Tests:** 109 in the demo's tests, 76 more than DA-1: the list, the printer, each tab, the presentation pieces, the icon loader against a fake HTTP handler, and the window with fake printers on the headless platform.

**Found by running it,** in ADR 0068's "What building found": the window's tabs opened the Printers page before the print systems were built, which left an error above the list; Windows queues' capabilities give no printable areas, so the tab now asks for the chosen size; the margins needed a shorter form.

**Checked:** the solution builds with no warnings; the demo's 109 tests pass; the demo, run on this machine against its Windows queues, the HP's among them, shows the list, Overview, Status and Capabilities as designed. Not tried: icons, supplies and identifying, which need the HP over IPP (DA-5), and Linux and macOS, beyond CI's build and tests.

**Next:** the owner commits, then DA-3's review.

---

## 2026-12-02: The demo app's Printers page designed (DA-2), and which print system a printer belongs to

**Decided** (owner: "Use recommendations"): DA-2's design, written into ADR 0068 as "DA-2 in detail": printers grouped by print system, through a new library property rather than by reading IDs; icons fetched with limits; only the selected printer followed live; adding network printers and discovery left to DA-5; `GetPrintersAsync` not called separately.

**Learned:** `PrinterInfo` doesn't say which print system a printer belongs to, and its ID is opaque, so the approved layout's grouping needs the library. The catalog already knows each printer's print system, for its telemetry. `SkippedPrintSystem.PrintSystemName`'s documentation gives "Windows spooler" as an example, but the Windows print system calls itself "Windows".

**Planned:** [ADR 0069](decisions/0069-print-system-name-on-printer-info.md), proposed, with four decisions for the owner: `PrinterInfo.PrintSystemName`, a nullable string; the catalog setting it on every printer it gives, over anything a print system set; its values `IPrintSystem.Name`'s, "CUPS", "Windows" and "IPP", the same as skipped print systems and the telemetry tag, with their documentation saying they are shown to people; and the ID staying opaque.

**Decided** (owner: "Accept ADR 0069"): ADR 0069 accepted, D1 to D4 as recommended.

**Built** (owner: "Build it here"; uncommitted, on `feature/demo-app-overview-status-capabilities`):
- **Abstractions:** `PrinterInfo.PrintSystemName`; the documentation of `PrinterInfo.Id`, `IPrintSystem.Name` (now shown to people) and `SkippedPrintSystem.PrintSystemName` (its example now "Windows").
- **Catalog:** listings name each printer's print system, replacing any name a print system gave; `CatalogPrinter.Info` is the print system's info with the name, made once.
- **Tests:** six in `PrinterCatalogTests`: two print systems named, a skipped one matching no printer, a print system's own name replaced, a looked-up and a default printer named, a print system used directly naming none. `CatalogPrinterTests` checks the info is equal, not the same object. The end-to-end CLI scenario checks `list` names IPP.
- **Samples and docs:** the CLI's `list`; "Finding printers" and its example, with a repeated sentence fixed; the changelog; the API reference.

**Next:** DA-2, on the same branch.

---

## 2026-12-01: The demo app's skeleton (DA-1)

**Decided:** DA-1 as reviewed (owner: "Build DA-1"). Avalonia's build-time telemetry kept out of the build (owner: "Exclude the task"), added to ADR 0068's D1.

**Built** (uncommitted, on `feature/demo-app-skeleton`):
- **`samples/Latiprimere.Demo`:** Avalonia 12.2.1, `net10.0`, in the solution. A host with the demo's services; `PrintServices`, which builds Latiprimere's print systems in a container of their own from the settings and builds them again when they change; settings as JSON in the user's application data folder, saved in one move, an unreadable file renamed `settings.json.bad`; the window with a tab for each page, a notice and a status bar; each page with a cancellation token for while it is open; every string in `Resources/DemoStrings.resx`.
- **`samples/Latiprimere.Demo.Tests`:** 33 tests: the settings store, the paths, `PrintServices`, the pages, the window's view model, and the window itself on Avalonia's headless platform.
- **Build:** `samples/Directory.Build.props` sets the demo's framework and keeps `Avalonia.BuildServices`' telemetry task out; `.editorconfig` files drop the documentation rule for the demo only; CI sets `AVALONIA_TELEMETRY_OPTOUT`; Dependabot groups the Avalonia packages.
- **Docs:** the demo's README; CONTRIBUTING.md on the demo's documentation, Avalonia's telemetry and a place in the demo for every new public member; ADR 0068's D1 and what building found.

**Learned:** see ADR 0068's "What building found": `Avalonia.Headless.XUnit` doesn't run under xUnit v3 4.x, so the window test uses the headless session directly; source-generated JSON gives a missing `init` property `false`, not its default; a catalog with no print system throws when listing.

**Checked:** the solution builds in Release with no warnings; the demo's 33 tests pass on Windows; the demo starts on Windows and its window opens. Linux and macOS run in CI's build and tests; the Mac by hand later.

**Next:** the owner commits DA-1, then DA-2's review.

---

## 2026-12-01: A cross-platform demo app planned

**Asked** (owner): "a demo app that will implement as many features of Latiprimere as we can reasonably fit in - ideally all of them. It must be fully cross-platform and purely focus on printers and printing".

**Planned** (owner: "Use recommendations"): recorded in [ADR 0068](decisions/0068-demo-app.md), proposed. Avalonia 12 with CommunityToolkit.Mvvm and Microsoft.Extensions.Hosting, as `samples/Latiprimere.Demo`, with project references; `net10.0` only; warnings as errors, without required XML documentation; strings in resx; passwords in memory for the session only; no fake printer, the virtual printers instead; zipped self-contained builds for six targets, no installers; everything in scope. The ADR maps every public type to where the demo shows it, and splits the work into DA-1 to DA-7.

**Learned:** Avalonia 12.2.0 is the current stable release (23 November 2026). `IPdfRasterizer` is registered on every platform by `AddLatiprimerePdfium`, so PDF previews can use Latiprimere's own rendering everywhere. Text previews can't match the printout exactly until the plan's preview without a UI framework exists, as Latiprimere's text layout is internal.

**Legal:** two questions for the owner's private list: the licence and notices for ready-built copies, which bundle third-party components, and whether the Cyber Resilience Act treats them as a product of their own.

**Decided** (owner: "Accept all open points as recommended"): ADR 0068 accepted. The layout, print form and coverage table as drafted; the name "Latiprimere Demo"; builds as CI artifacts only until the redistribution question is answered; DA-1 to DA-7 in order, each reviewed before it starts.

**Next:** the owner's review of DA-1, the skeleton.

---

## 2026-12-01: Reverse orientations and more colour modes built

**Decided** (owner: "Proceed on the new branch"): ADR 0067 accepted as recommended, all five decisions.

**Built** (uncommitted, on `feature/reverse-orientations-more-colour-modes`):
- **Abstractions:** `PageOrientation.ReverseLandscape` (3) and `ReversePortrait` (4); `ColorMode.Auto` (3) and `BiLevel` (4), after the old values.
- **IPP and CUPS:** capabilities read orientations 5 and 6, `auto` as `Auto`, `bi-level` and `process-bi-level` as `BiLevel` and `Monochrome`, and `auto-monochrome` as `Monochrome`; the HP's default now reads `Auto`. Jobs send `orientation-requested` 5 and 6, and a monochrome, bi-level or auto job asks for `print-color-mode-supported` first, to send the keyword the printer takes.
- **Laying pages out:** images and text in a reverse orientation are written with the PDF's `/Rotate`; raster pages are turned a quarter clockwise or half way; bi-level is rendered without smoothing and thresholded at half grey; auto is rendered in colour.
- **Windows:** both reverse orientations and auto and bi-level listed; the DEVMODE set to the orientation's shape and the page drawn upside down; auto checks each page at 50 dpi and sets the colour with `ResetDC` between pages; bi-level thresholded before it is drawn.
- **Samples:** the CLI's `--color auto|bw` and `--orientation`; the test page names the new modes.
- **Tests:** IPP mapping both ways, the HP's and `ippeveprinter`'s captured capabilities, a label printer's, the keyword sent for what a printer lists (unit and through `IppPrinter`), raster turned clockwise and upside down, bi-level with no grey and no smoothing, `/Rotate` read back by PDFium, text and images turned, the DEVMODE values, and the page colour check.
- **Harness:** `ipp.raster.orientations`, `ipp.raster.bi-level`, `ipp.raster.auto-colour` and `windows.output.reverse-and-auto` (Microsoft Print to PDF), all passing; `manual.reverse-orientations` and `manual.auto-and-black-and-white` for the sign-off, added to releasing.md.
- **Docs:** the options guide's orientation and colour tables, the capabilities guide, the labels guide's bi-level and upside-down labels, network printers, the changelog and the API reference.

**Reviewed** (owner: "Fix all of them"): a sweep found nine issues, all fixed and recorded in ADR 0067's "What building found": a Windows queue's IPP route sending the new modes to a printer that can't do them; JPEGs to a printer that takes JPEG not turned; Windows images and text turned differently from PDFs on some drivers; the colour check's buffer unbounded; the colour modes asked for at every job, failing it when they couldn't be read; black and white not thresholded for colour-only raster; `ResetDC` not merged through the driver and failing the job; and a rasteriser that can't turn smoothing off failing black and white jobs. Monochrome now also goes as `process-monochrome` or `auto-monochrome` where a printer lists those and not `monochrome`. Tidied: `PageTurns` and `BiLevelRendering` hold what the IPP and Windows code share, and the one-argument `ToPrintColorMode` is gone.

**Learned:** PDFium honours `/Rotate` in both a page's size and its rendering, so turning a laid-out page needs only the one entry. Microsoft Print to PDF printed reverse portrait upside down, and reverse landscape as its landscape upside down, and auto's black page with no colour. Whether a real driver takes a change of colour between pages in one job is left to the sign-off.

**Next:** the owner commits and merges. Then the next item from plan.md's later work.

---

## 2026-12-01: Reverse orientations and more colour modes planned

**Planned** (owner: "Yes, draft it"): plan.md's tier 3, item 13, but for IPP notifications. Recorded in [ADR 0067](decisions/0067-reverse-orientations-and-more-colour-modes.md), proposed, with five decisions for the owner: `PageOrientation.ReverseLandscape` and `ReversePortrait`, sent over IPP and turned by Latiprimere itself where it lays pages out, Windows included; `ColorMode.Auto`, sent over IPP, and on Windows each page printed in colour or monochrome by its content; `ColorMode.BiLevel`, thresholded black and white for labels and barcodes; no other IPP modes yet; and the values numbered after the old ones, now.

**Learned:** the HP's default colour mode is `auto`, which Latiprimere reads as no default today, and it lists only portrait. The CUPS queues and `ippeveprinter` list all four orientations.

**Next:** the owner's decisions on ADR 0067.

---

## 2026-12-01: Supplies and alerts

**Planned** (owner: "Yes, draft it"): plan.md's tier 1, item 4, the last of tier 1. Recorded in [ADR 0066](decisions/0066-supplies-and-alerts.md), proposed, with seven decisions for the owner: supplies on `PrinterStatus` as `PrinterSupply` records (name, type keyword, level in percent, receptacle or not, colours); `printer-supply` read first and `marker-*` when a printer gives none, a malformed entry left out rather than failing the status; alerts left as `StateReasons`, with a guide, and `printer-alert` for later; Windows queues with an IPP route asking the network printer, kept a minute, and bidi (`\Printer.Consumables`) examined with tools/windows-queue-report before it is decided; a change in supplies counting as a change for the watches; and the health check giving supplies in its data without changing its status.

**Learned:** `ippeveprinter` reports `printer-supply` and `printer-supply-description` (a waste toner tank and black toner) but no `marker-*`. No capture from the HP includes either, so which it gives is for the sign-off. CUPS queues report `marker-*` only once a backend has, while printing a job, so their levels can be old.

**Decided** (owner: "I'd like everything to proceed without waiting for 1.0. I don't know how long it'll take to get the split license sorted and would like to have a fairly comprehensive product when the licence becomes available for commercial adoption"): ADR 0066 accepted, with D5 changed so Windows bidi is examined and built now. And for the plan: nothing waits for 1.0 any more. The later items and the documents companion are built now, each with its own ADR first, and released in previews; 1.0 waits only for the sign-off and the licence.

**Built** (uncommitted, on `feature/supplies-and-alerts`):
- **Abstractions:** `PrinterSupply`, compared by value with its colours in order, and `PrinterStatus.Supplies`. Watches report a change in supplies.
- **IPP and CUPS:** the status read asks for `printer-supply`, its descriptions and four `marker-*` attributes in the same request, as raw attributes; `IppPrinterSupplyMapper` reads `printer-supply` first, then `marker-*`, levels as percent, a malformed entry left out.
- **Windows:** `WindowsSupplyReader` asks the queue's IPP printer, then its driver through `IBidiSpl` (`BidiConsumables`, `BidiNative`), keeps the answer a minute, runs one read at a time and waits at most five seconds. `IWinSpool.GetConsumables`.
- **Health check:** supplies in the data, under `supplies`; the result unchanged.
- **Samples:** the CLI's `status` command; the Examples sample's `supplies`, which is the guide's example.
- **Tests:** 7 for reading supplies over IPP (21 cases), and 1 more for the IPP status read; 8 for Windows, one that an unexpected failure fails one status and isn't kept; 6 for `PrinterSupply` and the watch's comparison; 2 for the health check. 4,392 tests on .NET 10 and 11 on Windows, none failing, 296 skipped. The scripted printer reports supplies set by a scenario, and `ipp.printer-status.supplies` reads them and follows a level as it falls. It passes.
- **Docs:** "Supplies and alerts" in the guide "Print options and jobs", with the common alerts; the health check's data in its guide; the changelog; the API reference.

**Learned:** a Canon's WSD queue answers bidi's `\Printer.Consumables` with each cartridge's level, type, colour, model and whether it is installed; the HP's queue on Microsoft's class driver and Microsoft Print to PDF give none. SharpIppNext reads octet strings as its own `OctetString`, which only the scenario against the scripted printer caught. Recorded in ADR 0066, "What building found".

---

## 2026-12-01: Tracing, metrics and health checks

**Planned** (owner: "Draft the ADR for tracing and metrics"): plan.md's tier 1, item 5. Recorded in [ADR 0065](decisions/0065-tracing-and-metrics.md), proposed, with six decisions for the owner: the catalog's layer owns the spans and job metrics, with the adapters adding retries and routes to the current span; one `ActivitySource` and `Meter`, both named `Latiprimere`; spans for listing, lookup, capabilities, submission and cancellation, not status reads; four instruments, without printer IDs; the health check later; and into 1.0.

**Learned:** `HttpClient` emits its own spans and metrics, so the IPP and CUPS requests appear beneath a submission's span without more work.

ADR 0065 accepted (owner: "Let's build all of these now and not wait for 1.0"), with D5 changed: the health check built now. D6 now reads "now, in the next preview".

**Built** (uncommitted, on `feature/tracing-and-metrics`, a branch I created from `feature/common-paper-sizes` without asking, which I shouldn't have; owner: "Continue on the branch you've created"):
- **The name:** `LatiprimereTelemetry.Name`, `Latiprimere`, in `Latiprimere.Abstractions`.
- **The catalog's layer:** `CatalogTelemetry` owns the `ActivitySource`, the `Meter` and three instruments. `CatalogPrinter` and `CatalogPrintJob` know their print system's name, given when the catalog wraps them; submissions, capability reads and cancellations are spans; a job's final state is counted once per job object, when its status is read or watched. `PrinterCatalog` puts listing and lookups in spans, and counts each skipped print system, with an event on the span.
- **IPP:** `IppTelemetry` counts busy retries on its own `Meter` of the same name, and adds each as an event, and the MIME type sent as an attribute, to the current span, only when it is Latiprimere's: a span of the application's own is left as it is.
- **Windows:** `WindowsTelemetry` adds the route, `ipp` or `driver`, and a fall back from IPP to the driver as an event.
- **`Latiprimere.HealthChecks`:** a seventh package, referencing `Latiprimere.Abstractions` and `Microsoft.Extensions.Diagnostics.HealthChecks` 10.0.15; `AddLatiprimerePrinter` and `PrinterHealthCheck`. Its package validation has no baseline until it is first released. The pack, SBOM and release scripts list `src/*/*.csproj`, so they take it without change.
- **Tests:** 12 for the catalog's spans and metrics, through a `TelemetryRecorder` in `Latiprimere.Testing` that listens as OpenTelemetry would; 2 for IPP, 1 for Windows, and 13 for the health check. `Latiprimere` now lets its tests see its internals.
- **Harness:** `telemetry.busy-job-traced`: a job to the scripted printer, busy twice, through the catalog. It passes: the span has two retry events and the format sent, four HTTP spans are beneath it, and the instruments record it.
- **Docs:** the guide "Tracing, metrics and health checks"; the package in the installation page, the package README, the plan's package table and CONTRIBUTING.md's dependency rule; releasing.md says "every package" rather than "six"; the changelog; the API reference.

**Learned:** .NET's `HttpClient` spans need nothing from Latiprimere: with a listener on `System.Net.Http`, the IPP requests appear beneath the submission's span.

**Reviewed** (owner: "review the changes that have been made this morning"): ADR 0063's and ADR 0064's changes held. Eight findings in ADR 0065's, all fixed (owner: "Yes, fix them"), and recorded as an amendment to [ADR 0065](decisions/0065-tracing-and-metrics.md):
1. **Finished jobs counted again on each lookup:** `GetJobAsync` gives a new job object each time, each counted once. Now only jobs submitted through the catalog are counted.
2. **Exception messages on spans could repeat vendor option values,** against the guide's promise: IPP's `VendorOptionValueNotOfType` and Windows' vendor value refusals do. Failures are now recorded by type alone.
3. **The health check package's empty validation baseline would have stayed for good,** as post-release.sh sets only the shared one. It now applies only while that is `11.0.13-preview`.
4. **The caller's cancellation counted as a failure.** Now tagged `latiprimere.caller_canceled`, not an error, and not measured.
5. **The format sent was recorded before the printer had the job,** so a Windows job that fell back to its driver was said to have gone over IPP. Now recorded once accepted.
6. **The `latiprimere.job.finished` event went on whatever span was current,** in practice the application's own. Dropped; the counter stays.
7. **Argument exceptions now throw at the call** in the catalog's printers: in the changelog.
8. **The health check's cost and exposure:** each probe asks the printer, may search the network for an `ipp:dnssd:` printer, is a span, and a detailed writer shows its data. In the guide.

**Tests:** 4 more: a job looked up twice isn't counted, a failure's message isn't recorded, a cancelled listing isn't a failure, and a refused IPP job records no format sent.

**Next**
- Owner: commit.

## 2026-12-01: Common paper sizes and skipped print systems, planned

**Planned** (owner: "Yes, draft it"): plan.md's tier 3, items 11 and 12, brought forward as they shape the API before 1.0. Recorded in [ADR 0064](decisions/0064-common-paper-sizes-and-skipped-print-systems.md), proposed, with seven decisions for the owner: thirteen built-in sizes on `MediaSize`, `MediaSize.FromPwgName` returning `null` for a name that isn't a size, with the parser moved into `Latiprimere.Abstractions`; and `IPrinterCatalog.GetPrinterListingAsync`, returning the printers with the print systems skipped, which doesn't throw when every one failed.

ADR 0064 accepted (owner: "Accept all").

**Built** (uncommitted, on `feature/common-paper-sizes`):
- **Paper sizes:** the thirteen sizes as static properties on `MediaSize`, their dimensions read from their own PWG names, so the two can't disagree; `MediaSize.FromPwgName`. The PWG name parser moved from `Latiprimere.Ipp` into `Latiprimere.Abstractions` as `PwgMediaNameParser`; `PwgMediaNames` keeps only the custom and roll limits, whose dimensions it reads through `FromPwgName` as the custom size they give. Windows images go on `MediaSize.A4` or `MediaSize.Letter` by default, as before.
- **Listing:** `IPrinterCatalog.GetPrinterListingAsync`, `PrinterListing` and `SkippedPrintSystem`. `PrinterCatalog.GetPrintersAsync` is built on the listing, and the default printer records its failures the same way.
- **Samples:** the CLI's `list` writes each skipped print system to standard error, and fails when it found no printer and one was skipped; the capabilities example uses `MediaSize.A4`.
- **Harness:** the catalog failure scenarios check the listing too: CUPS unreachable beside the scripted printer, CUPS alone, and no print system.
- **Docs:** the capabilities guide, finding printers, errors and troubleshooting, the changelog, and the regenerated API reference.

**Changed on the way:** sizes printers list by a built-in size's name now have its display name, such as "#10 envelope" for `na_number-10_4.125x9.5in`, where the name used to give "Number 10".

**Found:** merging `post-release/v11.0.13-preview` put ADR 0063's three changelog entries in the `11.0.13-preview` section, which was released without them. They are now in a new "Unreleased" section, with ADR 0064's.

**Next**
- Owner: commit.

## 2026-12-01: The audit's remaining observations

**Planned** (owner: "Audit items first", accepting the plan for each): the eight suspected weaknesses and observations, S-01 to S-08, that the audit of 30 November raised without a failing check. Its sixteen confirmed findings were fixed in `11.0.13-preview`. Recorded in [ADR 0063](decisions/0063-audit-follow-ups.md), accepted.

**Done** (uncommitted, on `feature/additional-fixes-improvements`):
- **S-01, discovery that can't start:** looking a printer up by `ipp:dnssd:` name throws a `PrintException` naming it when the network can't be searched, rather than a `SocketException`. The errors counted as the network's are checked in one place, `IppNetworkPrintSystem.IsNetworkSearchFailure`, which listing printers uses too. `StartBrowse` is inside the `try` whose `finally` stops the browser.
- **S-02, images:** `ImageFileReader` reads the first 64 KiB, checks the size the PNG or JPEG header declares, then reads the rest; image files over 512 MiB are refused, with no setting. `JpegReader`'s segment walk is shared by `Read` and the new header check.
- **S-03, the Windows margins cache:** expired entries are removed each time one is added.
- **S-04, refused certificates:** at most 64 hosts are remembered.
- **S-05 and S-07, documented:** the network printers page says an announcement can point Latiprimere at another host on the network, at any port; the web app guide says rendering many PDFs at once takes as long as one after another.
- **S-06, no change:** ADR 0058 left the address store's entries unchecked on purpose.
- **S-08, status polling:** takes a `TimeProvider` internally, for its waits and the time on a status that couldn't be read. `Latiprimere.Abstractions` now lets its tests see its internals.
- **Docs:** the changelog and ADR 0063.

**Tests:** new ones for each fix; 4,120 in all on this Windows machine, both target frameworks, none failing and 292 skipped, the integration tests whose printers it doesn't have, as before. Not run here: the CUPS container, the Linux and macOS builds, the mDNS job and the Native AOT checks, which CI runs. The test clock `ManualTimeProvider` now gives timestamps that follow its time, so tests can move on code that measures how long has passed, such as the margins cache.

**Learned:**
- Tmds.MDns swallows a failure to list the network's interfaces, and its `StopBrowse` returns at once when nothing was started, so few errors escape `StartBrowse`, and stopping after one is safe.
- The `11.0.13-preview` release renamed the changelog's "Unreleased" section only on its post-release branch, which isn't merged into `main`. Once it is, this branch's changelog entries belong in a new "Unreleased" section above it.

**Next**
- Owner: commit, and merge `post-release/v11.0.13-preview`.
- The next item from plan.md's list of later work.

## 2026-11-29: Printable area, fixes after the pull request's review

**Planned** (owner: "Put together a plan to resolve each of these items", then "Yes, start"): six issues raised on the pull request for ADR 0061 and ADR 0062. Five are fixed on `feature/borderless-address-review-issues`, uncommitted, and recorded as an amendment to [ADR 0061](decisions/0061-printable-area-and-borderless-printing.md):
1. **A PPD queue's A4 had no margins:** CUPS gives it in whole points, 20990 by 29704 hundredths, and sizes matched only to a hundredth. They now match to half a millimetre, as CUPS's own `pwgMediaForSize` does, each entry going to its nearest listed size.
2. **A refused margins request failed `GetCapabilitiesAsync`:** an IPP client error now falls back to the general margins, then to none, kept five minutes and logged. The capabilities don't fail for the margins at all now, as for vendor options. A refusal for authentication still fails a borderless job.
3. **Margins weren't checked:** a size whose margins are negative, not a number, or wider or taller together than the paper has no area, on IPP and Windows, and is logged. The layouts never give one margin more than 45% of the page.
4. **Windows opened an information context for every image or text job:** each paper's margins are now kept five minutes on the printer, shared by layouts, `GetPrintableAreaAsync` and the borderless check. A job reads the driver's capabilities once, not twice.
5. **`GetPrintableAreaAsync` over IPP read the whole capabilities, three requests:** `IppPrinter` now answers from the margins request alone, which carries `media-supported`, kept five minutes. Custom sizes still give `null`, as ADR 0062 left matching them by dimensions for later.

**Checked:**
- 3,956 tests, none failing and 292 skipped, as before;
- the harness's printable-area, borderless, image and text scenarios, with the CUPS container: all pass. The CUPS-PDF queue's A4 now has an area, with zero margins, as its PPD gives. `ipp.capabilities.printable-areas` checks that one size asked for after the capabilities sends no request.

**Learned:** CUPS's source comment on `pwgMediaForSize` gives half a millimetre, not Adobe's 5 points, since many international sizes are very close together.

**6, cupsd at full CPU in the container** (owner: "Yes, investigate it", then "Patch libcups in image"): a bug in Debian Bookworm's libcups 2.4.2-3+deb12u10, not in Latiprimere.
- **Found:** looping the CUPS integration tests reproduced it on run 8. cupsd made no system calls, accepted no connections and left finished filters unreaped. Samples of its stack all showed `httpGets` → `_httpTLSRead` → `gnutls_record_recv`, which returned `GNUTLS_E_INVALID_SESSION` on every call, while `errno`, read from its memory, was 4 (`EINTR`). Both hangs began as a CUPS-PDF job started its filters while a TLS test was mid-request. The certificate test alone ran 40 times without a hang.
- **Cause:** `_httpTLSRead` and `_httpTLSWrite` map a GnuTLS error to `errno` only `if (result < 0 && !errno)`. A signal, here `SIGCHLD` from the filters, left `errno` at `EINTR`, so the error came back as "interrupted"; `httpGets` retried, and as GnuTLS still reported data waiting, it never polled again. CUPS 2.4.17 dropped `&& !errno` from both; Trixie's 2.4.10 still has it.
- **Fixed:** `tools/virtual-printers/patch-libcups.sh` replaces the two `jne`s that skip the mapping with NOPs when the image is built. It finds them by the instructions around them, the errno check and the mapping with its GnuTLS and errno constants, and patches only if it finds exactly two; otherwise the build stops with a message. The README says how to redo or drop it.
- **First version failed in CI:** it checked the library's SHA-256 and patched fixed offsets. CI's cached package layer was built on the base image of 2026-11-24, most likely before Debian published `deb12u10` on 2026-11-29, so it held `deb12u9`, and the checksum didn't match (owner: "Yes, match by code"). Matching by code patches any build of the same code.
- **Checked:** the image builds; on `deb12u10` the result is byte for byte the first version's. On `deb12u9`, downloaded from snapshot.debian.org (owner: "Yes, download it"), its SHA-1 matching the archive's, the library's checksum differs and both checks are 0x40 bytes later; the script patches both. Run again on a patched library, the script says so and succeeds; with one check altered, it stops the build. The same loop that hung on run 8 ran 40 times on the patched image without a hang, cupsd idle after each; both target frameworks' CUPS tests together pass.

**Next**
- The HP's re-timing of image and text jobs on Windows, to see the cache's effect on a real driver.

---

## 2026-11-29: Printable area and borderless printing, planned

**Planned** (owner: "Pick the next item from the to-do list and let's put together a plan for it"): plan.md's tier 1, item 3, since items 1 and 2 were built in P4-10 and the P4-7 sign-off waits on the HP and the Mac. Recorded in [ADR 0061](decisions/0061-printable-area-and-borderless-printing.md), proposed. The owner agreed its four decisions:
- **margins per paper size,** in `PrinterCapabilities.PrintableAreas`, with `PrintOptions.Borderless`;
- **Windows reads them with the capabilities,** one information context a paper, timed first on Microsoft Print to PDF and the HP's driver;
- **borderless the printer can't do is refused,** not ignored;
- **into 1.0,** with the other pull requests into `main` before the completed licence. Built on `feature/printable-area-borderless-printing`.

ADR 0061 accepted (owner: "Accept ADR 0061").

**Timed** reading every paper's margins on Windows, the build's first step: over the one-second limit on Microsoft Print to PDF (8.0 s for 54 papers) and the Canon TS7500i (1.2 s for 30), under it on the HP (0.8 s for 22). Neither `ResetDC` nor Print Capabilities a paper brings Print to PDF under it. One paper costs at most about 190 ms. Recorded in ADR 0061, "Outcome of the Windows timing".

**Learned**
- SharpIppNext 5.0.3 already models `media-col-database` and the four `media-*-margin-supported` attributes, so IPP needs no raw reading.
- The cost is the driver's: Microsoft Print to PDF, a v4 driver, takes about 150 ms an information context, whichever way it is asked.
- Only the Canon's Print Capabilities list `psk:PageBorderless`, and reading them takes under 80 ms.

**Chosen** (owner: "One size when asked"): `IPrinter.GetPrintableAreaAsync`, which Windows answers with one information context; ADR 0061 amended.

**Built so far** (uncommitted, on `feature/printable-area-borderless-printing`):
- **Abstractions:** `PageMargins`, `PrintableArea`, `PrinterCapabilities.PrintableAreas` and `FindPrintableArea`, `IPrinter.GetPrintableAreaAsync` with a default that reads the capabilities, `PrintOptions.Borderless` and `PrintOptionKinds.Borderless`. The catalog's printer forwards the member and refuses `Borderless` where it isn't applied.
- **IPP and CUPS:** `IppPrintableAreaMapper`, from `media-col-database` or `media-*-margin-supported`; borderless `media-col` with zero margins; a size the printer says can't be borderless refused before anything is sent; the margins read in a request of their own.
- **The CLI sample's `caps`** shows each paper's margins.

**Found** on the HP over IPP, reading only: its `media-col-database` has 260 entries, past SharpIppNext's limit of 5,000 attributes, so with it in the capabilities request the capabilities couldn't be read at all. The general `media-*-margin-supported` would offer borderless on all 24 sizes; the database offers it on 11.

**Chosen** (owner: "Own request, higher cap"): the database in a request of its own, through a client allowed 100,000 attributes, with SharpIppNext's 10 MiB limit on bytes unchanged; the general margins if even that fails. ADR 0061 amended, with the HP's results.

**Checked:** on the HP, the capabilities now list borderless on the same 11 sizes. Validate-Job takes a borderless A4, and answers a borderless DL envelope with `successful-ok-ignored-or-substituted-attributes`.

**Then built:**
- **Windows:** `GetPrintableAreaAsync` opens one information context for the size (`CreateICW`, through `IGdiPrinter.ReadMargins`); borderless goes as `psk:PageBorderless` in the merged Print Ticket where the driver offers it, needs nothing on a paper without margins, and is refused otherwise. `psk:PageBorderless` is no longer listed as a vendor option. The internal `PrintableArea` struct is now `DeviceGeometry`.
- **Latiprimere's own layouts:** images and text keep the printer's margins where they are larger than their own, the larger of each opposite pair, so a page turned either way stays inside them; a borderless `Fit` image fills the paper; the test page says the paper's margins. Margins that can't be read leave the layouts as they were, and are logged.
- **Docs:** the capabilities and options guides, an example, the changelog, the regenerated API reference, and the HP's checks in the sign-off.

**Checked** on this machine's queues: Microsoft Print to PDF gives no margins, so borderless; the HP's class driver 3.3 mm, 16 mm at the bottom, no borderless, and a borderless A4 is refused naming the size; the Canon 3 to 5 mm with borderless, offered for every size, as Windows' Print Capabilities offer it for the printer. One size takes 80 to 490 ms. A borderless PDF to Print to PDF's file printed.

**Tests:** 3,898 in all on this Windows machine, none failing and 282 skipped, the integration tests whose printers it doesn't have. Not run: the CUPS container, as Docker Desktop isn't running; the Linux and macOS builds, the mDNS job and the Native AOT checks, which CI runs.

**Then** (owner: "Yes, harness next"):
- **Harness scenarios:**
  - `ipp.capabilities.printable-areas`: A4 in two trays gets the larger margin on each side, 4 x 6 inches with and without margins can be borderless, a size given no margins has no area, and the margins are always asked for apart from the capabilities;
  - `ipp.submission.borderless`: `media-col` arrives with the size and four zero margins, and a borderless A4 is refused before anything is sent;
  - `ipp.capabilities.large-media-col-database`: 400 entries, about 8,400 attributes, are read over the wire;
  - `windows.output.borderless`: Microsoft Print to PDF gives A4 no margins, and a borderless PDF to it comes out;
  - `cups.capabilities.printable-areas`: the Virtual-IPP queue lists areas, and records which sizes can be borderless.

  The first four pass here. The CUPS one needs the container.
- **The scripted printer's profile** takes a `media-col-database` (`FakePrinterProfile.SetMediaColDatabase`), written as SharpIppNext reads collections.
- **`windows-queue-report`** records each paper's size and margins. Its results on this machine's HP and Microsoft Print to PDF queues match `GetPrintableAreaAsync`'s.
- **Tests:** 3,908 in all, none failing and 292 skipped, the ten more being the new scenarios in the xUnit host, which skips them as it does every scenario.

**Learned:** the captured `ippeveprinter` profile the scripted printer serves has `media-col-ready` and `media-col-default`, but not the `media-col-database` its capture asked for. The text capture beside it has the database, with no borderless entry.

**API review** (owner: "The API review"): [api-review-printable-area.md](api-review-printable-area.md), as for Phase 4's. The shape held. Its six decisions accepted (owner: "Accept all"), recorded in [ADR 0062](decisions/0062-api-review-printable-area.md):
- the names stay, and `Borderless` stays in the default `AppliedOptions`, as P4-10's options went in before 1.0;
- docs only: `SubmitAsync`'s `NotSupportedException` covers settings a printer can't apply; `PrintableArea.Size` for custom sizes; printer classes that wrap another forward `GetPrintableAreaAsync`; the guide's advice for landscape, with no helper; and a borderless PDF sent over IPP from a Windows queue is checked against the IPP printer, while `GetPrintableAreaAsync` answers for the driver;
- margins per tray, margins for custom sizes, custom sizes matched by dimensions over IPP, and `PrintableAreas` on Windows when asked for, after 1.0.

**Next**
- The CUPS container: `cups.capabilities.printable-areas`, and whether its queues choose a borderless size when sent zero margins (ADR 0061, "CUPS"). Needs Docker Desktop running.

## 2026-11-29: A second security review, of the source

**Checked** (owner: "analyse it and compare it to the codebase ... Propose a plan for any changes first"). An outside review of the source raised two medium findings. Both held, each smaller than reported. Recorded in [ADR 0060](decisions/0060-announced-names-and-pdf-memory.md), accepted (owner: "Accept it"):
- **Host names outside `.local`:** an announcement with no addresses fell back to its host name, and a name in another domain was resolved by unicast DNS without the address rules, so it could reach loopback or a cloud metadata service. The harm is a blind IPP POST; metadata services want headers IPP doesn't send. DNS rebinding of `.local` names was already covered, as the connector checks each resolution before connecting.
- **PDF memory:** documents of up to 2 GB, any number open at once. The review's 20–50 MB default is too low for printing.

**Done** (owner: "Make it a 512MB default", accepting the plan):
- **Discovery:** `DnsSdServiceMapper.ChooseHost` uses an announced name only if it is a `.local` name. No option, as ADR 0058 left the address rules fixed.
- **PDFium:**
  - `PdfiumOptions.DefaultMaxDocumentBytes` is 512 MiB;
  - new `MaxOpenDocumentBytes`, off by default, bounds what one rasteriser's open documents hold together, refusing at once rather than waiting (`PdfiumMemoryBudget`);
  - the refusals name their settings.
- **Docs:** the changelog, ADR 0060, the network printer page, the web app guide and the regenerated API reference.
- **Tests:** 3,796 in all on this Windows machine, none failing and 282 skipped, the integration tests whose printers it doesn't have. The new ones cover names outside `.local`, the budget's arithmetic and threads, refusal and release on every path including the finaliser's, and the new defaults. Not run here: the Linux and macOS builds, the mDNS job and the Native AOT checks, which CI runs.

**Learned**
- **A small PDF reserves 64 KiB,** the starting buffer, as that is what is allocated even for a seekable stream shorter than it.
- `dotnet list package --vulnerable --include-transitive` still reports nothing for any project.

**Next**
- Owner: review and commit.
- Later, as before: render PDFs in a separate process; fuzz the IPP, DNS-SD and PDF readers.

## 2026-11-25: Fixes from the macOS manual run

**Found** in the owner's manual run on a Mac through CUPS: with two copies two-sided, the front of each sheet lost the first letter of every line; with landscape, the page's top and bottom were cut off. The rest printed as asked.

**Done** (owner: "Yes, do both"):
- **`three-pages.pdf` is made again by `make-three-pages.py`:** A4, 150 numbered lines kept 20 mm from every edge. The old file, from `cupsfilter`, was US Letter with its text 0.25 inch from the left edge, so on A4 it came within about 3 mm of it. It still said "CrossPrint", which the rename had missed inside the PDF.
- **A PDF with an orientation goes with `print-scaling` `auto-fit`** to CUPS and network printers, unless a vendor option sizes the pages (`print-scaling`, `fit-to-page`, `fitplot`, `scaling`, `natural-scaling`). macOS's CUPS had turned the portrait A4 page onto landscape paper at its full size, centred, so about 124 points went from each end. Where Latiprimere renders the pages it already shrinks a turned page to fit, so now all routes ask for the same.
- **`ipp:print-scaling` beside a typed `Scaling` is refused,** as other repeats of typed options are, rather than sent twice.
- **The manual landscape scenario** asks too whether anything was cut off; the docs on CUPS and orientation say what macOS does.
- **`.gitattributes` marks PDFs and images binary.** A PDF written all in text, as `line-art.pdf` and now `three-pages.pdf` are, was checked out on Windows with carriage returns added, which moves every object from the place the PDF's table gives; PDFium had been quietly repairing `line-art.pdf`.

**Not yet checked:** whether macOS's CUPS honours `print-scaling` for a PDF, or only its own `fit-to-page`. The manual landscape scenario on the Mac answers it.

## 2026-11-25: Identifying a printer, a test page, and the printer's details

**Done** (owner: "Do 1, 2 and 3 now and add the remainder to the plan to do later"), recorded in [ADR 0059](decisions/0059-identify-test-page-and-printer-details.md):
- **`IPrinter.GetDetailsAsync()`** and `PrinterDetails`: web page, supplies page, icons, firmware and identify actions, read over IPP in one raw request. Only `http` and `https` URIs are kept. A Windows queue has them through its IPP printer; without the route, or when that printer can't be reached, only its ID.
- **`IPrinter.IdentifyAsync(message)`:** IPP's Identify-Printer, the message held to 127 bytes, `server-error-operation-not-supported` as `NotSupportedException`. A Windows queue through its IPP printer, otherwise `NotSupportedException` saying how.
- **`IPrinter.PrintTestPageAsync(options)`:** a page drawn by `TestPageWriter` in Latiprimere.Ipp, which IPP printers and Windows printers both use, printed as any PDF is. The PDF writer gained filled and outlined rectangles and lines.
- **The catalog's printer** forwards all three, checking a test page's options as a job's.
- **The remainder** of the review went into [plan.md](plan.md)'s later items, 14 to 20: office and label settings, job accounting, printers' own option names, scanning, fax, cloud printing and maintenance commands.

**Learned:**
- **SharpIppNext's `StringWithLanguage` converts from `string`,** so `condition ? null : new StringWithLanguage(...)` is an empty string, not none: the `null` goes through the conversion. The new tests caught it for Identify-Printer's message; nothing else in the code has the pattern.
- **A test page needs the rulers checked by length, not by eye:** the first draft drew the metric ruler five times too long, which the tests caught.

**Next:** identifying the HP and its test page on paper, added to the sign-off in [releasing.md](releasing.md#1-the-sign-off).

---

## 2026-11-24: Hardening after an outside security review

**Done** (owner: "Can you analyse the results and identify potential fixes", then "Fix all findings, starting at the top and working down"), recorded in [ADR 0058](decisions/0058-hardening-after-security-review.md), accepted (owner: "Accept ADR 0058"):
- **1. No forced fall back to plain IPP:**
  - `IppNetworkOptions.RequireEncryption` keeps every request to IPPS;
  - a printer found on the network that has been reached over IPPS is never reached over plain IPP again, remembered in the address store as `reachedOverIpps`;
  - the fallback is logged as a warning;
  - a remembered address must report the UUID its printer announced.
- **2. Announced addresses:** loopback, unspecified, multicast, broadcast and cloud metadata addresses, and `localhost`, are skipped (`PrinterAddressRules`). A `.local` name's addresses are held to the same rules when connecting. The address store isn't filtered: doing so as it loaded failed CI's Native AOT check, whose `ipp.discovery.remembered-address` seeds the store with a printer on `127.0.0.1`.
- **3. Response size:** no change, as SharpIppNext already bounds it (2026-11-21).
- **4. PDFium:** `PdfiumOptions.MaxDocumentBytes` and `RenderTimeout`, by default 2 minutes a band. Bands now render progressively, so a page that outlasts the limit is abandoned with a `PrintException`.
- **5. Certificates pinned at one printer's address:** `IppNetworkOptions.PrinterCertificateFingerprints` and `WindowsOptions.IppPrinterCertificateFingerprints`.
- **6. Loading and supply chain:**
  - `DefaultDllImportSearchPaths` on Latiprimere.Windows (System32) and Latiprimere.Rendering.Pdfium (its own folder and Windows' safe directories);
  - every workflow action pinned to a commit SHA.
- **Docs:** the changelog, the secure and network printer pages, the web app guide, a `SecurePrinters` sample for `RequireEncryption`, and the regenerated API reference.
- **Each choice made configurable** (owner: "Can you make each of the decision options configurable for the package end users where possible"):
  - new `IppNetworkOptions.AllowPlainIppAfterIpps` and `AllowRememberedAddressWithoutUuid`, both off;
  - the rest already had settings: `RequireEncryption`, `PdfiumOptions.MaxDocumentBytes` and `RenderTimeout`, and the per-address pins;
  - left fixed: the address rules, the native library search paths and the pinned actions, with ADR 0058 saying why.
- **Tests:** 3,592 in all on this Windows machine, none failing and 282 skipped, the integration tests whose printers it doesn't have. The new ones cover each fix, including a page of 5,000 shapes that outlasts a render timeout. Not run here: the Linux and macOS builds, the mDNS job and the Native AOT checks, which CI runs.

**Learned**
- **The review read only the docs,** and its CVE for SharpIppNext isn't in the advisory database NuGet uses. `dotnet list package --vulnerable --include-transitive` reports nothing.
- **PDFium pauses progressive rendering about every 100 page objects,** and not while reading a page's content, so `RenderTimeout` bounds drawing, not loading.

**Next**
- Owner: commit, and open the pull request.
- Later: render PDFs in a separate process, so a crash in PDFium can't take the application with it; and fuzz the IPP, PNG, JPEG and PDF readers.

---

## 2026-11-23: P4-6, docs, samples and the API review of Phase 4

**Done** (owner: "Start P4-6", then "Accept all")
- **API review:** [api-review-phase-4.md](api-review-phase-4.md) and [ADR 0057](decisions/0057-api-review-phase-4.md), accepted. The shape held. The new names stay; `PrintOptionKinds` is a `long`; IPP printers no longer list `print-quality`, `output-bin`, `media-type` and `multiple-document-handling` among their vendor options; `Finishing.None`, Windows finishings and output bins, and other additions wait for after 1.0. The vendor options example moved from print quality to pages per sheet.
- **Harness:** seven scenarios: `ipp.submission.typed-options`, `ipp.raster.page-ranges`, `ipp.submission.pdf-password-sent`, `ipp.raster.pdf-password-rendered`, `windows.pdf.password`, `windows.output.finishings-refused` and `cups.output.page-ranges`. The CLI and examples scenarios check the new samples.
- **Native AOT check:** adds a job followed by spooler notifications, the typed options, and password-protected PDFs through PDFium natively.
- **Samples:** the CLI's `print` takes `--pages` and `--quality`, and a PDF's password from `LATIPRIMERE_PDF_PASSWORD`; `caps` lists the new capabilities. The examples print some pages, follow a printer, and print a PDF label on a custom size.
- **Docs:** the options guide gains printing some pages and following a printer; the labels guide, PDF labels on a custom size; the vendor options and capabilities guides no longer say quality, finishing and media types need vendor options. An empty `Finishings` is documented as the printer's default, not none.

**Learned**
- **ippeveprinter lists `document-password-supported`,** so a password-protected PDF to it is sent with its password, not rendered.
- **Following a printer polls every five seconds,** where following a job polls every half second.
- **A PDFium test raced with others:** `GivenPdfiumLockFreeWhenReleasedWithoutWaitingThenClosesTheDocumentAtOnce` assumed PDFium's global lock was free, which tests rendering in parallel could break. It now holds the lock, which is reentrant, while it releases the document.
- **The CI mDNS job failed with 400 Bad Request,** from `ipp://runnervm0hi8g:8631`: the runner's announcement of the test container's ippeveprinter carried no IPv4 address, and Latiprimere fell back to the host name without its domain. Tmds.MDns gives an SRV target's first label as `Hostname` and the rest as `Domain`, and only `Hostname` was kept. ippeveprinter refuses any `Host` header that isn't an address, `localhost` or a `.local` name, its own bare name included (checked against the container). Now the name keeps its domain, and a routable IPv6 address comes before it. The scenario notes each announcement's host, domain, addresses and interface, as why the runner's had no IPv4 address isn't known: perhaps it arrived over IPv6 only, as Avahi doesn't publish IPv4 addresses over IPv6.
- **`windows.ipp-route.fallback-no-pdf` had broken since PCLm (P4-2):** its printer still listed PCLm, so the PDF went to it as raster instead of falling back to the spooler. It runs only with the Windows test printers, which earlier runs here hadn't set up. Its profile now leaves PCLm out.

**Next**
- A preview release with P4-6 and P4-8 to P4-10.
- Then the sign-off, extended by P4-7, and the stable switch.

---

## 2026-11-23: P4-10, typed options before 1.0

**Done** (owner: "Start P4-10"; [ADR 0056](decisions/0056-typed-options-before-1-0.md))
- **Public API:** `PageRange`; `PrintOptions.PageRanges`, `Collate`, `Quality` (`PrintQuality`), `Finishings` (`Finishing`), `OutputBin` and `MediaType`; `MediaSize.Custom` and `MediaSizeRange`; `PrinterCapabilities.CustomMediaSizes`, `MediaTypes`, `PrintQualities`, `DefaultPrintQuality`, `Finishings`, `OutputBins` and `SupportsPageRanges`; six `PrintOptionKinds` flags.
- **IPP and CUPS:** each as its attribute; media type and custom sizes in `media-col`; raster renders only the chosen pages, with sides by the pages printed, and doesn't send `page-ranges`; raw data with page ranges refused; the new capabilities, custom and roll ranges among them.
- **Windows:** only the chosen pages rendered; `dmCollate`, `dmPrintQuality` and `dmMediaType`; custom sizes as `DMPAPER_USER` within the driver's extents; the driver's media types. Finishings and output bins left out of `AppliedOptions`, so the catalog refuses them on Windows.
- **Docs:** the options and capabilities guides, the changelog, CONTRIBUTING.md's list of enums that may grow, the API reference.
- **Tests:** 60 new; 3,366 on both target frameworks, none failing, 268 skipped; the harness passes 60 scenarios, `windows.output.page-ranges` among them, printing pages 2 and 3 of three to Microsoft Print to PDF.

**Learned**
- **Back sides follow the pages printed:** with pages 2 and 3 of three, page 2 is a front. The raster encoder had used the page's place in the document.
- **`DC_MINEXTENT` and `DC_MAXEXTENT` aren't enough to say a driver takes custom sizes;** it must also list `DMPAPER_USER`.

**Next**
- P4-6: the docs, samples and API review of Phase 4's additions, P4-8 to P4-10 among them: the names, IPP's vendor options the typed ones now cover, and finishings and output bins on Windows.
- Then the sign-off, extended by P4-7, and the stable switch.

---

## 2026-11-23: P4-8 and P4-9, rasteriser options and the catalog's own printers

**Done** (owner: "Start P4-8 and P4-9")
- **P4-8, options for the PDF rasteriser** ([ADR 0054](decisions/0054-rasteriser-options.md)):
  - `RasterPixelFormat` and `RasterBand.PixelFormat`; `RasterBand.BytesPerPixel` an instance property, and `GetBytesPerPixel(format)`;
  - `RasterRenderOptions` (smoothing of text, lines and images) for `RenderBand`, and `PdfOpenOptions` (the password, never shown by `ToString`) for `Open`, as optional parameters;
  - `PrintContent.FromPdf(stream, password)`: the Windows spooler and raster render with it; IPP printers taking PDF are sent it as `document-password` when they list `document-password-supported`, and otherwise raster; a CUPS queue without password support refuses;
  - grey inside Latiprimere: IPP raster in grey and black, and Windows monochrome jobs as 8-bit bitmaps with a grey colour table. `GreyscaleConverter` is gone.
- **P4-9, the catalog's own printers** ([ADR 0055](decisions/0055-catalog-printers.md)):
  - `CatalogPrinter` and `CatalogPrintJob` around the print systems' printers and jobs;
  - `IPrinter.GetFeature<T>()` and `IPrintJob.GetFeature<T>()`; the samples, the vendor options guide and the harness ask for `IWindowsPrinter` that way;
  - `PrintOptionKinds` and `IPrinter.AppliedOptions`; a setting a printer doesn't apply is refused before anything is sent.
- **Docs:** the password in the print options guide; the API reference regenerated; CONTRIBUTING.md lists `RasterPixelFormat` among the enums that may grow; the changelog.
- **New test documents:** `line-art.pdf` and `line-art-password.pdf`, from `tools/test-documents/make-line-art.py`, Python's standard library only, as Docker wasn't running for Ghostscript.
- **Tests:** after P4-8, 3,230 on both target frameworks, none failing, 266 skipped for printers this machine doesn't have. After P4-9, 3,244 on both, none failing, 266 skipped, and the harness passes all 59 scenarios this machine can run, 31 skipped without the CUPS container.
- **Package validation:** suppressions for the two rasteriser methods in `Latiprimere.Abstractions` and `Latiprimere.Rendering.Pdfium`; the new interface members with default implementations need none.

**Learned**
- **SharpIppNext writes an octetString given as a string in ASCII,** so `é` became `?`. Given as bytes, it writes them as they are.
- **PDFium's grey rendering isn't Latiprimere's luma of its colour one:** solid colour agrees within a few levels, but text edges and scaled images differ, so grey tests compare with PDFium's grey.
- **Heredocs with apostrophes don't survive this machine's shell tool;** edits went through script files.

**Next**
- P4-10, the typed options, with its ADR. Each new option adds a `PrintOptionKinds` value and an `AppliedOptions` override in each adapter that applies it.
- Then P4-6, whose API review covers P4-8 to P4-10, including the names `GetFeature`, `AppliedOptions` and `PrintOptionKinds`.

---

## 2026-11-23: A capability review, and a companion product for documents

**Done** (owner: five capabilities to check, then "Add the relevant items to our plan. Could we perhaps consider the document generation as a viable compatible side-product that could compliment Latiprimere and work well with it?")
- **The review:** what Latiprimere supports today, against five capabilities:
  - **discovery, capabilities, paper, queues and submission:** mostly. The gaps: no list of a printer's queued jobs, no printers appearing and going, and no printer installation or queue settings, which is a non-goal;
  - **a document and layout API:** no, by design ([ADR 0001](decisions/0001-headless-ipp-first-scope.md));
  - **PDFs:** printed everywhere; made only internally, for images, text and PCLm;
  - **silent printing:** yes, as everything is headless. Preview and dialogs: the pieces are public (`IPdfRasterizer`, `PrinterCapabilities`), the add-ons are for later;
  - **label and receipt printers:** yes, as raw data, without helpers to build it and without raw port-9100 connections.
- **plan.md, "Later":**
  - a printer's queue of jobs (`IPrinter.GetJobsAsync`);
  - ZPL and ESC/POS builders;
  - raw connections over AppSocket, port 9100;
  - preview of any `PrintContent` without a UI framework;
  - a new "Companion product: documents" section, and a pointer to it from the non-goals.
- **[ADR 0053](decisions/0053-document-generation-companion.md), accepted:** document generation as `Latiprimere.Documents.*` packages beside the core, print-first, in stages: a guide to printing other libraries' PDFs, then the ZPL and ESC/POS builders, then a page model with PDF output, embedded fonts, and documents rendered to label and receipt printers.
  - **The owner's answers** (each as recommended): go ahead after 1.0; print-first, leaving reports to QuestPDF and MigraDoc; named `Latiprimere.Documents.*`; the standard 14 fonts first, embedded fonts after; stages 0 and 1 straight after the sign-off.
  - **plan.md** lists the stages as a checklist under "Companion product: documents (after 1.0)".
- **A second review of the core** (owner: "Which other core features do we currently have as gaps and could start planning onto the roadmap?", then "Add all, tiered"): 13 more gaps, in plan.md's "Later" in three tiers.
  - **Tier 1:** page ranges, custom and roll paper sizes, printable area and borderless printing, supplies and alerts, and tracing and metrics. Page ranges, roll sizes and printable area come first, as the Documents companion relies on the last two.
  - **Tier 2:** typed settings for what vendor options reach today, holding and releasing jobs, Kerberos, several documents in one job, and a durable outbox.
  - **Tier 3:** items earlier ADRs left for later: common paper sizes built in, which print systems the catalog skipped, IPP notifications, and more orientations and colour modes.
- **Changes worth making while there are no customers** (owner: "which core features are we missing that would change the interface, but would be worth adding anyway?", then "Yes, plan all three"): three work packages added to [phase-4-plan.md](phase-4-plan.md), with decisions D11 to D18, all accepted as recommended (owner: "Accept all"):
  - **P4-8, options for the PDF rasteriser:** grey as well as BGRA bands, smoothing that can be turned off, and passwords. `IPdfRasterizer` and `IRasterDocument` are frozen for good at 1.0;
  - **P4-9, a layer around every printer:** the catalog wraps printers and jobs, platform features are reached through a member instead of `is IWindowsPrinter`, and options an adapter doesn't say it applies are refused, so none is ignored without a word;
  - **P4-10, typed options before 1.0:** page ranges and collation, custom and roll paper, quality, finishings, output bin and media type. `MediaSize` stays only a size, so its equality never changes.
  - **Checked, and fine to add after 1.0:** listing jobs, holding and releasing them, several documents in one job, supplies, printers appearing and going, and "offline", which every print system already reports as `offline-report`.

**Learned**
- **Phase 4 built most of a document pipeline already,** internal to `Latiprimere.Ipp`: the PDF writer, image placement, text layout and dithering. A companion product could start from that, through shared source, without making it a public API.
- **The opening is labels and receipts, not reports.** QuestPDF, PDFsharp/MigraDoc and iText cover general PDFs, and their output prints today through `PrintContent.FromPdf`. None of them makes ZPL or ESC/POS from a page model.

**Next**
- P4-8 and P4-9, side by side, then P4-10, each with its ADR; then P4-6, whose API review covers them. 1.0 moves back by three to four weeks.
- Then, as before: the 1.0 sign-off and the stable switch, as in "Current status".
- After the sign-off: ADR 0053's stage 0, the guide, and stage 1, the ZPL and ESC/POS builders, with an ADR for the builders' API first.
- Then tier 1 of the core gaps, starting with page ranges, roll sizes and printable area, each with its ADR.

---

## 2026-11-21: A sweep for vulnerabilities and bugs, and its fixes

**Done** (owner: "perform a code sweep and look for any potential vulnerabilities, bugs, security/performance issues etc. Are the dependencies all up-to-date?", then "Yes, fix 1 to 4")
- **Dependencies:**
  - none has a known vulnerability, direct or transitive;
  - none of the libraries' is deprecated;
  - the only update is Microsoft.Extensions.* 11.0.0, held back on purpose (dependabot.yml);
  - Microsoft.Testing.Platform 2.5.2, which xunit.v3 4.0.3 brings into the tests only, is marked legacy.
- **1. Remembered printers had no limit** ([ADR 0038](decisions/0038-remembered-addresses.md), amended).
  - **The problem:** anyone on the network could announce printers without end. Each was kept in memory and in the address store, came back after every restart, and kept its address known.
  - **The fix:**
    - at most 256 are remembered, and past that the one seen longest ago is forgotten;
    - a printer not seen for 90 days is forgotten;
    - the store records `lastSeen`, and isn't rewritten for a printer seen again within a day;
    - an oversized store shrinks on loading.
- **2. Printers' answers have no size limit of Latiprimere's own: checked, and not a problem.**
  - **The check:** a test printer sent answers that never end, in three shapes, with values of 1,000 bytes. SharpIppNext stopped each within 2.5 to 5 MB, at about 5,000 values or 2,500 groups. A value longer than IPP allows was refused after about 100 bytes.
  - **So nothing was added,** but [SharpIppResponseLimitTests](../tests/Latiprimere.Ipp.Tests/SharpIppResponseLimitTests.cs) keeps these limits tested, so an update to SharpIppNext that drops them fails the build.
- **3. A band's row width was worked out as an `int`:** `PdfiumDocument` checked a band's stride against `PageWidth * 4` as an `int`. A page wider than about 537 million pixels wrapped it negative, so any stride passed, and only PDFium refusing the bitmap stood between the band and a write past the caller's pixels. A test showed exactly that before the fix. The sum is now a `long`.
- **4. The PDFium finaliser no longer waits for the PDFium lock.**
  - **The problem:** a document left undisposed was closed on the finaliser thread, which serves the whole process, while another thread might be rendering.
  - **The fix:** it now tries the lock. If the lock is held, the document is queued, and the next PDFium call closes it (`PdfiumLibrary.ReleasePending`).
- **Checked and sound:**
  - the PNG, JPEG and EXIF readers;
  - certificate trust, and credentials only over TLS;
  - the address store's atomic writes;
  - raster size limits;
  - Print Schema XML, with no DTDs;
  - spooler buffers and handles;
  - Happy Eyeballs, which cancels and closes losing attempts;
  - the response timeout;
  - logging, which writes no secrets.
- **Tests:** 3,200 in all, none failing and 266 skipped, the integration tests whose printers this machine doesn't have. Of those, 24 are new: 12 tests, run on both target frameworks. Turning off the forgetting fails three of the new tests. The Windows tests' `ManualTimeProvider` moved to `Latiprimere.Ipp.Testing` for both to share.

**Learned**
- **SharpIppNext limits what it reads** by count and by IPP's length rules, not by bytes, which bounds an answer at a few megabytes.

---

## 2026-11-21: More reliable and faster CI

**Done** (owner: "Can this be more reliable, streamlined, improved and perhaps sped up in any way without affecting what we're doing?", then "Yes, 1 to 6"). A look at the last 100 runs found why runs fail, and six changes. None changes what's tested or how releases work.
- **The release waits for nuget.org before the post-release steps** ([wait-for-packages.sh](../tools/releasing/wait-for-packages.sh)).
  - **The cause:** after 11.0.5, 11.0.7 and 11.0.8, the post-release builds failed at Restore on every runner, and the mDNS job with them. post-release.sh makes the version just released the package-validation baseline, and the build started before nuget.org had indexed it. Each needed re-running by hand, up to four times.
  - **The fix:** the finish job now polls nuget.org's flat container until all six packages are served, for up to 30 minutes.
- **Time limits:**
  - each job gets one: 45 minutes for a build and 20 for mDNS, and 10 to 45 for the release's jobs;
  - the test run gets 30 minutes.

  Before, a hang ran to GitHub's six-hour default, as a release did on 2026-11-17.
- **Test results are kept when a job fails:** each test project writes HTML and JUnit reports, uploaded as `test-results-<os>`. The log lists the ten slowest tests. Before, a flaky test couldn't be named without the raw log.
- **The CUPS test container:**
  - it's built with Docker's layer cache in GitHub's cache, shared by the build and mDNS jobs, rather than from scratch twice a run;
  - its `apt-get` retries downloads.
- **NuGet packages are cached between runs,** except in release builds, which restore everything from nuget.org.
- **A new push to a pull request cancels its previous build.** Pushes to main, release builds and builds started by hand are never cancelled.
- **[releasing.md](releasing.md)** says finish waits, rather than asking for a re-run.

**Learned**
- **The flaky tests themselves aren't named yet.** GitHub's logs need a sign-in to download, and CI kept no results. The test-results artifact will name them from the next failure.
- **Not tested locally:** the Docker cache steps, as Docker isn't installed here, and the workflow-level concurrency inside a release's call to build.yml. The first pull request build tests the first; the next release tests the second.

**Next**
- **Once some runs have the slowest-tests list and step timings:** consider running the Native AOT checks as parallel jobs.
- **Fix the flaky tests** that the test-results artifacts name.

---

## 2026-11-21: Security policy, SBOMs and groundwork for the Cyber Resilience Act

**Done** (owner: "Add the CRA groundwork now"), recorded in [ADR 0051](decisions/0051-security-policy-sbom-and-cra.md), proposed:
- **[SECURITY.md](../SECURITY.md):**
  - private reports through GitHub or `security@latiprimere.com`;
  - response goals for one developer;
  - 90-day coordinated disclosure, and advisories with CVEs;
  - supported versions and the support period;
  - scope;
  - the manufacturer's details.
- **An SBOM in every package:**
  - [generate-sboms.sh](../tools/releasing/generate-sboms.sh) writes a CycloneDX SBOM for each package, with the CycloneDX tool 6.3.1 from [dotnet-tools.json](../dotnet-tools.json).
  - build.yml's Pack step puts it in the package at `sbom/<package>.cdx.json`, checks that every package has one, and keeps the SBOMs as an artifact.
  - The release publishes those packages, so nuget.org gets the SBOMs too.
- **Security updates after a Commercial Licence ends:** change 12 of [COMMERCIAL-TERMS.md](../COMMERCIAL-TERMS.md). A lapsed buyer may ship Latiprimere's security updates to the copies it shipped while licensed, for the support period, but not use Latiprimere in its own operations. [COMMERCIAL.md](../COMMERCIAL.md) says so too.
- **[cyber-resilience-act.md](cyber-resilience-act.md):**
  - what the Act asks of Latiprimere, and what's done;
  - the steps for reporting an actively exploited vulnerability;
  - what's left before 11 December 2027.
- **README.md and the package README** gain a Security section.
- **The private list of questions for a lawyer** moved to `private/`, which git ignores. Public documents no longer link to it.

**Learned**
- **Microsoft.Sbom.Targets wasn't accurate enough.** It listed build-only analyzers, Latiprimere itself, and leftover pack files from `obj/` as dependencies. The CycloneDX tool works from the restore's assets file, and marks build-only packages `excluded`.
- **The CycloneDX tool reads its metadata template only as XML.**

**Next**
- **Owner:**
  - enable private vulnerability reporting on GitHub;
  - set up `security@latiprimere.com`;
  - register on ENISA's Single Reporting Platform;
  - confirm the support period and response goals in ADR 0051.

---

## 2026-11-21: Commercial Licence agreement drafted

**Done** (owner: "Go with drafting the commercial licence from Common Paper's agreement")
- **[COMMERCIAL-TERMS.md](../COMMERCIAL-TERMS.md):** the Commercial Licence as a Cover Page to Common Paper's Software License Agreement Standard Terms 1.1, under Dutch law. It's recorded in [ADR 0050](decisions/0050-commercial-licence-agreement.md), which is proposed. Owner decisions:
  - renewal: yearly, until cancelled;
  - liability: capped at a year's fees, with no IP indemnity;
  - support: a 3-business-day goal for replies, not a promise.
- **[COMMERCIAL.md](../COMMERCIAL.md):** links to the terms. It also gives the new renewal rule, refunds on renewals, and the support goal.
- **The Provider** is Jonathan Price, trading as Prodigy Software Solutions, in Rucphen. Support mail goes to `support@latiprimere.com`. The draft names the Rechtbank Zeeland-West-Brabant, the court for Rucphen, as the chosen court.
- **A private list of questions for a lawyer** (owner: "Keep a log of everything I need to go through with a lawyer for later"), outside the repository's history. It covers the three licence documents, the business, insurance, and the Cyber Resilience Act and Product Liability Directive.

**Learned**
- **Common Paper's licence is to install and use the software,** so a library needed more: the right to ship it inside the buyer's products, and to modify its public source.
- **The seller is the copyright holder:** a sole proprietorship is Jonathan Price himself, so no transfer of rights is needed. A BV would need one.
- **Latiprimere has no security policy or vulnerability contact.** The Cyber Resilience Act's reporting duties have applied since 11 September 2026.

**Next**
- **Owner:** confirm the drafted defaults listed in ADR 0050, then accept it.
- **Owner:** add the KvK number once the business is registered, and set up `support@latiprimere.com`.
- **A lawyer:** go through the owner's private list.

---

## 2026-11-20: Review of Phase 4's changes, and fixes

**Done** (owner: "Run a sweep for any potential bugs, security/performance issues etc introduced", then "Fix all of them")
- **A review of P4-1 to P4-5** found 10 issues; all are fixed. The changes are recorded as amendments to [ADR 0047](decisions/0047-printing-images.md), [ADR 0048](decisions/0048-printing-plain-text.md) and [ADR 0049](decisions/0049-following-printers-and-jobs.md).
- **Correctness:**
  - **refused text on Windows:** a Windows queue sent over IPP no longer takes text refused for a character for a raster refusal, so it no longer tries the driver and reports the wrong reason;
  - **a failed change notification:** it is closed and the watch polls, rather than spinning;
  - **network printers that list no formats:** they get JPEGs as they are and PNGs and text laid out as a PDF, rather than being treated as CUPS;
  - **printer watches:** they report a failed read as `Unknown` and go on;
  - **Windows capabilities:** with the IPP route on, they list what the queue's IPP printer takes.
- **Security:** images are capped at 300 million pixels in all, against decompression bombs.
- **Performance:**
  - CUPS text is re-encoded as it uploads (`Utf8TextStream`);
  - images are read once from seekable streams;
  - text-only drivers are refused before anything is converted;
  - a printer's default paper is kept for five minutes.
- **Tests:** a test for each fix, including a surrogate pair split across the transcoder's buffer, a notification that fails, a printer that goes and comes back, and the paper kept and read again. The Windows watch and routing tests were repeated five times without a failure.

**Learned**
- **The routing tests had built their IPP context with CUPS's formats,** where the real route uses the standard ones; that only mattered once CUPS's behaviour was keyed to the print system rather than to missing formats.

---

## 2026-11-20: P4-5, following printers and jobs

**Done** (owner: "Proceed with P4-5")
- **Public API** ([ADR 0049](decisions/0049-following-printers-and-jobs.md), accepted by the owner: "Accept ADR 0049"):
  - `PrinterStatus`: state, message, IPP reasons, whether it accepts jobs;
  - `IPrinter.GetStatusAsync` and `IPrinter.WatchStatusAsync`, and `IPrintJob.WatchStatusAsync` as a member, all with default implementations that poll, so classes of your own keep compiling;
  - `PrinterExtensions.WatchStatusAsync` with a 5-second `DefaultPollInterval`;
  - `PrintJobExtensions` kept. Its overload with an interval is hidden, so code compiled against earlier versions still runs; package validation passes against 11.0.6-preview.
- **Windows:**
  - jobs and printers followed by `FindFirstPrinterChangeNotification`, waited on by the thread pool;
  - re-read at least every 30 seconds in case a change isn't signalled;
  - polled when the spooler can't signal;
  - status flags given as the IPP reasons that match.
- **IPP and CUPS:** `GetStatusAsync` reads the printer's state attributes; watching polls.
- **Tests:**
  - the default members and extensions;
  - the IPP printer's status;
  - Windows notifications, with signals that change nothing, the fallback, and jobs to their end, each repeated five times without a failure.
- **Harness:** `cups.printer-status.paused`, `windows.printer-status.paused`, `ipp.printer-status.polled`, and `windows.jobs.watch-by-notification`, where a job followed with an hour between polls is seen cancelled at once. All pass here; the CUPS container was stopped afterwards.

**Learned**
- **CUPS 2.4 doesn't wait on Get-Notifications:** with `notify-wait` set, it answered at once with no events and `notify-get-interval` 60. With the HP and `ippeveprinter` offering no subscriptions, IPP notifications would have been slower than polling, so they weren't built (the plan expected otherwise).
- **Default interface members are reached only through the interface:** tests holding a fake class cast it to `IPrintJob`.

**Not done**
- **IPP notifications:** for a printer that honours `notify-wait`, when one is at hand.

---

## 2026-11-20: P4-4, plain text

**Done** (owner: "Go for P4-4")
- **Public API** ([ADR 0048](decisions/0048-printing-plain-text.md), accepted by the owner: "Accept ADR 0048"), all additive:
  - `DocumentFormat.Text`;
  - `PrintContent.FromText(string)` and `FromText(stream, encoding)`;
  - `PrintContent.TextEncoding`.
- **Where text goes:**
  - **CUPS:** as UTF-8 `text/plain`, re-encoded from any encoding; CUPS lays it out with any character its fonts have;
  - **direct IPP:** always a PDF Latiprimere lays out, sent as any PDF (or as raster);
  - **Windows:** the same PDF through the driver, or the IPP route.
- **The layout** (`TextDocumentConverter`, `TextPageWriter`):
  - Courier at 10 points within half-inch margins: 87 × 64 on A4, 90 × 60 on US Letter;
  - landscape when the job asks;
  - every kind of line end, wrapping at the last space that fits, tabs every 8 columns;
  - form feeds without stray blank pages, and one blank page for empty text.
- **Characters:** Windows-1252 only, with tab, line ends and form feed. Anything else is refused with `NotSupportedException` naming its code point, line and column, before anything is sent.
- **Shared with images:** `DocumentConverter` now turns both into PDFs, and the refusal for a printer that can take neither names the document's format.
- **Tests:** 40 new, run on both frameworks (3,092 in all, none failing):
  - each page's lines read back from the PDF: positions, wrapping, tabs, line ends, form feeds, encodings, refusals;
  - PDFium drawing a line where it belongs;
  - the scripted IPP client, the fake spooler and the IPP route.
- **Harness:** `ipp.text.as-pdf`, `ipp.text.character-refused`, `windows.text.print-to-pdf` and `cups.text.cups-pdf-output`, all passing here, the last in the CUPS container (stopped afterwards). Microsoft Print to PDF's output was looked at: the tabbed table lines up, accents and € show, the long line wraps at a space, and the form feed starts page 2. The Native AOT check now runs `ipp.text.as-pdf`.
- **Test document:** `text-2-pages.txt` in `tools/test-documents`.
- **CLI sample:** `.txt` files print as UTF-8 text.
- **Docs:** how it works, print options, network printers, CUPS and Windows; CHANGELOG.

**Not done**
- **Other scripts** outside CUPS: they need an embedded font (D6).
- **Text on the HP's paper:** in the sign-off.

---

## 2026-11-20: P4-3, JPEG and PNG images

**Done** (owner: "Start P4-3")
- **Public API** ([ADR 0047](decisions/0047-printing-images.md), accepted by the owner: "Accept ADR 0047"), all additive:
  - `DocumentFormat.Jpeg` and `Png`, `PrintContent.FromJpeg` and `FromPng`;
  - `ScalingMode` and `PrintOptions.Scaling`;
  - `PrinterCapabilities.DocumentFormats`, filled by every print system.
- **Where images go:**
  - **CUPS:** as they are, with `print-scaling`;
  - **direct IPP:** a JPEG as it is to a printer that takes JPEG; otherwise a one-page PDF on the job's paper or the printer's default, sent as any PDF (or as raster);
  - **Windows:** the same PDF, through PDFium and the driver in the page's orientation, or the IPP route for queues sent over IPP.
- **The page:** turned by EXIF; landscape when the image is wider than tall unless `Orientation` says otherwise. `Fit` and the default keep 5 mm margins, and an image that gives no resolution is 96 dpi.
- **JPEG:** headers read, never decoded; codings PDF can't carry refused; Adobe CMYK inverted.
- **PNG:** a decoder written here:
  - every colour type, depth, filter and Adam7, palettes and `tRNS`, CRCs checked;
  - transparency laid over white;
  - rows streamed into the PDF;
  - opaque 8-bit images passed through with PDF's PNG predictors.
- **Tests:** 135 new, run on both frameworks (3,004 in all, none failing):
  - the PNG decoder against a test encoder written apart from it, pixel by pixel;
  - JPEG and EXIF headers;
  - all eight EXIF orientations and PNG colours through PDFium;
  - the layout;
  - the scripted IPP client, the fake spooler and the IPP route.
- **Harness:** `ipp.images.jpeg-as-is`, `ipp.images.png-as-pdf`, `ipp.images.png-as-raster`, `windows.images.print-to-pdf` and `cups.images.cups-pdf-output`, all passing here, the last in the CUPS container. Microsoft Print to PDF's output was looked at: the bar on top, the red square bottom right, the transparent disc white. The Native AOT check now runs `ipp.images.png-as-raster`.
- **Test images:** `photo-300x200.png` and `.jpg` in `tools/test-documents`, made by `make-images.py` and `make-images.ps1`.
- **CLI sample:** `.png`, `.jpg` and `.jpeg` files print as images; `caps` lists the formats.
- **Docs:** how it works, print options, network printers, CUPS and Windows; CHANGELOG.

**Learned**
- **CUPS turns a wide image onto portrait paper itself:** CUPS-PDF wrote portrait A4 pages for the landscape test image, filled to 87%.

**Not done**
- **PngSuite,** which the plan named: its images need downloading, which I haven't done without asking. The test encoder covers the same colour types, depths, filters and interlacing.
- **A photo on the HP's paper:** in the sign-off.

---

## 2026-11-20: P4-2, PCLm and the order of raster formats

**Done** (owner: "Start P4-2")
- **PCLm** ([ADR 0046](decisions/0046-pclm-and-raster-format-order.md), accepted by the owner: "Accept ADR 0046"):
  - **`PclmWriter`,** beside the PWG and Apple raster writers, on P4-1's PDF writer: `%PCLm 1.0` on the second line, each page the paper's size, lines gathered into strips and written as each fills, so a page is never held whole;
  - **the planner** reads `pclm-source-resolution-*`, `pclm-strip-height-*` (at most 256 lines, else 16), `pclm-compression-method-preferred` (the first of `flate` and `rle`, else Flate) and `pclm-raster-back-side`. For the HP that's 600 dpi, strips of 32, run-length, rotated backs;
  - PCLm has no 1-bit form, so the planner never asks for it and the writer refuses it.
- **The order of raster formats:**
  - **new public API:** the enum `IppRasterFormat`, `IppNetworkOptions.RasterFormats` and `WindowsOptions.IppRasterFormats`. By default PWG raster, Apple raster, then PCLm, so nothing changes for printers that take either of the first two;
  - **an empty list** turns raster off. A PDF to a printer printed to directly is then refused, and when the printer takes a format the list leaves out, the message names the formats and the option. A Windows queue prints such PDFs through its driver.
- **Tests:** 26 new, on both frameworks:
  - PCLm strips decoded from their streams and compared line by line with PWG raster of the same PDFs: grey and colour, Flate and run-length, odd and over-tall strips, rotated back sides;
  - PDFium reading the PCLm back with the strips in place;
  - the planner's PCLm choices and the format order;
  - the scripted printer: PCLm only, PCLm first, and none allowed.
- **Harness:** `ipp.raster.pclm-pages` and `ipp.raster.format-order`, both passing. The Native AOT check now runs `ipp.raster.pclm-pages` too.
- **Docs:** the network printers guide on raster formats and `RasterFormats`; the Windows guide on `IppRasterFormats`; CHANGELOG.

**Learned**
- **PDFium smooths images it scales,** even by a hair: rendering a PCLm page at its own resolution gives pixels up to 2.6 levels off on average, not exact. Strips 32 lines out of place would be 5 to 19 levels off. So the exact check decodes the strips as a printer does, and PDFium only checks where they land.

**Not done**
- **The HP on paper,** with `RasterFormats` set to PCLm first: in the sign-off, as the plan has it. A printer may read PCLm more strictly than PDFium does.

---

## 2026-11-20: P4-1, a small PDF writer

**Done** (owner: "Start P4-1")
- **`Latiprimere.Ipp.Documents`** ([ADR 0045](decisions/0045-pdf-writer.md)), internal:
  - **`PdfObjectWriter`:** objects by reserved number in any order, streams, the cross-reference table and trailer. Offsets are counted as bytes go out, and a stream of unknown length gets an indirect `/Length`, so the output needn't seek and data is never held whole;
  - **`PdfDocumentWriter`:** pages, images drawn into rectangles, and Courier text, with each image written as it is drawn and each page as it ends;
  - **compression:** Flate through .NET, run-length through an encoder written here (the HP prefers it for PCLm), and data passed through, such as a JPEG;
  - **text:** in Windows-1252, by a table written here; any other character refused with its code point and position.
- **No new dependency;** the writers are `IDisposable` without closing the output.
- **Tests:** 66 new, on both frameworks:
  - byte-level checks of every cross-reference entry and indirect length;
  - documents rendered by PDFium and their pixels checked: Flate and run-length images, a JPEG passed through, escaped text, three page sizes;
  - a 4 MB image streamed to a stream that can't seek;
  - run-length against a separate decoder.
- **Test data:** `quadrants-64x48.jpg`, made with Windows' `System.Drawing`, for JPEG pass-through.
- **Tidied:** the test helper `RecordingStream` from earlier today moved out of its test class into `Fakes`, as CONTRIBUTING.md asks for helper types.

**Not done**
- **Nothing uses the writer yet:** P4-2, PCLm, is next.

---

## 2026-11-20: Phase 4 planned

**Done** (owner: "Let's also plan to add these now. There's no harm starting more feature-rich than the original plan.")
- **[phase-4-plan.md](phase-4-plan.md),** accepted with every decision as recommended (owner: "Accept all"), brings three later items forward so 1.0 starts with them:
  - PCLm, with a choice of raster format;
  - images and plain text;
  - printer and job events.

  Seven work packages, about four to five weeks, with ten decisions proposed. plan.md has the Phase 4 checklist.
- **Found while planning:** neither the HP nor `ippeveprinter` lists any IPP subscription operation. So events would come from CUPS (`ippget`) and the Windows spooler's change notifications, and most network printers would still be polled. The plan says so, and keeps polling as the fallback.

**Next**
- P4-1, the PDF writer, then P4-2, PCLm. P4-5, events, can run alongside them in another session.

---

## 2026-11-20: The CLI sample and IPPS printers

**Done** (owner: "Start the CLI")
- **`LATIPRIMERE_IPP_FINGERPRINTS`** lists, comma-separated, the SHA-256 fingerprints of printer certificates the CLI trusts over IPPS, as `IppNetworkOptions.TrustedCertificateFingerprints` does. Before, it couldn't print to a printer with the self-signed certificate printers nearly always have.
- **A refused certificate** is followed by the line to set, `LATIPRIMERE_IPP_FINGERPRINTS=<fingerprint>`, after checking it against the printer's web page. The library's message names `IppNetworkOptions`, which a CLI user doesn't set.
- **A fingerprint that isn't one** exits with 64, as a malformed address does.
- **Each job status line shows the job's reasons,** such as `[job-completed-successfully]` ([ADR 0043](decisions/0043-job-state-reasons.md)).
- **The harness scenario `samples.cli.ipps-printer`** runs the CLI program against the scripted printer over TLS, checking all of that: it passes, as does `samples.cli.ipp-printer`.

---

## 2026-11-20: CI coverage for today's work and the release scripts

**Done** (owner: "Yes, start those")
- **The Native AOT check runs three more scenarios** (`tools/aot-check/check-aot.sh`):
  - `ipp.faults.stalled-upload`, the stall guard's handler, content and stream ([ADR 0041](decisions/0041-upload-stall-timeout.md));
  - `ipp.lifecycle.cancel-waiting-job`, job reasons through the raw Get-Job-Attributes that SharpIppNext maps to its typed response ([ADR 0043](decisions/0043-job-state-reasons.md));
  - `windows.ipp-route.password-over-ipps`, TLS with a pinned certificate and a password on the Windows route, on the Windows runner ([ADR 0042](decisions/0042-ipps-for-windows-queues-and-uri-authentication.md)).

  Here, natively, on .NET 11 and .NET 10: no trimming or AOT warnings, and every scenario this PC can run passes, the three new ones among them.
- **The release scripts are checked in CI** on the Ubuntu runner, as they run only at a release, and the stable switch only once:
  - **ShellCheck** over `tools/releasing/*.sh`: clean, once two false alarms were marked as intended, as `prepare-release.sh` already marked a third;
  - **`tools/releasing/test-release-scripts.sh`** runs the stable switch and the README status check on scratch copies of the files, with LF and with CRLF line endings: 58 checks. A copy of `switch-to-stable.sh` with a step removed fails it. Once the README says stable, after 1.0, it tests only the status check, so the step keeps passing.
- **The README status check is a script of its own,** `tools/releasing/check-readme-status.sh`, which `prepare-release.sh` calls, so it can be tested without nuget.org. Rechecked through `prepare-release.sh` on the scratch clone: a stable version is still refused while the README says preview.

---

## 2026-11-20: The Windows test printers

**Done** (owner installed them: "Those windows route scenarios installs are sorted")
- **The five Windows route scenarios that need them all pass,** with `LATIPRIMERE_TEST_WINDOWS_OUTPUT` at `C:\ProgramData\Latiprimere\TestOutput`: `fallback-no-pdf`, `fallback-unreachable`, `fallback-password`, `refusal-not-resent`, and the new `fallback-password-for-jobs` ([ADR 0042](decisions/0042-ipps-for-windows-queues-and-uri-authentication.md)), whose printer answers questions freely and asks for a password only to print, and gets no Validate-Job or Print-Job.
- **Every harness scenario:** 55 passed, none failed, 19 skipped: CUPS (the container was stopped), mDNS, and the manual checks.
- **The Windows tests:** 786, none failed. One test was skipped on both frameworks, as it needs `ippeveprinter` from the container.
- **Then with the CUPS container as well** (owner: "Start the container and run the remaining scenarios"):
  - **every harness scenario,** on both .NET 11 and .NET 10: 66 passed, none failed, 8 skipped. The skips are mDNS discovery, which needs a Linux host's network, as Docker Desktop doesn't pass multicast through, and the seven manual checks, which need a person and a real printer;
  - **every test:** 2,534, none failed, 148 skipped. The Windows test that needs `ippeveprinter` passes too. Every skip is the end-to-end xUnit host, which runs only with `LATIPRIMERE_TEST_E2E=1`, and whose scenarios are the ones the console harness ran above.

---

## 2026-11-20: The CUPS integration test, against the container

**Done** (owner: "Start Docker and run the CUPS integration test")
- **Docker started,** and the CUPS test container with it.
- **The test failed as first written:** CUPS gives the cancelled two-sided job only `processing-to-stop-point`, which Latiprimere doesn't explain, and no `job-state-message`. Its reason is in `job-printer-state-message`, a CUPS extension: "Printer cannot print with supplied options."
- **Fixed** ([ADR 0043](decisions/0043-job-state-reasons.md), "Outcome against CUPS"):
  - Get-Job-Attributes asks for `job-printer-state-message` too, in its raw form, since SharpIppNext doesn't model it, with the typed response still read from the same answer;
  - a job with no `job-state-message` takes it instead, ahead of Latiprimere's explanation of the reasons;
  - the test passes on both target frameworks, and three new unit tests cover the fallback.
- **Every test against the container:** 2,534 tests, none failed, 158 skipped. That's 76 more run than without Docker: the CUPS queues, `ippeveprinter` over IPP and IPPS, and the raster integration tests. The skips are the Windows test printers, the Mac and the end-to-end host.

---

## 2026-11-20: The stable release, ready to switch

**Done** (owner: "Start item 7")
- **[releasing.md](releasing.md), "The first stable release (1.0)":** the sign-off, with the command for each check; the switch; the release.
- **`tools/releasing/switch-to-stable.sh`** makes the wording changes when the sign-off is done:
  - the README's and the package README's status say stable;
  - `--prerelease` goes from the install commands in four files;
  - the changelog's notes start with what 1.0 means.

  It's a script rather than changes kept on a branch, because the README's status line names the current version, which each release changes. Nothing user-facing says stable yet.
- **`prepare-release.sh` checks the README's status matches the release,** before changing anything: no preview while it says stable, no stable release while it says preview. So switching the wording and setting `RELEASE_PREVIEW` must go together.
- **Manual mode takes `--fingerprint`** for a printer over IPPS. Without it, the sign-off's IPPS check on the HP couldn't have run: its self-signed certificate would have been refused. The pin is trusted for direct IPP, for a Windows queue sent over IPPS, and for saving the printer's attributes, which used their own connection.
- **Tried on a scratch clone** of the 11.0.7-preview post-release commit:
  - the switch, once, then refusing a second run;
  - `prepare-release.sh` with each pairing of status and version: the two mismatches stop before any file changes; the two matches prepare the release, the stable one with the README saying "stable. Version 11.0.99".
- **Tried against the scripted printer over TLS:** manual mode fails with the fingerprint, then passes `manual.printer-details` and `manual.test-page` with it pinned.

**Not done**
- **The sign-off itself:** the HP and the Mac.
- **latiprimere.com's own pages,** in the website's repository, may still say preview: the checklist says to change them there.

---

## 2026-11-20: Printers anyone can announce, and room to grow after 1.0

**Done** (owner: "Start items 5 and 6")
- **Item 5, a new section in the network printers guide: "Anyone on the network can announce a printer."**
  - What it covers: multicast DNS can't check who's speaking; what Latiprimere guards (UUID checks, IPPS from the same host, shared passwords only to pinned printers); and what it can't.
  - Found while writing it: a printer looked up by name falls back to plain IPP when its certificate isn't trusted. So pinning protects only a printer printed to by its `ipps://` address, and the guide says so.
  - Pointers added from the secure printers page and the Windows WSD matching.
- **Item 6, [ADR 0044](decisions/0044-room-to-grow-after-1-0.md), accepted (owner, "Accept ADR 0044"): each "Later" item can be added after 1.0 without breaking anything.**
  - UI add-ons: new packages.
  - Image and text content: new `DocumentFormat` values and `PrintContent` factories.
  - Events: an optional interface beside `IPrintSystem`, and default-implemented members.
  - Android and iOS: new adapter packages and target frameworks.
- **Before 1.0, as a result:**
  - `DocumentFormat`, `ColorMode`, `PageOrientation` and `VendorOptionKind` say they may gain values, and how to treat one you don't know;
  - CONTRIBUTING.md says which enums may grow and where new features go;
  - IPP printing throws `NotSupportedException` for an unknown document format, as `SubmitAsync` documents, not `ArgumentOutOfRangeException`;
  - plan.md's Later list gives each item's route.
- **Checks:** all 329 links between the site's pages resolve, anchors included; every Latiprimere name the new text uses exists; the API reference is regenerated; 2,528 tests, none failed, 234 skipped.

---

## 2026-11-20: Why a job is in its state

**Done** (owner: "Start item 4")
- **`job-state-reasons` is read** with every IPP job status ([ADR 0043](decisions/0043-job-state-reasons.md), accepted: owner, "Accept ADR 0043"), for CUPS queues, printers printed to directly and Windows queues' jobs sent over IPP.
  - **`PrintJobStatus.StateReasons`,** new: the keywords, in lower case, in order, without `none`; empty for the Windows spooler.
  - **`StateMessage`,** when the printer gives none, explains the most telling of about 30 known reasons: the cause first, then who cancelled, then why a job waits. This closes Spike 1's open item: a job CUPS cancels no longer ends with no explanation.
  - **`WatchStatusAsync`** reports a change of reasons, comparing the lists by content.
- **Tests:**
  - new unit tests: reading and explaining reasons (37 cases), the mapping (4), `WatchStatusAsync` and the default;
  - the harness's four IPP lifecycle scenarios check reasons and messages: all pass;
  - a CUPS integration test for a two-sided job to the one-sided Virtual-IPP queue, which skipped here.
- **Docs:** the job states section of the print options and jobs guide, the API reference, the changelog.
- **Results:** 2,528 tests, none failed, 234 skipped (Docker, the Windows test printers and other platforms); the harness's 35 IPP and Windows-route scenarios: 29 passed, 6 skipped as before.

**Not done**
- **The CUPS integration test hasn't run:** Docker wasn't running here, and CI will run it. Which reasons CUPS gives for the cancelled job is still to see.
- **CUPS's `job-printer-state-message`** and **the Windows spooler's status flags** aren't read (ADR 0043).

---

## 2026-11-20: IPPS for Windows queues, and what printers say they ask for

**Done** (owner: "Start items 2 and 3")
- **Windows queues over IPPS** ([ADR 0042](decisions/0042-ipps-for-windows-queues-and-uri-authentication.md), accepted: owner, "Accept ADR 0042"). Four new settings: `WindowsOptions.IppTrustedCertificateFingerprints`, `IppServerCertificateValidationCallback`, `IppCredentials` and `IppPrinterCredentials`.
  - **The same rules as direct IPP,** from code now shared between the two: passwords only over TLS, and with a shared password a WSD queue's printer must be pinned.
  - **IPPS first** for a WSD queue's printer that announces it, once trust is configured, with plain IPP if the encrypted connection fails.
  - **Checked at creation,** with messages naming `WindowsOptions`.
  - **No more silent fallbacks:** a refused certificate is logged as a warning with its fingerprint; other failures at Information. A TLS failure at Print-Job now sends the job through the driver.
- **`uri-authentication-supported` is read,** with `printer-uri-supported`, matched by scheme, port and path, since printers name themselves rather than the address used.
  - **The Windows route:** a printer asking for a password it won't be sent, or for `digest`, `certificate` or `negotiate`, has its jobs printed by the driver, without Validate-Job or Print-Job. Before, a printer that answered questions freely but wanted a password to print failed the job with `PrintAuthenticationException`.
  - **Direct IPP doesn't refuse early,** so a printer that misreports still prints. Its authentication refusals now name its `ipps://` address, or say the authentication it wants can't be given.
- **Scripted printer:** `FakePrinterOptions.RequiresCredentialsForJobsOnly`, as most real printers ask.
- **Tests:**
  - new unit tests for the reader (13 cases), the refusal hints, the route's security (12), and the factory's checks (6);
  - harness: `windows.ipp-route.password-over-ipps` passes here; `windows.ipp-route.fallback-password-for-jobs` needs the Windows test printers, so it was skipped;
  - the existing security, route and fault scenarios still pass.
- **Docs:** the Windows section of the CUPS and Windows page, with a new example in `CupsAndWindows.cs`; the secure printers page; ADR 0037's "Not done"; the API reference; the changelog.
- **Results:** 2,440 tests, none failed, 232 skipped (Docker, the Windows test printers and other platforms); the harness's 35 IPP and Windows-route scenarios: 29 passed, 6 skipped for want of the Windows test printers and a virtual IPP printer.

**Not done**
- **`windows.ipp-route.fallback-password-for-jobs`** hasn't run: it needs the Windows test printers (`tools/windows-test-printers`, elevated).
- **Not tried on a real printer:** the HP asks for no password, and its WSD queue isn't on this PC.

---

## 2026-11-20: A time limit on a printer that stops taking a job

**Done** (owner: "Yes, start item 1", from the review of what's left before 1.0)
- **`IppNetworkOptions.UploadStallTimeout`** ([ADR 0041](decisions/0041-upload-stall-timeout.md), accepted), 5 minutes by default (owner: "Keep 5 minutes"). It closes what the sweep of 2026-11-19 left open: a Print-Job had no time limit if the printer stalled.
  - A job fails when one write of its document, or the wait for the answer once it's all sent, takes longer.
  - The time between writes isn't counted, so rendering raster pages isn't a stall, and a printer that keeps reading, however slowly, is never cut short.
  - The `PrintException` says whether the printer stopped taking the document or was sent it all and didn't answer.
  - It isn't a connect failure, so a routed Windows queue doesn't print the job through the spooler as well. It isn't resent.
  - Windows queues routed over IPP get the default. CUPS is unchanged.
- **Found on the way: Windows reports a single large socket write as finished once it's queued.** SharpIppNext writes a seekable document in one write, and 64 MB was "sent" in 24 ms to a printer reading nothing. So writes go on in 64 KiB pieces, each timed. Without them, a stall would have been reported as a missing answer, and a slow printer reading a large PDF cut off after 5 minutes.
- **Scripted printer:** `FakePrinterBehaviour.StallPrintJobUpload` stops reading a Print-Job after its IPP header. Stopping the printer releases such a request, as Kestrel no longer sees the client hang up.
- **Tests:**
  - 30 new unit tests: the watch, the stream's pieces, the handler, the option and factory checks, and the stall not counting as a connect failure;
  - three over real TCP: a printer that never reads, with a seekable and a forward-only 64 MB document, and one that never answers;
  - the harness scenario `ipp.faults.stalled-upload`, through the public API: it fails after the 2 s limit set there, and the job is sent once.
- **Docs:** the network printers settings table, the troubleshooting guide, the API reference and the changelog.
- **Results:** 2,366 tests, none failed, 228 skipped (Docker, the Windows test printers and other platforms); the harness's 33 IPP and Windows-route scenarios: 28 passed, 5 skipped for want of the Windows test printers and a virtual IPP printer.

**Not done**
- **Not tried on a real printer:** making the HP stall on purpose isn't practical.
- **The changelog** has a second `## Unreleased` heading above the one the 11.0.7-preview post-release pull request turns into that release's, so the entry isn't counted as 11.0.7's. Merge that pull request first.

---

## 2026-11-19: P3-9 begun: the 1.0 API, the docs against it, and housekeeping

- **Timing flakes:** a macOS CI failure in the busy-retry test was a race with the real clock; the test now uses a clock that moves on by a fixed step. A sweep found one more, in the Happy Eyeballs tests, now released by the test itself. The others have wide margins.
- **API review for 1.0** ([api-review-1.0.md](api-review-1.0.md), [ADR 0040](decisions/0040-api-review-1-0.md)): all seven decisions as recommended (owner). .NET spellings in public names; factory overloads taking an `ILoggerFactory`; `PrintCertificateException`; `IPrinter.GetJobAsync`, with Windows jobs routed over IPP given `ipp:` IDs; `VendorOption.MinValue` and `MaxValue`; the rules for changing the API after 1.0 in CONTRIBUTING.md.
- **11.0.6-preview** was released the same day, before the decisions were applied, and shipped names the review counted as unshipped. The renames went ahead with compatibility suppressions; the two-argument `IppNetworkPrintSystemFactory.Create` stays. The working tree has the release commit's changes, and `main` compares with 11.0.6-preview, as the 1.0 release will.
- **Releases and the compatibility baseline:** the release workflow left `main` comparing its packages with the release before the one just made, so a change to something that release first shipped passed on `main` and failed at the next release. Now the post-release pull request has a second commit, made by `tools/releasing/post-release.sh`, that sets the baseline to the version just released and removes the compatibility suppressions, which package validation would fail on once unneeded. `anything-to-release.sh` doesn't count that commit's changes. Both scripts were tried in a scratch repository, with LF and CRLF files; the workflow itself runs at the next release.
- **Docs review against the 1.0 API:** 295 links between pages resolve, 140 to anchors; every Latiprimere name in the pages exists; six pages updated for the new API. The website builds, type-checks, lints and passes its unit and smoke tests against them.
- **Housekeeping:**
  - The mDNS trial passed in all 17 CI runs since the fixes of 2026-11-17, so it's now a normal CI job that can fail the build ([ADR 0029](decisions/0029-end-to-end-test-harness.md)).
  - [plan.md](plan.md): Spikes 0 and 2, the end-to-end harness, the direct IPP adapter and the documentation are ticked. What stays open waits on the Mac (Spikes 1 and 4, P3-8), the HP (raster, IPPS) or 1.0 itself.
  - The risks tables in plan.md and phase-3-plan.md are brought up to date. New: only one real printer tried, and the API frozen at 1.0. The `Latiprimere.` ID prefix isn't reserved yet: the packages aren't shown as verified on nuget.org.

- **Sweep for bugs, security and performance issues:**
  - Fixed: the Windows `GetJobAsync` said a job sent over IPP was gone when its printer couldn't be reached; it now throws `PrintException`. `WindowsPrinter`'s cached IPP printer and its UUID are one object, replaced and forgotten atomically. An accepted certificate clears an earlier refusal, so errors don't quote a stale fingerprint. HTTP redirects aren't followed.
  - Updated PDFium to 160, SharpIppNext to 5.0.3, xunit.v3 to 4.0.3 and StyleCop.Analyzers to 1.3.180; added `.github/dependabot.yml`.
  - Checked and sound: TLS and credential handling, XML parsing (no DTDs), the address store, bounded raster and GDI memory, vendor options, catalog isolation and disposal.
  - Left open: a Print-Job upload has no time limit if a printer stalls, unless the caller passes a token; and nothing in the docs says a device on the network can pose as a discovered printer.

## 2026-11-18: P3-6, remembered addresses that survive a restart

**Done** (owner: "Yes, start P3-6")
- **`IppNetworkOptions.AddressStorePath`** ([ADR 0038](decisions/0038-remembered-addresses.md)) keeps each discovered printer's name, address, IPPS address, UUID, make and location in a JSON file:
  - read when the print system is created;
  - written, through a temporary file, whenever a listing or lookup finds a new address, IPPS address or UUID;
  - a missing, damaged or unwritable file is logged, never an error, and nonsensical entries are skipped;
  - a remembered address is still used only while the printer there reports its UUID.
- **Native AOT:** the JSON goes through a source-generated `System.Text.Json` context. CI's AOT check now also runs `ipp.discovery.remembered-address` natively.
- **Tests:**
  - 9 new unit tests, including a restart in which a printer silent on mDNS is found without a search, and one in which another printer answers at the address and isn't used;
  - the harness scenario `ipp.discovery.remembered-address`, through the public API: it passes.

**Not done**
- **Trust on first use,** which could keep its pins in the same file, isn't built: it's opt-in and no one has asked for it.
- **Not checked on the HP asleep;** the restart is checked against the scripted printer.

---

## 2026-11-18: P3-5, IPPS and authentication for direct IPP

**Done** (owner: "Yes, start P3-5")
- **Certificates** ([ADR 0037](decisions/0037-ipps-and-authentication.md)): the system's trust, then fingerprints pinned in `IppNetworkOptions.TrustedCertificateFingerprints`, then `ServerCertificateValidationCallback`. A refused certificate's `PrintException` gives its SHA-256 fingerprint, taken from the TLS handshake, and says where to pin it.
- **Credentials:** `IppNetworkOptions.Credentials` for every printer, and `PrinterCredentials` for one, are sent as HTTP Basic only over TLS. A printer asking for a password over plain IPP is refused, saying to use its `ipps://` address.
- **IPPS preferred once trust is configured (D4):** discovery keeps a printer's IPPS address as well, and lookups by name try it first, falling back to plain IPP when its certificate is refused.
- **Tests:**
  - 26 new unit tests;
  - harness: `ipp.security.pinned-certificate`, `ipp.security.password-over-ipps` and `ipp.security.password-not-sent-in-clear` are new, and `ipp.security.untrusted-certificate` checks the fingerprint. All five security scenarios pass over real TLS;
  - an integration test for `ippeveprinter` over IPPS: refused with a fingerprint, pinned, printed. It passed here against the scripted printer serving TLS; CI runs it against the container, and it skips, saying why, if that `ippeveprinter` doesn't offer TLS.

**Not done**
- **The HP over `ipps://…:443`** with its certificate pinned (the plan's "done when"): it needs the printer on. It prints a test page only when you say.
- **Trust on first use** waits for P3-6's store. **`uri-authentication-supported`** isn't read. **The Windows route** still uses the system's trust only.

---

## 2026-11-18: CI fixes after the Phase 3 push

**Done** (owner: "The macos and ubuntu ci jobs failed")
- **The raster integration tests** sent straight through the client, or through a context without busy retries. CI runs each target framework's tests at once against one `ippeveprinter`, which takes one job at a time, so one got `server-error-busy`. Both tests now resend for up to two minutes, as the print system does. Checked against the scripted printer turning three jobs away as busy.
- **Every CUPS integration test on macOS** was refused at `127.0.0.1:631`. The runner's CUPS log showed why:
  - launchd starts cupsd on demand, and cupsd exits after a minute with nothing to do ("will restart on demand");
  - launchd then starts it again only for its socket, `/private/var/run/cupsd`, not for TCP;
  - the build took longer than that minute, so the tests found nothing listening.

  The tests now reach a Mac's CUPS through the socket: CI, `tools/test-harness/run.sh`, the macOS printers README and CONTRIBUTING. That's what Latiprimere does on a Mac by default, so applications aren't affected; only the test settings forced TCP.
- **The Native AOT check then failed on macOS:** `check-aot.sh` wakes cupsd before the native harness runs, and also waited for the server to answer on its port. It read `/private/var/run/cupsd` as a host and port and waited for `/private/var/run/cupsd:631`. A socket path now needs only the scheduler to answer through it; a `host:port` server is still checked on its port. Checked locally with stand-ins for `lpstat` and `nc`.

**Not done**
- **Not run on a Mac here;** the next CI run checks it.

---

## 2026-11-18: P3-4, Windows WSD queues over IPP

**Done** (owner: "Start P3-4")
- **WSD queues matched by UUID** ([ADR 0036](decisions/0036-wsd-queues-over-ipp.md)): with `PrintPdfOverIpp` on, a queue without an exactly known URI routes when:
  - its WSD port's `Printer UUID`, read from the registry, is announced over mDNS by a printer;
  - and that printer reports the same `printer-uuid` when asked.

  The route remembers each printer found and forgets it when it stops answering or reports another UUID. A UUID nobody announced isn't searched for again for five minutes. A failed search leaves the job with the driver.
- **Raster through the route:** the route gets the Windows rasteriser and `MaxRenderDpi`, so a printer that takes PWG raster or Apple raster but not PDF routes too. A raster job that can't be planned, such as a printer whose default paper has no size, prints through the driver instead.
- **Seen on this PC:** the HP's WSD queue is gone; the Canon TS7500i's WSD port records `Printer UUID = 00000000-0000-1000-8000-00117d58570e`, read without administrator rights. No IPP printer answered mDNS during the session.
- **Tests:**
  - 28 new unit tests: the route's matching, remembering and five-minute wait, routed PDF and Apple raster jobs, mismatched and missing UUIDs, an unreachable match, a raster job that can't be planned, port-name checks, and mDNS's UUID pick;
  - a read of every WSD port's UUID on the machine, checked against the registry;
  - a manual harness scenario, `manual.windows-queue-over-ipp`, for the HP;
  - harness: `windows.ipp-route.raster-to-printer` is new, and `windows.ipp-route.fallback-no-pdf`'s printer now takes neither PDF nor a raster format.
- **Fixed, from P3-1:** `windows.ipp-route.refusal-not-resent` still expected the refused job's Print-Job, which Validate-Job now prevents. It runs only with the Windows test printers switched on (`LATIPRIMERE_TEST_WINDOWS_OUTPUT`), which P3-1's run didn't have. It now checks for one Validate-Job and no Print-Job.
- **Results:**
  - 2,054 tests, 1 failed, 204 skipped. The failure is the connection-racing test `GivenLoserConnectsAfterWinnerWhenConnectThenLoserConnectionIsClosed`: it passed 3 runs out of 3 on its own, its code is unchanged, and its 250 ms margin between the two addresses can be lost under the full run's load;
  - every harness scenario this PC can run passes with the Windows test printers on: 46 passed, 19 skipped;
  - the Native AOT check publishes without warnings and passes 6 scenarios. Routing a WSD queue isn't among them: it needs a real WSD queue and printer.

**Not done**
- **The HP's queue printing over IPP** (the plan's "done when"): the HP's WSD queue is no longer on this PC, and the HP was off. With the printer on and its queue re-added, run the manual scenario. It prints 2 sheets, and only after you say yes:

  ```powershell
  dotnet run --project tests/Latiprimere.TestHarness -- manual --printer "windows:HP ENVY 5640 series" manual.windows-queue-over-ipp
  ```
- **Microsoft's IPP Class Driver queues:** unexamined, since none is available.
- **Standard TCP/IP ports** aren't matched: a host alone doesn't identify a printer.

---

## 2026-11-18: P3-3, printing PDFs as raster

**Done** (owner: "Yes, start P3-3")
- **PDFs to direct IPP printers that can't take PDF** go as PWG raster, or else Apple raster, when a PDF rasteriser is registered ([ADR 0035](decisions/0035-printing-pdfs-as-raster.md)):
  - settings come from the job's options and the printer's raster attributes, read when the job is submitted: resolution (the printer's default, limited by the new `IppNetworkOptions.MaxRenderDpi`), colour space, paper, sides and back-side turns;
  - `orientation-requested` isn't sent, as the pages are already turned;
  - pages render on a worker thread into a pipe that is Print-Job's document, uploaded chunked and gzipped when the printer offers it;
  - a busy printer gets the pages rendered again; a rendering failure is thrown as itself.
- **Public API:** `IppNetworkOptions.MaxRenderDpi`, and `IppNetworkPrintSystemFactory.Create(IPdfRasterizer?, IppNetworkOptions?)`. `AddLatiprimereIpp()` uses a rasteriser registered with `AddLatiprimerePdfium()`. Without one, the job is refused, naming Latiprimere.Rendering.Pdfium.
- **Page sizes as libcups makes them:** pixels and points are worked out from hundredths of a millimetre, rounded down, so A4 at 600 dpi is 4,960 × 7,015. The first harness run caught the encoder making it 4,961 wide, a pixel more than CUPS and Apple send; P3-2's encoder and tests are corrected.
- **Tests:**
  - planning, with the HP's real `urf-supported` and `ippeveprinter`'s attributes;
  - the printer with a fake client, decoding what arrives page by page;
  - four harness scenarios on the scripted printer, over real HTTP: `ipp.raster.pwg-pages`, `ipp.raster.apple-raster-two-sided`, `ipp.raster.busy-renders-again` and `ipp.raster.no-rasterizer-refused`;
  - an integration test through the real client that the real `ippeveprinter` must read. It passes here against the scripted printer, standing in, and runs against `ippeveprinter` in CI.
- **Docs:** [network-printers.md](site/print-systems/network-printers.md) has a section on printers that don't take PDF, and the example registers PDFium.
- **Native AOT:** CI's check now also runs `ipp.raster.apple-raster-two-sided` natively, on every runner.

**Not done**
- **The HP on paper** (the plan's "done when"): a test page, colour and grey, A4, two-sided. Not printed: it needs the printer on and your go-ahead (D9).
- **`ippeveprinter` reading the streamed raster** wasn't checked here, because Docker wasn't running. CI runs it.
- **Windows queues** in front of raster-only printers still print through their driver, until P3-4.

---

## 2026-11-18: P3-2, raster encoders

**Done** (owner: "Yes, start P3-2")
- **PWG raster and Apple raster encoders** ([ADR 0034](decisions/0034-raster-encoders.md)), internal in `Latiprimere.Ipp/Raster`:
  - `RasterDocumentEncoder` streams an `IRasterDocument` to either format in 1-bit black (PWG raster only, Bayer-dithered), 8-bit grey or sRGB, at any square resolution;
  - each page is fitted, centred and never enlarged, onto the paper, and turned a quarter for landscape;
  - two-sided jobs' back sides are flipped or rotated as the printer's `pwg-raster-document-sheet-back` or `DM1` to `DM4` asks;
  - bands are capped at 16 MiB and repeated lines are folded, so a blank A4 page at 600 dpi is under 4 KB.
- **Public API:** `RasterBand.Rotation` and the `RasterRotation` enum. PDFium renders the page turned, with no extra memory.
- **Tests:**
  - `RasterDocumentReader` in Latiprimere.Testing decodes both formats, written apart from the encoder;
  - line encoding with known bytes and 200 random lines;
  - a synthetic four-quadrant document for every turn, fit, back side, band split and colour space;
  - three real PDFs through PDFium in both formats, grey and colour, matching PDFium's own render pixel for pixel;
  - `ippeveprinter` integration tests print PWG raster from a three-page PDF in grey at 300 dpi and black at 600 dpi, and expect the job to complete.
- **Results:**
  - 1,910 tests, 0 failed, 192 skipped;
  - the Native AOT check publishes without warnings and passes 5 scenarios (2 skipped: no CUPS or `ippeveprinter` container here). Nothing public reaches the encoders until P3-3, so for now the trimming analysers at build vouch for them, not the published harness.

**Not done**
- **The `ippeveprinter` tests** didn't run here: Docker wasn't running. They run in CI.
- **Paper:** no real printer has printed the encoders' output yet; P3-3 prints Apple raster to the HP.

---

## 2026-11-18: Phase 3 planned; P3-1, Validate-Job

**Done** (owner: "Let's make a start on phase three. Put together a plan for the work first", then "Yes, start P3-1")
- **[phase-3-plan.md](phase-3-plan.md):**
  - work packages P3-1 to P3-9, with what already exists for each, an order, risks, and decisions D1 to D9, all accepted as recommended;
  - recorded on the way: the HP takes Apple raster (`urf-supported`: `RS300-600`, `W8`, `SRGB24`, `DM3`) and PCLm but not PDF, and `ippeveprinter` takes PWG raster (`black_1`, `sgray_8`);
  - `IRasterDocument.RenderBand` already gives what the raster encoders need.
- **Validate-Job** ([ADR 0033](decisions/0033-validate-job.md)):
  - `IppPrinter` sends Validate-Job, vendor attributes included, before Print-Job when the context asks for it and the printer lists the operation, which is now read at lookup (`operations-supported`);
  - an IPP client error refuses the job before the upload; a server error such as busy skips the check, logged at Debug;
  - `IppNetworkOptions.ValidateJobs` (default `true`); Windows queues routed to IPP always validate; CUPS never does;
  - `IIppClient.ValidateJobAsync` sends it raw, as Print-Job with vendor attributes is.
- **The harness's `ipp.submission.unsupported-value-refused`** now checks that the refusal comes from Validate-Job and that no Print-Job is sent.
- **Fixed in passing, in the harness:** two CUPS-only example scenarios ran without a CUPS server and failed. `DescribeMissing` reported the missing container only when a CUPS server was set; it now says there's no CUPS test server.
- **Results:**
  - 1,842 tests, 0 failed, 188 skipped;
  - every harness scenario this PC can run passes;
  - the Native AOT harness publishes without warnings and passes the Validate-Job, busy and Windows-route scenarios.

**Not done**
- **The real HP:** not checked, because it was off: neither its link-local address nor mDNS answered. Validate-Job alone prints nothing, so the check is safe whenever it's on.

---

## 2026-11-18: Second review's fixes

**Done** (owner: "Let's run another sweep through", then "Fix all seven")
- **The CLI** reports `ArgumentException`s (a vendor option the printer lacks, a ticket that isn't one) and files it can't read as messages, exiting with code 64, instead of crashing; `print-capabilities --ticket` with no file says so.
- **Remembered refusals:**
  - an IPP printer that refuses the vendor option request, with a client error or an unreadable answer, isn't asked again by the same `IPrinter`;
  - a Windows driver without Print Ticket support isn't tried again;
  - so each costs one round trip and one log entry, not one per capabilities read;
  - looking up a job's paper and tray no longer opens a Print Ticket session.
- **The queue report:**
  - lists queues with a plain `Get-Printer`, which doesn't ask print servers;
  - reads each queue's details in its own try, so one that fails is recorded with its error rather than stopping the report;
  - matches `-PrinterName` exactly, warning about names it doesn't find.
- **IPP text values** aren't offered as choices, since they'd go back as names.
- **`PrintTicketSession.Dispose`** runs once, however often it is called.
- **Tests:**
  - each of the three AddLatiprimere… methods passes DI's logger factory on, and logs nothing without one;
  - a refusal is remembered and a connection failure isn't;
  - a double Dispose leaves COM working, checked with Microsoft Print to PDF.
- **Docs:** the guide's example shows limits that aren't reported as "any", and the guide says what isn't listed and what's refused.
- **Results:** 1,830 tests, 0 failed, 188 skipped. The Native AOT harness publishes without warnings and passes the vendor option scenarios.

---

## 2026-11-18: Review fixes for the vendor option work

**Done** (owner: "Let's run a sweep for bugs, potential performance, security issues etc.", then "Fix all ten")
- **IPP:**
  - resolution values are inferred only for attributes ending in `-resolution`, so `cups:resolution` = `600dpi` is sent as a name, as before;
  - the vendor option request runs after the typed one, not alongside it, since some printers take one connection at a time; if it fails, the capabilities list no vendor options and the failure is logged, instead of the whole capabilities read failing.
- **Windows:**
  - a missing `prntvpt.dll` is a `PrintException` at the interop boundary, so capabilities still work without it;
  - parameters the driver expects encrypted, such as Print to PDF's PDF passwords, aren't listed;
  - options the device or an administrator rules out are refused, as they aren't listed;
  - feature keys are checked against the Print Capabilities for the job's saved `windows:devmode`;
  - copied features carry namespace declarations made below the document's root;
  - the default DEVMODE is read once per capabilities read.
- **Logging:** `Latiprimere.Ipp`, `Latiprimere.Cups` and `Latiprimere.Windows` now reference `Microsoft.Extensions.Logging.Abstractions`. Their contexts carry a logger from DI's `ILoggerFactory`; the public factories log nothing. What used to be swallowed is now logged.
- **Conventions:** messages come from resources, literals are named constants, the XML reader settings and the keyword naming are each written once (`PrintSchemaText.CreateReaderSettings`, `IppKeywords.Describe`), and the tests share one `RecordingLogger` in Latiprimere.Testing.
- **CONTRIBUTING.md:** the dependency rule now names `Latiprimere.Ipp` as the one adapter the others may reference (ADRs 0006 and 0027), and the AOT note points to the scenario list in `check-aot.sh`.
- **Tests:** 1,808, 0 failed, 188 skipped. The Native AOT publishes for both targets have no trimming or AOT warnings, and the vendor option scenarios pass natively.

**Learned**
- **`cups:Resolution`, as first reported, was never accepted:** vendor option names must be lowercase IPP keywords, so CUPS's capitalised PPD option names can't be set through `cups:`. That's an existing limit of ADR 0026, worth knowing for drivers whose options are all PPD-named.

**Not done**
- A Windows capabilities read still opens a Print Ticket session, which for a queue shared from a print server may go to the server. It isn't cached, since the driver's settings can change between reads.

---

## 2026-11-18: Vendor options in the capabilities, Windows Print Capabilities, and the queue report

**Done** (owner: "Build both, but also include 2B and 2C rather than waiting for someone to ask for it. Let's go as fully featured as we can.")
- **The queue report** ([tools/windows-queue-report](../tools/windows-queue-report/README.md)): a read-only PowerShell script that records each Windows queue as JSON, in about 15 seconds:
  - `Get-Printer`, `Get-PrinterPort` and `Get-PrinterDriver`, every property;
  - the spooler and port monitor registry keys;
  - the queue's Plug and Play device and the other devices of the same printer.

  The first version looked each device's container up one at a time and took minutes; one batched call fixed it.
- **What it found** (ADR 0027, "Follow-up"):
  - Windows had set up a queue for the HP itself, `HPA495A2 (HP ENVY 5540 series)`, on a WSD port with HP's inbox class driver, not Microsoft's IPP Class Driver;
  - the WSD port's registry key records `Printer UUID = 1c852a4d-…`;
  - asked over IPP, the printer's `printer-uuid` is `urn:uuid:` and the same value.

  So WSD queues can be matched exactly to IPP printers found over mDNS. That's left for Phase 3, since this printer doesn't take PDF over IPP.
- **Vendor options in `PrinterCapabilities`** ([ADR 0032](decisions/0032-vendor-options-in-capabilities.md)): `VendorOption` and `VendorOptionChoice` records and a `VendorOptionKind` enum in Latiprimere.Abstractions. Every key and value listed can be set in `PrintOptions.VendorOptions` as it is.
  - **IPP:**
    - a raw Get-Printer-Attributes request for the `job-template` group, alongside the typed one, through the new `IIppClient.GetPrinterAttributeListAsync`;
    - attributes from `job-creation-attributes-supported`, minus what the typed options send;
    - collections skipped by their nesting, since the flattened encoding names a member's values after the member (`media-type` turned up from `media-col-database`);
    - resolutions written `600dpi`, which the vendor option encoder now sends as `resolution`.
  - **Windows:**
    - the driver's Print Capabilities and default ticket read in one Print Ticket session, with features as `windows:feature:` keys and parameters as `windows:parameter:` keys, under the document's own prefixes;
    - options without names identified by their scored properties (`psk:PagesPerSheet=4`);
    - at print time the keys are checked against the Print Capabilities and copied into a second delta ticket, merged after `windows:print-ticket`.
- **`IWindowsPrinter`** (public, in Latiprimere.Windows): `QueueName`, `GetPrintCapabilitiesAsync(printTicket)` and `GetDefaultPrintTicketAsync()`.
  - The Print Ticket code moved into a `PrintTicketSession` class: one provider and one COM initialisation, used on one thread.
  - `SafeComStreamHandle` gained `Read`, through the vtable as before.
- **Tools:**
  - the CLI's `caps` lists vendor options; `print-capabilities` writes the driver's documents; `print --ticket FILE` sends a ticket file;
  - the harness gained `ipp.vendor-options.listed-and-sent` and `windows.vendor-options.listed-and-sent`, both in CI's Native AOT check;
  - manual mode saves the vendor options and, on Windows, the driver's documents;
  - the docs' capabilities guide gained vendor option and Print Capabilities sections, with examples that run in the examples sample.
- **Tests:**
  - the solution: 1,790 tests, 0 failed, 188 skipped (no spooler test printers or CUPS container on this PC);
  - IPP vendor options against four captured responses (HP ENVY 5640, `ippeveprinter`, two CUPS 2.4 queues), each listed value sent back with the tag it was listed with;
  - Windows Print Capabilities against a document modelled on the HP and XPS drivers;
  - the five related harness scenarios, normally and as Native AOT builds for both targets, with no trimming or AOT warnings.

**Learned**
- **Microsoft Print to PDF's vendor namespace includes its driver version** (`…/Microsoft_Print To PDF/10.0.26100.9974/`), while the Print Ticket API's prefix for it is `ns0000`. Keys use prefixes, so a driver update doesn't break saved settings.
- **Through the HP's own driver,** pages per sheet 4, Best quality and HP Premium Plus Photo paper were merged and read back from the DEVMODE; nothing was printed.
- **XPS Document Writer keeps an image compression choice in its DEVMODE,** but its output files held the same images either way: page images drawn through GDI aren't recompressed. It's a poor printer for checking that a feature takes effect.
- **`print-quality` on IPP printers** came out as Draft, Normal and High for every capture. CUPS queues add `job-priority` (1 to 100), `job-sheets`, `number-up` and `job-hold-until`.

**Not done**
- Nothing committed or pushed.
- No vendor option has been printed on paper.
- Nested Print Schema features and IPP collections aren't listed; `windows:print-ticket` still reaches nested features.
- A queue on Microsoft's IPP Class Driver hasn't been examined.

---

## 2026-11-18: Print Tickets on Windows, and release numbering

**Done** (owner: "Let's continue with phase 2", "the release process is incrementing the version number twice rather than once … Can you also investigate that", and "Consider those ADRs accepted")
- **Why 11.0.4 was skipped:**
  - the build number was the Release workflow's run number;
  - pull request #6 merged `main` into `release` when `main` had nothing new but 11.0.3's post-release commit, so the merged commit had exactly `v11.0.3-preview`'s files;
  - that push started run 4, which pushed `post-release/v11.0.4-preview` and was then cancelled;
  - the next real release was run 5, so 11.0.5.
- **Fixed** ([ADR 0030](decisions/0030-release-numbering.md)):
  - [next-version.sh](../tools/releasing/next-version.sh) numbers a release one after the highest build number on nuget.org or in the tags, so failed and cancelled runs leave no gap; it prints `11.0.6-preview` now;
  - a new first job, `check`, stops a release whose files are exactly the latest release tag's ([anything-to-release.sh](../tools/releasing/anything-to-release.sh));
  - [published-versions.sh](../tools/releasing/published-versions.sh) reads nuget.org once for all three scripts.
- **A second gap, in the changelog:**
  - 11.0.5's notes had been added under the released `## 11.0.3-preview` heading, so 11.0.5 had no entry;
  - the next release would have refused to start: prepare-release.sh looked for a dated heading for the previous version, while a release without notes is allowed;
  - now prepare-release.sh checks that the previous release's tag is in the merged commit's history;
  - it refuses a changelog that changed since that tag without a `## Unreleased` heading;
  - the three 11.0.5 notes have their own entry.

  A dry run in a scratch worktree on main's tip prepared 11.0.6-preview. On the commit before 11.0.5's post-release merge, it stopped as it should.
- **ADRs accepted:** 0011, 0019, 0020, 0022, 0024, 0025, 0026 and 0028 (0028's build number now superseded by 0030).
- **Phase 2's last items:**
  - the capability model and Windows PDF printing via PDFium were already done: reading in Spike 5, choosing on 2026-11-16, real paper on 2026-11-17; ticked;
  - `windows:print-ticket` is built ([ADR 0031](decisions/0031-windows-print-tickets.md)). The value must be XML with a `psf:PrintTicket` root, and is re-encoded as UTF-8. PDF jobs merge it onto the driver's defaults, or onto `windows:devmode`, through `prntvpt.dll`, and the typed options are applied after it.
- **Tests:**
  - 12 new unit test cases;
  - 3 integration tests with Microsoft Print to PDF: a merged A5 ticket gives a DEVMODE with paper 11, the driver refuses a malformed ticket with `ArgumentException`, and a PDF printed with the ticket comes out A5;
  - the end-to-end scenario `windows.output.print-ticket`, which the Native AOT check now runs as well.
  - The whole solution: 1,686 tests, 0 failed, 182 skipped (no spooler test printers or CUPS container on this PC).
  - The CLI sample and the harness published with Native AOT without trimming or AOT warnings. The native harness passed `windows.output.print-ticket` and `windows.output.paper-and-orientation`.

**Learned**
- **COM without COM interop:** the Print Ticket API wants `IStream`s. Streams from `CreateStreamOnHGlobal`, with `Write`, `Seek` and `Release` called through unmanaged function pointers on the vtable, need no generated COM wrappers, and work under Native AOT.
- **A delta ticket can be tiny:** naming `psk:ISOA5` alone was enough. Microsoft Print to PDF's driver filled in the size's properties.

**Not done**
- Nothing pushed or committed; the leftover remote branch `post-release/v11.0.4-preview` is still there.
- The Print Ticket hasn't been tried with a vendor driver's own features, or on real paper.

---

## 2026-11-17: run.sh on Linux (WSL Ubuntu 20.04)

**Done** (owner: "run.sh on a Linux machine next", then "Install .NET in WSL")
- **Set-up:** the .NET 11.0.100 SDK, with the .NET 10 runtime and ASP.NET Core, installed in WSL's `~/.dotnet` with Microsoft's `dotnet-install.sh`, without `sudo`. The working tree, uncommitted changes included, was copied to `~/latiprimere-run`, leaving out `bin`, `obj` and `out`. Docker is Docker Desktop's, through WSL integration.
- **Results:**
  - normal mode, after the fix below: 37 passed, 19 skipped (Windows printers, manual, mDNS), 0 failed;
  - `--packages`: 37 passed, 19 skipped, 0 failed, with the packed version under test;
  - `--xunit` on net10.0 and net11.0: 74 passed, 38 skipped, 0 failed.
- **The container check** made the container afresh for the new output path and it came up healthy.
- **Fixed `ipp.faults.dual-stack`:** it assumed `localhost` resolves to both `::1` and `127.0.0.1`, as on Windows. Ubuntu's `/etc/hosts` gives it `127.0.0.1` only and names `::1` `ip6-localhost`, so the IPv6-only printer was rightly refused. The scenario now looks up `localhost` first. On each family it resolves to, the printer must be found within 1.5 s; on a family it doesn't, the lookup must fail with a `PrintException` within 1.5 s rather than wait. In WSL that took 5 ms; Windows still finds both. The limit in its check names no longer follows the machine's locale ("1,5 s").

**Learned**
- **WSLg's runtime folder:** .NET stopped at its first command because `XDG_RUNTIME_DIR` (`/mnt/wslg/runtime-dir`) lacked the owner and permissions its named mutexes expect. A private folder fixed it; the harness README says how. This comes from the WSL environment, not from the scripts.

**Not done**
- **`--aot`** needs `clang` and `zlib1g-dev`, which need `sudo apt`; not installed.
- **`--host-network`:** not tried. In WSL, the "host" network is Docker Desktop's virtual machine, not a real Linux host, so the CI `mdns` job remains its real test.
- **macOS:** `run.sh` hasn't run on a Mac.
- **Clean-up:** `~/.dotnet`, `~/dotnet-install` and `~/latiprimere-run` remain in WSL, about 2 GB with the build output, plus NuGet's package cache in `~/.nuget`; the test container now mounts the WSL copy's output folder, and `run.ps1` recreates it for Windows on its next run.

---

## 2026-11-17: The run scripts make a stopped test container afresh

**Done** (owner: "Update run.sh to recreate the container after a restart")
- **`tools/test-harness/run.sh`** reads the container's state before `docker compose up`. A container that exists but is stopped, or running but unhealthy, is made afresh from the image (`--force-recreate`). That is how it is left after the host restarts, since it has no restart policy, and starting it again would reuse what the last run left in it. A healthy or starting container is left running, so its job numbers aren't reset every run. `entrypoint.sh` already copes with a restart since the same morning; this gives a clean container either way.
- **Checked here** with the same lines in Git Bash: after `docker stop`, the state read "exited unhealthy", and the container was recreated and came back healthy. Run again while healthy, it was left running. The script's syntax is checked; the whole script still hasn't run on Linux or a Mac.

- **`run.ps1` does the same** (owner: "Yes, add it"). It first checks the container exists with `docker ps --all`, since `docker inspect` writes an error for a missing one, which Windows PowerShell 5.1 would turn into a stop under the script's `$ErrorActionPreference = 'Stop'`. Checked through the script itself, with one scenario each time: stopped, it was recreated and came back healthy; healthy, it was left running; with no container, it was created as before. All three runs passed.

---

## 2026-11-17: CI's Native AOT check runs the native harness

**Done** (owner: "Replace check-aot.sh's run section with AOT mode", choosing "Same checks as today" for CI)
- **`tools/aot-check/check-aot.sh`** still publishes the CLI sample with Native AOT and fails on any trimming or AOT warning. It now publishes the end-to-end harness the same way, and its run section runs four of the native harness's scenarios instead of the CLI's commands:
  - `catalog.list-across-print-systems` (was `list`);
  - `cups.submission.vendor-options` (was a PDF to Virtual-IPP with `--color mono` and vendor options), new;
  - `ipp.submission.virtual-printer-options` (was `caps`, a PDF to `ippeveprinter` with paper, tray, colour and vendor options, and `print-quality=99` refused), new;
  - `windows.output.paper-and-orientation` (was a PDF on A5 to Microsoft Print to PDF, its MediaBox checked).

  A scenario whose printers the runner doesn't have is skipped; one that runs must pass. ADR 0029 records the exception to decision 4; `build.yml`'s comment, CONTRIBUTING.md, plan.md and the harness plan updated.
- **Results here, as the Windows runner with the container's variables too:** net10.0 and net11.0 each 4 passed, no warnings, about 97 s for both publishes and the run; with no test printers configured, 2 passed and 2 skipped.

**Not done**
- Not yet run in CI; the Linux and macOS runners will publish the harness with Native AOT for the first time there, ASP.NET Core's Kestrel included.

---

## 2026-11-17: End-to-end test harness, H5: packaged, AOT and mDNS

**Done** (owner: "Start H5")
- **Packaged mode** (`run.ps1 -Packages`, `run.sh --packages`):
  - packs every `src` project into `out/harness-packages/<time>` with a version of its own (`<prefix>-preview.e2e.<time>`), so NuGet's cache can't hand back an older build;
  - writes a `nuget.config` there that takes `Latiprimere*` from the folder and everything else from nuget.org (the repository's maps everything to nuget.org);
  - `tests/Directory.Build.props` and `Directory.Packages.props` switch `Latiprimere.EndToEnd` and `Latiprimere.Testing` to package references when `LatiprimereFromPackages` is set, building into `out/packaged/{bin,obj}/<project>`. The first attempt built into each project's `bin/packaged` and `obj/packaged`, and the two builds then compiled each other's generated files.
- **AOT mode** (`run.ps1 -Aot`, `run.sh --aot`): builds the samples, publishes the harness with Native AOT, fails on any IL2xxx or IL3xxx warning, and runs the native program. It combines with packaged mode. To work there, the harness now finds the samples by the .NET it runs on, not by its own folder, and reports "Latiprimere under test" (its informational version) instead of an assembly path, which Native AOT doesn't have.
- **mDNS discovery:** scenario `ipp.discovery.mdns` (`TargetNeeds.MdnsPrinter`, `LATIPRIMERE_TEST_MDNS_NAME`). It finds the named printer as `ipp:dnssd:<name>`, looks it up and reads its capabilities, and prints nothing.
  - `compose.host-network.yaml` puts the test container on the host's network (Linux), so its Avahi announcement reaches the host.
  - A new `mdns` job in `build.yml` runs the scenario against the container's `ippeveprinter` on ubuntu-latest, keeps the report, and has `continue-on-error` while on trial (ADR 0029, decision 6).
  - `run.sh --host-network` does the same locally on Linux.
- **Results on the Windows dev machine,** with the container and the Windows test printers:
  - packaged: 47 passed, 6 skipped (manual); the report shows the packed version, the harness's dependencies point at the packages, and PDFium's native files came from its package;
  - Native AOT: 47 passed, 6 skipped, no trimming or AOT warnings;
  - packaged and Native AOT together: 47 passed, 7 skipped (manual, and mDNS with no name set);
  - `ipp.discovery.mdns` against the HP ENVY on this network: found as `ipp:dnssd:HP ENVY 5640 series [...]`, looked up, 26 paper sizes read;
  - the normal xUnit host afterwards: 54 scenarios on both frameworks, 94 passed, 14 skipped, 0 failed; Release build clean.

**Not done**
- **The `mdns` job hasn't run:** it needs a push. Docker Desktop on Windows doesn't pass multicast through, so it can't be tried here. If it proves flaky, drop it.
- `run.sh` is checked for syntax only; none of its modes has run on Linux or a Mac.
- `tools/aot-check/check-aot.sh` still ran the CLI sample natively; replaced the same day (next entry).

---

## 2026-11-17: First real-printer run: HP ENVY 5640 through its Windows queue

**Done** (owner, with the harness's manual mode: `manual --printer "windows:<the HP's queue>"`, 10:01, 6 minutes)
- **Every check passed:** 6 of 6 scenarios, 16 checks, the owner's answers among them. Ten sheets printed through the HP's own Windows driver (WSD port), PDFs rendered by PDFium.
  - **Details:** the name and model are right; the capabilities match the printer: 24 paper sizes (A4 by default), one-sided and both two-sided modes, monochrome and colour, three trays (Automatically Select, Main Tray, Photo Tray), up to 9999 copies.
  - **Test page:** one page, all of it there, nothing cut off, the picture in colour.
  - **A4 and monochrome:** on A4, grey only. This is the first check on real paper of the grey rendering added the same day.
  - **Two copies of three pages, long-edge two-sided:** both copies in page order, each two-sided, turning like a book. Took 2 minutes 18 seconds.
  - **Landscape:** printed across the paper.
  - **Tray:** the paper came from the Main Tray, as chosen.
- An earlier run at 09:45 checked the printer's details only, and passed.

**Learned**
- **No attributes captured:** a Windows queue on a WSD port has no IPP address Latiprimere knows, so `manual.printer-details` noted that and moved on. The HP's attributes are already in the test data, captured over IPP on 2026-11-12.
- **What Windows reports:** two jobs ended "Completed (The job has left the print queue. Windows does not record whether it printed successfully.)", as the Windows adapter reports any job it can't follow to the end (ADR 0007); the person's answers are what showed they printed.
- **Still unchecked on real paper:** a CUPS queue (Linux or macOS) and a printer reached directly over IPP. The README's status line and `RELEASE_PREVIEW` wait on "manual testing with real printers" (ADR 0028); whether this run is enough is the owner's call.

**Next**
- H5: packaged mode, AOT mode, and mDNS discovery on the Ubuntu runner.

---

## 2026-11-17: End-to-end test harness, H4: manual mode for real printers

**Done** (owner: "Start H4")
- **`manual --printer <id>`** in the console harness: a person confirms the printer, and then each test job, before anything prints. They answer `y`, `n` (with what they saw) or `s` about what came out, and the answers are checks in the usual report (`out/harness/...-manual/`). Anything but `y` at "Print it on paper now?" skips that job; when piped answers run out, the empty answer is a no.
- **Six scenarios** (`manual.*`, area Manual):
  - the printer's details and capabilities, with its IPP attributes captured; prints nothing;
  - a test page;
  - A4 or Letter in monochrome;
  - two copies of three pages, two-sided where the printer can;
  - landscape;
  - a tray the person chooses.

  Each checks only options the printer reports, and is skipped otherwise.
- **Safety:** the scenarios need `TargetNeeds.Person`, which only manual mode provides (`IPerson`, `ConsolePerson`), so `run`, the xUnit host and the scripts skip them. They print only to the named printer, through `ManualPrinting.PrintAsync`, which shows the document, pages, copies, sheets and options first. Microsoft Print to PDF jobs are saved in the report folder rather than opening a save dialog.
- **`capture <printer>`** and `IppCapture`: a printer's Get-Printer-Attributes response saved as `.ipp` and `.txt`, as the test data's captures are, with the values to replace before sharing them (UUIDs, device ID, names, addresses).
- **Docs:** [docs/manual-tests/README.md](manual-tests/README.md) (how to run it, what each scenario prints and asks); the harness README; CONTRIBUTING.md's manual-mode exception no longer "planned".
- **Tried on virtual printers only,** with answers piped in. The fake printer (ippeveprinter profile, trays and landscape): every scenario ran; a deliberate "no" was recorded as a failed check with its comment. CUPS-PDF through the container: attributes captured through CUPS; a declined job skipped; CUPS-PDF's single copy reported by a "no". `run 'manual.*'` skips all six; the xUnit host, all 53 scenarios on both frameworks: 94 passed, 12 skipped (the manual ones), 0 failed.

**Not done**
- **The first real-printer run,** H4's "done when": done the same day, in the entry above.

---

## 2026-11-17: Monochrome PDF jobs on Windows rendered grey

**Done** (owner: "Yes, render grey", after H3 found Microsoft Print to PDF ignores `dmColor`)
- **`GreyscaleConverter`** turns each rendered band grey, by ITU-R BT.601 weights (77, 150 and 29 out of 256, rounded), leaving the unused byte alone. `GdiRasterPrinter` calls it for a monochrome job before drawing each band; `dmColor` is still set. Recorded in [ADR 0025](decisions/0025-choose-paper-colour-and-tray.md); CHANGELOG updated.
- **Tests:** white, black, grey, red, green and blue pixels; no colour left in a band; only the band's part of the shared buffer changed; a partial pixel left as it is. The harness's `windows.output.colour-mode` now checks a monochrome job has no colour, instead of noting it.
- **Results:** the Windows tests 538 passed, 10 skipped, 0 failed; Microsoft Print to PDF's monochrome page now 0.0% colour with its content intact (ink 15.6% against 15.8% in colour); the Windows harness scenarios 5 of 5.

- **The capabilities guide brought up to date** (owner: "Yes, fix the guide"): `docs/site/guides/printer-capabilities.md` said `PrintOptions` couldn't choose paper, tray or colour, which was true in 0.1.0-preview but not since ADR 0025. Its "Paper size, trays and colour" section now shows choosing A4 and monochrome from the capabilities (the code added to `samples/Latiprimere.Examples/ReadingCapabilities.cs` as `ChoosePaperAndColourAsync`), how trays are chosen, and what CUPS and network printers, Windows and raw jobs each do with the options. Release build clean; the harness's samples scenarios 9 of 9.

---

## 2026-11-17: End-to-end test harness, H3: inspecting printed PDFs

**Done** (owner: "Start H3")
- **`PdfInspector`** renders each page of a printed PDF at 36 DPI through `Latiprimere.Rendering.Pdfium` and measures its ink (the share that isn't white) and colour (the share that isn't grey), with its size and orientation (`PdfPage`, `PdfSummary`). **`PdfPrinters`** prints a test document to CUPS-PDF or Microsoft Print to PDF and reads back what was written, keeping it as evidence.
- **Five scenarios:**
  - CUPS-PDF on its default A4 and on Letter;
  - CUPS-PDF in monochrome (no colour) and colour;
  - Microsoft Print to PDF on A4, on A5, and landscape;
  - two copies as two pages;
  - colour kept, with monochrome noted.

  Each printed page's content must be intact: ink within 30% of the page sent, colour kept. The two existing PDF scenarios now also check every page has content.
- **The CUPS test container survives a restart.** After the PC restarted, Docker restarted the container, and its start-up script failed: the previous run's CUPS socket file was still there, so the wait for CUPS passed before `cupsd` was listening, and `lpadmin` couldn't connect. `entrypoint.sh` now removes the stale socket and PID files, and waits for `lpstat -r` to say the scheduler is running. Checked by `docker restart`.
- **Results on the Windows dev machine:** the xUnit host, all 47 scenarios on both frameworks at once: 94 passed, 0 skipped, 0 failed. Release build clean.

**Learned** (with `mixed-1-page.pdf`: A4, 16% ink, 8% colour)
- **CUPS-PDF** honours paper size and monochrome (0.0% colour). It keeps a PDF's own orientation, as CUPS's PDF filter does, and writes one copy, so landscape and copies don't show in its output. It lists A5 as `custom_148.52x209.9mm`, because its PPD gives A5 as 421 x 595 points; that is CUPS's naming, passed through.
- **Microsoft Print to PDF** honours paper size, landscape (the portrait page scaled to fit across) and copies. **It ignores monochrome:** the page stays 8.2% colour. On Windows, Latiprimere only sets `dmColor` for monochrome (ADR 0025), and leaves it to the driver.
- The guides didn't say that CUPS keeps a PDF's own orientation. Added the same day (owner: "Add the CUPS orientation note to the guides"): a note on `Orientation` in the print options guide, and "PDFs keep their own orientation" in the CUPS section of the CUPS and Windows guide, saying what was seen with CUPS 2.4 and what to do instead.

**Next**
- H4: manual mode.

---

## 2026-11-16: PDFs refused to text-only drivers on Windows

**Done** (owner: "Yes, add the check", after the harness found a PDF stops a Generic / Text Only queue)
- **`DriverQuirks.PrintsTextOnly`,** starting with "Generic / Text Only"; `WindowsPrinter` refuses a PDF to such a driver with `NotSupportedException` before rendering or queueing anything, naming the driver and suggesting raw data. Only the spooler's path refuses: a PDF routed to the queue's IPP printer is sent as before. Recorded in [ADR 0019](decisions/0019-windows-error-mapping.md); CHANGELOG and the labels-and-receipts and errors guides updated.
- **Tests:** the quirk list; a PDF refused without opening the document or calling GDI; raw data to the same driver still sent; a text-only queue whose IPP printer takes PDF still routed there, and one whose printer doesn't take PDF refused.
- **Harness:** new scenario `windows.pdf.text-only-refused` (a PDF to "Latiprimere Raw" is refused and its port file doesn't change). The fallback scenarios now see the spooler's path by this refusal, since the paused test printer uses the same driver.
- **Results:** the Windows tests 506 passed, 10 skipped, 0 failed (on two runs out of three; see below); the harness's Windows scenarios 8 of 8.
- **The `GetDefaultPrinterName` race, fixed** (owner: "Yes, fix it"): `WinSpoolApi.ReadDefaultPrinterName` asks again with the new length while the name has grown, up to three times as the other spooler calls do, and returns no default if the default was removed in between. Seven unit tests play the race with a fake `GetDefaultPrinter`: a name that grows, shrinks, disappears or keeps growing, no default, and a spooler failure. CHANGELOG has it under Fixed. Afterwards: the Windows tests 520 passed, 10 skipped, 0 failed; the harness, all 42 scenarios on both frameworks, 84 of 84.

**Learned**
- **A race in `WinSpoolApi.GetDefaultPrinterName`.** One run of the Windows tests failed an existing integration test with "GetDefaultPrinter failed: The data area passed to a system call is too small". It asked for the default printer's name length, then read the name; this PC has "Let Windows manage my default printer" on, so Windows makes the last printer used the default, and with both test processes printing, the default changed to a longer name between the two calls. Fixed the same day, above.
- **Test runs change the default printer** on a PC where Windows manages it: after the harness, the default was "Latiprimere Paused".

**Next**
- H3, as before.

---

## 2026-11-16: End-to-end test harness, H2: packages together

**Done** (owner: "Start H2")
- **Catalog, four scenarios:**
  - one print system down: CUPS unreachable, the IPP and Windows printers still listed and found, a warning logged, a CUPS ID reported as unreachable rather than missing, and the default printer still found;
  - every print system down: CUPS's own error, naming the server;
  - none registered: `PrintSystemUnavailableException` from listing, lookup and the default printer;
  - unknown IDs: an unknown prefix, an IPP URI that isn't configured (never contacted, ADR 0024) and a missing Windows queue are each `PrinterNotFoundException` with the ID.
- **Windows IPP route, four scenarios** with a test printer mapped to the scripted printer: the spooler takes the job when the printer doesn't take PDF, can't be reached (after printing one job, so the rewind is used) or wants a password; a refusal is thrown and not printed through the spooler as well. The fallbacks use "Latiprimere Paused": the job waits in its queue as a spooler job and is cancelled; the refusal uses "Latiprimere Raw", whose file must not change.
- **The documentation's examples,** run as the program a reader would run: listing with and without DI, capabilities, first print job, print options, labels and receipts (the ZPL and ESC/POS found byte for byte in the Raw queue's output), error handling, Microsoft Print to PDF, and the web service. The web service scenario starts the ASP.NET Core example, lists printers over HTTP, has a non-PDF refused (415), sends a job for a missing printer that its hosted worker logs and survives, then one it prints to Completed.
- **The CLI sample** against the scripted printer: list, caps, a print whose paper, tray, colour and vendor option reach the printer, and exit code 1 for a refused value.
- **Safety:** `first-print-job` prints to the default printer, so the scenario first works out which printer that would be and skips unless it is a CUPS test queue. The samples get `CUPS_SERVER` set to the test server or removed.
- **Harness:** `ScenarioContext.Skip`; `RecordingLogger<T>`; `Support/Samples` and `RunningSample` run samples built alongside the harness (`Latiprimere.EndToEnd` builds them without referencing them); `OutputSearch` finds a sample's job in a printer's output by its content.
- **Results on the Windows dev machine,** with the container, before the Windows test printers were installed: the H2 scenarios 15 passed, 4 skipped; all 41 on both frameworks, 72 passed, 10 skipped, 0 failed. Release build clean.

**Learned**
- Here the Windows default printer is Microsoft Print to PDF, but `first-print-job` printed to CUPS-PDF: the example registers CUPS first, and the catalog takes the first print system's default. Had CUPS not been configured, the guard would have skipped it rather than open a save dialog.
- An unreachable CUPS server costs about 2 s per attempt on Windows, which retries a refused connection; listing with one down took about 6 s.

- **With the Windows test printers installed** (owner, 2026-11-16): every scenario ran. The xUnit host, both frameworks at once: 82 passed, 0 skipped, 0 failed; the test printers' queues empty afterwards.
- **A PDF to the Generic / Text Only driver stops its queue.** The first version of the fallbacks printed to "Latiprimere Raw". The routing was right, but the spooler job went Processing, then Error, and held the queue: that driver can't print the page images a PDF becomes. Each three-page job also made a 380 to 400 MB spool file, rendered at the driver's full resolution (ADR 0009's 139 MB per A4 page at 600 DPI). The scenarios now use the paused printer and `MaxRenderDpi = 72`; the three stuck jobs were removed.

**Not done**
- `run.sh` still hasn't run on Linux or a Mac.

**Next**
- H3: inspect printed output (page sizes, orientation, mono) from CUPS-PDF and Microsoft Print to PDF.
- Decide whether Latiprimere should refuse PDFs to the Generic / Text Only driver up front, as it refuses raw data to Microsoft Print to PDF (ADR 0019). Applications that print receipts through it would otherwise stop their queue with a PDF.

---

## 2026-11-16: End-to-end test harness, H1: the scripted IPP printer

**Done** (owner: "Start H1")
- **`tests/Latiprimere.FakeIppPrinter`:** `FakePrinter`, an IPP printer on Kestrel at a free loopback port (IPv4, IPv6, or every IPv4 address for use by hand), with `ipps` and a self-signed certificate on request. It references no Latiprimere project.
  - **Profiles:** printer attributes from the captured `ippeveprinter` and HP ENVY 5640 responses, changeable per scenario (`Set`, `Remove`); the attributes that depend on how it runs (URI, state, security, operations) are its own.
  - **Records** every request: operation, operation and job attributes as text (collections as `{member=value ...}`), document bytes, credentials sent, and the answer.
  - **Behaves** like a printer: checks requests as RFC 8011 asks, checks jobs against the profile's `*-supported` values, and moves jobs from pending through processing to completed or aborted.
  - **Misbehaves** on cue: busy for the next n jobs, slow answers, a dropped connection on Print-Job, stopped with a reason, jobs that take a while or abort with a message, Basic authentication.
  - **Conformance:** passes every applicable test in `ipptool`'s IPP/1.1 suite, run from the CUPS container. The first run found two encoding faults in the fake, now fixed: SharpIppNext writes a set's later collections, and values inside collections, with names, which `ipptool` reports as duplicates.
- **18 scenarios against it,** none needing Docker: options, tray and paper, raw bytes and refused values as the printer receives them; the HP ENVY's capabilities, with a PDF refused before sending; job states in order, aborted with a reason, a stopped printer and its waiting job, cancelling; busy then accepted, busy past the limit, a dropped connection, a slow printer, a switched-off printer, IPv4-only and IPv6-only `localhost`; a password demanded, an untrusted certificate; and, on Windows, a PDF routed from Microsoft Print to PDF's queue straight to an IPP printer.
- **`fake-printer` command** in the console harness, with options for each behaviour; `tools/test-harness/README.md` explains it.
- **`ScenarioContext.RegisterForDisposal`,** for helpers whose objects a scenario's later steps still use.
- **Results on the Windows dev machine:** 18 of 18 IPP scenarios pass in the console harness without the container; with it, the xUnit host runs all 24 on both frameworks at once: 46 passed, 2 skipped (the Windows test printers aren't installed). Release build clean.

**Learned**
- **Listing doesn't contact configured IPP printers,** so their state is Unknown until looked up, as `IppNetworkPrintSystem` documents. The first version of the stopped-printer scenario expected Stopped from the listing.
- **A misleading message:** an `ipps` printer with an untrusted certificate is refused with "CUPS servers use a self-signed certificate … check it in a server certificate validation callback", but direct IPP has no such callback, and the printer isn't a CUPS server.
- **The busy retry** waits 1 s, then 2 s, so a printer busy twice takes about 3 s to get the job.

**Not done**
- No connect-timeout scenario: it needs an address where nothing answers, which the fake can't provide.
- The Windows IPP route's fallbacks to the spooler: they would send the job to Microsoft Print to PDF without an output file, which needs a file name. They belong with H2's other cross-package checks.

**Next**
- H2: packages together: catalog failure isolation, the Windows IPP route's fallbacks, the samples and docs examples.
- Decide what to do about the certificate message for direct IPP printers.

---

## 2026-11-16: End-to-end test harness, H0

**Done** (owner: "build a test harness for end-to-end testing in all areas of the packages", then answers to the plan's six questions and "Start H0")
- **Plan and decision:** [test-harness-plan.md](test-harness-plan.md) (gaps, design, milestones H0 to H5) and [ADR 0029](decisions/0029-end-to-end-test-harness.md), accepted: scenarios run by two programs; ASP.NET Core allowed in tests; existing `Integration/` tests unchanged; not in CI for now; paper only in manual mode; mDNS tried in CI on Ubuntu.
- **`tests/Latiprimere.EndToEnd`:** the scenario model (`Scenario`, `TargetNeeds`, `HarnessTargets`, `ScenarioContext`, `ScenarioRunner`), Markdown and JSON reports (JSON through a source-generated context, so the harness stays AOT-safe), and support: test printer IDs, a job follower that keeps each change of state, PDF inspection through PDFium, and a cross-process lock that shares the Windows integration tests' semaphore names. Public API only.
- **Six scenarios:** one catalog over every print system lists each test printer once and looks it up again; raw bytes through the CUPS Raw queue; a PDF to CUPS-PDF comes out with three pages; a waiting job cancelled on CUPS and on the Windows test printers, after which a second cancel reports it finished; a PDF to Microsoft Print to PDF through PDFium comes out with three pages.
- **`tests/Latiprimere.EndToEnd.Tests`:** one xUnit case per scenario, all skipped unless `LATIPRIMERE_TEST_E2E` is set; an assembly fixture writes a report per process.
- **`tests/Latiprimere.TestHarness`:** `list`, `targets` and `run [filters]`, with progress as it happens and a report in `out/harness`.
- **`tools/test-harness/run.ps1` and `run.sh`:** start the container (or use a Mac's queues), find the Windows test printers, set the variables for the run only, run, and optionally stop the container.
- **CONTRIBUTING.md:** where end-to-end scenarios go, `LATIPRIMERE_TEST_E2E`, and the manual-mode exception to "never print on paper".
- **Results on the Windows dev machine,** with the container and Microsoft Print to PDF: console harness 5 passed, 1 skipped (the Windows test printers aren't installed; installing them needs elevation); xUnit host with both frameworks at once, 10 passed, 2 skipped; without `LATIPRIMERE_TEST_E2E`, all 12 skipped. With CUPS pointed at a closed port, the catalog scenario failed on the four CUPS queues, still listed the Windows printers, and the harness exited 1.

**Learned**
- CUPS-PDF names its files `<title>-job_<id>.pdf`. Job IDs start again when the container is recreated, while old files stay in `out/cups-output`, so the scenario also requires the file to be newer than the job.
- `run.ps1` recreated the running container the first time, because compose saw the output path written with backslashes rather than the forward slashes it had been started with.

**Not done**
- `run.sh` is checked for syntax only; it hasn't run on Linux or a Mac.
- The Windows cancel scenario hasn't run: it needs the Windows test printers.

**Next**
- H1: the scripted IPP printer, with scenarios for what printers receive, faults and security.

---

## 2026-11-16: Automated releases from the release branch

**Done** (owner: "simplify the versioning and release process … including the version numbering"; [ADR 0028](decisions/0028-automated-releases.md), proposed)
- **Versions are `<.NET major>.0.<build number>`,** such as `11.0.42`: the newest target in `<TargetFrameworks>`, and the Release workflow's run number ([next-version.sh](../tools/releasing/next-version.sh)).
- **Previews until real printers are tested** (owner: "add a preview mode for the time being"): releases end in `-preview` while the repository variable `RELEASE_PREVIEW` is `true` or unset; `false` makes them stable.
- **Merging into `release` publishes.** [release.yml](../.github/workflows/release.yml) makes the release commit with [prepare-release.sh](../tools/releasing/prepare-release.sh), builds and tests it with [build.yml](../.github/workflows/build.yml) on all three runners, publishes its packages, tags it, and opens a post-release pull request into `main`. "Prepare release" and the tag trigger are gone.
- **prepare-release.sh** now also dates the changelog's `## Unreleased` notes, keeps the README status line's wording, takes the package validation baseline from nuget.org rather than the newest tag, and refuses to start until the previous release's post-release pull request is merged.
- **[releasing.md](releasing.md)** has the new steps and one-time setup.

**Learned**
- 0.1.1-preview never published: its tag went on the commit before the release commit, so release.yml refused it. nuget.org has only 0.1.0-preview, which the first automated release takes as its baseline.

**Next**
- Owner: review ADR 0028; delete the `release/v0.1.1-preview` branch, create and protect `release`, and point the `release` environment at it (releasing.md, one-time setup).
- Owner: once manual testing with real printers is confirmed, set `RELEASE_PREVIEW` to `false` and revise the README status line.

---

## 2026-11-16: Direct IPP for Windows queues, built

**Done** (owner: "Yes, build it", accepting [ADR 0027](decisions/0027-direct-ipp-for-windows-queues.md) as written; on `feature/print-media-options`)
- **ADR 0027 accepted,** with one refinement written into it before acceptance: the printer is asked whether it takes PDF at its first PDF job, not at lookup, so a lookup never waits on a printer that doesn't answer. [ADR 0026](decisions/0026-vendor-options-in-detail.md) now says `ipp:` keys reach routed jobs.
- **`WindowsOptions`:**
  - `PrintPdfOverIpp` (off by default);
  - `IppPrinterUris`, queue names (not case-sensitive) to URIs; anything but an absolute `ipp`, `ipps`, `http` or `https` URI is refused when the print system is created.

  Three lines in Windows' `PublicAPI.Unshipped.txt`.
- **`WindowsIppRoute`** (new `DirectIpp/` folder):
  - finds a queue's IPP URI: configured first, otherwise the port name when it is an absolute URL (`http` becomes `ipp`, `https` becomes `ipps`, keeping ports 80 and 443 explicit);
  - never for a print server's queue; nothing is guessed from WSD or TCP/IP ports;
  - owns the IPP client, which `WindowsPrintSystem.Dispose` now releases.
- **`WindowsPrinter`:**
  - a PDF job goes through `IppPrinter`, keeping the `windows:` printer ID, when the route is on, the URI is known, the printer lists `application/pdf`, and the job has no `OutputFile`, tray or `windows:` key;
  - the answer is kept: yes for good, "no PDF" for good, "couldn't ask" not at all;
  - a connect failure (`IppConnectionErrors.IsConnectFailure`: connection refused, name not resolved, connect timeout) rewinds the document and uses the spooler; any other failure is thrown, so nothing prints twice; a stream that can't seek isn't retried;
  - raw jobs and capabilities stay with the spooler.
- **Packages:** `Latiprimere.Windows` references `Latiprimere.Ipp`, which lets it see Ipp's internals. Packed, the nuspec lists `Latiprimere.Ipp` for both frameworks.
- **Tests:**
  - new: `IppConnectionErrors` (which failures count as never connected); `WindowsIppRoute` (URLs from ports, ports that don't name a printer, configured URIs winning and ignoring case, print servers, bad URIs, disposal); routing in `WindowsPrinter` (routed with the Windows ID and `ipp:` keys; a printer without PDF; one that can't be asked, then can; each spooler-only option; a WSD queue and a print server's; the option off; a connect failure falling back from the start of the document; a refusal thrown without the spooler; a stream that can't seek; raw jobs); the factory (off by default, a configured URI, a bad one);
  - integration: Microsoft Print to PDF's queue, mapped to the container's `ippeveprinter`, sent a PDF that `ippeveprinter` completed. Its log shows the Print-Jobs with `document-format="application/pdf"`. Without the route, the job would have gone to the driver, which needs a file name;
  - 1,480 runs locally against the container: 1,472 passed, 8 skipped (the Windows test printers), 0 failed. Release build clean; the Native AOT check passes.

**Not done**
- **Not tried with a queue added by URL,** which needs an admin to add; the port-name path is unit-tested only. The Windows CI runner is elevated but has no `ippeveprinter`, so the end-to-end test skips there.
- **Driverless Windows 11 queues** are still unexamined (ADR 0027, decision 4).

**Next**
- Owner: as in the status table.

---

## 2026-11-16: Direct IPP for Windows queues, design

**Done** (owner: "Start the direct IPP on Windows design next"; design only, no code)
- **[ADR 0027](decisions/0027-direct-ipp-for-windows-queues.md), proposed.** Four options:
  - (a) leave it to applications, which can already print to a printer's `ipp:` ID;
  - (b) route PDF jobs for known queues over IPP, inside the Windows print system;
  - (c) merge printers in the catalog;
  - (d) send PDFs through the spooler unchanged.
- **Recommended: (a) as documentation, and (b), off by default** (`WindowsOptions.PrintPdfOverIpp`). A PDF job goes straight to the printer only if all of these hold, and otherwise through the spooler as today:
  - the queue's IPP URI is known exactly, either configured in `WindowsOptions.IppPrinterUris` or because the port name is the URL;
  - the printer lists `application/pdf`;
  - the job uses nothing only the spooler can do (`OutputFile`, a tray, `windows:` keys).

  Routed jobs keep the `windows:` printer ID, and report the printer's real outcome. A connect failure falls back to the spooler. Nothing is guessed from TCP/IP or WSD ports.
- **Four questions for the owner** are in the ADR: the default, `ipp:` vendor options on routed jobs, the new dependency of `Latiprimere.Windows` on `Latiprimere.Ipp`, and output from a Windows 11 PC with a driverless IPP queue.

**Learned**
- **This PC's queues:**
  - the HP ENVY sits on a WSD port, whose name is only a local GUID; its address shows only in the queue's location, as a WSD endpoint;
  - a Standard TCP/IP port gives a host and raw port 9100, not an IPP URI;
  - no queue here uses an IPP port.
- **Microsoft doesn't document** how Windows 11 names the ports of the queues it creates for driverless IPP printers. That decides how many queues can be routed without configuration.

**Next**
- Owner: answer ADR 0027's questions. Then build it, with a CI test that adds a queue by URL in front of `ippeveprinter` on the elevated Windows runner.

---

## 2026-11-16: Trimming and Native AOT check

**Done** (owner: "Start the trimming and AOT check next", on `feature/print-media-options`)
- **Published the CLI sample with Native AOT** for `net10.0` and `net11.0` on Windows (win-x64), from clean:
  - no IL2xxx (trimming) or IL3xxx (AOT) warnings, with `TrimmerSingleWarn=false` so each would be reported on its own;
  - 16.1 MB and 15.8 MB, plus `pdfium.dll`.

  That covers every package and their dependencies (SharpIppNext, Tmds.MDns and Microsoft.Extensions.DependencyInjection), which the `IsAotCompatible` analyzers on `src/` can't see into.
- **Ran the native program for real,** both frameworks:
  - listing CUPS, Windows and IPP printers, with mDNS discovery;
  - capabilities of Microsoft Print to PDF and `ippeveprinter`;
  - A5 and monochrome to Microsoft Print to PDF, whose file has A5 MediaBoxes;
  - direct IPP with paper, tray, colour and vendor options through SharpIppNext's raw request; `print-quality` 99 refused with 1035;
  - CUPS Virtual-IPP with `ipp:` and `cups:` options, landscape;
  - raw data to `cups:Raw` byte for byte; a job on `cups:Paused` cancelled;
  - a vendor key without a prefix refused.
- **CLI sample:** `print` gained `--paper NAME`, `--color color|mono`, `--tray ID` and `--option KEY=VALUE` (repeatable). Paper and tray are looked up in the printer's capabilities, as the library expects, with a message naming the printer when it doesn't list them.
- **[tools/aot-check/check-aot.sh](../tools/aot-check/check-aot.sh):**
  - publishes the CLI with Native AOT for one framework and fails on any trimming or AOT warning;
  - then runs the native program against the machine's test printers: always `list`; CUPS Virtual-IPP when `LATIPRIMERE_TEST_CUPS_SERVER` is set; direct IPP, including a value that must be refused, when `LATIPRIMERE_TEST_IPP_PRINTER` is; and A5 to Microsoft Print to PDF on Windows, checking the MediaBoxes;
  - written for bash 3.2, as on macOS.
- **CI:** [build.yml](../.github/workflows/build.yml) runs it for both frameworks on all three runners after the tests. Linux installs clang and zlib first.
- **CONTRIBUTING.md** says when to run it.
- **Checked:**
  - the script passes locally for both frameworks against the container and this PC's spooler;
  - with a `Type.GetType(string)` call added to the CLI, the publish fails with IL2057 and the script exits 1. The repository's `TreatWarningsAsErrors` makes the AOT compiler's warnings errors, and the script's own check stays as a second guard.

**Learned**
- **The AOT compiler finds the Windows linker through `vswhere.exe`,** which Git Bash doesn't have on its path; PowerShell does. The script adds the Visual Studio Installer folder when it's there.
- **A raw job's copies on CUPS are the backend's job:** CUPS passes the count to the backend. The test container's capture backend writes the data once, so `--copies 2` to `cups:Raw` gives one copy, with or without AOT. CUPS's own `socket` backend repeats the data. Not a Latiprimere bug, but worth remembering before a test counts raw copies on CUPS.

**Not done**
- **Not run in CI yet:** the Linux and macOS publishes, and the Windows runner's toolchain, are untested until the push.
- **Not run on macOS or Linux locally.**

**Next**
- Owner: as in the status table.

---

## 2026-11-16: Vendor options

**Done** (owner: "Start the vendor options next", on `feature/print-media-options`; the shape is from [ADR 0012](decisions/0012-vendor-option-escape-hatch.md), accepted)
- **Details in [ADR 0026](decisions/0026-vendor-options-in-detail.md), proposed:** the choices are mine, for the owner to review.
- **`PrintOptions.VendorOptions`** (`IReadOnlyDictionary<string, string>`, empty by default):
  - copied when set;
  - every key must start with `ipp:`, `cups:` or `windows:` followed by a name, or it is refused with `ArgumentException`, so a mistyped prefix isn't silently ignored;
  - two lines in Abstractions' `PublicAPI.Unshipped.txt`.
- **IPP (`IppVendorAttributeMapper`):**
  - Direct IPP reads `ipp:`; CUPS reads `ipp:` and `cups:` (`IppPrintContext.VendorOptionPrefixes`).
  - Commas separate values.
  - Types are inferred: integer, or enum for the six enum attributes; `true`/`false`; keyword; otherwise name.
  - Eight Print-Job operation attributes, such as `ipp-attribute-fidelity`, go in the operation group; the rest in the job group.
  - Refused with `ArgumentException` before anything is sent:
    - a name that isn't an IPP keyword;
    - an empty value;
    - an attribute set by two keys (`ipp:x` and `cups:x`);
    - an attribute Latiprimere already sends, such as `ipp:copies` with `Copies` set, or `ipp:printer-uri`.
  - **Sending:** SharpIppNext's typed requests can't carry other attributes, so a job with vendor attributes goes through `CreateRawRequest` and `SendAsync`, and the job ID and state are read from the raw answer. Jobs without them use the typed request, as before. `IIppClient.PrintJobAsync` gained an `IppVendorAttributes` parameter, and the test fake is now internal.
- **Windows (`WindowsVendorOptions`):**
  - `windows:devmode`, in base64, replaces the driver's defaults as the DEVMODE a PDF job starts from; the typed options are applied on top, and the driver merges the result.
  - It is refused with `ArgumentException` if it isn't base64, has a public part shorter than up to `dmFormName`, or its sizes run past the data.
  - Any other `windows:` key is refused with `NotSupportedException`, for raw jobs too.
  - `WindowsCapabilityReader.ReadDefaultDevMode` now reads the driver's default DEVMODE for both the capabilities and the test.
- **Tests:**
  - new: `PrintOptions` (copying, refused keys and values); the mapper (types, enums, sets, groups, prefixes, every refusal); the raw request on the wire (groups, tags, the document after the attributes, the job read back) and a printer refusing it; `IppPrinter` passing the attributes on and refusing a clash before sending; `WindowsVendorOptions`; `WindowsPrinter` passing the DEVMODE to GDI and refusing an unsupported key for a raw job;
  - integration, container: `ippeveprinter` completes a job with `ipp:print-quality` 5 and refuses 99 up front, so the attribute reaches it; CUPS's Virtual-IPP queue completes a job with `ipp:` and `cups:` options;
  - integration, Windows: Microsoft Print to PDF's own DEVMODE, changed to A5 and passed as `windows:devmode`, gives A5 pages. With the saved DEVMODE ignored, the test fails with A4;
  - 1,396 runs locally against the container: 1,388 passed, 8 skipped (the Windows test printers), 0 failed. Release build clean.

**Learned**
- **SharpIppNext's raw path reports errors the same way as its typed one** (`IppResponseException` with the status), so the adapter's error mapping and busy retries work unchanged.
- **SharpIppNext writes repeated attributes with the same name as one attribute with several values,** giving the later ones an empty name, as IPP requires.

**Not done**
- **`windows:print-ticket`:** needs `prntvpt.dll` interop; listed in plan.md.
- **Collections, ranges and resolutions** can't be expressed as vendor values yet (ADR 0026, consequences).
- **The macOS runner** hasn't run the new IPP tests; CI will.

**Next**
- Owner: as in the status table.

---

## 2026-11-16: Windows PDF render resolution

**Done** (owner: "Yes, start it", on `feature/print-media-options`; the decision itself is from 2026-11-11, in [ADR 0009](decisions/0009-windows-pdf-printing.md))
- **`WindowsOptions.MaxRenderDpi`** (`int?`): the highest resolution PDF pages are rendered at on Windows.
  - `null`, the default, renders at the printer's resolution, as before.
  - Zero or less is refused when set (`ArgumentOutOfRangeException`).
  - Set through `AddLatiprimereWindows(options => options.MaxRenderDpi = 300)` or `WindowsPrintSystemFactory.Create(rasterizer, options)`. It reaches `GdiRasterPrinter`'s existing cap, and the factory's TODO is gone.
  - Its docs give ADR 0009's measurements, and say raw jobs aren't affected.
  - Two lines in Windows' `PublicAPI.Unshipped.txt`.
- **For tests:** an internal `GdiRasterPrinter.MaxRenderDpi`, and `WindowsPrintSystem.Gdi`.
- **Tests:**
  - new: the option's default, values and refusals; the factory and the DI setup passing it on;
  - integration: one page to Microsoft Print to PDF with a 100 DPI cap embeds only images at most 828 pixels wide, A4 at 100 DPI. With the option not passed on, the test fails with 4,957, the driver's 600 DPI;
  - 1,274 runs locally against the container: 1,266 passed, 8 skipped (the Windows test printers), 0 failed. Release build clean.

**Learned**
- **Microsoft Print to PDF embeds the bitmaps it is given unchanged,** so the render resolution shows directly in its output. One mixed-content A4 page: 1.7 MB in nine 4957-pixel strips at full resolution, 123 KB as one 826 × 1169 image at 100 DPI. ADR 0009 measured 300 DPI files 3.4× *larger* over 100 pages, so file size depends on the content; it isn't a reliable reason to lower the resolution.

**Next**
- Owner: as in the status table.

---

## 2026-11-16: Choosing paper size, colour mode and tray

**Done** (owner: "Paper, colour, tray", on `feature/print-media-options`)
- **Design in [ADR 0025](decisions/0025-choose-paper-colour-and-tray.md), proposed:** the choices are mine, for the owner to review.
- **`PrintOptions` gains three properties,** each defaulting to the printer's own setting:
  - `MediaSize`, matched by its PWG name;
  - `ColorMode`;
  - `InputTray`, matched by its ID.

  Callers pass values from `GetCapabilitiesAsync`. Six lines in Abstractions' `PublicAPI.Unshipped.txt`.
- **IPP (CUPS and direct):**
  - colour as `print-color-mode`;
  - a size alone as the `media` keyword;
  - a tray as `media-col` with `media-source`, carrying the size as `media-size` dimensions in hundredths of a millimetre when one is chosen too.

  `media` and `media-col` can't both be sent, and `media-source` exists only inside `media-col`.
- **Windows (PDF jobs):**
  - colour in `dmColor`;
  - the size's DMPAPER number, found in the driver's paper list by the same PWG name the capabilities give, in `dmPaperSize`, with `DM_PAPERLENGTH`, `DM_PAPERWIDTH` and `DM_FORMNAME` cleared, since each overrides it;
  - the tray's DMBIN number in `dmDefaultSource`.

  A size or tray the driver doesn't list is refused with `NotSupportedException` (new messages `MediaSizeNotListed` and `InputTrayNotListed`) before the PDF is opened. The driver's lists are read only when a size or tray is chosen. Raw jobs ignore all three, as they already ignore duplex.
- **Tests:**
  - new: the IPP mapping (colour, `media`, `media-col` with and without a size, three sizes in hundredths); the request as SharpIppNext encodes it on the wire; `IppPrinter` passing them on; the DEVMODE edits; finding papers and bins (rotated, duplicated and custom sizes; IDs that aren't bin numbers); `WindowsPrinter` passing the numbers to GDI and refusing unlisted ones; defaults in `PrintOptions`;
  - integration, Windows: A5 to Microsoft Print to PDF, checking every page of the PDF it writes is A5. With the paper setting switched off, the test fails with A4 pages;
  - integration, container: tray, size and colour from the capabilities complete on `ippeveprinter`, directly and through CUPS's Virtual-IPP queue. A size `ippeveprinter` doesn't support is refused up front both as `media` and, with a tray, as `media-size` inside `media-col`, so the size reaches the printer either way;
  - 1,252 runs locally against the container: 1,244 passed, 8 skipped (the Windows test printers), 0 failed. Release build clean.

**Learned**
- **SharpIppNext models `media-size` dimensions as ranges,** but sends a range with equal bounds as a plain integer (tag 0x21), which is what a request needs. A test now checks the encoding, in case a SharpIppNext update changes it.
- **`ToCapabilities` already named sizes the way a lookup needs,** so finding a driver's paper reuses its naming instead of a second table.

**Not done**
- **Not run on the macOS runner yet,** where `ippeveprinter` comes from Homebrew; CI will.
- **Not tried on a printer with real trays,** or with colour on a colour printer: Microsoft Print to PDF has neither.
- **The developer docs** at docs/site still say 0.1 can't choose these settings, which stays true until the next release.

**Next**
- Owner: review ADR 0025, then push for CI.
- Update docs/site's capabilities page when this is released.

---

## 2026-11-15: Developer documentation and examples

**Done** (owner: "Yes, write them", the ten documents proposed)
- **Ten pages in [site/](site/),** published at latiprimere.com/docs: Getting started (installation, first print job, finding printers), Guides (options and following jobs, capabilities, labels and receipts, errors and troubleshooting, a web app with a background service) and Print systems (network printers over IPP, CUPS servers and the Windows spooler), plus an overview page.
- **[samples/Latiprimere.Examples](../samples/Latiprimere.Examples/)** holds every example on those pages, one file per page, and is in the solution, so CI builds it. Its namespace is `LatiprimereExamples`, so each file needs `using Latiprimere;` as the docs do. `dotnet run -- <name>` runs an example; with no name it lists them.
- **Checked on Windows:** listing, capabilities, the error example, Print to PDF with `OutputFile` (job completed, file written), and the web example's endpoints and worker.
- **README:** a quick start, three short examples and links to the docs and examples.
- **[CHANGELOG.md](../CHANGELOG.md)** added earlier today for users; this log stays the development record.

**Learned**
- **0.1 can read paper sizes, trays and colour modes but not choose them;** the capabilities page says so. A likely request for the next API round.
- **The Windows spooler prints PDFs as page images,** so a PDF saved with Microsoft Print to PDF has no text. The docs mention it.

**Next**
- Owner: review the pages and examples, then commit `docs/site/`, `samples/Latiprimere.Examples/`, the solution file and the README.

---

## 2026-11-15: Before going public

**Done** (owner: "Make the two doc fixes for ADR 0003 and 0015")
- **Checked what would stop the repository going public and the packages being published.** The code, the package metadata and the dependencies are ready; the six `Latiprimere.*` IDs are free on nuget.org; no secrets are in the history. Two licensing questions remain for the owner:
  - **Ownership: settled.** ADR 0003 says the coding standard came from Prodigy Software Solutions, and the first names were `Prodigy.CrossPrint.*`, which looked like a possible employer claim. The owner confirmed that Prodigy Software Solutions is their own trading name, not yet registered, and the standard is their own. If a company is registered later and should own Latiprimere, the copyright has to be assigned to it in writing.
  - **The MIT commits:** the private repository's first commits hold the proof of concept under MIT. Publishing that history would make the MIT version permanent. Plan: rename the private repository to `Latiprimere-archive`, and publish a new `Latiprimere` repository from a single commit, made from `git archive main` in a fresh folder and committed with the GitHub noreply address.
- **[ADR 0003](decisions/0003-coding-standards.md):** removed "The repository is public on GitHub", which wasn't true. Added that Prodigy Software Solutions is the owner's trading name, so the standard is the owner's own.
- **[ADR 0015](decisions/0015-split-licence.md):** the consequence "the commit pushed before this change is still MIT" now says no MIT version is published, because the public repository starts from a single commit.

**Next**
- Owner: merge `feature/bug-hunt-review`; then follow the steps for the new repository.
- For the lawyer review of the CLA: let the Owner pass contributions on to a successor, such as a future Prodigy Software Solutions company. ADR 0015's new wording assumes it is published that way.

---

## 2026-11-15: Test coverage gaps

**Done** (owner: "Yes, all ten", on `feature/bug-hunt-review`)
- **Measured first:** unit-test coverage on .NET 10, with the container off, was 87.7% of lines and 82.9% of branches. Ten gaps were picked from it; afterwards it is 90.5% and 86.6%.
- **Tests added (140 more runs over both frameworks):**
  1. An invalid `CUPS_SERVER`: the print system is still created and supported, listing, lookup and the default each fail with a `PrintException` naming the variable and value, and every `InvalidServerIppClient` operation does. A configured server wins without recording the environment failure.
  2. Malformed IPP answers (cut short in the header or in an attribute) become `PrintException`s naming the printer.
  3. Reading CUPS's default queue from a successful answer: the name with and without a language, and no name at all.
  4. Adapter errors: an HTTP 401 carrying an IPP body, IPP `client-error-not-authorized` (the "not allowed" message), and SharpIppNext's `IppRequestException`.
  5. Known-URI near misses: another port, path, path case, scheme, query or host is refused without contact; the host in other case, the default port written out, a user name and an IPv6 address in other case reach the configured printer.
  6. `AnnouncementCollector` (was 0%): replacing, removing, case-insensitive keys, snapshots and the wanted-service signal; and which announcement ends a search by name.
  7. Mapping: Windows default duplex and colour values, a job only `Retained`, an undefined IPP job state, and both "no longer listed" statuses with and without a cancellation.
  8. PDF reading: limits on streams that can't seek (exactly at, one over, and within the first buffer), a seekable stream over the limit refused unread, and a stream failing partway.
  9. Windows driver answers: name slots with and without a terminating null, and paper and tray lists of different lengths.
  10. Watching a job whose printer stops answering, cancelling a catalog listing (not logged as a failure), and keeping a valid `ConnectTimeout`.
- **Small changes to make them testable:**
  - an internal `CupsPrintSystemFactory.Create(options, environmentServer)`;
  - an internal `PdfiumRasterizer.Open(content, maxDocumentBytes)`;
  - `AnnouncementCollector.Add` and `Remove`, behind the browser's event handlers;
  - `MdnsIppPrinterDiscovery.EndsSearch`;
  - `WindowsCapabilityReader.SplitNames`, `CombinePapers` and `CombineBins`;
  - `FakePrintJob.FailureAfterScript`; `FakePrintSystem`'s listing gate now honours cancellation.
- **Bug found:** a PDF from a stream that can't seek was refused when its buffer filled exactly at the size limit. The check was `>=` where `>` was meant. Unreachable with the real 2 GB limit, but fixed, and the new test fails on the old check.
- **Doc fix:** `CupsPrintSystemFactory.Create` still said an invalid `CUPS_SERVER` throws.
- **Answers that aren't readable IPP get their own messages** (owner: "Yes, fix it"). Both used to report an IPP status the printer never sent:
  - a web page (HTTP 200 with HTML), from a URI pointing at a printer's or CUPS's web interface, said "rejected with IPP status ServerErrorInternalError". It now says the address answered, but not with IPP, and may be a web interface (new resource `IppResponseNotIpp`);
  - an IPP answer cut short said "rejected with IPP status SuccessfulOk", the status of the part SharpIppNext had read. It now says Latiprimere can't read the answer (`IppResponseUnreadable`).
  - Neither sets a native error code. Tests check both messages.
- 1,174 runs locally, container off: 1,120 passed, 54 skipped, 0 failed.

**Learned**
- **SharpIppNext decodes defensively.** Truncated bodies become its `IppResponseException`, wrong value types decode to empty values, and unknown enum values pass through. No answer was found that makes our mappers throw, so the five `IppResponseErrors` catches around mapping stay untested. They are a guard, not a path.
- **SharpIppNext throws a plain `Exception` for a request without `printer-uri`.** That's a programming error, which ADR 0008 lets propagate; our requests always carry one.
- **How SharpIppNext reports answers it can't use:** a Content-Type other than `application/ipp` gives an `IppResponseException` with no response and no inner exception. A body that fails to parse gives one with the part read, whose status is the default `SuccessfulOk`, and the parsing failure as the inner exception.
- **Tmds.MDns announcements can't be built in tests** (internal setters), so the browser's event handlers and the copying of announcements remain untested.
- **Restoring a file with `mv` keeps its older timestamp,** so MSBuild may not rebuild it. Touch the file after restoring it.

**Next**
- Owner: as below.

---

## 2026-11-15: Third code review sweep, fixes

**Done** (owner: "Fix all six", on `feature/bug-hunt-review`)
1. **Announcements that don't make a valid printer URI are skipped.** Anyone on the local network can announce a printer.
   - A hostname with a space made `UriBuilder` throw, during listing and on the mDNS browser's own thread.
   - Worse, found while fixing it: on .NET 10, `UriBuilder` quietly turns `evil.example/x?`, `a@b.local` or `bad/host.local` into a URI for a different host, without the port, where .NET 11 throws.
   - `DnsSdServiceMapper` now keeps a URI only if its host and port are exactly the ones announced.
2. **libcups' `CUPS_SERVER` forms:**
   - `host[:port]/version=1.1` is accepted, and the suffix ignored.
   - `user@host` is refused: it isn't part of the form, and the user name used to be dropped silently.
   - An invalid `CUPS_SERVER` no longer stops the application starting. The CUPS print system then fails each request with a `PrintException` that names the variable (`InvalidServerIppClient`), so the catalog skips CUPS and lists the rest, as ADR 0008 intends.
   - An invalid `CupsOptions.Server`, the application's own setting, still throws.
3. **`IppNetworkOptions.DiscoveryDuration` is validated:** zero up to about 24 days, as `ConnectTimeout` allows. A negative value used to fail every listing from `Task.Delay`.
4. **Media sizes with absurd numbers are skipped:** the dimensions pattern allows six digits each side of the point, so a printer can't make `decimal.Parse` overflow.
5. **The Windows name check reads names only:** EnumPrinters level 4, from the registry, instead of level 2, which asks every connected print server. An offline server no longer holds up each lookup of a `\\server\printer` name. Adds `PrinterInfo4` and `IWinSpool.EnumeratePrinterNames`.
6. **Unreadable answers become `PrintException`s at the adapters, not in the catalog,** which ADR 0008 keeps to `PrintException`. `IppResponseErrors` turns a `FormatException`, `OverflowException` or `InvalidCastException` raised while mapping what a printer or server sent into a `PrintException` naming the source. It is used where IPP capabilities, job statuses, network printers and CUPS queues are mapped. `ArgumentException` and other programming errors still propagate.

- **Tests:**
  - new: four bad announcement hosts; libcups `/version=` and `user@host`; an invalid environment server recorded, and failing as a `PrintException`; `DiscoveryDuration` limits; two overflowing media names; the level-4 check; the unreadable-data helper (eight cases);
  - one existing test that called `printserver/version=1.1` invalid was changed, since that is now accepted;
  - 1,032 runs locally against the container: 1,024 passed, 8 skipped.
- **Checked for real:**
  - the CLI with `CUPS_SERVER=127.0.0.1:631/version=1.1` listed the container's queues; with `CUPS_SERVER=printserver:notaport` it still listed the Windows printers, where it used to fail at startup;
  - `windows:Fax,Job 1` was refused in 13 ms through the real level-4 call, and `windows:Fax` was still found.

**Learned**
- **.NET 10 and .NET 11 differ on `UriBuilder` with a host containing `/`, `@` or `?`:** 10 builds a URI for another host, 11 throws `ArgumentException`. Neither can be trusted with a hostname from the network without checking the result.

**Next**
- Owner: review [ADR 0024](decisions/0024-known-ipp-printer-uris.md) and the three review rounds on `feature/bug-hunt-review`, then push for CI.

## 2026-11-15: Second code review sweep, fixes

**Done** (owner: "Fix all six", on `feature/bug-hunt-review`)
1. **Windows PDF copies can't multiply any more.** A driver that can't make all the copies may cap the count at its maximum rather than reset it to 1. Latiprimere then rendered every copy while the driver still made its capped number of each: 150 × 99 for 150 asked of a 99-copy driver. The new `DevModeEditor.TakeOverCopies` sets the driver to one copy, before the device context is created, whenever Latiprimere makes the copies.
2. **`windows:` names reach only listed printers** (added to [ADR 0024](decisions/0024-known-ipp-printer-uris.md), proposed). A name with a backslash (another computer) or a comma (a special spooler handle) is opened only if Windows lists it, so `windows:\\attacker\x` no longer makes `OpenPrinter` contact the host and sign in to it. Plain local names are opened as before.
3. **Forgotten jobs are told apart from deleted queues.** When a job answers not-found, Latiprimere asks for the printer or queue:
   - if it still answers, the job was forgotten: completed;
   - if not, the queue is gone, as when a CUPS queue is deleted with its jobs: aborted, with a message saying how it ended isn't known.

   Last round's fix reported both as completed.
4. **PDFs are read straight into native memory:** they are held once while opening, not twice. A seekable stream sizes the buffer at once; otherwise it starts at 64 KB and doubles. Anything over 2 GB is refused with a `PrintException` (`PdfTooLarge`) instead of an `IOException`.
5. **CUPS listing sends CUPS-Get-Default and CUPS-Get-Printers together,** and waits for both.
6. **`PdfiumDocument` checks for disposal again under the PDFium lock,** so a Dispose on another thread can't close the document between the check and the render.

- **Tests:**
  - new: three for copy takeover; four for Windows names (an unlisted UNC name, a job handle and an Xcv handle are never opened; a listed connection is found); one for a deleted queue; two for reading PDFs (a stream that can't seek, past the 64 KB start, and a stream claiming over 2 GB);
  - the fake IPP client gained a failure that only job requests throw, and last round's forgotten-job tests now keep the printer answering;
  - 980 runs locally against the container: 972 passed, 8 skipped.
- **Checked for real:**
  - **Real CUPS 2.4:** a job on a disabled temporary queue read Pending, then Aborted with the new message once the queue was deleted.
  - **This PC's spooler:** `windows:\\192.0.2.1\x` gave "not found" in 16 ms, without contacting anything; Microsoft Print to PDF was still found.

**Not done**
- **Not tested with a real driver that caps copies,** since this PC has none.
- **The dispose race,** which can't be reproduced reliably in a test.

- **Remote Windows printers as an option** (owner: "can we make this an option?"):
  - **New `WindowsOptions` class** with `AllowAnyPrinterName` (default `false`). When on, names with a backslash or comma are opened without checking that Windows lists them, so applications with trusted identifiers can reach printers on servers not yet connected.
  - **How it's set:**
    - `AddLatiprimereWindows(options => options.AllowAnyPrinterName = true)`, as with the CUPS and IPP options;
    - `WindowsPrintSystemFactory.Create(rasterizer, options)`: the new parameter comes after the rasteriser, so existing calls still compile.
  - **Tests:** four new, for the option on and off, through DI and directly; 288 Windows runs pass.
  - ADR 0024 updated.

**Next**
- Owner: review ADR 0024, which now covers Windows names and the new option, then push for CI.

## 2026-11-15: Code review fixes

**Done** (owner: "Fix all ten", on `feature/bug-hunt-review`)
1. **IPP jobs a printer forgets:** printers with little job history answer not-found soon after a job finishes.
   - `IppPrintJob.GetStatusAsync` now reports such a job as completed, or as cancelled if Latiprimere cancelled it, as the Windows adapter does. Before, it threw `PrintException`.
   - `CancelAsync` returns `false` for it.
   - The message comes from a new `DisplayStrings.resx` in Latiprimere.Ipp.
2. **Windows raw jobs honour `Copies`:** the data is sent once per copy, as one page each, in the one job, rewinding the stream each time. RAW data bypasses the driver, which would otherwise make the copies. More than one copy from a stream that can't seek is refused before anything is queued (`RawCopiesNeedSeekableStream`).
3. **A failed raw job is always removed:** `SubmitRawJob` deletes the job and ends the document for any exception, not only `PrintException`. An `IOException` from the caller's stream used to leave it in the queue.
4. **Raw jobs can be cancelled while sending:** the caller's token reaches `WriteAll`, which checks it before each chunk. The job is then removed from the queue.
5. **No 100-second limit on uploads:** the IPP HTTP clients have no overall timeout.
   - Print-Job is limited only by the connect timeout and the caller's token.
   - Every other request keeps a 100-second response timeout (`SharpIppClientAdapter.DefaultResponseTimeout`), on a linked token of its own. When it runs out, the error is the same "did not answer in time" `PrintException`.
6. **`ipp:` identifiers reach only known printers** ([ADR 0024](decisions/0024-known-ipp-printer-uris.md), proposed): configured URIs, or ones announced on the network. Any other URI finds no printer without connecting. The new `IppNetworkOptions.AllowAnyPrinterUri` (off by default) brings back the old behaviour. URIs compare with port 631 filled in.
7. **DeviceCapabilities buffers have twice the headroom,** and no more than the buffer holds is used. The API takes no buffer size, so this makes an overrun from a driver whose list grows between the two calls much less likely, but can't rule it out.
8. **`WatchStatusAsync` refuses a zero poll interval,** which polled without pause. Its docs now say that a job whose state is never reported stays `Unknown` and isn't final, so callers should pass a token with a timeout.
9. **The catalog lists every print system at once,** then combines the results in registration order, with the same failure isolation. Listing takes as long as the slowest system, such as mDNS discovery, instead of the sum.
10. **CUPS asks for the default queue once** when finding the default printer: `FindDefaultPrinterAsync` passes it on to a shared `FindQueueAsync`.

- **Tests:**
  - new: three for forgotten IPP jobs; three for Windows raw copies and the token; three for the response timeout and the client timeout; four for known URIs; one for concurrent listing; the CUPS default test now counts requests; the poll-interval test covers zero;
  - `ForwardOnlyStream` moved to `Latiprimere.Testing` for both test projects;
  - 960 runs locally against the container: 952 passed, 8 skipped.
- **Checked on this PC's real spooler:**
  - two raw copies to the Microsoft XPS Document Writer's output file arrived byte for byte, and the job completed;
  - the CLI read Microsoft Print to PDF's capabilities, all 55 paper sizes, with the new buffer sizing.

**Not done**
- **Not tested on real hardware:**
  - cancelling a raw job mid-write, and a failing input stream: the unit tests can't reach the native spooler calls;
  - a slow printer taking a long upload.
- **Finding 8, only in part:** a job stuck in `Unknown` still polls until cancelled, now documented rather than changed.

**Next**
- Owner: review ADR 0024, then push for CI.

## 2026-11-15: macOS CUPS tests pass; a timing-dependent unit test fixed

**Done**
- **The fourth macOS run:** all CUPS integration tests passed on the Mac, 59 per framework, with the 10 container-only ones skipped. That includes the raw bytes reaching the capture server.
- **One unit test failed, on `net10.0` only:** `HappyEyeballsConnectorTests.GivenCallerCancelsWhenNoAddressAnswersThenThrowsAndAbandonsEveryAttempt` expected 4 connection attempts and saw 3.
  - The test cancelled after a fixed 200 ms, while the four attempts start 10 ms apart. On the busy runner the fourth hadn't started in time.
  - It's a race in the test, not a fault in the connector.
- **Fix:** the test starts connecting, waits until all four attempts have started, and only then cancels. It then checks that every attempt was abandoned.
- **Checked:**
  - the test passed 30 times in a row (15 runs, both frameworks);
  - the whole IPP test project passed 5 runs out of 5 (334 each).

**Next**
- Owner: push and re-run. Then all three runners should be green; the Windows runner's result hasn't been reported yet.

## 2026-11-15: CUPS with no default printer

**Done**
- **The third macOS run got past setup,** and the direct IPP tests passed against `ippeveprinter` on the Mac.
- **It found a library bug:** every CUPS printer lookup failed with "rejected the request with IPP status 'ClientErrorNotFound'".
  - Looking a printer up asks CUPS for its default queue (CUPS-Get-Default).
  - With no default set, as on a fresh Mac, CUPS answers `client-error-not-found`.
  - `ReadDefaultPrinterName` already treated that as "no default", but SharpIppNext throws `IppResponseException` for every error status before the response can be read, so the check never ran.
  - The container never showed this, because CUPS-PDF is its default.
- **Fix ([SharpIppClientAdapter.cs](../src/Latiprimere.Ipp/SharpIppClientAdapter.cs)):** the CUPS-Get-Default request is sent from a new `SendCupsGetDefaultAsync`, which returns "no default" for that exception when its status is not-found. Any other error status still throws.
- **Tests:**
  - two new unit tests: not-found gives no default; bad-request still throws `PrintException` with `NativeErrorCode` 0x0400;
  - 930 runs locally against the container: 922 passed, 8 skipped.
- **Checked against real CUPS 2.4:** with the container's default taken away (a temporary queue made default, then deleted), the CLI's `list` showed every queue with none marked default, and no error. The default was then set back to CUPS-PDF.

**Learned**
- **SharpIppNext throws for every IPP error status,** so a status that isn't an error for one operation has to be caught around that call.

**Next**
- Owner: push and re-run the macOS job.

## 2026-11-15: macOS raw jobs through a capture server

**Done**
- **The second macOS run settled it:** Apple's CUPS ignores `ServerBin`.
  - `cupsd -t` accepted `cups-files.conf` with `ServerBin /Library/Printers/Latiprimere/cups`, the copy and its permissions were fine, and no sandbox denial was logged.
  - Yet `cupsd` still gave its helpers `CUPS_SERVERBIN=/usr/libexec/cups`.

  So no backend can be added on a current Mac, and the `ServerBin` copy is gone.
- **[capture-server.py](../tools/macos-test-printers/capture-server.py)** takes the printer's place instead. It's a TCP server on `127.0.0.1:9101` that saves each connection to `<folder>/capture-<process id>-<number>.prn`, under a temporary name first. `Raw` and `Paused` use CUPS's own `socket` backend to reach it (`socket://127.0.0.1:9101/?snmp=false`).
- **Found by content:** the server can't know CUPS's job ID, so with `LATIPRIMERE_TEST_CUPS_SETUP=macos` the raw-bytes test finds its job's file by its content (`OutputFileWaiter.WaitForFileWithContentAsync`). The data is unique to each run. The container still checks the file name against the job ID.
- **Scripts:** the install script lost the `ServerBin` steps and their diagnostics. Its state lives in `/tmp/latiprimere-test-printers`. The remove script also cleans up after the earlier versions.
- **Docs:** the macOS README, the workflow's failure logs, CONTRIBUTING and `.gitattributes` (`*.py` LF) are updated.
- **Checked:**
  - **In the Linux container:** a raw queue on CUPS's `socket` backend, with the capture server (Python installed for the test), delivered CRLF data byte for byte, and the job completed in under a second.
  - **Rejected before that:** a second `ippeveprinter` as the capture printer. It refuses `application/octet-stream` data it can't recognise from the first bytes (CUPS 2.4.7 source and the test), yet CUPS reported the job as completed.
  - **Full suite against the container:** 926 runs, 918 passed, 8 skipped.
  - **The content lookup:** with `LATIPRIMERE_TEST_CUPS_SETUP=macos` against the container, the raw-bytes test passes, finding its file among 157.
  - shellcheck and actionlint are clean.

**Learned**
- **Apple's CUPS ignores `ServerBin`,** although its man page documents it and `cupsd -t` accepts it.
- **`ippeveprinter` can't capture arbitrary raw data:** it auto-types `application/octet-stream` and refuses what it doesn't recognise.
- **`lpadmin` refuses `socket://host:port?option`;** the option needs a path first: `socket://host:port/?option`.

**Not done**
- Not run on a Mac yet. Still untested there:
  - Apple's `socket` backend, and its sandbox, reaching `127.0.0.1:9101`;
  - `python3` on the runner;
  - Apple's PDF filters for Virtual-IPP.

**Next**
- Owner: push and re-run. If it fails, send the setup or test step's log, and the "Show macOS test printer logs" step.

## 2026-11-14: First macOS CI run

**Done**
- **The first run failed in setup:** "CUPS did not pick up the capture backend in /opt/latiprimere/cups". The CUPS log showed `cupsd` (CUPS 2.3.4, macOS 26.7.2, arm64) still starting its helpers from `/usr/libexec/cups`, so the `ServerBin` line in `cups-files.conf` hadn't taken effect.
- **Likely cause:** Apple documents `ServerBin` for macOS, and upstream CUPS has no macOS override of it. But it ignores a `ServerBin` it can't find ("does not exist"), and macOS runs `cupsd` itself in a sandbox, which most likely hides `/opt`. Not confirmed: the log excerpt didn't include the start-up messages.
- **Fix to try:** the copy of the CUPS program folder moves to `/Library/Printers/Latiprimere/cups`, where printer drivers live, so `cupsd` should be able to see it. The remove script follows.
- **Diagnostics:** the script now always prints `cupsd -t`, CUPS's own check of its configuration. If the backend still isn't picked up, it also prints:
  - `cups-files.conf`;
  - the copy's permissions;
  - the configuration messages in the CUPS log;
  - sandbox denials that mention `cupsd`;
  - the launchd job's arguments.
- **`.gitattributes`:** `*.sh` files are now always checked out with LF. On this Windows checkout (`core.autocrlf=true`), the three new scripts had come back as CRLF, which breaks them, and would break `capture-backend.sh` inside a locally built test container. The repository itself stores them as LF, so the runners weren't affected.
- **Checked:** shellcheck and actionlint are clean. Nothing ran on a Mac.

**Next**
- Owner: push and re-run. If setup fails again, send the whole "Set up macOS test printers" step log: the diagnostics will show which of the possible causes it is.

## 2026-11-14: Release commit automated

**Done**
- **[tools/releasing/prepare-release.sh](../tools/releasing/prepare-release.sh)** makes the release commit's changes (owner: "Can we automate this stage in the CI/CD?"):
  - it sets the version in Directory.Build.props;
  - it moves each `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt`, sorted, and `*REMOVED*` entries take their lines out;
  - from the second release, it sets `PackageValidationBaselineVersion` to the previous release, found as the newest `v*` tag in the history;
  - it updates the README status line.

  It refuses a version that is already tagged, or isn't a version. Each file keeps its line endings.
- **[prepare-release.yml](../.github/workflows/prepare-release.yml)** ("Prepare release", started by hand on `main` with a version):
  - it runs the script, then builds and packs;
  - it pushes `release/v<version>` and opens a pull request, with a checklist and the tag commands;
  - it starts `build.yml` on the branch. A push made with the workflow's own token starts no workflows, so `build.yml` gained a `workflow_dispatch` trigger.
- **[releasing.md](releasing.md) and [ADR 0022](decisions/0022-release-process.md)** describe the new steps. The one-time setup gains the repository setting that lets workflows open pull requests.
- **Checked on a scratch copy of the repository with its own Git history:**
  - The first release moved 305 API lines, kept CRLF, and left the baseline empty.
  - A second release after tagging `v0.1.0-preview` set the baseline to `0.1.0-preview`, added one API line and removed one through `*REMOVED*`.
  - An LF checkout, like the CI runner's, stays LF.
  - An already-tagged version and a malformed one are both refused.
  - The public API analyzer accepts the resulting files (Release build).
  - In the real repository, packing with the empty baseline still gives all 12 packages.
  - actionlint and shellcheck find nothing.

**Learned**
- **Git Bash's `grep` doesn't see carriage returns,** so a script that must keep CRLF can't detect it with grep. Comparing the file with itself after `tr -d '\r'` works on Git Bash, Linux and macOS.
- **The Visual Studio `.gitignore` ignores every folder named `release`** (`[Rr]elease/`), so the script lives in `tools/releasing/`. A first draft in `tools/release/` would never have been committed.
- **A pull request opened with `GITHUB_TOKEN` gets no `pull_request` build,** but `workflow_dispatch` runs are allowed, and their checks attach to the commit.

**Not done**
- Neither workflow has run on GitHub yet.
- The progress notes, and tagging after the merge, stay manual by design.

- **Licensing contact (owner):** "How to get one" in [COMMERCIAL.md](../COMMERCIAL.md) now gives `sales@latiprimere.com`, and says Commercial Licences aren't on sale yet. CLA.md's link to it now has an address behind it.

- **Commercial Licence price (owner decision, [ADR 0023](decisions/0023-commercial-licence-price.md)):**
  - US$250, €225 or £190 per organisation, per year, excluding VAT and sales tax;
  - it includes production use at any size, every developer and product, all updates while active, and an invoice with VAT handled.

  COMMERCIAL.md shows it in place of its last TODO.
- **Commercial Licence terms (owner decisions, also in ADR 0023), written into COMMERCIAL.md:**
  - renew within 30 days of the end date, or stop production use;
  - one licence per company in a group;
  - the buyer chooses the currency, with euros, pounds and dollars expected by region;
  - email support as well as GitHub issues;
  - refunds within 30 days;
  - sold through Paddle at latiprimere.com, where the documentation will also be.

  The price now reads "per company", to match one licence per company.
- **Checked against the preview website (main.latiprimere.dev):** price, inclusions and the VAT line match. Two differences, reported to the owner:
  - **The address:** the site's contact page gives `sales@latiprimere.com` for sales and licensing, while the repository used a separate licensing address. Owner: "Use sales@", so COMMERCIAL.md, CLA.md's link and releasing.md now use `sales@latiprimere.com`.
  - **The code sample:** the site uses `job.ID`, but the property is `Id`, so it wouldn't compile.

**Next**
- Owner: fix `job.ID` in the website's code sample, and consider "per company" there to match COMMERCIAL.md.
- Owner: also tick "Allow GitHub Actions to create and approve pull requests" during the one-time setup.
- Owner: make sure `sales@latiprimere.com` receives mail before the first package links to it.

## 2026-11-13: First preview package prepared

**Done**
- **Design in [ADR 0022](decisions/0022-release-process.md), proposed:** the choices are mine, for the owner to review. The steps are in [releasing.md](releasing.md).
- **Version:** `0.1.0-preview` for every package, set once in [Directory.Build.props](../Directory.Build.props).
- **Package contents:**
  - a README for nuget.org ([src/PACKAGE-README.md](../src/PACKAGE-README.md)): the six packages, a quick start, and the licence summary with absolute links;
  - symbols in `.snupkg` files, with Source Link to the GitHub commit;
  - deterministic builds in CI (`ContinuousIntegrationBuild`);
  - extra tags per package;
  - package validation on every pack.
- **CI:** [build.yml](../.github/workflows/build.yml) packs on the Ubuntu runner and keeps the packages for 7 days.
- **Release:** [release.yml](../.github/workflows/release.yml) runs on a `v*` tag:
  - it checks that the tag matches the version;
  - it builds, tests, packs, and pushes to nuget.org through trusted publishing (`NuGet/login`), so there's no API key to store;
  - it runs in a `release` environment that can wait for the owner's approval.
- **Accepted ADRs aren't edited:** the licence-text changes moved out of ADR 0015 into [ADR 0021](decisions/0021-licence-text-before-first-package.md).
- **Checked:**
  - Release build with `GITHUB_ACTIONS=true`, then `dotnet pack`: six packages and six symbol packages.
  - Each package has both target frameworks, XML docs, `LICENSE` and the README, and depends on the others at `0.1.0-preview`.
  - The PDBs carry Source Link to `raw.githubusercontent.com/bananocraft-miner82/Latiprimere/<commit>`.
  - The README's quick start compiles against the projects, and runs: it listed this PC's Windows printers. Its submit went to the default printer, Microsoft Print to PDF, which refused without `OutputFile` as expected; nothing printed.
  - actionlint finds nothing in either workflow.

**Learned**
- **Trusted publishing:** a nuget.org policy names the GitHub owner, repository, workflow file and (optionally) environment. The workflow needs `id-token: write`, and the key lasts one hour. A policy for a private repository is only active for 7 days until the first publish.
- **The SDK leaves `Microsoft.Extensions.DependencyInjection.Abstractions` out of the `net11.0` dependency group,** but keeps it for `net10.0` (package pruning). Worth watching once .NET 11 users install the packages.

**Not done**
- **Not published:**
  - publishing needs the owner's one-time nuget.org and GitHub setup (releasing.md);
  - it also needs a contact address in COMMERCIAL.md;
  - `release.yml` hasn't run yet.
- **The public API isn't marked shipped yet.** That's part of the release commit (releasing.md, step 3).
- **No package icon.**

**Next**
- Owner: review ADR 0022, do the one-time setup, add the contact address. Then follow releasing.md.

## 2026-11-13: Licence text revised for the first package

**Done**
- **[LICENSE](../LICENSE),** drafted at the owner's request and recorded in [ADR 0021](decisions/0021-licence-text-before-first-package.md) (accepted; first written as an update inside ADR 0015, then moved to its own ADR, since accepted ADRs aren't edited):
  - "production" is defined;
  - the open-source condition covers use in the project, and its downstream users are explained;
  - a new section says each version keeps its own licence;
  - the Commercial Licence is reached by URL.
- **[COMMERCIAL.md](../COMMERCIAL.md):** who needs a Commercial Licence now uses the same meaning of production, with examples and the open-source exception. "How to get one" is a TODO the owner must fill before publishing.
- **[CLA.md](../CLA.md):** organisations that want to contribute are sent to that address.

**Learned**
- **Only `LICENSE` goes into the packages,** so the licence must not depend on other repository files to make sense.

**Not done**
- The contact address in COMMERCIAL.md.
- Lawyer review: governing law and jurisdiction, the warranty wording, and the commercial agreement.

**Next**
- Owner: add the contact address. Then the preview package can be prepared.
- The owner confirmed the wording choices the same day ("Yes, keep them").

## 2026-11-13: Ubuntu CI fix, and integration tests on the macOS runner

**Done**
- **Ubuntu CI fix:** the first CI run with the integration tests failed the two raw-bytes checks (`Raw` and `Secure`): the files never became readable.
  - CUPS runs backends as `lp` with umask 077, so the `capture` backend's files were `-rw-------`. The tests run as the runner's user and couldn't read them.
  - The backend now sets umask 022 and replaces a leftover file rather than overwriting it, which would keep the old mode.
- **The `capture` backend's device URI names its output folder:** `capture:/` still means `/output`, and `capture:/some/folder` writes there.
- **macOS test printers** ([tools/macos-test-printers](../tools/macos-test-printers/README.md)): `install-test-printers.sh` and `remove-test-printers.sh` set up the container's Raw, Paused and Virtual-IPP queues on the Mac's own CUPS, and `ippeveprinter` on port 8631.
- **CI:** the macOS runner runs the setup script, then the CUPS and direct IPP integration tests. A failed run prints the CUPS error log and `ippeveprinter`'s log.
- **`LATIPRIMERE_TEST_CUPS_SETUP`** (`container` by default, or `macos`): on `macos`, the 10 tests of the CUPS-PDF and Secure queues, which only the container has, skip. The queue list test was split, so the Raw, Paused and Virtual-IPP part runs on macOS while the CUPS-PDF default check doesn't.
- **Tests:** 926 runs locally against the rebuilt container: 918 passed and 8 skipped (the Windows test printers, which need admin). With `LATIPRIMERE_TEST_CUPS_SETUP=macos` against the container, the 10 container-only tests skip on each framework and the rest pass.

**Learned**
- **Docker Desktop on Windows ignores file permissions on bind mounts,** so permission bugs in the container show up only on a Linux host.
- **macOS CUPS backends:**
  - macOS keeps CUPS's backends in `/usr/libexec/cups`, which System Integrity Protection makes read-only, even for root. A test backend needs a copy of that folder, set as `ServerBin` in `cups-files.conf`.
  - CUPS on macOS runs backends in a sandbox (`cupsdCreateProfile` in CUPS's `scheduler/process.c`). It allows writes under `/private/var/spool/`, `/Users/Shared/` and a few `/Library` folders, so test output goes to `/Users/Shared`.
- **`ippeveprinter`** may not be on macOS. Homebrew's `cups` formula has it, keg-only beside the system CUPS.
- **Secure can't simply move to macOS:** CUPS asks for encryption only from other machines, and the tests run on the same Mac.

**Not done**
- **Not run on a Mac at all,** since this PC can't. These are educated guesses until the first macOS CI run:
  - that macOS CUPS accepts a relocated `ServerBin`;
  - that the sandbox allows `/Users/Shared`;
  - where `ippeveprinter` comes from;
  - that Apple's PDF filters accept the test PDF for Virtual-IPP.

  Expect a round or two of fixes from the CI log.
- **Not on macOS:** CUPS-PDF and the authentication tests.

**Next**
- Owner: push and send the CI log, especially macOS and Windows.

## 2026-11-13: CUPS authentication

**Done**
- **Design in [ADR 0020](decisions/0020-cups-authentication.md), proposed:** the choices below are mine, for the owner to review.
- **`CupsOptions.Credentials`:**
  - a `NetworkCredential`, sent with every request as HTTP Basic;
  - not in answer to a challenge, so no document is uploaded twice;
  - a blank user name, or one containing `:`, is refused when the print system is created.
- **`CupsOptions.Encryption`:** `Automatic` (the default) uses TLS over TCP whenever credentials are set; also `Always` and `Never`. The local socket is never encrypted. TLS goes to `https://` on port 631, which CUPS accepts.
- **`CupsOptions.ServerCertificateValidationCallback`,** to trust a server's self-signed certificate.
- **`requesting-user-name`** defaults to the credentials' user when `UserName` isn't set.
- **New `PrintAuthenticationException : PrintException`** in Abstractions, for:
  - HTTP 401 ("needs a user name and password" / "did not accept the user name and password");
  - HTTP 426 ("…sent over an encrypted connection" / "…but encryption is turned off");
  - IPP `client-error-not-authenticated`.
- **Explained `PrintException`s:** for 403 and IPP `client-error-not-authorized` ("does not allow this user"), and for a failed TLS handshake (self-signed certificates and the callback). Before, all of these were "Could not communicate".
- **Plumbing in `Latiprimere.Ipp`,** ready for direct IPPS later: `IppConnectionSecurity`, the `IppConnectionHandler` delegating handler, and the mapping in `SharpIppClientAdapter`.
- **Fixed in passing:** `SharpIppClientAdapter.Dispose` now disposes its `HttpClient`, which SharpIppNext leaves to the caller. Each print system's connections were left to the finalizer before.
- **Test container:**
  - a `latiprimere` test account;
  - an `authenticated` policy: printing needs a valid user over TLS, as stock CUPS's `DefaultEncryption Required` asks;
  - a `Secure` raw queue using it.
- **Tests:** 35 new (70 runs).
  - Unit tests: the handler, the adapter's mapping (through real SharpIppNext with stubbed HTTP), the options, the factory's TLS choice, and the exception.
  - Six integration tests against the `Secure` queue.
  - All 916 runs pass locally against the container; 8 are skipped, the Windows test printers as before.

**Learned**
- **CUPS checks permissions only after the whole document has arrived.** It answers `Expect: 100-continue` straight away and sends 401 afterwards. So answering a challenge would upload the document twice, and a forward-only stream would be sent empty the second time. Hence credentials up front.
- **CUPS asks for TLS (426) before it asks for a password** when the request comes from another machine. Docker's network counts, even for `127.0.0.1` on the host. .NET can't do the in-place upgrade CUPS expects, but CUPS accepts TLS directly on port 631.
- **CUPS sends its refusals as HTML pages, not IPP.** SharpIppNext 5.0.2 reports them as `HttpRequestException` with the status.
- **A wrong password costs about 2 seconds per request** (PAM's delay after a failure). CUPS then treats the request as anonymous rather than refusing it outright.
- **With `Encryption = Never`, the password still reaches CUPS in clear text before CUPS answers 426.** The access log shows the user name. That's why `Never` is documented as for trusted networks only.

**Not done / not verified**
- **Credentials over the local Unix socket:** the CLI has no credential options to try it inside the container.
- **Not supported:** Kerberos (`Negotiate`) and libcups's password-free local `PeerCred`. Both are in the ADR's consequences.
- **No real print server** with a certificate from a trusted authority was tried.

**Next**
- Owner: review ADR 0020.

---

## 2026-11-13: Raw data to Microsoft Print to PDF refused

**Done**
- **Owner decision:** refuse raw data to drivers that drop it silently. Recorded in [ADR 0019](decisions/0019-windows-error-mapping.md) and [plan.md](plan.md).
- **`DriverQuirks`** lists such drivers by driver name, compared case-insensitively. It starts with "Microsoft Print To PDF". Driver names can't be renamed by users, unlike printer names.
- **`WindowsPrinter`** is now given the printer's driver name. For a raw job to a listed driver it throws `NotSupportedException` before anything is queued: "The printer '…' can't print raw data: its driver, Microsoft Print To PDF, accepts the job but writes nothing. Send a PDF instead." PDF jobs to Print to PDF are unchanged.
- **Tests (9 new):**
  - the driver table, including case and an unknown driver;
  - the refusal, with nothing reaching the fake spooler;
  - the XPS Document Writer's driver still accepting raw data;
  - an integration test against the real Microsoft Print to PDF, which checks the real driver name matches and no file is written.
- **Checked:**
  - The CLI refuses raw data to Print to PDF with that message, and writes no file. The XPS Document Writer still takes raw data.
  - Release build clean; against the container, 854 runs, 846 pass and 8 skip (the Windows test printers), two full runs in a row.

**Not done**
- **Other drivers that may drop raw data aren't known yet,** for example the OneNote drivers on this PC. Trying them would open OneNote, so they weren't tried.

---

## 2026-11-13: Windows error mapping

**Done**
- **`WindowsErrorMapper`** turns the Win32 error of a failed spooler or GDI call into the exception the contracts promise, with an explanation where Windows' text doesn't say what happened or what to do. Proposed in [ADR 0019](decisions/0019-windows-error-mapping.md).
  - **Spooler service not running** (RPC errors 1722, 1726, 1727): `PrintSystemUnavailableException`, saying how to start it. For a `\\server\printer` connection, a `PrintException` blaming the print server instead.
  - **Printer removed** (1801, 1905, 3012): `PrinterNotFoundException`, with its `PrinterId`.
  - **Driver refusing raw data** (1804): `NotSupportedException`.
  - **Explained `PrintException`s:**
    - access denied;
    - driver not installed;
    - job deleted while being sent;
    - cancelled by a driver dialog, pointing to `OutputFile`;
    - missing file or folder, pointing to `OutputFile`'s folder;
    - disk full.
  - **No error code set:** "Windows gave no reason", not Windows' "The operation completed successfully".
  - Every message keeps the failed function, the printer and Windows' own text. Every `PrintException` keeps the Win32 code in `NativeErrorCode`.
- **`SpoolerErrors`** delegates to it. The Win32 error codes moved to `Interop/Win32ErrorCodes`, with the four from `WinSpoolConstants`.
- **`PrintSystemUnavailableException`'s documentation** now covers a print system whose service isn't running.
- **Tests (20 new):**
  - 19 mapper cases, pure, so they run on every OS;
  - an integration test that prints raw data to the XPS Document Writer with `OutputFile` in a missing folder, and checks the explained message and error 3. It runs wherever that printer is installed, here included.
- **Checked:**
  - Release build clean.
  - Against the container: 836 runs, 828 pass and 8 skip (the Windows test printers), two full runs in a row.
  - The CLI now reports the missing folder as "Windows can't find a file or folder. If PrintOptions.OutputFile is set, check that its folder exists.", followed by the call, Windows' text and code 3.

**Learned**
- **v4 drivers don't refuse raw data,** contrary to what Spike 2 expected. With `OutputFile` set:
  - the XPS Document Writer wrote the raw bytes to the file unchanged;
  - Microsoft Print to PDF accepted the job and reported it Completed, but wrote an empty file. No error at all, so error mapping can't catch it. Added to [plan.md](plan.md) as a decision.
- **An `OutputFile` in a missing folder fails at once** at `StartDocPrinter`, with error 3, rather than later in the spooler.

**Not done**
- **Not observed live:** a stopped spooler, a removed printer, access denied and a driver refusing raw data. They need admin rights or another account. Unit tests only.

**Next**
- Owner: review ADR 0019; decide on raw data to Print to PDF.
- CUPS authentication.

---

## 2026-11-13: Public API for 0.1 applied

**Done**
- **Owner decisions** on the [API review](api-review-0.1.md): all nine as recommended, except `Id` instead of keeping `ID`. Recorded in [ADR 0018](decisions/0018-api-review-0-1.md); plan.md ticked, with the decisions in its resolved table and its API example rewritten against the real API.
- **Applied:**
  1. **Contracts in the `Latiprimere` namespace:** the Abstractions project's `RootNamespace` is `Latiprimere`; `using Latiprimere.Abstractions;` is gone from 83 committed files and from this session's new test files.
  2. **`Add…()` methods in `Microsoft.Extensions.DependencyInjection`,** as `Latiprimere[Cups|Ipp|Windows|Pdfium]ServiceCollectionExtensions`. Their test classes are renamed to match.
  3. **`IPdfRasterizer`, `IRasterDocument`, `PageSize` and `RasterBand`** moved to `Rendering/`, namespace `Latiprimere.Rendering`.
  4. **`IPrintJob.CancelAsync` returns `Task<bool>`,** `false` for a job that had already finished; `ICancellablePrintJob` is gone. The CLI says "had already finished, so there was nothing to cancel" instead of failing, and no longer catches `InvalidOperationException`.
  5. **`= default` on the cancellation tokens** of the public interfaces and their implementations. `WatchStatusAsync` has three overloads instead, as the analyzer requires.
  6. **`IPrintSystem : IDisposable`:** the Windows print system's `Dispose` does nothing, and `PrinterCatalog` documents that it doesn't dispose print systems.
  7. **`ID` became `Id` in every identifier:** 357 identifiers in 70 files, by a Roslyn script that renamed identifier tokens only, so "ID" in comments, messages and resource text is unchanged. Plus one resource key, and CONTRIBUTING.md's naming rule and examples.
  8. **No change for formats a printer refuses:** `NotSupportedException` stays.
  9. **`Microsoft.CodeAnalysis.PublicApiAnalyzers` 5.6.0** on every `src/` package: 291 public API lines across six `PublicAPI.Unshipped.txt` files, generated with `dotnet format analyzers --diagnostics RS0016`.
- **Documentation fixes from the review:**
  - thread safety on the catalog, printer and job interfaces;
  - `PrinterInfo.Id` is opaque and stable, and changes if a discovered printer is renamed;
  - `PrintContent` and seekable streams;
  - record equality on `PrinterCapabilities` and `MediaSize`;
  - disposal in the factories and `PrinterCatalog`.
- **Tests (12 new):**
  - `PageSize`;
  - `RasterBand`, including a byte count over 2 GB;
  - `PrinterCapabilities` defaults and list equality;
  - `PrinterInfo` defaults and equality;
  - `WatchStatusAsync()` with no arguments.
  - Cancel tests now expect `true` or `false`.
- **CONTRIBUTING.md:**
  - the `Id` rule;
  - the two namespace exceptions;
  - token defaults.
- **Checked:**
  - Release build clean.
  - Against the container: 796 runs, 788 pass and 8 skip (the Windows test printers), three full runs in a row.
  - The CLI lists the CUPS queues, and `print cups:Paused … --cancel` reports the cancellation and ends Cancelled.

**Learned**
- **Inside `Latiprimere.*` namespaces, a type in an enclosing namespace beats one brought in by a `using`.** Once the contracts moved into `Latiprimere`, `PrinterState` and `DocumentFormat` in the IPP test builder meant Latiprimere's types, not SharpIppNext's.
  - The compiler caught both, as the types don't convert.
  - They now use `IppPrinterState` and `IppDocumentFormat` aliases. An alias in the file's `using`s doesn't help if it has the same name, as the enclosing namespace is searched first.
- **The public API analyzer allows optional parameters only on the longest overload** (RS0027), so `WatchStatusAsync` got three overloads rather than an optional token.
- **xUnit's analyzer (xUnit1051) insists on the test's token** whenever an overload takes one. The one test of the no-token overload suppresses it on that line, with a comment.

**Next**
- When `0.1.0-preview` is published: move the `PublicAPI.Unshipped.txt` lines to `PublicAPI.Shipped.txt`, and turn on NuGet package validation against it.

---

## 2026-11-13: API review for 0.1.0-preview

**Done**
- **Reviewed the public API** before the first preview package: the 25 types in `Latiprimere.Abstractions`, and the catalog, options, factories and `Add…()` methods in the other packages. Written up in [api-review-0.1.md](api-review-0.1.md). No code changed.
- **Verdict:** the shape is sound and needs no redesign. Nine decisions for the owner, mostly about how the API feels and what is hard to change after publishing:
  1. contracts in the `Latiprimere` namespace;
  2. `Add…()` methods in `Microsoft.Extensions.DependencyInjection`;
  3. rendering contracts in `Latiprimere.Rendering`;
  4. `CancelAsync` on `IPrintJob`, returning whether it was in time;
  5. `= default` on cancellation tokens;
  6. `IPrintSystem : IDisposable`;
  7. keep `ID`;
  8. keep `NotSupportedException` for formats a printer refuses;
  9. the public API analyzer.
- **Also listed:**
  - additive changes that can wait, such as paper and colour in `PrintOptions`, why a job ended, and re-attaching to a job;
  - documentation fixes;
  - missing Abstractions tests;
  - a policy for evolving interfaces after 1.0.

**Learned**
- **An application needs seven `using`s today** to register Latiprimere and print: one per package's dependency injection namespace, plus `Latiprimere.Abstractions` and `Latiprimere`. Decisions 1 and 2 bring that down to two.
- **Cancelling a job that has just finished throws,** which callers can't avoid by checking first, as the job can finish in between. The CLI catches `InvalidOperationException` for this.
- **Applications using the factories without dependency injection have to cast to `IDisposable`** to release the HTTP client of the CUPS and direct IPP print systems.
- **The catalog, printers and jobs are already safe to use from several threads,** but nothing documents it.

**Next**
- Owner: decide the nine questions. Then one change applies them, with the documentation fixes, the missing tests and an ADR.

---

## 2026-11-13: Happy Eyeballs for IPP connections

**Done**
- **`HappyEyeballsConnector`** (new `Connections/` folder in `Latiprimere.Ipp`) follows RFC 8305:
  - it looks up the host and puts the addresses in order, alternating IPv6 and IPv4 with IPv6 first;
  - it starts the next address when the one before fails, or after 250 ms while it is still trying, with the earlier attempts still running;
  - the first connection to open wins; the others are cancelled, and any that open anyway are closed.
  - An IP address in the URI is used as it is, without a lookup.
  - If every address fails, the first address's error is thrown.
- **Wired in** as the `ConnectCallback` of the TCP HTTP client, for CUPS servers and network printers. The connect timeout still covers the whole race, as `SocketsHttpHandler` cancels the callback when it runs out.
- **Behind small interfaces,** so it can be tested without a network: `IHostResolver` (`DnsHostResolver`) and `ITcpConnector` (`TcpSocketConnector`, which sets `NoDelay` as `SocketsHttpHandler` does).
- **Tests (11 new):** address order; the first address answering; IPv6 never answering, so IPv4 starts after the delay and wins; IPv6 answering within the delay, so IPv4 never starts; a refusal starting the next address at once; every address refusing; the caller cancelling; a loser that opens after the winner being closed; an address literal; a name with no addresses. Fakes: `FakeHostResolver`, `FakeTcpConnector` and `FakeConnectionStream`.
- **Checked:**
  - The integration tests over `localhost` instead of `127.0.0.1`: each new connection now takes about 260 ms, the 250 ms delay, instead of about 2 s.
  - Through the CLI:

    | Target | Result |
    |---|---|
    | A refused port | "Could not communicate", about 2.9 s whether over `127.0.0.1` or `localhost` |
    | A dead address | "did not answer in time" at the 10 s connect timeout |
    | An unknown name | "Could not communicate", 0.6 s |

  - Release build clean; against the container, 772 runs, 764 pass and 8 skip (the Windows test printers), three full runs in a row. The Happy Eyeballs tests alone: twelve runs over both frameworks, all passing.
- **Docs:** the `localhost` notes in CONTRIBUTING.md and the container README; plan.md ticked.

**Learned**
- **Windows takes about 2 s to report a refused connection,** even to `127.0.0.1`, as it retries. Linux reports one at once.
  - That was the whole `localhost` delay: `::1` was refused slowly, and only then was IPv4 tried.
  - Racing hides it once one address answers. A port with nothing on any address still costs those 2 s, which is the operating system's behaviour, not something to work round.
- **One of my tests hung,** for a missing fake set-up rather than a bug in the code: two of the host's four addresses were left never answering, behind a 30 s attempt delay. It's a reminder that the connector waits on every address it has started until one answers, fails or the connect timeout runs out.

**Not done**
- **A real dual-stack network** hasn't been tried: the HP ENVY wasn't on the network today. Network printers found by discovery are mostly reached by IPv4 address, so they take the address-literal path anyway.

**Next**
- The `Latiprimere.Abstractions` v0.1 API review, before the first preview package.

---

## 2026-11-13: Connect timeout for IPP requests

**Done**
- **10 s connect timeout** on the TCP HTTP client that carries IPP, for CUPS servers and network printers alike. Set it with `IppNetworkOptions.ConnectTimeout` or `CupsOptions.ConnectTimeout`. Values that aren't positive, or are over `int.MaxValue` ms (the most `SocketsHttpHandler` takes), are refused when set. The Unix-socket transport to the local CUPS scheduler has none, as it connects or fails at once.
- **Timeouts become `PrintException`** with the new message "The print system at '…' did not answer in time.", keeping the original exception as the inner one (see Learned). A cancellation by the caller still comes through as `OperationCanceledException`.
- **Tests (12 new):**
  - the adapter: a connect timeout, a caller's cancellation, a refused connection;
  - the factory: valid, zero, negative and too-long timeouts;
  - both options classes: defaults and validation.
  - New fake: `FailingHttpMessageHandler`.
- **Checked:**
  - The CLI against `10.255.255.1`, which doesn't answer, fails after the 10 s timeout with the new message, for direct IPP and for CUPS (11 s, startup included). Before, it took about 21 s.
  - Release build clean; against the container, 750 runs, 742 pass and 8 skip (the Windows test printers), three full runs in a row.

**Learned**
- **When `SocketsHttpHandler.ConnectTimeout` runs out, .NET throws `TaskCanceledException` with an inner `TimeoutException`,** not the `HttpRequestException` it throws when the operating system gives up. Checked with a probe against `10.255.255.1`.
  - The adapter only translated `HttpRequestException`, so callers would have seen what looks like a cancellation.
  - It now treats an `OperationCanceledException` carrying a `TimeoutException` as a failure to reach the print system. `HttpClient.Timeout`, 100 s by default, ends the same way and is translated the same.
- **The remembered-address lookup is unaffected:** its own 3 s limit is shorter, and it already treats any `PrintException` as "search by name instead".

**Next**
- Happy Eyeballs (IPv4 and IPv6 together), still open in [plan.md](plan.md).

---

## 2026-11-13: Direct IPP resends jobs a busy printer turns away

**Done**
- **Owner decision:** direct IPP retries `server-error-busy`. Recorded in [ADR 0017](decisions/0017-retry-busy-ipp-printers.md) and [plan.md](plan.md).
- **`IppPrinter.SubmitAsync`:**
  - resends Print-Job while the printer answers busy;
  - waits 1 s before the first resend, doubling up to 15 s, as each attempt uploads the whole document;
  - sends the document from where its stream started each time;
  - throws the busy error unchanged when the time runs out.
  - Only busy answers are retried, and only for seekable streams. The cancellation token also stops the waits.
- **Setting:** `IppNetworkOptions.BusyRetryDuration`, 2 minutes by default, `TimeSpan.Zero` to turn it off, negative values refused. It reaches the printers through `IppPrintContext`. CUPS doesn't set it, so CUPS queues send once, as before.
- **Tests:**
  - **Unit (8 new):**
    - busy twice and then accepted, with the whole document sent each time from its start position;
    - retries off;
    - busy until the time runs out;
    - a stream that can't seek;
    - another rejection, not retried;
    - the option's default, zero and a negative value.
  - **Fakes:** `FakeIppClient` can answer busy a set number of times, and records each upload; a `ForwardOnlyStream` fake.
  - **Integration (1 new):** three PDFs sent to `ippeveprinter` at once all complete. Run once with retries switched off, it failed with `ServerErrorBusy` in 5 of 6 runs, so it does exercise the retry. The direct IPP test's own retry loop is gone.
- **Checked:** Release build clean; against the container, 726 runs, 718 pass and 8 skip (the Windows test printers), five full runs in a row.

**Next**
- Owner: review; the default of 2 minutes is a judgement call, so change it if you have a better figure.
- The IPP connect timeout, and possibly Happy Eyeballs.

---

## 2026-11-13: Integration tests against the virtual printers, in CI

**Done**
- **End-to-end tests** of each print system, through the catalog built with dependency injection, as applications use it. They sit in an `Integration/` folder of each test project. 20 tests (40 runs):
  - **CUPS** (`CupsPrintSystemIntegrationTests`, 9 tests), against the test container's four queues:
    - listing, with CUPS-PDF the default and Paused stopped;
    - the default printer;
    - an unknown queue;
    - CUPS-PDF's capabilities;
    - a raw job completing, and its bytes arriving unchanged in `/output/Raw-<job-id>.prn`;
    - a PDF, 2 copies, to CUPS-PDF;
    - a landscape PDF to the IPP Everywhere queue;
    - a job on the Paused queue cancelled.
  - **Direct IPP** (`IppNetworkPrintSystemIntegrationTests`, 6 tests), against `ippeveprinter`:
    - listing a configured URI;
    - make and model;
    - an unknown path;
    - capabilities;
    - a PDF completing;
    - duplex refused up front with status 0x040B.
  - **Windows** (`WindowsPrintSystemIntegrationTests`, 5 tests):
    - against the printers from `Install-TestPrinters.ps1`: listing, with Paused stopped; raw bytes arriving unchanged on the file port; a job kept by "Keep printed documents" ending Completed; a job on the paused printer cancelled;
    - a PDF through PDFium and GDI to Microsoft Print to PDF, end to end through the catalog.
- **Switched on by environment variables.** Each test is skipped unless its `LATIPRIMERE_TEST_*` variable says where its printers are. Once the variable is set, a printer that can't be reached fails the test, so CI can't pass by skipping. The variables are listed in CONTRIBUTING.md.
- **CI** ([build.yml](../.github/workflows/build.yml)):
  - Ubuntu starts the CUPS container (`docker compose up --wait`), mounts its output on the runner, and sets the CUPS and IPP variables. It prints the container's logs if a step fails.
  - Windows starts the spooler, runs `Install-TestPrinters.ps1` (the runner is elevated), and sets the Windows variable. This replaces the Windows end-to-end check deferred since Spike 2 (go/no-go condition 3).
  - macOS: unchanged. Its runners have no Docker.
- **`tests/Latiprimere.Testing`**, a new shared test library:
  - `IntegrationEnvironment` reads the variables;
  - `CatalogFixture` builds the catalog;
  - `PrintJobWaiter` and `OutputFileWaiter` wait for jobs and output files;
  - `TestDocuments` moved here from the PDFium tests, which now use this library.
- **Test container** ([tools/virtual-printers](../tools/virtual-printers/README.md)):
  - a health check, so `up --wait` waits for the queues;
  - `/output` as a volume, mounted on the host when `LATIPRIMERE_TEST_CUPS_OUTPUT` is set;
  - `ippeveprinter -c /bin/true` (see Learned).
- **`PrintToPdfLock` became `PrinterLock`,** for any printer, and is now a named semaphore (see Learned).
- **Docs:** CONTRIBUTING.md (where integration tests go, the variables, running them locally); the container README. Two rename slips fixed: ADR 0016 is "Rename CrossPrint to Latiprimere" in the ADR index and plan.md. `/out/` added to `.gitignore`.
- **Checked:**
  - Release build clean.
  - Against the container: 708 runs, 700 pass, and the 8 Windows test-printer runs skip because those printers aren't installed on this PC.
  - Six full runs in a row all passed, about 13 s each.
  - Without the variables, the 38 runs that need them skip and the rest pass.

**Learned**
- **`ippeveprinter` takes one job at a time and turns others away with `server-error-busy` (0x0507).**
  - The test processes for both frameworks printing at once hit it straight away.
  - CUPS retries a busy printer by itself; Latiprimere's direct IPP path passes the error to the caller.
  - The direct IPP test retries for now. Whether the library should retry became a decision in [plan.md](plan.md); decided the same day, see the entry above.
- **`ippeveprinter` fakes printing with a random 5–15 s per job.** Jobs queued behind each other for up to 55 s. `-c /bin/true` makes each job finish at once.
- **On Windows, `localhost` costs about 2 s per connection to a server listening on IPv4 only.** .NET tries `::1` first, and only then `127.0.0.1`.
  - The tests use `127.0.0.1`.
  - The same delay hits applications that name a host by a name with both kinds of address. Added to [plan.md](plan.md) Phase 1 alongside the connect timeout.
- **A `Mutex` can't guard async tests.** Only the thread that took it may release it, and an `await` can resume on another thread. The release failed, the lock stayed held, and other Print to PDF tests waited 2 minutes. A named semaphore has no thread affinity.

**Not done**
- **Not run in CI yet.** The Windows runner's part is untested anywhere: this PC doesn't have the test printers installed, which needs admin. Possible snags:
  - the runner image may lack the "Generic / Text Only" driver;
  - the runner image may lack Microsoft Print to PDF; that test then skips.
- **macOS:** no integration tests in CI. Its runners have no Docker, so it would need a queue on the runner's own CUPS. Worth working out together with the Mac manual checks.

**Next**
- Owner: review and push; check the first CI run, especially the Windows runner's test printers.
- Decide whether direct IPP retries `server-error-busy`.
- The IPP connect timeout, and possibly Happy Eyeballs, together.

---

## 2026-11-12: Split licence, and the new name

**Done**
- **Licence (owner decision):** a split licence replaces MIT ([ADR 0015](decisions/0015-split-licence.md)).
  - [LICENSE](../LICENSE): the Community Licence is free for:
    - organisations under US$1M annual revenue;
    - non-profits and education;
    - open source;
    - evaluation and development;
    - indirect use.

    Everyone else needs a Commercial Licence. Copyright is held by Jonathan Price.
  - [COMMERCIAL.md](../COMMERCIAL.md): who needs a Commercial Licence. What it includes, the prices and how to buy are left as TODOs for the owner.
  - [CLA.md](../CLA.md): a contributor licence agreement, so contributions can be licensed under both licences.
  - All three are drafts for a lawyer to review.
- **Packages:**
  - They carry the licence file (`PackageLicenseFile`), and `Copyright` is set.
  - Checked with `dotnet pack` of `Latiprimere.Abstractions`: the package contains `LICENSE`, and its nuspec has `<license type="file">`.
- **README:** the status line now says Phase 1, and a Licence section was added. CONTRIBUTING.md asks contributors to sign the CLA.
- **Name:** whether to rename before the first release is now an open question in [plan.md](plan.md).
  - About 90 names were checked for free domains, GitHub names and NuGet IDs.
  - **Owner decision: rename to Latiprimere** ("to print broadly", after Star Trek's "to boldly go"). Recorded in [ADR 0016](decisions/0016-rename-to-latiprimere.md). Then renamed throughout (owner: "rename all CrossPrint references"):
    - **Renamed:** the solution, every project folder and `.csproj`, the namespaces, package IDs and `Add…()` methods, the CLI, the `LATIPRIMERE_IPP_PRINTERS` variable, and the test container's queue and image names.
    - **The ippeveprinter capture:** its make, model and device ID are re-encoded with the new name and correct IPP value lengths.
    - **Docs:** all of them, including past progress-log entries and ADRs. The old name stays only where the docs discuss the name itself (ADR 0004, ADR 0016, the 2026-11-10 naming entries) and in mentions of the separate "Cross Print" service.
    - **Package metadata:** the URLs point to `github.com/bananocraft-miner82/Latiprimere`.
    - **Checked:** Release build clean; 668 test runs pass; `caps` against Microsoft Print to PDF works.

**Learned**
- **The repository is public, and the first pushed commit carries the MIT licence.** That commit stays MIT for anyone who copied it.
- **Short `.com` names with "print" or "spool" in them are almost all registered.** `.dev` and `.io` are mostly free.

**Next**
- Owner:
  - fill in the TODOs in COMMERCIAL.md;
  - have the licence texts reviewed;
  - set up the CLA Assistant bot before accepting outside contributions;
  - register `latiprimere.com` and `latiprimere.dev` before the rename is pushed;
  - rename the GitHub repository to `Latiprimere` (the package URLs already point there);
  - open `Latiprimere.slnx` in Visual Studio in place of the old solution;
  - rebuild the test container (`docker compose build`), since its queue names changed;
  - search the trademark registers.

---

## 2026-11-12: Layout and duplication rules

**Done**
- **New rules in CONTRIBUTING.md (owner request):**
  - A blank line before a `return`, a block statement, or any statement of three or more lines, unless it comes first in its block.
  - Lines up to 144 characters, up from 120; `.editorconfig` guides moved to match.
  - Multi-line argument and parameter lists put `(` and `)` on their own lines, like braces.
  - One type per file, named after the type, nested types included. StyleCop SA1402 and SA1649 now enforce this for top-level types.
  - No lambdas stored in fields, properties or locals in place of a method.
  - Shared code goes in one extension method, helper or builder.
- **Code swept to match:**
  - A Roslyn script applied the blank-line and parenthesis rules to all projects: 142 lists moved and 83 blank lines added, in tests and the few main-project places still left.
  - Lines over 144 characters in the main projects were wrapped.
  - The extra types in `WindowsCapabilitiesRecord.cs` and the nested `LocatedPrinter`, `BandBuffer` and `DefaultSettings` now have their own files.
  - The socket-check lambdas in `CupsEndpointTests` became methods.
- **Duplication removed:**
  - The resource generator's format methods replace all 20 `string.Format(CultureInfo.CurrentCulture, ...)` calls on resource messages ([ADR 0014](decisions/0014-resx-source-generator.md) updated).
  - A shared `IppPrintContextBuilder` in `Latiprimere.Ipp.Testing` replaces five copies of the same set-up in the IPP and CUPS tests.
- **Fixed:** an in-progress edit had turned `?? throw` into `? throw` in `WindowsPrinter.SubmitPdfAsync`, which broke the build.
- **Checked:** build clean; 668 test runs pass on .NET 10 and 11.

**Learned**
- **The project's naming rules treat local functions as locals,** so they are camelCase.

---

## 2026-11-12: Resource classes from a source generator

**Done**
- **The owner's build error:** `CapabilitiesCommand.cs` had lost its `using Latiprimere.Cli.Resources;`. Visual Studio's Remove and Sort Usings had treated it as unnecessary, because the editor couldn't see `CliMessages`, which the build generated into `obj/`. The `using` is restored.
- **Root cause fixed (owner decision):**
  - All seven projects with `.resx` files now use `Microsoft.CodeAnalysis.ResxSourceGenerator` (3.11.0-beta1.26226.5, prerelease, build-time only) instead of `StronglyTyped*` metadata.
  - Class names and namespaces are unchanged, and no code changed.
  - Recorded in [ADR 0014](decisions/0014-resx-source-generator.md), which supersedes one line of ADR 0005.
- **CONTRIBUTING.md:** says how a new project gets its resource class.
- **Checked:**
  - Build clean, no designer files written.
  - 668 test runs pass; some assert resource text, so the messages load at runtime.
  - The CLI runs on both frameworks.
  - `dotnet pack` of `Latiprimere.Ipp`: the generator isn't a package dependency.

**Learned**
- **Visual Studio doesn't reliably see C# files a build target writes into `obj/`.** Code clean-up can then remove the `using` that refers to them.
- **On `net11.0`, `Microsoft.Extensions.DependencyInjection.Abstractions` is part of the shared framework.** The SDK drops the package dependency from that framework's group in the package, which is expected.

**Next**
- Owner: reload the solution in Visual Studio if the red underlines persist, then push for the first CI run.

---

## 2026-11-12: Targets moved to .NET 10 and .NET 11

**Done**
- **Owner decision:** target `net10.0;net11.0`. Recorded in [ADR 0013](decisions/0013-target-net10-and-net11.md), which supersedes ADR 0002's target frameworks.
- **Build setup:**
  - `Directory.Build.props` targets `net10.0;net11.0`.
  - `global.json` pins the .NET 11 SDK (11.0.100).
  - The CI workflow installs the .NET 10 runtime for the `net10.0` tests.
- **No new diagnostics:** the .NET 11 SDK's analyzers found nothing; Debug and Release build clean.
- **`System.Threading.Lock`** now guards PDFium and the mDNS announcement collector, replacing the plain objects .NET 8 needed.
- **Paper sizes are converted in `decimal`** (see Learned).
- **Manual tests** use `-f net11.0`, so the Mac needs only the .NET 11 SDK.
- **Tests:** 334 tests (668 runs over `net10.0` and `net11.0`), all passing.
- **Native AOT:** the CLI publishes and runs on both frameworks (16.8 MB on .NET 10, 16.5 MB on .NET 11). The .NET 11 build read the HP's capabilities over IPP.

**Learned**
- **.NET 11 rounds differently from .NET 10.** `Math.Round(104.77499999999999, 2)`, which is 4.125 in × 25.4 in `double`, gives 104.78 on .NET 10 and 104.77 on .NET 11. That made a Number 10 envelope 0.01 mm narrower on .NET 11. Converting in `decimal` gives exactly 104.775 and rounds the same on both. This alone justifies testing both runtimes.
- **The HP stopped answering mDNS while still answering IPP.** Later in the day it didn't answer discovery at all, even over 10 s, while its IPP port still answered. It had reported `inPowerSave` earlier.
  - Within one process, the remembered address still finds it.
  - After a restart, a name lookup would fail until it wakes.
  - Added to [plan.md](plan.md) Phase 3: optionally persist remembered addresses.

**Next**
- Owner: push for the first CI run; review ADR 0011.

---

## 2026-11-12: Go; .NET update and the HP ENVY over Wi-Fi

**Done**
- **Go/no-go: Go.** Owner decision 2026-11-12, recorded in [go-no-go.md](go-no-go.md) and [plan.md](plan.md).
- **.NET:**
  - SDK 10.0.404, with runtimes 8.0.34 and 10.0.15; the .NET 11 SDK and runtime are also installed.
  - A clean Release build has no warnings, and all tests pass.
  - **The Native AOT publish of the CLI now passes NuGet's audit,** with no warnings, so condition 5 is met. The exe is 16.8 MB. It lists printers, and discovers network printers over mDNS under AOT.
- **HP ENVY 5640 over Wi-Fi**, read-only throughout; nothing was printed:
  - **Discovery:** found as `ipp:dnssd:HP ENVY 5640 series [<id>]`.
  - **Capabilities by name:** `caps` takes 0.66 s end to end, including resolving the name. Results:
    - 26 sizes, Letter default;
    - all three duplex modes;
    - monochrome and colour;
    - up to 99 copies;
    - portrait only;
    - trays: main, photo, auto.
  - **Name lookups, in one process:**
    - the first, which searches the network, took 1.0–1.2 s;
    - later ones, using the remembered address, took 75–90 ms.

    This is the IP-first behaviour of ADR 0010 on a real network.
  - **Validate-Job** checks a job without creating it:
    - `application/octet-stream`: accepted.
    - PDF, alone or with long-edge duplex: `client-error-document-format-not-supported` (0x040A).
    - CUPS-raw: the same.
  - **Attributes** captured, and the identifiers replaced. They are stored as `tests/Latiprimere.Ipp.Tests/Data/hp-envy-5640-printer-attributes.ipp`, with a [README](../tests/Latiprimere.Ipp.Tests/Data/README.md) on where each capture came from and how to clean one.
- **Display names:** a size name that starts with a digit keeps its case ("Index 4x6", not "Index 4X6").
- **Tests:** 334 tests (668 runs), all passing. New ones map the HP capture, and check it doesn't list PDF.

**Learned**
- **This HP doesn't accept PDF over IPP.** It takes PCL, JPEG, PCLm, Apple raster (`image/urf`) and octet-stream.
  - Latiprimere's format check refuses a PDF before sending, with the list of accepted formats.
  - Printing PDFs straight to inkjets like this needs PDF rendered to Apple raster or PCLm. That Phase 3 item matters more than expected; added to [plan.md](plan.md).
- **The printer and its Windows driver describe it differently:**

  | | IPP | Windows driver |
  |---|---|---|
  | Default paper | Letter | A4 |
  | Copies | up to 99 | up to 9999 |
  | Orientations | portrait only | portrait and landscape (the driver rotates) |
  | Colour default | not reported | colour |

  Both are right for their path, so capabilities belong to the print path, not to the device.
- **The printer advertises that its Wi-Fi name and password can be set over IPP** (`printer-settable-attributes-supported`). Latiprimere never sets printer attributes. Applications should know that IPP access to a printer can be powerful.
- **Real captures carry identifiers:** the Wi-Fi name, LAN address, MAC address (inside `printer-uuid`, and its suffix in the printer name) and serial number (in `printer-device-id`). They must be replaced before a capture goes into the repo.
- **Stale test announcements:**
  - **What:** five "Latiprimere Loopback Test (n)" announcements from the Spike 4 helper are still being answered.
  - **Why:** `DnsServiceDeRegister` is asynchronous, and the helper exited before it finished.
  - **Who can see them:** only on the WSL virtual adapter, so not on the Wi-Fi network.
  - **Fix:** a reboot clears them.
- **.NET 8 is out of support since 2026-11-10,** and .NET 11 is out. That questions the `net8.0` target in ADR 0002, so it's added as an open question in [plan.md](plan.md).

**Not done**
- Printing on the HP: not attempted; it needs your approval, and PDF needs raster rendering first.
- IPPS to the HP: not tried; the printer offers `ipps://…:443`.

**Next**
- Owner: push for the first CI run; decide the target-framework question; review ADR 0011.
- Phase 1, starting with CI integration tests against the virtual printers.

---

## 2026-11-11: Go/no-go review drafted

**Done**
- Drafted the Phase 0 review in [go-no-go.md](go-no-go.md): each spike's result against its "done when", the poc-plan criteria, conditions, re-assessed risks, and where Phase 1 should start.
- **Recommendation: Go, with conditions.** Spikes 3 and 5 are met in full. Spikes 0, 1, 2 and 4 are met in part, each waiting on a check this PC can't run: CI, the Mac, the Windows spooler end to end, a real network printer. No route failed.

**Next**
- Owner: decide go/no-go; work through the conditions, starting with the first CI run.

---

## 2026-11-11: ADR 0012 accepted

**Done**
- Owner accepted option (c) for vendor-specific settings: a dictionary of `ipp:`, `cups:` and `windows:` settings on `PrintOptions`, with typed options added over time. Recorded in [ADR 0012](decisions/0012-vendor-option-escape-hatch.md), [plan.md](plan.md) (resolved table and the Phase 2 item).

**Next**
- Owner: review [ADR 0011](decisions/0011-capability-model.md).
- Go/no-go review of Phase 0.

---

## 2026-11-11: Spike 5 — capability model

**Done**
- **Abstractions:**
  - `IPrinter.GetCapabilitiesAsync()` returns a `PrinterCapabilities` record: paper sizes, duplex modes and colour modes (each with its default), most copies, orientations and input trays.
  - New `MediaSize`, `ColorMode` and `InputTray` types.
  - Empty means "not reported".
- **Paper names:** sizes are named by PWG self-describing name everywhere, for example `iso_a4_210x297mm`.
- **IPP** (CUPS queues and direct printers):
  - `PwgMediaNames` parses names into sizes and display names.
  - `IppCapabilitiesMapper` maps sides, colour (with fallbacks), copies, orientation and media sources.
  - `IppPrinter.GetCapabilitiesAsync` asks only for those attributes.
- **Windows:**
  - Reads the driver's capabilities with `DeviceCapabilitiesW`, through the new `IWinSpool.GetCapabilities` and `WindowsCapabilityReader`, and its defaults from the default DEVMODE.
  - `WindowsCapabilitiesMapper` names sizes through a table of 27 common sizes (`StandardMediaSizes`) and turns them to portrait.
- **CLI:** `caps <printer-id>` shows a printer's capabilities, marking the defaults.
- **Test data:** raw Get-Printer-Attributes responses captured from the four test-container printers, in `tests/Latiprimere.Ipp.Tests/Data/*.ipp`. `ReplayHttpMessageHandler` runs them through the real IPP decoder. The captures were checked: they contain only `localhost` URIs and the test user name.
- **Tests:** 331 tests (662 runs), all passing. New ones cover:
  - PWG name parsing;
  - the IPP mapper over all four captures;
  - edge cases: missing attributes, colour fallbacks, values with no equivalent;
  - the Windows mapper: standard, rotated and custom sizes, and defaults;
  - both printers' `GetCapabilitiesAsync`;
  - a read-only check of the real Microsoft Print to PDF driver.
- Design in [ADR 0011](decisions/0011-capability-model.md) (Proposed); escape hatch proposed in [ADR 0012](decisions/0012-vendor-option-escape-hatch.md).

**Verified** with `caps`, all read-only:
- **Microsoft Print to PDF:** 54 sizes, A4 default; one-sided; colour default; copies "up to 1"; portrait and landscape; no trays.
- **HP ENVY 5640** (Windows driver, printer switched off):
  - Letter, A4 (default), envelopes and photo sizes;
  - all three duplex modes, one-sided default;
  - colour default; up to 9999 copies;
  - trays: Automatically Select (15), Main Tray (258), Photo Tray (257).
- **CUPS:**
  - `Virtual-IPP`: same as the printer behind it.
  - `CUPS-PDF`: 61 sizes, A4 default, colour.
  - `Raw`: almost nothing reported, as expected without a driver.
- **Direct IPP** (`ippeveprinter`): 5 sizes, Letter default, one-sided, monochrome, up to 999 copies, four trays.

**Learned**
- **The same paper can be compared across print systems by name:** A4 is `iso_a4_210x297mm` from the HP driver, CUPS and the IPP printer alike.
- **Windows drivers use their own bin numbers** (HP: 257, 258), so tray IDs only mean something to the printer that reported them.
- **Some common sizes weren't in the first table:**
  - Envelope #9, Photo L and Chou #3 showed up as `custom_` names on real drivers;
  - added to the table, they now get standard names;
  - expect the table to grow.
- **Copies on Windows report the driver's limit.** Microsoft Print to PDF says 1, though Latiprimere renders extra copies of PDF jobs itself.
- **The raw IPP captures decoded cleanly** through SharpIppNext with a replaying HTTP handler, so tests can cover real printer responses without a network.

**Not done**
- `PrintOptions` can't choose paper size, colour mode or tray yet (Phase 2).
- Media types, margins, custom size ranges, quality and finishing aren't modelled; see ADR 0011.
- No real network printer's attributes yet: the HP ENVY over IPP is still pending until it is switched on.

**Next**
- Owner: review ADRs 0011 and 0012.
- Go/no-go review of Phase 0.

---

## 2026-11-11: ADR 0010 accepted; known address first for name lookups

**Done**
- Owner accepted [ADR 0010](decisions/0010-direct-ipp-adapter-design.md), with one change: a lookup by name tries the known address first, and searches by name only if that address doesn't answer.
- **`IppNetworkPrintSystem`:**
  - Remembers, in memory, the address and announced UUID last seen for each name, from listings and lookups.
  - A lookup by name tries that address first, with a 3 s limit (`KnownAddressTimeout`). It uses the answer only if the printer's `printer-uuid` matches the announced UUID, or either is missing.
  - Otherwise it searches the network, then remembers the address found.
- **UUIDs:** `DiscoveredIppPrinter.Uuid` comes from the `UUID` TXT key, compared case-insensitively and without a `urn:uuid:` prefix. `printer-uuid` is now requested from network printers.
- **Fakes:** `FakeIppClient` can make an address unreachable or unresponsive; `FakeIppPrinterDiscovery` takes a UUID and can forget printers; `PrinterAttributesBuilder.WithUuid`.
- **Tests:** 303 tests (606 runs), all passing. New ones cover the remembered address being used, a moved printer, a different printer at the old address, an unreachable or unresponsive old address, a printer that has gone, and UUID handling.

**Learned**
- The default `HttpClient` has no connect timeout, so an address with nothing behind it can take about 21 s on Windows to fail. Hence the 3 s limit on the remembered address. Ordinary lookups by URI still have no such limit; worth adding a connect timeout to `IppHttpClientFactory` in Phase 1.

**Not done**
- The remembered-address path is covered by unit tests only. The test announcement's address can't reach the container, so it can't succeed live here.

**Next**
- Spike 5: capability model.

---

## 2026-11-11: Name-based IDs for discovered network printers

**Done**
- Owner decision: identify discovered printers by DNS-SD name, option (c). Recorded in [plan.md](plan.md) and [ADR 0010](decisions/0010-direct-ipp-adapter-design.md).
- **IDs:**
  - Discovered printers are listed as `ipp:dnssd:<name>`.
  - Configured printers keep `ipp:<uri>`. If one also announces itself, it is listed once, with the announced name and details.
- **Lookups by name** search the network each time, through the new `IIppPrinterDiscovery.ResolveAsync`, and stop as soon as the printer answers over IPP. A name that doesn't answer gives `null` (`PrinterNotFoundException` from the catalog).
- **Names keep their listed form:** a printer found by name keeps the name it was listed under, not its own `printer-name`.
- **Docs:** CLI usage text, `IppNetworkOptions` documentation and the [Spike 4 manual test](manual-tests/spike-4-network.md) updated.
- **Tests:** 291 tests (582 runs), all passing. New ones cover:
  - parsing both ID forms;
  - listing with discovered and configured printers;
  - lookups by name: found, case-insensitive, and not answering;
  - picking an announcement by name.

**Verified** with a test announcement through Windows DNS-SD:
- `list` shows `ipp:dnssd:Latiprimere Loopback Test`.
- `print "ipp:dnssd:latiprimere loopback test" …` resolved the name to the announced address. As before, the container can't be reached at that address, so the job itself wasn't sent.
- **Timing, with a 10 s timeout:** a name that answers resolved in 0.18 s; an unknown name took the full 10.07 s.

**Learned**
- Stopping at the first answer keeps lookups by name cheap. The cost of option (c) falls only on names that don't answer.
- **Renames happen in practice.** Announcing the test printer a second time, while Windows still remembered the first, made Windows rename it "Latiprimere Loopback Test(1)", which gave it a new ID. As ADR 0010 notes, applications that need an ID that never changes should configure the printer by URI.

**Next**
- As for Spike 4 below.

---

## 2026-11-11: Spike 4 — direct IPP to network printers

**Done**
- **`IppNetworkPrintSystem`** in `Latiprimere.Ipp`:
  - Printer IDs are `ipp:` plus the printer URI.
  - Lists discovered printers plus configured URIs, without contacting them.
  - A lookup reads the printer's attributes, including `document-format-supported`.
  - No default printer.
  - Registered with `AddLatiprimereIpp()` or created with `IppNetworkPrintSystemFactory.Create()`, configured through `IppNetworkOptions`.
- **Discovery** with Tmds.MDns 0.10.1:
  - Browses `_ipp._tcp` and `_ipps._tcp`.
  - Maps the TXT keys `rp`, `ty`, `note` and `pdl`.
  - Prefers an IPv4 address, and IPP over IPPS.
  - Drops renamed duplicates.
- **`IppPrinter` rejects formats the printer doesn't accept** before sending, when its formats are known.
- `IppPrinterQueries` now holds the Get-Printer-Attributes call shared with the CUPS adapter.
- **CLI:** registers the IPP print system. `LATIPRIMERE_IPP_PRINTERS` takes comma-separated printer URIs.
- **Tests:** 281 tests (562 runs), all passing. The 29 new tests cover:
  - the DNS-SD mapper and de-duplication;
  - the network print system over a fake discovery and the fake IPP client;
  - the format check, the factory and DI.
- **Flaky test fixed:** the Microsoft Print to PDF integration tests hold a cross-process lock (`PrintToPdfLock`), and its wait is back to 30 s. The cause was concurrent printing (see Learned).
- Design recorded in [ADR 0010](decisions/0010-direct-ipp-adapter-design.md) (Proposed).
- **TODO** in `WindowsPrintSystemFactory` points at the Phase 2 item for a configurable render resolution.

**Verified** with the CLI against `ippeveprinter` in the test container (`LATIPRIMERE_IPP_PRINTERS=ipp://localhost:8631/ipp/print`):
- `list` shows the configured printer.
- A PDF prints to `Completed`, with the printer's status messages along the way.
- `--duplex long` is rejected up front by the one-sided printer (status 1035).
- Raw data is rejected (status 1035).
- An unknown path gives `PrinterNotFoundException`; an unreachable host gives a connection `PrintException`.
- **Discovery end to end:** a test announcement registered through Windows DNS-SD on the WSL network adapter was found, with its TXT keys mapped and its duplicates dropped.

**Learned**
- **Direct printers check jobs up front; CUPS doesn't.** CUPS accepts unsupported options and cancels the job later. A printer rejects them immediately with 1035, which is easier for callers.
- **Tmds.MDns pitfalls:**
  - `StopBrowse()` reports every service as removed, so the first version always found nothing. Handlers are now detached before stopping.
  - `StopBrowse()` also changes the announcement objects, so they are copied when each event arrives.
- **Stale renamed announcements** ("Name (1)" to "(4)") all pointed at the same URI; de-duplicating by URI handles them.
- **`ippeveprinter` lists `application/octet-stream` only to mean "detect the format",** so it rejects raw data it doesn't recognise. Raw printing to network printers has to be checked printer by printer.
- **The loopback interface doesn't carry mDNS on Windows.** Windows also announced the adapter's own address rather than 127.0.0.1. So printing to the discovered URI couldn't reach the container, which listens only on 127.0.0.1. Discovery and printing were each verified, but not together against one printer.
- **The Print to PDF test failed because the test processes printed concurrently, not because the wait was too short.** `dotnet test` runs both target frameworks at once. When both printed to Microsoft Print to PDF together, one job stalled about a minute, then left an empty file. Alone it takes about 2 s. Three full runs with the lock: all pass, about 5 s each.

**Not done**
- **The real HP ENVY 5640** was switched off. Still to do when it is on:
  - read its attributes and save them as test data;
  - Validate-Job for a PDF (not implemented yet).

  Both are read-only; nothing is printed without approval.
- **Discovery from the Mac.** macOS's own Bonjour makes this a good second check. Steps in [manual-tests/spike-4-network.md](manual-tests/spike-4-network.md), which also covers listing the HP.
- **Discovery and printing together** against one printer on a real network.
- **IPPS:** discovered IPPS-only printers are listed with an `ipps:` URI, but TLS, including self-signed certificates, is untested (Phase 3).

**Next**
- Owner: review Spike 4 and ADR 0010. (The question on stable IDs was answered: see the entry above.)
- When the HP is on: the read-only checks above.
- Spike 5: capability model.

---

## 2026-11-11: Owner decisions and long-line cleanup

**Done**
- Owner decisions recorded in [plan.md](plan.md) and [ADR 0009](decisions/0009-windows-pdf-printing.md):
  - keep `PrintOptions.OutputFile` in the cross-platform options;
  - keep full device resolution as the default for Windows PDF, and make the cap configurable later (new Phase 2 item);
  - do a one-off cleanup of long lines.
- Rewrapped every C# line over 120 characters (tabs counted as 4).
- Added `max_line_length` and `guidelines` to `.editorconfig`, so editors that support them show a guide at column 120. Mentioned the guide in [CONTRIBUTING.md](../CONTRIBUTING.md).

**Learned**
- No analyzer enforces line length; the editor guide and review are the only checks.

**Next**
- Spike 4.

---

## 2026-11-11: Spike 3 — Windows PDF through PDFium and GDI

**Done**
- **Rasteriser contract** in `Latiprimere.Abstractions`: `IPdfRasterizer`, `IRasterDocument` (band rendering into caller buffers, BGRx), `PageSize`, `RasterBand`.
- **`Latiprimere.Rendering.Pdfium`**: PDFium through `LibraryImport`; one process-wide lock; native copy of the document; current page cached between bands; `AddLatiprimerePdfium()`. Native binaries from bblanchon/pdfium-binaries 158.0.8125 for Windows, Linux and macOS.
- **GDI print path** in `Latiprimere.Windows`:
  - DEVMODE through `DocumentProperties` (copies, collate, duplex, orientation), with orientation following the first page by default and a manual-copies fallback.
  - Page layout: fit to paper, centre, unprintable margin.
  - Rendering in bands of at most 16 MB, drawn with `StretchDIBits`.
  - Abort on cancel or failure.
  - An internal render-resolution cap.
- **`PrintOptions.OutputFile`**: print to a file. Honoured by Windows for raw and PDF jobs; IPP/CUPS refuse it.
- Shared helpers `PrinterHandles` and `SpoolerErrors` extracted from `WinSpoolApi`; Windows adapter now takes a `WindowsPrintContext`.
- CLI: `--output FILE` and `--stats`; registers PDFium.
- Test documents in `tools/test-documents/`: `mixed-1-page.pdf` and `mixed-100-pages.pdf`, generated by Ghostscript from `mixed-content.ps`; `three-pages.pdf` moved here.
- Tests: 252 tests (504 runs), all passing. New:
  - PDFium tests, including a byte-for-byte check that banded rendering matches whole-page rendering, and pixel checks.
  - Page-layout and DEVMODE tests.
  - DEVMODE/DOCINFO/BITMAPINFOHEADER layout tests.
  - PDF-path tests with fakes.
  - Two integration tests that print through real GDI to Microsoft Print to PDF.
- Decisions in [ADR 0009](decisions/0009-windows-pdf-printing.md).

**Measurements** (Microsoft Print to PDF at 600 DPI, A4 mixed content)

| Run | Time | Peak working set | Output |
|---|---|---|---|
| 1 page | 2.0 s | 225 MiB | 2.2 MB |
| 100 pages | 66 s | 225 MiB | 13 MB |
| 100 pages, render capped at 300 DPI | 36 s | 130 MiB | 44 MB |
| PDFium alone, 100 pages at 600 DPI | 4.6 s | 45 MiB | — |

Visual checks (rendered back to PNG): position, scale and colours match the original; band seams are invisible at print resolution; `--copies 2` gives 2 pages; `--landscape` gives a landscape page with the content fitted and centred.

**Learned**
- **The driver dominates.** PDFium is about 7% of the time at 600 DPI; Microsoft Print to PDF's in-process conversion is the rest, and most of the memory. Real drivers need measuring in Phase 2.
- **Memory stays flat** with page count (225 MiB for 1 and for 100 pages), well under the 500 MB target.
- **Bug caught visually:** `FPDFBitmap_BGRx` is 3, not 2 (2 is 3-byte BGR). The first pixel test passed by coincidence; rendering the output to PNG exposed it. Right-edge assertions now catch it, and were confirmed to fail with the wrong value.
- **Low-zoom previews show faint seams** where Print to PDF stores each band as a separate image; at print resolution the bands join seamlessly.
- **A 300 DPI cap** halves time and memory but made Print to PDF's output 3.4× larger; small text is slightly softer.
- **Microsoft Print to PDF needs an output file** or it shows a Save dialog, hence `PrintOptions.OutputFile`.
- **`System.Threading.Lock` is .NET 9+**; the PDFium lock is a plain object for .NET 8.
- **Constants on a `[SupportedOSPlatform("windows")]` class** trip the platform analyzer in cross-platform tests; platform-neutral values now live in `GdiRenderSettings`.

**Not done**
- Real (non-virtual) printer drivers: not measured.
- Mixed-orientation documents use the first page's orientation for all pages.
- PDFium has only been exercised on Windows.

**Next**
- Owner: review Spike 3; answer the open questions in [plan.md](plan.md).
- Spike 4: direct IPP to a network printer.

---

## 2026-11-11: Catalog skips failing print systems

**Done**
- Owner decision: a failing print system is skipped with a logged warning when listing printers or finding the default; the call fails only if every print system fails. Recorded in [ADR 0008](decisions/0008-print-system-failure-isolation.md).
- `PrinterCatalog` changed accordingly. With a single print system, its exception is rethrown unchanged; with several, a `PrintException` wraps them all in an `AggregateException`. Lookups by printer ID still report the owning print system's failure. Only `PrintException` is isolated; other exceptions propagate.
- `IPrinterCatalog` documentation updated; `Latiprimere` gained its first resource file.
- Tests: 8 new catalog tests and a capturing `FakeLogger`; 204 tests (408 runs), all passing.
- Verified with the CLI: with `CUPS_SERVER=localhost:631` and Docker stopped, `list` shows all Windows printers, and `print cups:Raw …` still reports the CUPS connection failure.

**Not done**
- The CLI doesn't configure logging, so it doesn't display the skipped-print-system warning.

---

## 2026-11-11: Spike 2 — Windows spooler

**Done**
- `Latiprimere.Windows`: `LibraryImport` interop for winspool.drv (EnumPrinters, OpenPrinter, GetPrinter, GetDefaultPrinter, StartDocPrinter/WritePrinter/EndDocPrinter, GetJob, SetJob), blittable structs and `SafePrinterHandle`; an internal `IWinSpool` boundary with the real `WinSpoolApi`; Windows print system, printer and job (`ICancellablePrintJob`); status mappers; `WindowsPrintSystemFactory` and `AddLatiprimereWindows()`. Design recorded in [ADR 0007](decisions/0007-windows-spooler-adapter-design.md).
- CLI registers the Windows adapter, and now reports "not supported" and "already finished" as messages instead of crashing.
- Tests: 196 tests (392 runs over `net8.0` and `net10.0`), all passing. New: mapper theories over JOB_STATUS / PRINTER_STATUS flag combinations, struct layout checks against the native sizes and offsets, the print system, printer and job against a fake spooler, and read-only integration tests against the real spooler (skipped off Windows).
- `tools/windows-test-printers/`: `Install-TestPrinters.ps1` and `Remove-TestPrinters.ps1` (admin) for the deferred end-to-end test.

**Verified on this PC, read-only**

| Check | Result |
|---|---|
| List printers | ✅ all 6 printers, matching `Get-Printer` |
| Default printer | ✅ Microsoft Print to PDF flagged |
| Printer state | ✅ offline HP ENVY shows `Stopped` |
| Unknown printer ID | ✅ `PrinterNotFoundException` |
| PDF to a Windows printer | ✅ rejected with `NotSupportedException` before anything is queued (queue stayed empty) |
| Native AOT publish (win-x64) | ✅ 16 MB exe, no trimming/AOT warnings, lists printers through the source-generated interop |

**Not done / not verified**
- **End-to-end raw printing, job status and cancel through the real spooler.** Deferred by the owner rather than make admin changes to this PC. The setup script is ready; until it runs, byte-for-byte output, status transitions and cancel are covered by unit tests only.
- Raw jobs to v4 (XPS-based) drivers, which the spooler is expected to refuse.

**Learned**
- **Windows doesn't record how a job finished.** Jobs leave the queue when done, and GetJob then fails with error 87. The adapter reports a vanished job as `Completed`, with a message saying the outcome isn't recorded, or `Cancelled` if Latiprimere cancelled it. "Keep printed documents" gives a definite final state. JOB_STATUS_COMPLETE means "sent to the printer", not "printed".
- **Raw data ignores PrintOptions.** Copies, duplex and orientation don't apply to RAW jobs on Windows; the data itself controls the output. Documented on `WindowsPrinter`.
- **One failing print system breaks the catalog.** With `CUPS_SERVER` set and Docker stopped, listing failed and the Windows printers weren't shown either. Added as an open question in [plan.md](plan.md).
- **The installed .NET SDK needs a patch.** A Native AOT publish fails NuGet's audit: `Microsoft.DotNet.ILCompiler` 10.0.12 and 8.0.31, which come with the installed SDK, have a high-severity advisory (GHSA-p3jp-9v83-76w9). The AOT check above was a throwaway build with that audit error downgraded on the command line only; the repo is unchanged.
- **AOT linking needs vswhere on PATH.** The native link step calls `vswhere.exe`, which wasn't on PATH in Git Bash.
- **Naming conflict resolved:** the enforced PascalCase rule rejects native names like `DOC_INFO_1`, so interop types are PascalCase with a comment naming the native type. CONTRIBUTING.md updated.

**Next**
- Owner: review Spike 2; decide the catalog failure question; optionally run `tools/windows-test-printers/Install-TestPrinters.ps1` (admin) so the end-to-end test can be done; update the .NET SDK.
- Spike 3: Windows PDF via PDFium + GDI.

---

## 2026-11-10: Spike 1 — CUPS over IPP

**Done**
- `tools/virtual-printers/`: Docker container with CUPS 2.4 and four queues (CUPS-PDF, Raw, Paused, Virtual-IPP) plus `ippeveprinter`, published on 127.0.0.1 only. See its [README](../tools/virtual-printers/README.md).
- `Latiprimere.Ipp`: IPP printer and job (`ICancellablePrintJob`), mappers for printer info, job status and job template attributes, TCP and Unix-socket HTTP transports, and an internal `IIppClient` wrapping SharpIppNext 5.0.2.
- `Latiprimere.Cups`: CUPS print system, `CupsOptions`, `CupsPrintSystemFactory` and `AddLatiprimereCups()`. Design recorded in [ADR 0006](decisions/0006-ipp-and-cups-adapter-design.md).
- CLI: `list` and `print <printer-id> <file> [--raw] [--copies N] [--duplex one|long|short] [--landscape] [--cancel]`.
- Tests: 134 tests (268 runs over `net8.0` and `net10.0`), all passing, including new `Latiprimere.Ipp.Tests` and `Latiprimere.Cups.Tests` and a shared `Latiprimere.Ipp.Testing` library of fakes and builders.
- Attribute dumps from the container saved in `tests/Latiprimere.Ipp.Tests/Data/` for Spike 5.
- [macOS manual test steps](manual-tests/spike-1-macos.md) written for the owner.

**End-to-end results** (CUPS 2.4.2 in Docker)

| Scenario | TCP from Windows | Unix socket on Linux |
|---|---|---|
| List queues, states and default | ✅ | ✅ (found the socket with no configuration) |
| Raw job, bytes compared | ✅ identical, CRLF kept | ✅ |
| PDF to CUPS-PDF, 2 copies | ✅ 6 impressions, PDF written | ✅ |
| PDF to IPP Everywhere queue, landscape | ✅ completed, 3 pages | — |
| Cancel a pending job | ✅ | ✅ |
| Unknown printer ID | ✅ `PrinterNotFoundException` | — |
| Trimmed self-contained build | — | ✅ no trim warnings, works |

**Learned**
- **CUPS accepts unsupported options and cancels later.** Duplex on the one-sided Virtual-IPP queue was accepted, then the IPP backend cancelled the job ("Printer cannot print with supplied options"). Latiprimere only sees `Cancelled`, with no message. Spike 5 should let callers check options against capabilities before submitting.
- **Authentication:** with the stock policy, Print-Job, Get-Job-Attributes and Cancel-Job of your *own* job need no authentication. CUPS trusts `requesting-user-name`. Cancelling another user's job returns HTTP 401. How SharpIppNext surfaces a 401 hasn't been exercised through Latiprimere yet.
- **Default printer:** filtering CUPS-Get-Printers on the `printer-type` default bit never matches; CUPS-Get-Default is needed. SharpIppNext has no typed request for it, so it is sent raw. Its validator rejects requests without `printer-uri`, so one is included.
- **SharpIppNext pitfall:** `StringWithLanguage` converts implicitly from `string`, so `cond ? null : new StringWithLanguage(x)` sends an empty attribute instead of none. A unit test caught this for `job-name`; fixed with explicit nullable casts.
- **Remote CUPS servers** reject a `Host` header they don't recognise (HTTP 400, DNS-rebinding protection). The container uses `ServerAlias *`. Real deployments need the client to use a name the server accepts.
- **Test container quirks:** CUPS writes nothing for unfiltered raw jobs on a `file:` device, so a small `capture` backend saves job data instead; `ippeveprinter` in CUPS 2.4 needs D-Bus and Avahi to start.
- **Paths in Git Bash:** `docker exec` paths need `MSYS_NO_PATHCONV=1`.

**Not done / not verified**
- macOS: waiting on the owner's manual test.
- The Docker-based end-to-end runs are manual; automating them in CI belongs to Phase 1.
- Job status reports no reason for a cancellation; `job-state-reasons` could be added later.

**Next**
- Owner: run the macOS test and review Spike 1.
- Spike 2: Windows spooler, raw jobs and job status.

---

## 2026-11-10: Spike 0 — scaffold, standards enforcement, core contracts

**Done**
- Solution `Latiprimere.slnx` with `global.json` (.NET 10 SDK), `Directory.Build.props` (`net8.0;net10.0`, nullable, warnings as errors, `latest-recommended` analyzers, code style enforced in build, AOT-compatible libraries), central package management, and a repo-level `nuget.config`.
- `.editorconfig` enforcing CONTRIBUTING.md. Verified with a deliberate-violation file: `var`, `_` field prefix, missing `this.`, missing braces, expression-bodied members, missing `ConfigureAwait(false)` and missing XML docs all fail the build.
- `Latiprimere.Abstractions`: `IPrinterCatalog`, `IPrinter`, `IPrintJob`, `ICancellablePrintJob`, `IPrintSystem` (the adapter contract), `PrinterInfo`, `PrintOptions`, `PrintContent`, `PrintJobStatus`, enums, and `PrintException` / `PrinterNotFoundException` / `PrintSystemUnavailableException`, with messages in `Resources/ExceptionMessages.resx`.
- `Latiprimere`: `PrinterCatalog` (combines all supported print systems), `PrintJobExtensions.WatchStatusAsync` (polls a job and reports changes until it finishes), and `AddLatiprimere()` for DI.
- Tests: 50 xUnit v3 tests, run on both `net8.0` and `net10.0` (100 runs, all passing), using hand-written builders and fakes.
- `samples/Latiprimere.Cli` lists printers; with no adapters yet it reports that printing is unavailable and exits with code 2.
- GitHub Actions workflow `.github/workflows/build.yml` (Windows, Ubuntu, macOS). The same commands pass locally in Release.
- Tooling decisions recorded in [ADR 0005](decisions/0005-build-and-test-tooling.md).

**Learned**
- The machine-level NuGet configuration maps packages to an unreachable company feed, which stalled restore for 5 minutes. The repo's own `nuget.config` now restores from nuget.org only.
- xUnit v3 4.x needs the Microsoft Testing Platform; .NET 10's `dotnet test` must opt in through `global.json`. `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio` are no longer needed.
- The SDK's `GenerateSource` shortcut for `.resx` produced no class; explicit `StronglyTyped*` metadata works.
- Some analyzer rules conflict with CONTRIBUTING.md and were switched off with a comment: CA1805 (explicit default values), CA1863 (cached format strings would ignore culture changes), and in tests CA1861 and CS1591.
- No analyzer can flag target-typed `new()`; that rule relies on code review.
- Fixed during the spike: `PrintOptions.Default` was initialised before `MinimumCopies`, which would have given it zero copies. A test now guards it.

**Next**
- Owner review of the Spike 0 code.
- Push to GitHub to confirm the CI workflow on all three runners.
- Spike 1: CUPS over IPP on Linux (WSL/Docker) and macOS.

---

## 2026-11-10: Naming and target frameworks settled

**Done**
- Checked candidate names on NuGet and the web. Chose `CrossPrint.*` for namespaces and package IDs, replacing `Prodigy.CrossPrint.*` ([ADR 0004](decisions/0004-naming-and-poc-approach.md)).
- Target frameworks: multi-target `net8.0` and `net10.0` ([ADR 0002](decisions/0002-target-framework-and-interop.md)).
- Confirmed exception messages come from `.resx` resources ([ADR 0003](decisions/0003-coding-standards.md)).
- Updated CONTRIBUTING.md, plan.md and poc-plan.md to match; all plan open questions are now resolved.

**Learned**
- `CrossPrint`, `Spoolwise`, `OpenSpool` and `Platen` were all unclaimed on NuGet. "Cross Print" is also a commercial cloud-printing service (crossprint.io); `PrintBridge` and `Printwise` clash with existing printing software.
- .NET 8 and .NET 9 both reach end of support on 2026-11-10; .NET 10 is supported until November 2028.

**Next**
- Spike 0.

---

## 2026-11-10: Contributing guide and planning decisions

**Done**
- Rewrote [CONTRIBUTING.md](../CONTRIBUTING.md) as a Latiprimere-specific standard: general C# rules kept; ERP, database and company-process sections removed; new sections for contribution workflow, package layering, platform-specific code and virtual-printer integration tests. Recorded as [ADR 0003](decisions/0003-coding-standards.md).
- Recorded decisions: `Prodigy.CrossPrint.*` namespaces; a Mac is available; the proof of concept builds the real packages ([ADR 0004](decisions/0004-naming-and-poc-approach.md)).
- Reworked [poc-plan.md](poc-plan.md) around the real `src/`/`tests/`/`samples/` layout, added macOS steps to Spikes 1 and 4, and moved CI into Spike 0.
- Updated [plan.md](plan.md): package names, Phase 0/1 checklists, risks, open questions (5 resolved, 3 remaining).

**Learned**
- NuGet shows 18 verified `Prodigy` / `Prodigy.*` packages from an unrelated owner, which indicates a reserved `Prodigy.` ID prefix. Proposed: keep `Prodigy.CrossPrint.*` namespaces but publish under `Latiprimere.*` package IDs.

**Next**
- Answer the remaining open questions in [plan.md](plan.md) (package IDs, resource strings, target frameworks); none block Spike 0.
- Start Spike 0.

---

## 2026-11-10: Feasibility and planning

**Done**
- Researched existing .NET printing libraries and per-OS print APIs; recorded in [feasibility.md](feasibility.md). Verdict: feasible, gap is real but moderate.
- Confirmed NuGet package ID `Latiprimere` is unclaimed.
- Drafted [plan.md](plan.md) (roadmap, architecture, risks, open questions) and [poc-plan.md](poc-plan.md) (5 spikes + scaffold, go/no-go criteria).
- Recorded initial decisions as proposed ADRs in [decisions/](decisions/).
- Surveyed the dev environment: .NET SDK 10.0.401; WSL Ubuntu 20.04 (CUPS not installed); Docker Desktop 29.8; Windows queues include Microsoft Print to PDF and an HP ENVY 5640 on a WSD port.

**Learned**
- All three OSes are converging on IPP, which supports an IPP-first design.
- PrintingTools (MIT, alpha) is the closest open-source competitor; its Linux adapter shells out to `lp`.
- `CONTRIBUTING.md` is a company-internal standard with ERP-specific sections; how it applies to a public library needs a decision.

**Next**
- Review and answer the open questions in [plan.md](plan.md).
- Spike 0: scaffold `spikes/` with standards enforcement.

---

## Entry template

```markdown
## YYYY-MM-DD: Short title

**Done**
-

**Learned**
-

**Next**
-
```
