# 0096: A print dialog for Avalonia

- Status: Accepted
- Date: 2026-12-29

## Context

plan.md lists UI add-ons, "print dialogs and preview for Avalonia, MAUI, WPF/WinForms", as new packages over the public API. Owner, 2026-12-29: "put together a new ADR for the avalonia print dialog. Ask any questions needed and make any suggestions you think could be useful."

**Why it's needed:**
- **An Avalonia app has no print dialog to call.** Avalonia 12.2.2, the version we use, has no printing in its documented API.
- **Each app would have to write its own,** and there is a lot to get right. The demo's Print tab takes about 800 lines just to turn a printer's capabilities into choices.

**What exists:**
- **Everything under the dialog:** `IPrinterCatalog`, `PrinterCapabilities`, `IPrinter.AppliedOptions`, and `Latiprimere.Preview` ([ADR 0074](0074-preview-without-a-ui-framework.md)), which was built to come before the add-ons.
- **Two print screens of our own:**

| | The demo's Print tab | Latiprimere Designer's dialog |
|---|---|---|
| Purpose | Shows every option Latiprimere has | Prints the document being designed |
| Options | All, with those a printer can't take greyed out | Printer, paper, copies and pages |
| Preview | Yes | No |
| For an app to reuse | No, it's a sample | No, it's inside the app |

- **An Avalonia package already,** `Latiprimere.Documents.Designer` ([ADR 0081](0081-visual-document-designer.md)), so building, testing and publishing one is worked out.

**Other libraries** (searched 2026-12-29; their listings read, none tried):
- [PrintingTools](https://www.nuget.org/packages/PrintingTools) has Avalonia dialogs and a preview. It is an alpha.
- [Avae.Printables](https://www.nuget.org/packages/Avae.Printables/) prints from Avalonia. Its listing mentions no dialog.
- [Movere](https://github.com/jp2masa/movere) has dialogs for Avalonia, its print dialog unfinished.

## Decision

Accepted 2026-12-29, every decision as recommended, with Dutch beside English (owner: "Accept, add Dutch"). The answers are at the end.

### D1. A dialog of our own, not the operating system's (Q1)

One dialog, the same on Windows, Linux and macOS, built from Latiprimere's catalog.
- **It shows every printer Latiprimere reaches:** network printers without a driver, port 9100 and `cloud:` printers as well as the system's own. The system's dialogs list only their own.
- **Its choices are `PrintOptions`,** so what the user picks is what prints.
- *Alternative:* each system's own dialog. It looks familiar, but means three integrations, and settings that would have to be translated back into `PrintOptions`.
- **What is lost** is the driver's own pages on Windows. D7 brings them back.

### D2. One new package, `Latiprimere.Dialogs.Avalonia` (Q2)

It is in `src/`, under the split licence, and references `Latiprimere.Abstractions`, `Latiprimere.Preview`, `Avalonia` and `CommunityToolkit.Mvvm`. No other package references it.
- **The name:** `Latiprimere.Avalonia` is shorter, but inside any `Latiprimere.*` namespace, `Avalonia.Something` would then mean ours, which would break code in the demo and the designer. `Latiprimere.Dialogs.Wpf` and others can follow the same pattern.
- **Avalonia 12 only,** as the designer is.
- **It looks like the app it's in:** it uses the app's theme, light or dark, and sets no colours of its own.
- **PDFium isn't a dependency.** The app gives the dialog a `PrintPreview`. Without one, the dialog works and shows no preview.
- **Ready for the next framework:** what the dialog offers and the `PrintOptions` it makes are kept in code with no Avalonia types, and a test checks that. It stays internal, and moves to `Latiprimere.Common` ([ADR 0085](0085-shared-source-in-latiprimere-common.md)) when a second dialog needs it.

### D3. Two ways to use it: print, or only choose (Q3)

```csharp
PrintDialog dialog = new PrintDialog(catalog, preview) { JobName = "Invoice 1042" };

// Shows the dialog and prints. Null if the user cancelled
IPrintJob? job = await dialog.PrintAsync(window, source, cancellationToken);

// Or only asks, and the app does the rest, such as queueing the job in Latiprimere.Outbox
PrintChoice? choice = await dialog.ChooseAsync(window, source, cancellationToken);
```

- **`PrintAsync` keeps the dialog open until the job is sent.** If sending fails, the message is shown there and the user can change something and try again.
- **`ChooseAsync` sends nothing.** `PrintChoice` has the `IPrinter` and the `PrintOptions`. Its source can be left out, for a dialog with no preview.
- **Cancelling while a job is being sent** cancels `SubmitAsync`. What that leaves in each print system's queue is checked in PD-3.
- **Following the job** stays with the app, through the `IPrintJob` it gets.

### D4. The document comes from a `PrintSource`

A `PrintContent` holds a stream that is read once, but the dialog reads the document for each preview and again to print.
- **`PrintSource.FromContent(content)`** is the simple case. A stream that can seek is rewound each time; any other is copied into memory. The app still owns the stream.
- **`PrintSource.Create((options, cancellationToken) => …)`** opens the document again whenever it's needed, with the options as they are then. So an app can **lay its document out again for the paper the user picks**. The dialog disposes the streams it is given this way.
- **`Latiprimere.Documents`** works through `document.ToPrintContent()`, with no reference between the packages. The guide shows it.

### D5. What it shows (Q4)

| Part | Options | Shown |
|---|---|---|
| **Printer** | The list, default first, with each one's state and location | Always |
| **Main** | Copies, collate, pages, paper, orientation, colour, two-sided | Where the printer has them |
| **More settings**, closed at first | Tray, paper type, quality, resolution, pages per sheet, booklet, borderless, scaling (images only), finishings, output bin | Where the printer has them |
| **Office**, under More settings | PIN, account, person charged, banner pages, hold, priority | Where the printer has them **and** the app asks |
| **Label printer**, under More settings | Darkness, speed, label tracking | Where the printer has them **and** the app asks |
| **The printer's own settings** | `PrinterCapabilities.VendorOptions` | Where the app asks |

- **An option that can't be used is left out,** not greyed out as in the demo, which is there to show everything. If the printer doesn't say whether it has an option, it is left out too, except for:
  - **paper,** where the common sizes are offered;
  - **copies, collate, pages, orientation and scaling,** which are offered wherever the print system applies them.
- **"Printer's default" says what it is** where that is known, such as "Printer's default (A4)".
- **Choices that exclude each other** can't both be made, such as a booklet and four pages per sheet.
- **The app decides what is offered** with `OfferedOptions`, a `PrintOptionKinds`, and sets the starting values with `Options`. A value the app sets for an option that isn't offered is still used.
- **A starting value the chosen printer can't take** goes back to the printer's default, and the dialog says so.
- **Raw documents** have no preview, and offer only the printer and copies, where they apply.

### D6. The preview, also as a control of its own (Q5)

- **In the dialog:** one page at a time, fitted to the space, with previous, next and the page number. Pages that won't print are dimmed, and the printer's margins are marked.
- **`PrintPreviewView`,** a public control, for an app that wants the preview in its own window. It is given a source, a printer and options. The dialog uses the same control, and so can the demo, in place of its own.
- **Always off the UI thread,** drawn again 300 ms after the last change, as in the demo. PDFium does one thing at a time in a process, so a page no longer wanted is dropped rather than waited for.
- **Not exact everywhere:** where CUPS or the printer lays the document out, the preview is close, not the same ([ADR 0074](0074-preview-without-a-ui-framework.md), D5). The guide says so.

### D7. The driver's own settings on Windows (Q6)

A **Printer settings…** button opens the settings window of the printer's driver, as people expect on Windows. It is the only way to reach some drivers' features.
- **A small addition to the core:** an optional interface in `Latiprimere.Abstractions`, found with `IPrinter.GetFeature<T>()`, that `Latiprimere.Windows` implements. It takes the owner window's handle as an `nint`, so no UI type enters the core, and the dialog needn't reference `Latiprimere.Windows`.
- **It takes and gives `PrintOptions`:** the driver's settings as `windows:devmode`, with paper, orientation, colour and two-sided read back, so the dialog and the preview show them.
- **The dialog's own choices win** over the driver's where both set something, as they do today ([ADR 0031](0031-windows-print-tickets.md)).
- **The catch:** a job with driver settings always goes through the Windows queue. A PIN, an account and the other office settings only work over IPP, so the dialog doesn't let both be used, and says why.
- **A trial comes first.** Windows' [`DocumentProperties`](https://learn.microsoft.com/en-us/windows/win32/printdocs/documentproperties) blocks the thread that calls it until the user closes the window, so it needs a thread of its own while the dialog's window waits.

### D8. Finding printers, and what goes wrong

- **The dialog opens at once** and fills in. The network search takes 2 seconds by default, so it says it's searching, and it keeps the last list for the next time the same `PrintDialog` is opened.
- **Printers that are off** are listed with their state, and can be chosen, as a Windows or CUPS queue keeps the job.
- **Print systems that failed** are named under the list (`PrinterListing.SkippedPrintSystems`).
- **Failures are said in plain words** beside the Print button, with the exception's message as the detail: can't be reached, needs a sign-in, certificate not trusted, option refused.
- **It doesn't ask for user names, passwords or certificates.** They are set when the app registers its print systems.

### D9. Remembering (Q7)

- **Within the app's run,** a `PrintDialog` used again starts from the last printer and choices, except pages, copies and the PIN.
- **Between runs,** the app stores the printer's ID and gives it back as `PrinterId`. The dialog writes nothing to disk.

### D10. Language and accessibility (Q8)

- **All text in `.resx`,** as elsewhere, but this time it is seen by an app's own users. So the first release has **English and Dutch** (Q8), the Dutch checked by someone who speaks it before release.
- **Native AOT needs checking.** .NET 11 is [reported](https://github.com/microsoft/PowerToys/pull/52851) to drop translations that come from a referenced project, though not from a package. So it is tried with the packed package.
- **The printer's own names** for its trays and paper types are in English over IPP today, made from keywords such as `by-pass-tray`. Showing them in the user's language is plan.md's item 16. **I suggest an ADR of its own, after this one:** it changes the IPP code, not the dialog, and fetches a file from an address the printer gives, which needs its own security rules.
- **Keyboard and screen readers:** everything can be reached and is named; Enter prints, Esc cancels, and errors are announced.

### D11. Tests

- **What is offered and made:** for each option, a printer that has it, one that doesn't and one that doesn't say; and every combination `PrintOptions` refuses.
- **The window,** through `Avalonia.Headless`: opening, choosing, printing, failing and trying again, cancelling, and changing printer while the last one is still being read.
- **Sources:** streams that can and can't seek, and one that fails; every stream opened is disposed.
- **Preview:** quick changes, and closing the window while a page is being drawn.
- **Native AOT and trimming,** through the demo and the Designer, which are published that way.
- **By hand:** on Windows and Linux, with the Fluent and Simple themes, and a page on the HP and the Canon. A Mac waits, as the sign-off does.

### D12. Where we use it ourselves

- **Latiprimere Designer** uses it in place of its own dialog, and gains the preview and the other options.
- **The demo** gets a **Print with the dialog…** button. Its Print tab stays, as it shows every option, and uses `PrintPreviewView`.
- **Docs:** a guide, "A print dialog in Avalonia", its code in the Examples sample, the API reference, the package lists, the changelog, and CONTRIBUTING.md, which still says the demo is the only place that uses Avalonia.

### Public API, in outline

Reviewed in PD-6, before release.

- **`PrintDialog`:**
  - constructor: `IPrinterCatalog`, and a `PrintPreview` or `null`;
  - `JobName`, `PrinterId`, `Options`, `OfferedOptions`;
  - `PrintAsync`, `ChooseAsync`.
- **`PrintChoice`:** `Printer`, `Options`.
- **`PrintSource`:** `FromContent`, `Create`, which since PD-3 also takes the document's format.
- **`PrintPreviewView`:** `Source`, `Printer`, `Options`, `Preview`, `PageNumber`, `PageCount`, and since PD-2 `Error`.
- **In `Latiprimere.Abstractions`:** `IPrinterSettingsWindow` (D7), with one method, `ShowSettingsAsync`.
- **Since PD-4,** `PrintDialog.OffersPrinterSettings` too.

### Work packages

Each is shown to the owner before the next starts. Sizes are relative: S, M or L.

| | What | Size |
|---|---|---|
| **PD-1** | The package, and what it offers and makes: capabilities to choices to `PrintOptions` (D2, D5). No window yet | M |
| **PD-2** | `PrintSource` and `PrintPreviewView` (D4, D6) | M |
| **PD-3** | The dialog: printers, printing, failures, remembering, keyboard and screen readers (D3, D8 to D10) | L |
| **PD-4** | The driver's settings on Windows: a trial, then built (D7) | M |
| **PD-5** | Latiprimere Designer and the demo use it (D12) | S |
| **PD-6** | API review, guide, sample, the Dutch text and its check, Native AOT check, printing by hand, packaging | M |

### PD-1 as built (2026-12-29)

`Latiprimere.Dialogs.Avalonia` has the logic of D5, in `Choices/`, internal and with no window yet. `PrintForm` is made for one printer and gives the `PrintOptions`, or everything that is wrong. What D5 left open was settled like this:
- **An app can insist on a setting** by setting it and leaving it out of `OfferedOptions`. It is then sent whatever the printer, which refuses the job if it can't do it. So an app whose documents must wait for a PIN never prints them without one.
- **A setting the app gives and offers, on a printer that doesn't say whether it has it,** is shown with that value, so the user can see it and take it off.
- **One value is no choice:** a printer with a single tray, say, shows no tray setting. Paper is always shown.
- **Custom paper sizes** can be typed where the printer gives ranges for them, in millimetres.
- **`OptimizeFor`,** which D5's table missed, is with the office settings, as Windows applies it the same way. **`JobName` and `OutputFile`** are the app's to set, and never shown.
- **A booklet** sets the sides, the pages per sheet and the collating, so they can't be changed while it is on. If the app insists on a value for one of them that no booklet can have, no booklet is offered.
- **On a Windows queue,** an office or label setting can't be used together with a tray, a `windows:` setting or an output file, as D7 says of the driver's settings. The dialog says so before the job is sent.
- **Pages** must be typed in order, as printers need; `7, 1-3` is refused rather than quietly sorted.

### PD-2 as built (2026-12-29)

`PrintSource` and `PrintPreviewView` are public, and the first part of the package an app can use. What D4 and D6 left open was settled like this:
- **`PrintPreviewView.Error`,** which the outline didn't have, gives the exception behind a missing preview, for the app's log. The control shows the user its message.
- **The function given to `PrintSource.Create` runs on a background thread,** as laying a document out can take a while. So it mustn't touch the app's controls. Its options always name the paper, the printer's default included, where that is known.
- **A stream is read by one reader at a time,** so a preview and a job can share it. One that can't seek is copied into memory once.
- **A printer that can't be asked still gives a preview** once a paper size is chosen, without its margins. Without one, the control says why there is no preview.
- **The printer is asked once** for what it can do, and once for its margins on each paper size, so a changed option needn't wait for it.
- **The page stays** while the document is laid out again for other options. Another document starts at its first page.
- **When the control leaves the window,** as when another tab is chosen, the document is closed. It is opened again at the same page when the control comes back.
- **Page Up and Page Down** turn the page, as the buttons do.
- **The code that opens and draws** is in `Previewing/` and `Sources/`, and uses no Avalonia types but in `PageView`, so a preview for another framework can share it (D2).

### PD-3 as built (2026-12-29)

`PrintDialog` and `PrintChoice` are public. What D3 and D8 to D10 left open was settled like this:
- **The dialog can be used before the search ends.** The printer used last, or else the default one, is looked up beside the search.
- **Without a default printer, the user has to choose.** If the printer in `PrinterId` isn't found, the default one is chosen, and the dialog says so.
- **A printer that can't be asked what it can do** can still be tried, with the usual settings, as a queue may keep the job. The dialog says why it doesn't know more.
- **Changing printer loses nothing.** A setting the new printer hasn't got goes back to its default, with a notice, and returns with the first printer. A printer's own settings are kept for each printer.
- **More settings** opens by itself when something in it is set, or has to be put right.
- **Only printing or choosing is remembered,** not a dialog that was cancelled. Setting `Options` or `OfferedOptions` forgets the last choices.
- **`PrintSource.Create` takes the document's `DocumentFormat`,** PDF unless told otherwise. The settings depend on it, and the dialog has to know them before it asks for the document. A function that gives another format is refused.
- **The app's `cancellationToken`** closes the dialog as Cancel does, and then `OperationCanceledException` is thrown.
- **The logic** is in `Printing/`, and uses no Avalonia types but in the window itself (D2).

**What cancelling while a job is sent leaves,** read in the code and not tried on printers:

| Print system | What is left |
|---|---|
| Windows queue | Nothing: the unfinished job is deleted |
| IPP and CUPS | Nothing, if the printer hadn't the whole document yet. If it had, it has the job |
| Port 9100 | What was sent may print, as there is no queue to take it out of |

So when a job is accepted in spite of the cancel, the dialog cancels it with `IPrintJob.CancelAsync`. If that can't be done, `PrintAsync` returns the job, so the app knows that it prints. Closing the window while a job is sent does the same, and the window stays until it's known. When the app's own window closes, the dialog doesn't keep it open.

**Known limit:** a driver's own paper names are shown as the driver gives them, so a label printer's default can be called just "Custom".

### PD-4 as built (2026-12-29)

**The trial went well,** so the button is built. Six drivers' windows were opened without printing: HP ENVY 5540, Canon TS7500i, Zebra ZD421, Microsoft Print to PDF, Microsoft XPS Document Writer and Generic / Text Only.
- Each opened in under a second, on a thread of its own, with the dialog as its owner. The dialog can't be used while it is open, and has the keyboard again after.
- The dialog's own thread never waited longer than 33 ms.

`WindowsPrinter` implements `IPrinterSettingsWindow`, so `GetFeature` finds it on a printer from the catalog too. What D7 left open was settled like this:
- **The driver's window starts from the dialog's settings,** made into a DEVMODE as a job's are.
- **Only what the user changes there comes back as a setting.** The typed options win over the DEVMODE when printing, so a changed one has to follow, or it would undo the change. One that wasn't changed stays as it was, so a job still follows its document's orientation, say.
- **More is read back than D7 says:** copies, collating, quality, resolution, tray and paper type too, for the same reason. A value Latiprimere has no name for is left to the DEVMODE.
- **OK without a change** gives the same options back where the driver does too, so the job isn't tied to the driver. Some drivers, such as HP's and Canon's, change a few bytes of their own, which counts as a change.
- **A `windows:print-ticket` and `windows:feature:` keys** are in the DEVMODE by then, so they are taken out of the options.
- **A paper listed twice in one size,** such as A4 with and without margins, stays the one chosen in the driver's window. This holds for any job with a `windows:devmode`.
- **The dialog says when the driver's settings are used,** with **Reset** beside it, which drops them and keeps what the dialog itself shows. They are kept for each printer until the dialog closes, and are for one job: a PIN typed in the driver's window can't be told apart from the rest. What the dialog itself shows is remembered as usual.
- **"Printer's default" in the dialog undoes a choice made in the driver's window.** Whatever has a typed option is put back in the DEVMODE to what it was before. Checked on eight drivers here, without printing.
- **A PIN or other office setting** can't go with them (ADR 0084). The dialog says so as soon as the window is accepted.
- **What the app insists on stays.** If the user changes such a setting in the driver's window, the dialog says that the change isn't used.
- **`PrintDialog.OffersPrinterSettings`** hides the button, for an app that limits what users can change: the driver's window has everything. It is an addition to this ADR.
- **Raw documents** have no button, as they don't go through the driver.
- **Cancelling or closing the dialog** closes the driver's window first.

**Known limits:**
- What only the driver knows, such as its own watermark, isn't in the preview.
- An app's insisted settings are kept only where Latiprimere has a name for them.
- Pages per sheet set both in the driver's window and in the dialog are applied twice.
- What is typed in the driver's window, a PIN included, is in the `windows:devmode` value, so an app that stores the options stores it too, as the outbox does with a job that waits.

### PD-5 as built (2026-12-29)

**Latiprimere Designer** prints with the dialog, over its main window, in place of its own.
- **The paper the document is designed on** is chosen where the printer has it, a label's or a roll's size included. Otherwise the printer's default is used, and the dialog says so.
- **One dialog is kept while the app runs,** so the printer and the settings stay for the next document. The settings start afresh when that document is on another paper.
- **Its start-up check opens the dialog and closes it,** as a window that doesn't load is something only a published build can show.

**The demo:**
- **Print with the dialog…** opens it with the document on the Print tab, starting from that tab's printer, and the job is followed there and on the Jobs page. The dialog has its own settings, not those chosen on the tab, as it would in an app. It prints one document, so it is off while several are in the job.
- **The Print tab's preview is `PrintPreviewView`.** It now also shows several pages on a sheet and booklets, which the demo's own left out. The page shown stays when an option changes; before, it went back to the first.
- **Raw data is still shown as text** by the demo, which also still says when PDFium is needed. A document sent as ZPL or ESC/POS is shown as its pages, on its own paper.
- **The demo's own view of a page stays for the Scan page,** which shows a scan, not a printout.
- **The demo still reads typed pages itself.** `Latiprimere.Common` has the same, but the demo uses only what other apps can.

### PD-6 as built (2026-12-29)

- **The API review** is [ADR 0097](0097-api-review-print-dialog.md). It found that an app couldn't print the document itself after `ChooseAsync`, as the preview had read it. `PrintChoice.OpenDocumentAsync` gives it again.
- **The guide** is "A print dialog in Avalonia", with its code in the Examples sample. That sample can't run it, as the dialog needs an app's window.
- **The Dutch text is a draft.** Claude wrote it, and CONTRIBUTING.md takes no machine translations. Someone whose own language is Dutch has to check it before release, and the file says so. Tests compare it with the English: every text that users read, with the same values to fill in.
- **What only the app's developer reads stays in English,** as exceptions do elsewhere.
- **The dialog follows the app's language,** `CultureInfo.CurrentUICulture`. So in an app that is only in English, such as Latiprimere Designer, it is in Dutch on a computer set to Dutch. The guide says how an app sets its own.
- **Native AOT keeps the Dutch.** The packed package was tried in an app published for `win-x64`, on .NET 10 and .NET 11: the dialog opened in Dutch and in English, without a trimming or AOT warning.
- **Printed through the dialog** with Microsoft Print to PDF, on its own driver: pages 2 and 3 of three, on A5, landscape, came out so.

**Fixed after a review of all the changes** (2026-12-29):
- **The driver's settings** are for one job, and the dialog's own choices win over them, as PD-4 now says.
- **Pages typed wrong stay as typed** when another printer is chosen, instead of becoming every page. For another setting typed wrong, the dialog says which one to check.
- **The app's stream is left alone once the dialog returns.** The preview stops at its next read, and the dialog waits for that.
- **An empty search says so,** in a new text.
- **The preview's page is a picture to a screen reader,** with its name and page number.
- **At the first and last page,** the keyboard moves from the button that is switched off to the page, so Page Up and Page Down go on working.

**Still to do by hand, before release:**
- the Dutch checked;
- a page on paper, on the HP and the Canon, and a job cancelled while it is sent;
- Linux, the Simple theme and a screen reader. On a Mac, the owner tried it on 2027-01-01, with a page on the HP through CUPS and a PDF saved.

**Changed 2026-12-30,** after a review of the scan dialog ([ADR 0099](0099-scan-dialog-for-avalonia.md#changed-after-a-review)): the window opens no larger than the screen has room for, and the printer scrolls with the settings, so the buttons stay in sight; a long message can be scrolled from the keyboard; and a screen reader says a printer's state and location after its name.

### Suggestions, not in this ADR

Each can be added later without breaking anything.
- **Save as PDF** as a destination in the printer list, as browsers have. Useful on Linux and for sharing. It needs a public way to turn images and text into a PDF, which ADR 0074 kept internal. **I'd do this first after release.** Proposed since in [ADR 0098](0098-save-as-pdf-in-the-print-dialog.md).
- **Presets,** such as "Two-sided, black and white", which an app offers or a user saves.
- **Ink and toner levels** beside the printer, from `PrinterStatus.Supplies`.
- **Several documents in one job** ([ADR 0087](0087-several-documents-in-one-job.md)).
- **A scan dialog,** over `Latiprimere.Scanning`, in the same package or one beside it. Proposed since in [ADR 0099](0099-scan-dialog-for-avalonia.md).
- **WPF/WinForms, then MAUI.** Each needs an ADR of its own.

## Questions for the owner

**Answered 2026-12-29** (owner: "Accept, add Dutch"): Q1 to Q7 as recommended, and Dutch for Q8. The owner looks through the Dutch first, then someone fluent verifies it.

1. **Q1. Our own dialog on every system, or each system's own?** *Recommended: our own (D1).*
2. **Q2. Is `Latiprimere.Dialogs.Avalonia` the right name?** *Recommended: yes (D2). It can't be changed once it's published.*
3. **Q3. Should the dialog print, or only return what was chosen?** *Recommended: both (D3).*
4. **Q4. Should office, label and the printer's own settings be hidden unless the app asks for them?** *Recommended: yes (D5), as most users would find them confusing. The cost is that a developer has to know to turn them on.*
5. **Q5. Should the preview also be a public control?** *Recommended: yes (D6). It's more API to keep stable, but plan.md names preview as well as dialogs, and the demo can use it.*
6. **Q6. Should the Windows driver's settings be in the first release?** *Recommended: yes (D7), as Windows users expect the button. It is the riskiest part, so if the trial goes badly the rest is released without it.*
7. **Q7. Is it enough that the dialog remembers only while the app runs?** *Recommended: yes (D9). Saving more would mean writing files in someone else's app.*
8. **Q8. Which languages besides English, and who can check them?** *No recommendation: it depends on your customers and who you can ask. Each is about a hundred short texts, and more can be added in any release.*

## Consequences

- **An Avalonia app gets a Print button in a few lines,** with a preview, on three systems.
- **The Designer loses a dialog of its own** and gains a better one.
- **A second package follows Avalonia's major versions,** and has to be released again when Avalonia 13 breaks something.
- **The core gains one optional interface** (D7), and nothing else.
- **Latiprimere has text that end users read,** so wording and translations become part of support.
- **The dialog isn't the system's own,** so it won't look quite like the ones in other programs.
