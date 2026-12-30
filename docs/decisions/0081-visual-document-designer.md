# 0081: A visual designer for documents and templates

- Status: Accepted
- Date: 2026-12-12

## Context

Owner, 2026-12-10, accepting [ADR 0079](0079-document-templates.md): "A visual designer is absolutely what I'd like and can be its own ADR as it'll be bigger. It should be both standalone as an app and also showcased in the demo app." plan.md lists it, with its own ADR to come once stage 2's templates existed. They do, merged as #71 and released in `11.0.14-preview`. Owner, 2026-12-12: "Draft the visual designer ADR".

What a designer gives:
- **Layouts made by people who don't write C#:** a shop's manager moving an address block, or a support engineer making a customer's label, without a developer or a release.
- **A faster loop for developers:** a layout made in code today is run to see it. A designer shows each change at once, filled with sample data.
- **A reason to choose Latiprimere's documents:** the print-first libraries ADR 0053 compared have no designer for labels and slips that also prints them; report engines with designers aren't print-first.
- **Templates for an application's own users:** a designer an application can host, so its users design their own slips, is what report engines sell. Templates from others are already safe to load (ADR 0079, T6).

What exists:
- **The element tree** ([ADR 0078](0078-documents-page-model-and-pdf.md), D1 and D15): immutable public records under `Latiprimere.Documents.Elements`, about 30 kinds. Containers (column, row, layers, absolute, table), content (text with plain, placeholder and page-number runs, image, barcode, line, box, ellipse, spacer, page break) and decorations (padding, border, background, size, align, keep together, show once, default text style). Every element can carry `Repeat`, `When` and `Unless`. A `Document` is made from a `PageSettings` and a content element, with an optional header and footer.
- **Mostly flowing layout:** columns, rows and tables place their children one after another and split them across pages. Absolute placement and layers exist beside it (D1), for labels where everything has a place.
- **Layout is internal:** `Latiprimere.Documents.Layout` measures and places each element and turns it into draw commands. Nothing public says where an element landed on a page, which a designer needs to know to select it with a click.
- **Templates** (ADR 0079): `.lpdt` files, `DocumentTemplate.Load` and `Save`, `formatVersion` 1, which refuse anything they don't know, with limits for files from others. A template saved without a model type has no `ModelName`, and nothing public sets one without the type.
- **Models:** `DocumentModelType` lists a model's properties, and their kinds and types, from the source generator's context. It lives in the application's own assembly, so an app outside it can't see it without loading that assembly and running its code. `DocumentModel.FromJson` fills a template from JSON with no type.
- **Preview:** `Latiprimere.Preview` ([ADR 0074](0074-preview-without-a-ui-framework.md)) lays out and renders any `PrintContent` with PDFium, as printed. The demo's Print tab already previews documents this way.
- **The demo app** ([ADR 0068](0068-demo-app.md)): Avalonia 12, MVVM with `CommunityToolkit.Mvvm`, compiled bindings, strings in `.resx`, Native AOT, built as CI artifacts for six targets, with Avalonia's build telemetry excluded. Its documents are a Document kind on the Print tab (ADR 0079's amendment).
- **The samples are MIT-0** ([ADR 0075](0075-mit-0-licence-for-the-samples.md)): anyone may take them without the split licence. Packages in `src/` are under the split licence.
- **The plan's UI add-ons,** print dialogs and preview for Avalonia, MAUI and WPF/WinForms, are planned as packages over the public API, and none exists yet.

## Decision

Owner, 2026-12-12, to the five questions: "Accept all five". So D1 to D14 as recommended. The answers are at the end.

**D1. Two parts: a designer control, and the apps that host it.** Recommended:
- **`Latiprimere.Documents.Designer`,** an Avalonia control library: the canvas, the outline, the properties panel, the toolbox and the model panel, with their view models, as a `DocumentDesigner` control any Avalonia app can place in a window.
- **The standalone app, "Latiprimere Designer",** a window around the control with files, recent files, settings and printers.
- **The demo's Designer page,** the same control, opening the demo's sample templates, and printing and previewing through the Print tab.

One control, so the app and the demo can't differ, and an application can host the designer for its own users.
- *Alternative:* the designer written inside the app, and the demo opening the app. Simpler at first, but the demo can't show it and no application can host it.

**D2. Avalonia 12, as the demo.** Recommended: the same stack as ADR 0068's D1, at the version `Directory.Packages.props` holds, with `CommunityToolkit.Mvvm` and compiled bindings, Native AOT safe. Avalonia runs on Windows, macOS and Linux, and is the framework the plan names first for UI add-ons. Avalonia's build telemetry is excluded from every designer project, as for the demo (ADR 0068, D1), in the `Directory.Build.props` of the folder each lives in.
- *Alternatives:* a web designer, in Blazor or JavaScript, which a web application could host for its users, but which would be a second UI stack, and the demo couldn't show it as itself; MAUI, which has no Linux desktop. A web designer could follow later over the same editing model (D5), as its own record.

**D3. Where they live, and their licence (Q1).** Recommended:
- **The control** in `src/Latiprimere.Documents.Designer`, a package under the split licence, like every package. It references `Latiprimere.Documents`, `Latiprimere.Preview` and Avalonia; nothing else references it, so no other package gains a UI dependency.
- **The app** in a new `apps/Latiprimere.Designer` folder, under the split licence, not in `samples/`, which is MIT-0. The app is a product, not code to copy.
- **The demo's page** in `samples/Latiprimere.Demo`, MIT-0 as the rest of the demo, using the package by project reference.
- *Alternative:* the app as a sample under MIT-0, which anyone could take, rebrand and sell.

**D4. What it edits: the element tree, as it is.** Recommended: the designer edits `Document`s and `DocumentTemplate`s through their public element records, and saves `.lpdt` files that `DocumentTemplate.Load` reads, with no format of its own and nothing added to the `.lpdt` format.
- **Every element kind** can be inserted, selected and edited, and every property set. An element added to `Latiprimere.Documents` later appears in the designer once it has an editor, and until then is shown, selectable and kept as it is.
- **Nothing is lost:** a file the designer opens and saves without a change is the same tree. A file it can't load, such as a later `formatVersion`, is refused with `Load`'s message, never opened in part.
- **Designer state stays out of the file:** the zoom, the sample data last used and the panels' layout are kept in the app's settings, per file, not in the `.lpdt`. So a file from the designer and one from code are the same.

**D5. The editing model.** Recommended:
- **The tree is immutable,** so each edit makes a new tree, replacing the elements from the edited one up to the root, as `with` does for records.
- **Undo and redo** keep earlier trees, up to 200 steps, which costs little as unchanged branches are shared.
- **Each edit is a command,** such as insert, delete, move, wrap in, unwrap, or set a property, tested without the UI, so a second UI could use the same commands.
- **Selection is a path** of child indexes from the root, kept valid across edits by the command that changes the tree.

**D6. The canvas: the real layout, drawn by PDFium, with selection drawn over it.** Recommended:
- **Each page drawn as printed:** the document laid out by `Latiprimere.Documents` and drawn through `Latiprimere.Preview`, so what the designer shows is what prints, with the printer's margins shown when a printer is chosen.
- **Laid out again after each edit,** debounced to about 100 ms while typing. A label or slip lays out in milliseconds.
- **Where each element landed,** from the layout, for selecting by click, outlining the selection and hovering. Layout stays internal: `Latiprimere.Documents` gives `Latiprimere.Documents.Designer` its internals, as `Latiprimere.Ipp` does for `Latiprimere.Preview` (ADR 0074), so no layout API becomes public and fixed before it's needed. An element split over pages has a box on each.
- **Zoom** from 25% to 800%, fit to width and fit to page, and every page shown one after another.
- *Alternative:* the canvas drawing the draw commands itself, with Avalonia, which is faster but would draw the standard 14 fonts with substitutes that differ from PDFium's, so the canvas wouldn't be the printout.

**D7. How elements are placed: by structure, with dragging where layout allows it.** Recommended, as most of a document flows:
- **The outline** shows the tree. Elements are dragged in it to reorder or to move into another container, and wrapped in or unwrapped from decorations.
- **The toolbox** inserts an element after the selection, or into it when it is a container.
- **On the canvas,** dragging moves and resizes items within an absolute or layers element, in millimetres, snapping to a grid and to other items' edges, and resizes size elements and table columns. Flowing elements are moved in the outline or with the keyboard, not by dragging them to a position the layout would ignore.
- **The properties panel** edits the selected element: text and runs, styles, alignment, lengths with units, colours, barcode kind and data, image and fit, borders, padding, `Repeat`, `When` and `Unless`.
- **Text is edited in the properties panel,** not by typing on the canvas, in the first release (Q4).

**D8. The page.** Recommended: the paper from `MediaSize`'s built-in sizes, a custom size, or a printer's own list, read through Latiprimere's catalog when the app has a printer chosen, with its printable area for the margins (`PageSettings.ForPrinter`). Header, footer and content are edited as the three parts of the tree. Title, author, subject and culture are on the document's own panel.

**D9. Placeholders, and where the model comes from (Q3).** Recommended. The standalone app can't load an application's assembly: that would run its code, and wouldn't work under Native AOT. So the model's shape comes from one of four sources:
- **A model description,** a `.lpdm` JSON file that the source generator writes for each `DocumentModelContext` when a project sets `<LatiprimereWriteDocumentModels>true</LatiprimereWriteDocumentModels>`: each type's name, and each property's name, kind and type, as `DocumentModelType` gives them. No values and no code. A new, small format of its own with a JSON Schema, version 1, read with the same rules as templates: nothing unknown ignored, limits for files from others.
- **Sample data,** a JSON file whose shape gives the paths, as `DocumentModel.FromJson` reads it.
- **A `DocumentModelType`,** when the designer is hosted in an application that has one, such as the demo, with nothing to describe.
- **The template itself:** the paths its placeholders already use, so a template opened with nothing else can still be edited.

The model panel lists the properties as a tree; dragging one onto text inserts a placeholder run, onto a barcode sets its data, onto an image sets its source, and onto a column or table row sets `Repeat`. Formats (`{{Date:d}}`) are chosen from the common .NET formats or typed. A placeholder whose path isn't in the model is underlined, with ADR 0079's checks, as `Load` and the generator report it.

**D10. Seeing it filled.** Recommended: two views, switched with one control.
- **Design view:** placeholders shown as their paths, in a chip, repeated content shown once, and conditional elements shown with a mark, so the whole layout is visible.
- **Filled view:** the template built with the sample data, from a JSON file or values made up from the model description (names, numbers, dates, three items per collection), laid out and paginated as it will print. Selection works in both.

**D11. Printing, saving and opening.** Recommended:
- **Open and save** `.lpdt` files, with `DocumentTemplate`'s default limits on opening. Save as PDF, through `Document.WritePdf`, filled or not.
- **Print** through Latiprimere, in the app, to any printer the catalog finds, with the demo's print options left to the demo: the app's print dialog has the printer, paper, copies and page range only. **Since built** ([ADR 0096](0096-print-dialog-for-avalonia.md), D12): the app uses Latiprimere's own print dialog, with a preview and each printer's settings.
- **Model name:** a template saved with a model description or a `DocumentModelType` names that model in its manifest, so `Load` checks it. This needs one addition to `Latiprimere.Documents`: `DocumentTemplate.WithModelName(string?)`, as no public member sets a model name without its type today. It goes through an API review with the generator's description output (D9).

**D12. Accessible and translatable.** Recommended: every command reachable from the keyboard, with arrow keys moving absolute items by 0.5 mm, or 0.1 mm with Shift; screen-reader names on every control; every string in `.resx`, English only for now, as the demo's are (ADR 0068, D4); light and dark as the system is.

**D13. Testing.** Recommended:
- **Commands:** every edit, and undo and redo, on trees of each element kind, with selection kept right.
- **Round trips:** every sample template opened and saved unchanged, as an equal tree.
- **Hit testing:** a click at a point selects the deepest element laid out there, on each page of a split element.
- **Model descriptions:** the generator's output for the models of ADR 0079's tests, checked against its schema, and hostile `.lpdm` files refused within their limits.
- **The views** through `Avalonia.Headless`, for selection, dragging and the panels' bindings, as view models can't hold those.
- **Native AOT:** the app published and started with `--startup-check`, as the demo is (DA-7), on each target in CI.
- **By hand:** the app started and a template designed on Windows, Linux and macOS before each release, in the manual tests. The Mac waits on hardware, as the sign-off does.

**D14. Building in parts.** Recommended: in work packages on one branch, each built, tested and shown before the next starts, as stage 2 was:
- **VD-1:** the control library and the app's skeleton; opening and saving `.lpdt`; the outline and the properties panel, with no canvas.
- **VD-2:** the canvas: layout, PDFium drawing, zoom, selection by click, the internals it needs.
- **VD-3:** editing: the toolbox, commands, undo and redo, the outline's drag and drop, and dragging and resizing on the canvas.
- **VD-4:** models and placeholders: the generator's `.lpdm` output, sample data, the model panel, design and filled views, `WithModelName`, and their API review.
- **VD-5:** the demo's Designer page, printing and PDF from the app, the app's publishing as CI artifacts for six targets.
- **VD-6:** docs: a guide, "Designing documents", the `.lpdm` format and its schema, the app's README, and the changelog.

### Not now

Typing text on the canvas (Q4); templates including other templates, expressions and translated text, which ADR 0079 left out of the format; a web designer (D2); several people editing a file at once; embedded fonts until stage 2b; designing ZPL and ESC/POS output until stage 3, after which the designer shows a document as a label printer would print it.

### The owner's answers

Owner, 2026-12-12: "Accept all five".

1. **Where and under which licence (D3):** the control as a package in `src/Latiprimere.Documents.Designer` and the app in `apps/Latiprimere.Designer`, both under the split licence.
2. **How the app reaches people (D3, D13):** as CI artifacts, as the demo is, until the demo's redistribution question is answered.
3. **Models for the standalone app (D9):** a `.lpdm` description written by the source generator, with sample JSON beside it.
4. **Text typed on the canvas (D7):** left for later; text is edited in the properties panel.
5. **The name:** "Latiprimere Designer" for the app and `Latiprimere.Documents.Designer` for the package.

## Consequences

- **Latiprimere gains its first UI package,** with Avalonia as a dependency of that package only. The core and `Latiprimere.Documents` stay free of UI.
- **`Latiprimere.Documents` gives its internals to the designer,** so a change to the layout can break the designer. The designer's tests run with every change to `Latiprimere.Documents`, so such a break is found at once.
- **A second small file format, `.lpdm`,** which can only grow, as `.lpdt` can.
- **One public addition to `Latiprimere.Documents`,** `DocumentTemplate.WithModelName`, and an MSBuild property for the generator, through an API review.
- **A new top-level folder, `apps/`,** for products that aren't packages or samples, with its own `Directory.Build.props`.
- **The demo gains a Designer page,** which the demo's coverage table lists.
- **plan.md** lists the work packages VD-1 to VD-6 under the visual designer.

## Amendment, 2026-12-16: editing on the canvas

Decided (owner: "Amend 0081 D7"; the clipboard "In-app"), after manual testing found that elements could be chosen on the canvas but not dragged, nor changed or inserted from a menu there:

- **D7, flowing elements dragged by structure:** a flowing element can be dragged on the canvas to a place in the tree, before or after another element in its list, or into a container, with a line showing where it would go, as the outline's drag and drop does. It is never dropped at a position the layout would ignore, which is what D7 ruled out. Items of an absolute or layers element keep being moved and sized freely. Dragging an element into or out of absolute placement is left for later.
- **A menu on right-click,** on the canvas and in the outline, the same in both: insert before, after or into, wrap and unwrap, duplicate, delete, move up and down, choose the parent, and a table's rows and columns. Shift+F10 and the Menu key open it at the chosen element, for D12.
- **A palette** of element kinds, clicked to insert as the toolbox does, or dragged onto the canvas or the outline to a place shown as above.
- **Cut, copy and paste** of elements, Ctrl+X, Ctrl+C and Ctrl+V, within the designer only: nothing is put on or read from the system clipboard, so nothing from outside has to be parsed.
- **Later:** typing text on the canvas (Q4), choosing several elements at once, choosing by dragging a rectangle, and tools to align elements to each other.
- **Built** on `feature/designer-wysiwyg-editor` as VD-7, in four parts, each shown before the next: the menu, dragging on the canvas, the palette, and the clipboard.

## Amendment, 2026-12-18: the toolbox and placing by drag

Accepted (owner: "Accept and start"), as proposed the same day (owner: "I'd like to see a decent toolbox with graphical options, fully accessible and with drag-drop placement onto the canvas"), after VD-7a, the menu, was built and merged. It replaces the previous amendment's palette and plans dragging on the canvas and the palette as one part, as both need the same thing: where a drop on the canvas lands in the tree.

**The parts, renamed.** VD-7b becomes dragging on the canvas and the toolbox together, and VD-7c the clipboard, as the previous amendment decided it. VD-7b is built on `feature/designer-toolbox-drag-drop` in three steps, each shown before the next:

1. **Where a drop lands, and moving elements there.**
   - **One drop finder,** with no UI in it, tested on its own: from a point on a page, the deepest box under it, and the place in the tree, before, after or into, that `DropPlace` allows, with the line to draw. Nothing is offered that the outline's drag and drop would refuse.
   - **Before and after follow the container:** above and below in a column, left and right in a row, where the line is drawn upright. Into is offered on an empty container, a table's cell, and the header, content and footer.
   - **A flowing element dragged on the canvas** goes there, as the previous amendment decided: a line where it would go and its container outlined; one edit and one step to undo; the element still chosen after; Esc cancels; the canvas scrolls when the pointer nears its edge, and a drag may cross pages.
   - Items of an absolute or layers element keep being moved and sized freely, as now.
2. **The toolbox,** replacing the toolbar's Insert menu:
   - **A strip of tiles docked beside the canvas,** each an icon and a name, in four groups: content (text, image, barcode, table), shapes (line, box, ellipse), layout (column, row, layers, absolute) and flow (spacer, page break).
   - **Icons drawn as vector paths** in a resource dictionary, in the theme's text colour, so they are sharp at any scale, follow light, dark and high contrast, and bring no image files or icon licences.
   - **A compact mode,** icons only, remembered; and a box that filters the tiles as you type.
   - **Header and footer** move to a small menu of their own on the toolbar. The right-click menu keeps its insert commands.
3. **Placing from the toolbox:**
   - **Dragged** onto the canvas or the outline, to a place shown as in step 1.
   - **Clicked, then clicked on the canvas** where it should go, so no drag is needed (WCAG 2.5.7). Esc puts the tile down.
   - **Enter** on a tile inserts it as the toolbar does: after the chosen element, or into it when it holds a list.

**Accessible (D12):**
- **The toolbox is one tab stop:** the arrow keys move between tiles, Home and End go to the first and last, and typing a letter goes to the next tile it starts. Each tile has a screen-reader name, and help text saying what Enter and Ctrl+Enter do. Its tooltip shows on keyboard focus as well as on hover.
- **Placing by keyboard:** Ctrl+Enter on a tile, or a "Move to…" command on the chosen element, in the right-click menu and on a key, starts placing. The arrow keys step through every place it can go, in the document's order, with the line drawn; each is announced, such as "After 'Total', in Column 2"; Enter puts it there and Esc cancels. This also moves an element into another container from the keyboard, which moving up and down can't.
- **Announcements** through a live region. A short spike first checks that Avalonia 12 passes them to Narrator, Orca and VoiceOver; where it doesn't, a status line shows the same words.
- **The drop line isn't colour alone:** it has marks at its ends and a contrast of at least 3:1. Focus is always visible.

**Added to what was decided:**
- **A new element dropped on an absolute or layers element** is placed where it's dropped, snapped to the grid unless Alt is held. Moving an existing element into or out of absolute placement stays for later.
- **Ctrl while dragging copies** rather than moves, on the canvas and in the outline.
- **A drop that can't be made says why:** the no-drop pointer, and a status message such as "A page break can't go in a table's cell".
- **After an insert,** the new element is chosen and its main property, its text or a barcode's data, has the focus, so it can be typed at once.

**Later:** ready-made blocks, such as a heading, a "Label: value" row, an address and a totals row.

**Testing (D13):** the drop finder in rows and columns, empty containers, cells, refused places, a page's edges and an element split over pages; and, through `Avalonia.Headless`, a flowing element dragged and cancelled, a tile dragged and placed by two clicks, placing by keyboard, the toolbox's arrow keys and letters, and a screen-reader name on every tile.

**Docs:** the "Designing documents" guide, the changelog and plan.md.

### What building found: step 1, 2026-12-18

- **Where into is offered:** a drop goes into a column or a row, empty or not, including the content's. A table's cell, and a header or footer whose top element is text, hold one element rather than a list, so on the pages an element is dropped beside the table, or beside what holds the part, not into them. Inserting there, as the toolbar does, puts the two in a column; whether a drop should do the same is a question for step 3, where new elements are dropped.
- **The edge:** 8 pixels at any zoom, and never more than a quarter of the element, so a small element still takes drops beside its neighbours. Where edges meet, the outermost column wins; the outline reaches the others.
- **Copying** is Ctrl, or Cmd on macOS, on the pages and in the outline.
- **A refused drop** shows the no-drop pointer. The message saying why comes with step 3's status line, which the keyboard's placing also uses.
- **A press on the chosen element** starts its drag, and a click with no drag chooses what's innermost when the button is let go rather than when it's pressed, so a column or row chosen in the outline can be dragged on the pages.

### What building found: step 2, 2026-12-18

- **A double-click inserts, and a single click chooses a tile.** Step 3 makes a single click pick the tile up, to put it down where the next click on the pages is. Until then, a single click inserting would change meaning between the steps.
- **Icons only is a public property,** `DocumentDesigner.IsToolboxCompact`, so the app that hosts the designer remembers it: a control has no place of its own to keep settings. Latiprimere Designer keeps it in `settings.txt` in its application data folder, as lines of `name=value`. It reads at most 64 KiB and ignores what it doesn't know. The demo doesn't remember it yet.
- **The filter is hidden with icons only,** as a 52-pixel strip has no room for it, and is cleared, so no tiles stay hidden behind it.
- **The keyboard's tooltip** is opened by the designer when the keyboard reaches a tile, as Avalonia shows tooltips for the pointer only.
- **The main property** is the first that can be typed in, in the properties panel: a text's text and a barcode's data, which the tests check. An element the toolbox makes inside a size element, such as an image, a box or an ellipse, gets the size's width first. Where nothing can be typed in, the focus stays in the toolbox.

### What building found: step 3, 2026-12-19

- **Drops into a single element:** on the pages, a new element dropped on a table cell's text, or on a header or footer whose top element isn't a list, goes beside what holds it, as a moved one does, or nowhere: the status line then says to choose the element and press Enter on a tile, which puts the two in a column. In the outline, a tile dropped before or after such an element does put the two in a column, as inserting does. Wrapping on the pages, where a drop can't show it, is left for later.
- **Layers** take a new element on top, as the last layer; where in the stack it goes is chosen in the outline. Placed items take it where it's dropped. A point near their edge, in a column or row, puts it beside them instead.
- **A refused drop says why:** that nothing goes beside a part's only element; that a moved element is already there; or, for a new element, the reason the edit would be refused, as the designer tries it without making it.
- **The keyboard's places** are every index of every column and row, and for a new element also the end of every layers and placed items, at their top left, in the order the document reads. A moved element's own place, and those inside it, are left out. A new element starts where inserting would put it, a moved one at the first place after its own. Each is said as "After Text “Total”, in Column in the content, 4 of 12", and the pages scroll to it. Tab, like Esc, stops it, so the keys can't be lost.
- **Move to…** is Ctrl+M (Cmd+M on macOS, where it's also the system's Minimize when the designer doesn't take it).
- **The live region:** Avalonia 12 has `AutomationProperties.LiveSetting`, whose peers raise live region changed events. The status line sets it to polite and gives its words as its name. Whether Narrator, Orca and VoiceOver read it is to be checked by hand; the line shows the same words either way, as the amendment allows.
- **A click on a tile picks it up,** outlined in a dashed line, and the second click of a double-click inserts instead. A click on the pages puts it down there; a right-click or Esc puts it down with nothing placed.
- **Scrolling** while a tile is dragged steps as the pointer moves near the pages' edge; the canvas's own drags scroll on a timer, as step 1 built them.
- **The content fills its space on the canvas** (owner, after a tile dragged onto a new document's page was refused: "Shouldn't we always start a new document with something like an invisible 'document' element?"). The content's column is that element already, but it was laid out only as tall as what it holds: none at all on a new document. So the canvas, and only the canvas, gives the content's box the whole space the content has on each page, from below the header, or the top margin, to the footer, or the bottom margin. A click or a drop on a page's blank space goes into the content, at the top of an empty one and after its last element otherwise. The pages print as laid out. The header's and footer's boxes stay as tall as they're laid out.

## Amendment, 2026-12-19: sizing elements on the canvas

Accepted (owner: "Accept and start"), as proposed the same day after the owner tried VD-7b: "We really need to be able to resize elements in the designer, such as scaling an image element's size, a row height etc. It's very clunky trying to move elements around because the sizes seem to change randomly and can't be corrected."

**What's wrong now:**
- **A drag leaves an element's size behind.** The toolbox makes an image, a box and an ellipse inside a size element. A click on the pages chooses what's innermost, the image itself, so a drag moves the image alone. The size element it leaves is empty, and is deleted, as a decoration with no content is. The image then fills its column's width. Any decoration around what's dragged, such as padding or a border, is lost the same way. This is a fault in VD-7b's step 1, and it applies to Move to… and to the outline's drag too.
- **A row's widths change as items come and go.** An item moved into a row gets an equal share of its width, and one moved out of a row loses the width it had there.
- **Sizes can't be corrected on the pages.** The size handles show only on a chosen size element, which a click never chooses, so images, boxes and ellipses never show them. A row's items and its height have no handles at all.

**The part:** VD-7d, sizing, built before VD-7c, the clipboard. It comes in four steps, each shown before the next, with the fix first, as it's what breaks documents now:

1. **An element moves with its decorations.** Dragging on the pages or in the outline, Move to… and the keyboard's placing move the element together with the unbroken run of decorations around it: padding, a border, a background, a size, alignment, kept together, shown once and a text style. What's chosen stays the element itself. Where that run reaches a part's top, nothing can move, as for the top element now. Unwrap stays the way to take an element out of a decoration. An item moved from one row to another keeps its width there. One moved out of a row into a column, if its width was fixed, takes that width with it in a size element, so it looks as it did.
2. **Size handles on any chosen element.** A chosen element that flows shows width and height handles, and a corner, on its own box. They change the size element around it, the nearest in its run of decorations, or wrap it in a new one if it has none. They snap to the millimetre grid and to the edges of what's beside it, as placed items do, and Alt places freely. A placed item keeps its own handles, which size the item.
   - **An image's corner keeps its proportions,** taken from its picture when it has one, so its box has no empty margins. Shift sizes it freely. A placeholder image has no picture, so it's sized freely.
   - **A double-click on a handle** takes that size away again: the size element's width or height goes back to none, and an empty size element is removed.
3. **A row's widths and height.**
   - **The edge between two of a row's items** can be dragged, as a table's column edges can. Each item keeps its kind of width: a fixed width changes in millimetres, a share changes against its neighbour's, and an automatic width becomes fixed.
   - **A row's bottom edge** sets its least height, as `MinHeight` on a size element around it, so what's in it is never cut off. The row is still as tall as its tallest item when that's taller.
4. **Sizes shown and typed.**
   - **While a handle is dragged,** its size shows beside the pointer and on the status line, such as "40 × 25 mm", and the status line says what it changes, such as "Width of the size around Image".
   - **The properties panel of the chosen element** shows the width and height of the size around it, and of its row item when it's in a row, so an exact size can be typed without choosing the size element in the outline. Clearing one takes it away, as the double-click does.
   - **From the keyboard:** Ctrl+Shift with the arrow keys sizes the chosen element by a millimetre, or a tenth with Alt as well; Right and Down make it larger. Each step is said on the status line. This is the keyboard's way to do what the handles do (D12).

**Accessible (D12):** the handles are at least 8 pixels across, and the size shown is in text, not only as the handle's place. The keyboard sizes everything the pointer does.

**Not now:** sizing a table's rows, as their heights come from their cells; percentages of the page; and locking an element's proportions as a property it keeps.

**Testing (D13):** moving with decorations, on the pages, in the outline and from the keyboard; widths kept across rows and out of them; the handles making, changing and taking away size elements; an image's proportions; a row's edges and height; the sizes typed in the panel; and, through `Avalonia.Headless`, a handle dragged, a double-click on one, and Ctrl+Shift with the arrow keys.

**Docs:** the "Designing documents" guide, the changelog and plan.md.

### What building found: step 1, 2026-12-19

- **One rule in the edit itself:** `EditCommands.Move` and `CopyTo` take the element with its decorations, `EditCommands.Wrapped`, so the pages, the outline and the keyboard all follow it with nothing of their own. What can be dragged, and the places offered, are worked out from the wrapped element too, so it's never offered a place inside its own decorations.
- **A row item's width** goes with it to another row, or to another place in its own, when moved or copied. Out of a row into a column or layers, a fixed width is kept in a size element: the size element already moved with the element when it has one, with its width set if it had none, or a new one around it. A share or an automatic width means nothing outside a row, so it isn't kept.
- **An element inside a placed item,** with decorations around it, can't be dragged on the pages, as moving out of placed items is still for later; the placed item itself moves and sizes as before.
- **The keyboard's Move to…** keeps the element chosen, inside its decorations, as a drag does.
- **The outline** moves the decorations with an element dragged there too. Unwrap is still how to take an element out of one.

### What building found: step 2, 2026-12-19

- **Every chosen element but a part's top and a page break** has width and height handles, a table as well as its column edges. They size the size element nearest it in its run of decorations, or wrap it in a new one, and the element stays chosen. Where decorations lie between, such as padding, the size changes by as much as the element's own box was dragged.
- **A handle reaches only a quarter of the way into a small box,** and its whole grip outside it. With handles on every element, the middle of a single line of text was within reach of its bottom handle, so a press there started sizing rather than dragging the text.
- **An image's corner** keeps the picture's proportions by whichever way the pointer went further, and Shift sizes it freely. Snapping rounds the width and the height each to the grid, so an image snapped may be off its proportions by up to a millimetre; Alt keeps them exact.
- **A double-click on a handle** takes its size away: the right edge the width, the bottom the height and the corner both. A size element with nothing left to size goes, and what was in it takes its place. A placed item's double-click does nothing, as its size is its item's, not a size element's.
- **The text's height can be made too small for it,** as a size element's height could already be set in the panel. The layout does what it does with any size element that's too small; step 4's sizes shown while dragging will make it easier to see.

### What building found: step 3, 2026-12-19

- **A row's items are found from where their elements start:** each reaches the next one's start, less the row's spacing, and the last reaches the row's right. A row draws no box of its own for an item, and an automatic width can't be worked out without laying the item out, so where the elements landed is what's known. An element narrower than its item, such as one in a size element, still starts where the item does.
- **Two shares side by side split what they had between them,** so the row's other shares keep their widths. A share beside a fixed or automatic width scales, as a table's columns do, and an automatic width becomes fixed. Neither item goes below a millimetre.
- **A row's bottom edge sets the size element's `MinHeight`,** and takes away a `Height` it had, as that would cut the row off. A double-click on a bottom handle now takes away a least height as well as a height, on any element.
- **Choosing a row on the pages** needs a click between its items, as a click chooses what's innermost, or the outline. Choosing the element around the chosen one from the keyboard or with the pointer would help here, and fits step 4.

### What building found: step 4, 2026-12-19

- **The size shown while a handle is dragged** says what's sized: the element itself when it's a size element or a placed item, "Size around" it, or "New size around" it when one will be made. It's to the millimetre while snapping and to a tenth with Alt. A placed item also snaps to the other items' edges, which the size shown doesn't foresee, so it may be off by that.
- **Sizes not snapped are kept to a tenth of a millimetre,** as a placed item's are, not to the half millimetre a size element's were, so Ctrl+Shift+Alt with the arrow keys, a tenth a step, does something.
- **Steps from the keyboard add up** before the pages are drawn again: the size last asked for is kept, under the element chosen after the edit, as making a size element moves the element one level down.
- **The panel's "Size around it" group** shows the width, height and least height of the size around the chosen element, and the "Placement" group its width in a row when decorations lie between. They show only when there's a size around it already: the handles or the keyboard make one. Clearing them in the panel leaves an empty size element, as the panel changes one element at a time; a double-click on the handle, or Unwrap, takes it away.
- **Esc chooses what holds the chosen element** (the menu's **Choose what holds it**, which shows Esc), so a row is chosen from what's in it. With nothing around the chosen element, Esc is left to the window. A drag, a tile held or placing under way still take Esc first, to stop.
- **Not checked by hand:** that the status line's sizes, a live region, are read out by Narrator, Orca and VoiceOver as the keyboard sizes.

### What trying it found, 2026-12-19

- **The owner's report:** "When I pulled the column border in the middle too far so that the image would have been off the edge, it threw an error and showed an error in the designer rather than just hard-limiting the extent I could drag the edge. This should just stop dragging when there's no more space to drag across." A row's edge stopped each item at a millimetre, not at what was in it, so an item holding a 40 mm image was made narrower than the image, and the pages couldn't be laid out. A table's column edges, the size handles and Ctrl+Shift with the arrow keys could do the same.
- **Least widths (`WidthLimits`)** are worked out from the document: a size's width or least width, padding and borders around it, a row's fixed items and spacing, the widest of a column's own cells with the table's cell padding. What flows, such as text, needs none. A row's and a table's edges stop where either side reaches its least, half a point short so a share or length rounded when it's kept can't come out too narrow; the line drawn while dragging stops there too.
- **A size handle stops at the space it's in:** its row item, or what holds it less its padding or border, and at what's in it needs. A table's cell and a placed item's space aren't known to the canvas, so there the next point decides. Ctrl+Shift with the arrow keys stops the same way, and the status line says there's no more room.
- **An edit made on the pages is refused if its pages would no longer lay out** (`DocumentDesignerViewModel.EditOnPages`, `CanvasLayout.WhyNot`), for whatever the limits miss: drags, keys, placing and moving. The status line says why; nothing changes and there's no step to undo. A document whose pages didn't lay out before can still be edited, so it can be put right. The panel and the outline are as they were: what's typed there is shown as the pages' error, as before.

## Amendment, 2026-12-20: handles on every edge, alignment and images

Accepted (owner: "Record and proceed"), after the owner tried VD-7d and found it still clunky: "Resizing an element: this currently only offers points on the right and bottom edges. This should offer points on every edge." Also: no way to place an element in a cell to the left, centre or right, or have it fill the cell; images leaving white space along the right edge when sized; and no way to choose an image to embed. On images the owner decided: "when it's set to 'fit inside', let's just hide the centre options and only allow the user to adjust from the corners, which will scale both aspects properly then."

**The part:** VD-7e, built in four steps on `feature/designer-toolbox-drag-drop`, each shown before the next, before VD-7c:

1. **Images keep their proportions.** An image set to fit inside (`ImageFit.Contain`) with a picture has handles only at its corners, which keep its proportions; Shift doesn't free them. Its size keeps only a width, its height following the picture, so its box is always the picture drawn, with no white space beside it. A placed item's image keeps only its width the same way. Ctrl+Shift with the arrow keys sizes it in proportion too: Left and Right by its width, Up and Down by its height. Covering and stretched images, and placeholders with no picture, size freely, as they fill their box by design or have no proportions to keep. An image with a width and a height already is put right the next time it's sized.
2. **Alignment.** The chosen element's properties, and the right-click menu, have an **Alignment** choice: **Left**, **Centre** and **Right** keep its width and place it in its cell, row item or column; **Fill** takes its width away, so it stretches with what holds it, and an image scales with it, in proportion. A vertical choice, **Top**, **Middle** or **Bottom**, places it in a row's item or a table's cell taller than it. The designer adds, changes and takes away the align and size elements around it, so they needn't be managed by hand.
3. **Handles on every edge.** Every chosen element that sizes has eight handles, its four corners and four edges; a fit-inside image its four corners. A placed item's left and top handles move it as well as size it. An element that flows has no place of its own, so its left and top handles size it as the right and bottom do, mirrored, and where it lands is its alignment's: its right edge moves when it's aligned left, both when centred, its left when aligned right. The outline drawn while dragging shows where it will be.
4. **Choosing an image to embed.** The image's properties have **Choose image…**, which opens a file picker for PNG and JPEG, and **Remove image**. The picture is embedded, kept in the template's file under `assets/` as images already are, so nothing depends on where it was. A new image from the toolbox puts focus on **Choose image…**. A PNG or JPEG dropped on the pages from the system's file manager adds an image element there, with the picture embedded. The picker is a service the host gives the designer, so it can be stood in for in tests and the control stays Native AOT safe.

**Accessible (D12):** the alignment is a choice in the panel, so it's reached from the keyboard; **Choose image…** is a button, with the picker the system's own.

**Testing (D13):** an image's corners keeping its proportions and its size keeping only a width; the keyboard sizing it in proportion; each alignment, Fill and the vertical choices, made and changed; each of the eight handles, for placed and flowing elements and each alignment; choosing, removing and dropping an image, with a stand-in picker; and, through `Avalonia.Headless`, a corner dragged, an edge handle on the left dragged, and a file dropped.

**Docs:** the "Designing documents" guide, the changelog and plan.md.

### What building found: step 1, 2026-12-20

- **Shift no longer frees an image's corner.** Only a fit-inside image with a picture keeps its proportions now, and the owner's decision is that it's sized only in proportion; a covering or stretched image, or a placeholder, has no proportions kept, so Shift had nothing left to do and is gone.
- **A placed item's image keeps only its width too:** its item's height is taken away, so the picture's own height decides, as in a size element.
- **The panel can still give an image a height,** under "Size around it" or a placed item's placement, as typing there is deliberate; the next drag or key on its corners takes it away again.
- **Ctrl+Shift with Up and Down** step the image's height by the millimetre and change its width by as much as its proportions ask, so a picture twice as wide as it's high grows 2 mm wider a step; the status line says the width and the height that follows.

### What building found: step 2, 2026-12-20

- **The choice is under "Placement",** as **Alignment** and **Vertical alignment**, beside the element's width in a row, since a text element's own **Alignment** already places its lines.
- **With no align element, an element with a width reads as Left, and one without as Fill,** as that's how it's laid out: a size's width at the left, or the whole space.
- **The align element goes around the element and all its decorations,** so padding or a border moves with it, and there's only ever one; it's taken away when it's left aligning neither way.
- **Fill takes away the size's width only,** keeping a height, and unwraps the size when that leaves it empty; an image set to fit inside then scales with its space, in proportion.
- **Changing the alignment changes what's around the element, so its path,** so the element is found again and chosen, the panel shown afresh, and focus put back on the choice, which a headless window test checks, as the combo box is replaced while it's being changed.
- **The right-click menu has an Alignment submenu** with the same choices, across then down, after Wrap and Unwrap.

### What building found: step 3, 2026-12-20

- **The right and bottom drags gained a side,** `FromLeft` and `FromTop`, and an anchor, what stays put: a placed item's opposite edge, or a flowing element's alignment, filling its space counting as the left. A centred element's handle changes its width by twice the pointer's way, so the handle stays under the pointer.
- **A placed item's left and top handles move it in the same edit,** its far edge staying put, and the near edge snapping instead of the far one.
- **A handle over something inside the chosen element reaches only outwards from its edge.** With handles on the top and left, clicking text at the top of a chosen row taller than it grabbed the row's top handle instead of choosing the text, which a window test caught. The grip is still drawn on the edge and taken on it or just outside it.
- **A flowing element aligned left, or filling its space, sized from its left edge** keeps its left edge, so its right edge moves, the other way from the pointer, as the outline drawn while dragging shows. Aligning it right first makes its left edge follow the pointer.
- **Corner cursors** follow the corner: top left and bottom right, or top right and bottom left.

### What building found: step 4, 2026-12-20

- **The host needn't give a picker after all.** The designer asks through Avalonia's own storage provider, from the window it's in, which is the system's file picker and stays Native AOT safe. The picker is an internal service (`IImagePicker`) the tests stand in for, so there's no new public API.
- **An image has a picture or a placeholder, never neither,** as saving a template needs one. **Choose image…** gives it its picture and takes the placeholder away; **Remove image**, offered only when it has a picture, puts back the "Image" placeholder a new image has, its fit kept.
- **The panel has a new kind of property, a button** (`ActionDesignProperty`), for **Choose image…** and **Remove image**. A picture that can't be used, such as a damaged file, says why under the panel and changes nothing.
- **A new element is now chosen inside the decorations it comes in,** as a click on the pages chooses it: a new image is its image, not the size around it, so the panel shows **Choose image…**, which gets focus; its size handles still size the size around it.
- **A file dropped on the pages** uses Avalonia's drag and drop, apart from the toolbox's pointer drag: the drop line shows where it goes while it's over the pages, and the first PNG or JPEG among the files dropped becomes a new image, sized as a new image is. Files are read up to 64 MB.
- **Avalonia doesn't let a test stand in for a file,** but its headless platform gives a real one from a path, so a window test drops a PNG written to disk.

## Amendment, 2026-12-20: decorations as properties of the elements they decorate

Accepted (owner: "Accept and start"), after the owner asked: "Why do we have selectable Alignment and Size entries in the Outline? These should be properties of the logical elements, which should be the only selectable entities in the designer."

**Why they're there:** the element tree ([ADR 0078](0078-documents-page-model-and-pdf.md), D1 and D15) builds layout from decorations, padding, border, background, size, align, keep together, show once and default text style, each an element of its own wrapped around what it decorates; an image 40 mm wide, centred, in a border is four: align, size, border, image. D7 had the outline show that tree as it is, with Wrap and Unwrap to add and take away decorations, so the designer edited exactly what's saved.

**Why that no longer fits:** since then the designer has hidden decorations a piece at a time. A click on the pages chooses what's innermost (amended 2026-12-18); an element moves with its decorations, its size handles make and change its size element, and the panel shows the size around it (2026-12-19); its alignment adds and takes away its align element, and a new element is chosen inside its decorations (2026-12-20). The pages treat an image as one thing; the outline, the Wrap and Unwrap commands, and choosing a decoration with Esc are what's left of treating it as four, and the two now disagree.

**The decision, VD-7f, before VD-7c:**

1. **Only elements are chosen:** content (text, image, barcode, line, box, ellipse, spacer, page break) and containers (column, row, layers, placed items, table). Decorations are never chosen: not in the outline, which shows an element in place of the run of decorations around it; not on the pages; not with Esc, **Choose the parent**, which goes to the element holding the run. What's chosen, moved, copied, deleted and duplicated is the element with its decorations, `EditCommands.Wrapped`, as moving already is.
2. **Decorations are properties of the element,** in its properties panel, under three headings:
   - **Layout:** width, height and least height (the size), alignment across and down (the align), margin and padding (padding outside and inside the border);
   - **Appearance:** border, its thickness and colour, background, and the text style for what's inside;
   - **Behaviour:** kept together, and shown once.

   Giving one a value adds its decoration in its place in the run; clearing it, or setting it back to none, takes the decoration away when it's left doing nothing, as alignment does now. "Size around it" and "Placement"'s alignment fold into Layout; an element's width in a row stays under Placement.
3. **One order,** outermost first: shown once, kept together, align, size, margin, border, background, padding, text style. The align is outside the size so the element is placed at its width; the size outside the margin so the size handles size what's drawn; the background inside the border so the border is drawn around it. A run the designer makes or changes is always in this order.
4. **Runs in another order are kept, not put in order.** A template made in code or by hand may have a run the order can't describe, such as two borders, or padding between two backgrounds. The designer doesn't reorder it on opening, which would change how it looks. The panel edits the nearest decoration of each kind and says, under the headings, that the element has decorations it can't show as properties; moving, copying and deleting take the whole run as now.
5. **Repeat, When and Unless go on the outermost decoration,** so a condition hides or repeats the element with everything drawn around it, its border too, and not the element alone. The panel shows them once, for the element; a condition already on an inner decoration, or on the element under decorations, is shown and edited where it is, and the panel says so if there's more than one.
6. **Wrap and Unwrap leave the menu and the toolbar.** Every decoration they made is a property now. The outline's drag and drop, and the keyboard's Move to…, offer places by element only, never inside a run.
7. **The tree, the template file and the library don't change.** The designer reads and writes decorations as before; only what it shows and lets be chosen does.

**The steps,** each shown to the owner before the next, on `feature/designer-toolbox-drag-drop` unless the owner makes a branch for it:

1. **Decorations read and written as properties,** with no UI: one place that reads an element's run into its properties, and writes a change back in the order above, adding and taking away decorations, and finds runs it can't describe; tested on runs of each kind, in order and not.
2. **Only elements chosen:** the outline's items, the pages' clicks, Esc and the selection after every edit go to elements; the outline's drag and drop and Move to… by element.
3. **The panel's headings,** Layout, Appearance and Behaviour, in place of the decorations' own properties and "Size around it", with the conditions on the outermost decoration; Wrap and Unwrap taken away.

**Accessible (D12):** the outline is shorter, with one item a screen reader reads for each element rather than one for each decoration; every decoration is a property, reached from the keyboard in the panel, as Wrap's menu was.

**Testing (D13):** reading and writing each decoration, in order and out of order, two of a kind, and a part's top that's a decoration; the outline's items for decorated elements, in the content, a header and a table's cell; clicks, Esc and every edit choosing elements; conditions on the outermost decoration; and, through `Avalonia.Headless`, the outline and the panel for an image in a size in a border.

**Docs:** the "Designing documents" guide, which loses Wrap and Unwrap and gains the three headings; the changelog; and plan.md.

### What building found: VD-7f step 1, 2026-12-20

- **One place, `Editing/Decorations`,** reads a run into its nine slots (`DecorationSlot`, `DecorationRun`) and writes a slot back: a decoration added in its place, changed in place keeping what's inside it, or taken away when the change gives none. What a new one goes around is the decoration in the slot before it nearest it, or the run's outermost.
- **Padding is a margin only with a border or a background inside it;** a padding on its own, or inside them, is the padding. Two paddings with nothing between them aren't in order: the inner is the padding and the outer the margin, each edited where it is.
- **A run out of order** has each slot's nearest decoration of its kind; a new decoration in one of the outer slots, to the size, goes round the whole run, and one of the inner slots directly round the element.
- **Conditions:** a new outermost takes Repeat, When and Unless from the old one; a decoration taken away gives its own to what it was around. When both have some, taking it away is refused with a reason, as joining two conditions into one isn't the designer's to do.
- **The size and alignment edits go through it,** so a size the handles, the keyboard or the panel make goes in its slot, outside a padding or border around the element rather than straight round it, and an align outside the size; what the handles measure for a new size is the box of what it will go around. One test that expected a size inside a barcode's padding now expects it outside.
- **Until step 2, a size chosen itself** still sizes itself, as decorations can still be chosen.

### What building found: VD-7f step 2, 2026-12-20

- **The outline's item for an element is made past its decorations,** at the element's own path, so the outline has no items for them. What a decoration is repeated over or shown when is said in the element's summary, after its own.
- **Whatever asks for a decoration to be chosen chooses the element in it:** a click on its padding or border on the pages, an edit whose result chose the decoration, as Wrap's does, and a problem the model panel points at. Esc and **Choose what holds it** go to what holds the run.
- **Delete, Duplicate, Move up and down, and inserting before or after** act on the run, as moving and copying already did (VD-7d, step 1); an outline drop before or after an element, or a new element there, goes beside the run, not into its innermost decoration. **Move to…** starts past the run's own place, and a place is named for the element beside it, not for the decoration around it.
- **The canvas's drop line needed no change:** it finds places in lists, and what a list holds is the run.
- **Until step 3 takes it away, Unwrap** takes away the decoration directly around the chosen element, as one can no longer be chosen. Two tests changed with this: Unwrap after a move, and Esc after sizing text, which now chooses the column holding it rather than the new size.

### What building found: VD-7f step 3, 2026-12-20

- **The three headings** are made from the run each time the panel is shown, every property written through `Decorations.Set` and shown afresh after, as alignment was; focus goes back to the property by its heading and name, since Layout's **Width** and a row's, under Placement, share a name.
- **Margin and the border's colour are shown only once there's a border or a background,** and for the colour, a border. Without one, a margin and a padding are the same space, and a margin typed then would read back as padding; with one, each has its own place. A border's thickness is typed in millimetres, as padding is.
- **Text style:** text has its runs' style of its own, so **Text style for what's inside** is offered for any other element, and for text only when one is already around it, to take away; the style's properties are shown under **Text style** while there's one.
- **Repeat, When and Unless** are shown for the outermost of the run and the element with any of them, or the outermost when none has; a note says when more than one has. A run out of order has a note under Behaviour.
- **Wrap and Unwrap are gone** with their edits and strings; `WrapKind` went with them, deleted with the owner's agreement. Templates in tests are decorated by hand, as one made in code is (`Builders/Decorate`).
- **When a decoration taken away gives its conditions to the element,** the element is a new object, so the panel finds it again at the run's outermost place, which doesn't move.

### What building found: VD-7c, the clipboard, 2026-12-20

- **Cut, Copy and Paste,** Ctrl+X, Ctrl+C and Ctrl+V and on the element's menu, keep the chosen element with its decorations in the designer's view model, never on the system clipboard, as decided above. Copy and Cut say on the status line what was kept. A text box or a combo box keeps the keys for its own text, as it already kept Delete and Ctrl+Z.
- **Paste goes where Insert puts a new element:** into the chosen column, row, layers or placed items, last; after any other chosen element, beside its decorations; into the content with the document chosen; after a table with one of its rows chosen. So with a row chosen, a paste goes into it, as an insert would.
- **Each paste is a copy all through** (`ElementTree.Copy`): the designer finds an element again by its object, as a property that changes what's around it does, so a copy sharing elements with what it came from could have been taken for it. Duplicate and copying by dragging with Ctrl had that flaw too, and use it now; moving keeps the element itself.
- **What's kept is the element as it was** when cut or copied, so a paste is that, whatever has changed since; it's kept for the designer's life, and isn't shared between two designers open at once.
- **Table rows** aren't cut or copied: the decision was for elements, and Cut, Copy and Paste can't run with a row chosen, other than pasting after its table.

## Amendment, 2026-12-20: the Panel, and tables that hold columns and rows

Accepted (owner: "Accept and start"), with [ADR 0078](0078-documents-page-model-and-pdf.md)'s amendment of 2026-12-20, one Panel, with modes, after the owner found the column and row elements "confusing with the table, which should be a holder of columns and rows", and that "Attempting to add a new column doesn't add one as I'd expect. Adding a table includes two columns by default, but in the outline, one is identified as a column while the other seems to be a 'Text' element."

**What happened at the table:** the new table was right, two columns with text in each cell. A click in a cell chooses its text, and **Add a column** only runs with the table or a row chosen, so it was unavailable; the toolbox's **Column**, the elements-one-under-another container, dropped on a cell's text, put the two in a column, which the outline showed as the first cell's element, the second cell's still being its text. The outline names a cell only by what's in it, and shows no columns.

**VD-7g, the Panel:**

1. **One Panel tile** in the toolbox's Layout group, in place of Column, Row, Layers and Placed items, making a panel stacked vertically. The outline names one by its mode, such as "Panel, stacked horizontally", and a part's top as its part, such as "Content".
2. **Mode,** the panel's first property: Stack vertically, Stack horizontally, Absolute positioning, Flow horizontally, Flow vertically, the last two once ADR 0078's P2 is built. Changing it is one step to undo, and converts the items' placements:
   - **to Absolute positioning,** each item at the place and size it has on the page now, so nothing moves;
   - **from Absolute positioning,** the items in reading order, top to bottom, then left to right, their sizes kept as their widths and, for heights, size decorations;
   - **to Stack horizontally,** an item with a width keeps it, and the others share what's left;
   - **between the others,** fixed widths kept and shares made automatic where the mode has none.
3. **An item's placement,** under Placement, only what the mode uses: its width, called the item's **Slot width** when stacking horizontally; X, Y, Width and Height, and **Fill the panel**, for Absolute positioning. Spacing, and for a flow Line spacing, are the panel's own.
4. **Drawing order,** in Absolute positioning: **Bring to front**, **Bring forward**, **Send backward** and **Send to back**, on the element's menu and with Ctrl+Shift+], Ctrl+], Ctrl+[ and Ctrl+Shift+[; the outline lists the items in drawing order, the last on top.
5. **On the pages,** a stacked panel takes drags and drops as columns and rows do now, and Absolute positioning as placed items do; a flow takes a drop between two of its items, a line showing where across or down the line, and a share's edge exists only when stacking horizontally.
6. **Words:** "column" and "row" are said only of tables, in the designer's strings, the guide and the toolbox.

**VD-7h, tables:**

1. **Columns and cells in the outline:** a table shows its **Columns**, Column 1, Column 2 and so on, each with its width, and its rows' **cells**, as "Cell 1: Text"; a column and a cell can each be chosen, on the pages too, a cell by a click in its padding.
2. **A column's properties:** its width, a share or millimetres, typed, as well as dragged by its edge on the pages; a cell's: its column span and row span, which the library has and the designer doesn't show.
3. **Table commands from anywhere inside the table:** with a cell, what's in it, a column or a row chosen, **Insert column left** and **right**, **Insert row above** and **below**, **Delete column** and **Delete row**, against that place, on the menu and the toolbar, in place of adding and taking away the last column.
4. **A drop on a cell with empty text replaces the text;** on a cell with text, the two are stacked, as now, the status line saying so.
5. **A table's column count and body row count** in its properties, to type.

**Accessible (D12):** a panel is one kind of element with one name, its mode read with it; columns and cells are items a screen reader reads; every new command has a key and a menu item.

**Testing (D13):** each mode change converting and undone, with positions kept to Absolute positioning; placement shown by mode; drawing order; the outline's names; a table's columns and cells chosen and their properties; each table command against a cell, a column and a row; the drop on an empty cell; and, through `Avalonia.Headless`, a panel's mode changed in the panel and a column inserted from a cell's menu.

**The order:** ADR 0078's P1, then VD-7g with the three modes from today, ADR 0078's P2 with the flows added to VD-7g, then VD-7h, each shown to the owner before the next.

## Amendment, 2026-12-21: a designer an invoice can be made in

Accepted (owner: "Accept and start"), after the owner, trying to make an invoice template, found it "was not straightforward to use", and listed: "Table -> header text fields should be bold by default, but customisable by the user once added"; "Row element -> Moving an element around keeps changing column sizes randomly"; "Menu -> This should have the standard buttons as graphical options, such as New, Open, Save etc - as well as the text menu"; "Text Element -> property Font: can we load in available fonts from the system?"; and "Numeric fields should be numeric controls, with up/down and validatable limitations applied. The colour picker should offer a colour picker etc." The goal, in the owner's words: "for the end user to be able to print a class instance/object to the printer and be able to get a formatted printout from the template."

**What a review of the designer found:**

- **Widths in a row move as elements do.** A row item's width is a share of what's left, and dragged edges leave shares such as 0.8 and 1.1. An element moved into a row arrives with a share of 1, or with the share it had in another row, where it means something else; the row it left spreads its room over the rest. So each move resizes its neighbours: not at random, but it looks so.
- **Every value but yes or no and a choice is typed as text,** with a hint such as "mm, or with cm, in or pt" or "such as #1F4E79"; a value that won't parse shows only in the bar above the pages. Conditions, repetitions and an image's or a barcode's data are typed as model paths, and a placeholder's format as a .NET format string.
- **Fonts are the five standard PDF families,** which the library writes without embedding (ADR 0078, D3). The system's fonts need stage 2b, embedded TrueType and OpenType fonts, which isn't built.
- **A table's header style exists in the library,** `TableElement.HeaderStyle`, but a new table doesn't set it and the panel doesn't show it.
- **The app's commands are in a text menu only,** and the designer's toolbar shows Unicode signs (↶ ↑ ✕), not icons.
- **An invoice's table needs what tables don't have:** lines between rows and columns, and a column's alignment, so money is right-aligned. Both are done today cell by cell, with a border and an alignment around each cell's text. That's ADR 0078's amendment of 2026-12-21.
- **Everything starts from an empty page,** and nothing shows what a finished template is like.
- **Printing a filled template takes three calls,** `Build`, `ToPrintContent` and `SubmitAsync`, with the paper size repeated in the options.

**VD-8, in six steps, each shown to the owner before the next:**

1. **Widths in a row stay as they're seen.** A test reproduces the owner's report first. Then:
   - **moving within a row** keeps every item's width;
   - **an element arriving in a row** takes a fixed width if it had one, as an item's fixed width or its size's width; otherwise it takes half the share of the shared item it's dropped beside, so no other item changes; with no shared item there, it fits its content;
   - **an element leaving a row** gives its share to the shared item before it, or after it when it was first, so no other item changes;
   - **an edge dragged between two shared items** changes only those two, their shares rounded to hundredths;
   - **the panel shows an item's Slot width** as a choice, Share, Fit content or Fixed, with its value, and the width it makes on the page, in millimetres, beside it.
2. **An editor for each kind of value,** in place of text:
   - **whole numbers,** such as Max lines and a cell's spans, and **lengths,** such as spacing and thickness: a number box with up and down, the unit shown, the property's least and most enforced, and steps of 1 (lengths in 0.5 mm, with Shift for 0.1 mm);
   - **edges,** margins, padding and borders: four number boxes, Left, Top, Right and Bottom, with **Same on all sides**;
   - **colours:** a swatch that opens a picker with the recent colours, the hexadecimal value to type, and **None** where a colour is optional. The picker is Avalonia's `ColorPicker`, from `Avalonia.Controls.ColorPicker`, MIT-licensed as Avalonia is, a new dependency of the designer;
   - **model paths,** for Repeat, When, Unless, an image and a barcode's data: a list of the model's properties that fit, collections for Repeat, values for When and Unless, images for an image, with what's been typed kept if it isn't in the model, marked as such;
   - **a placeholder's format,** in the text's properties: the formats that suit its value's sort, each with an example from the sample data or a made-up value, such as "€ 1.234,50" or "21 December 2026", and **Your own** to type one;
   - **the font:** the five families, each named in the face the pages draw it in.

   A value is checked as it's typed. One that isn't allowed is outlined, with why under the field, read by a screen reader, and isn't applied; Esc puts back what was there. Up and down apply at once, as one step to undo while the key's held.
3. **Toolbars with icons, as well as the menus,** from the toolbox's own vector icons:
   - **the app:** New, Open, Save, Save as; Export PDF and Print, each with its shortcut in its tooltip;
   - **the designer:** Undo, Redo; Cut, Copy, Paste, Duplicate, Delete; Move up, Move down; Design and Filled; and, when something in a table is chosen, the table's commands (step 4).

   Each button has an accessible name and a tooltip naming its key; the toolbars are reached with F6 and crossed with the arrow keys. The menus keep every command, for those who'd rather read than recognise.
4. **Tables an invoice is made of,** with VD-7h folded in, on ADR 0078's amendment of 2026-12-21:
   - **a new table's header is bold,** through the table's header style, shown in the panel as **Header text**, its bold, italic, size and colour, which a cell's own style still overrides; with **Header background**;
   - **lines,** under **Lines** in the table's properties: around the table, between rows, between columns, under the header, with a thickness, a colour and a style; a new table has them around it and under the header;
   - **a column's properties:** its width and its alignment, Left, Centre or Right;
   - **VD-7h as accepted:** columns and cells in the outline and chosen; insert a column left or right and a row above or below, and delete them, from anywhere in the table; a drop on an empty cell replacing its text; and the column and row counts to type;
   - **a table from a list:** a collection from the model dropped on the pages, not on a table, offers **Make a table of Lines**: its values, ticked, in the model's order, each a column with its name as the heading, such as "Unit price" for `UnitPrice`, numbers right-aligned and dates and numbers given a format by step 2's list; the body row repeats for each item. Dropped on a container, it repeats it, as now.
5. **Examples to start from.** **New** in the app offers **Blank**, **Invoice**, **Packing slip** and **Label**, each a template with a model description and sample data, filled at once:
   - **the invoice:** a logo, the seller and the customer side by side, the invoice's number and dates, its lines as a table, the subtotal, tax and total right-aligned, payment terms, and the page number in the footer;
   - **their models** are classes in `samples/Latiprimere.Examples`, with their `DocumentModelContext`, so the guide in step 6 runs against the same files.
6. **Printing an object,** with ADR 0078's amendment's `PrintAsync`:
   - **a guide, "Print an invoice from your own class":** the class, with its totals worked out in code; its `DocumentModelContext` and model description; the invoice designed from step 5's example; and one call that prints it;
   - **tried by hand:** before the release, the invoice is made in the app from a blank page, following the guide, and what gets in the way is fixed or recorded here.

**Totals stay in the model.** Sums, tax and a line's amount are the class's properties, worked out in code, rather than formulas in the template: the application stays the one place that calculates, where it's tested, and a template can't print a total its code wouldn't. The guide says so.

**Later, not in this amendment:**

- **Typing text on the pages,** with `{{` offering the model's properties: the largest gain left, and a text editor of its own.
- **The system's fonts,** with ADR 0078's stage 2b, embedded in the template as images are, so it prints the same elsewhere. A font whose licence forbids embedding is refused; whether a template carrying a font may be passed on is a question for the lawyer, logged when that work starts.
- **Choosing several elements,** and aligning and spacing them.

**Accessible (D12):** every editor is a standard control with the property's name, its unit and its limits read; a refused value is announced; the toolbars are reached and crossed from the keyboard; the table's lines and columns are properties a screen reader reads, and **Make a table** is a dialog of check boxes.

**Testing (D13):** step 1's rules, each with a test, starting from the owner's report; each editor's parsing, limits and refused values; the toolbar's commands; a new table's header style and lines; each table command; **Make a table** from a model's collection; each example loading, filling and checking against its model; and, through `Avalonia.Headless`, a length stepped with the arrow keys, a colour chosen, and a table made from a list.

**The order:** VD-8's six steps, with ADR 0078's amendment of 2026-12-21 built before step 4, as the content of the next update; then VD-7g and ADR 0078's P2.

### What building found: VD-8 step 1, 2026-12-21

- **The cause of the owner's report was two rules, not one.** An element arriving in a row got a share of 1, or the share it had in the row it came from, which means something else among other shares; and an element leaving took its share with it. Either way every shared item's width changed. A test reproduces it first: a row of three equal shares, an element moved in beside the first, one moved out, and one moved across.
- **The rules live in two places,** `Panels.Arrive` and `Panels.Leave`, which every way of putting an element in a row or taking it out goes through: inserting, the toolbox, dropping, pasting, duplicating, copying by dragging, moving and deleting. A move across its own row reorders the items, each keeping its width.
- **One difference from the amendment:** an element with a size of its own, such as an image from the toolbox, arrives **fitting its content** rather than with that width fixed on its item. The item is then as wide as the size, and the width stays in one place, the size, so sizing the element from its handles still widens its item.
- **The split share is rounded to hundredths,** and the item beside it keeps the rest unrounded, so the two sum to what that item had. **A dragged edge's shares stay at thousandths,** as before, not hundredths: at hundredths, a row's small item could not be dragged to the width an existing test asks for, and shares to a thousandth still show as two places once typed.
- **The width on the page** comes from the canvas, which the properties panel is given when it's built, so it reads **not laid out yet** where there's no canvas, as in a test. Choosing **Fixed** for a shared item fixes it at the width it has on the page, to a tenth of a millimetre, so nothing moves; with no canvas it starts at the placed width, 40 mm.

### What building found: VD-8 step 2, 2026-12-22

- **A property still reads and writes text;** its `PropertyInput` says what text is allowed, and picks its editor. So a length typed as `1 cm` works as before, and the check as it's typed is the one the change is made by.
- **The panel keeps its editors.** It was made afresh after a change to what's around an element, such as a first padding, which took the focus away and stopped a held key at its first step. It now goes on with the editors that still apply, after undo and redo too, so nothing has to put the focus back.
- **Ctrl+Z in a number box undoes in the document,** unless something typed there isn't used yet, as the box itself knows nothing of its steps.
- **A size with no room is refused in the panel** as it is on the pages: before, a typed margin or width too large left the pages showing an error.
- **A colour is used when the picker closes,** not at each movement in it, so trying some out is one step to undo. Esc puts back the one before; **Use this colour** takes the one shown when the picker opened.
- **Up and down on a size an element doesn't have** start from the size it has on the page.
- **Steps that differ from the amendment:** a share goes by 0.1, or 0.01 with Shift, and a barcode's module width, a third of a millimetre or so, by 0.05, or 0.01.
- **When and Unless list values only,** but a list or a picture typed there isn't marked, as a condition can use one. Where a repeat around the element isn't in the model, nothing is listed or marked, as what's in scope isn't known.
- **A text's or a yes-or-no value's placeholder shows no format,** unless it has one, as a format does nothing for it. Where the model is only guessed from the template's own placeholders, the formats for numbers and dates are both offered.
- **Sample dates were text when the pages were filled,** so their formats didn't show, though the application's own dates would be formatted. They're now read as dates and times by the model's sorts, with the date and time as written, whatever offset follows.
- **A family is named in the nearest face the computer has,** as the pages' own faces are the PDF standard's. Symbol and ZapfDingbats have no letters to be named in, so they're named in the panel's face with some of their signs after.
- **The picker's look is included by the designer,** so an application showing it adds nothing.

### What building found: VD-8 step 3, 2026-12-22

- **F6 needs no agreement between the designer and its application.** From anywhere in the designer it goes to the designer's toolbar. Pressed there, the designer leaves the key unused, so an application with a toolbar of its own can take the focus on to that, as Latiprimere Designer does; if nothing has taken it, the designer goes back to where the focus was. Esc in either toolbar goes back at once.
- **A button that can't be used any more loses the focus,** as Undo does after the last edit is undone, which would leave the keyboard nowhere. The toolbar gives it to the next button that can be used.
- **The toolbar's keyboard is one file, `ToolbarNavigation`,** which the app compiles too, rather than a public type of the designer's.
- **Design and Filled are a pair of buttons with words,** as no icon says either, and one is always pressed. They moved from above the pages, which now has only the zoom.
- **The table's commands are last,** so nothing moves as they come and go. They show for a table or one of its rows, as the commands work there today; step 4 makes them work from anywhere in the table.
- **Export as PDF had no key;** it's Ctrl+E now, so every button's tooltip has one.
- **The icons are drawn for this,** as the toolbox's are, on 24 by 24, so there's no icon set's licence to carry.
- **The designer's commands are on the right-click menu, not on the app's menu bar,** as before: undo and redo have their keys and buttons only.

### What building found: VD-8 step 4, 2026-12-22

- **Header text has every property of a text style,** not only bold, italic, size and colour, as the panel makes them all from one list.
- **A header style is a whole style,** so a new table's is the document's default text style in bold. Changing the document's default afterwards doesn't change it.
- **A table's own area on the pages is its cells',** so a click in it chooses a cell or what's in one. The table is chosen with Esc, in the outline, or with **Choose table**; **Choose column** and **Choose row** are there for the same reason.
- **The layout now records each cell's rectangle** when it marks elements. The designer had worked out a table's columns from what was in its cells, which a right-aligned column would have put wrong.
- **A new column takes half its neighbour's width,** and a deleted one gives its width to its neighbour, so the others stay as they're seen, as in a row (step 1). Columns that all have the same share stay equal.
- **A cell that spans** grows when a row or column is inserted inside it and shrinks when one is deleted; one whose first row is deleted goes on in the next.
- **A list dropped on the pages offers both,** the table, and **Repeat the column … instead** where there's a column to repeat, rather than choosing between them by what it's dropped on: a page's blank space is the content's column, so a drop there would never have offered a table.
- **Values of an item's own objects,** such as "Product code", are offered unticked, after the item's own. Text columns are twice as wide as the others.
- **A number is given two decimals,** or none when its type or the sample data says it's whole.
- **A drop near a table's top or bottom edge goes beside the table;** elsewhere in it, into the cell.

### What building found: VD-8 step 5, 2026-12-22

- **New asks in a window,** rather than a submenu, so the menu, the toolbar and Ctrl+N all lead to the same place, and each example has a picture. What to start from is asked before changes not saved are, so cancelling it asks nothing.
- **The examples are made in code and kept as files.** `StarterTemplates` in the samples writes them; the app embeds them, and a test fails when they aren't what the code makes. The source generator checks each one's placeholders against its model as the samples build.
- **A shipping label needed a model of its own,** `Shipment`, as an `Order` has no tracking number or sender.
- **The model stays when another template is opened,** which suits a user's own model but not an example's, whose paths would all be missing from the next document. The control has `ClearModel()` for this, and the app uses it only for an example's model.
- **A template doesn't carry its model or sample data,** so one saved from an example opens again without them. The guide says where the files are. The app could remember which description and data a template was last designed with; that's left for later.
- **Enter in a list of Avalonia's chooses the item it's on,** so it never reached the window's default button; the window takes it first.
- **The money is written with the format `C`,** in the document's culture, `en-GB`, so changing the culture changes the currency's sign too. It doesn't convert the amounts.

### What building found: VD-8 step 6, 2026-12-22

The guide is [Print an invoice from your own class](../site/guides/print-an-invoice-from-your-own-class.md), its code in the samples' `PrintingInvoices`. The invoice was made in the app from a blank page twice, by Claude with the mouse and keyboard: once before the guide was written, which found what's below, and once following it with the fixes in, to a finished page. The PDF was then made from the saved template by the guide's own code. It wasn't sent to a printer.

**Fixed, each in the way of the first try:**
- **The arrows in the outline and the model panel didn't open anything when clicked,** as the drag code took the pointer from them.
- **A value could go only into a text or a barcode that was there.** Dropped anywhere else it's now a text of its own, and an image an image, with the line showing where.
- **A value dropped on a new text gave `Text{{Seller.Name}}`.** The stock text is now replaced. A number or a date is given a format, as in a table made from a list.
- **There was no way to add a page number,** though the document model has them. They're `{{$page}}` and `{{$pages}}` in a text, there's a **Page number** tile, and a new footer starts with one.
- **The model panel said to open a model, but not how.** It has **Open model…** and **Open sample data…**, each until one is open.
- **A text of several lines took several lines of the outline.**

**Left, for later:**
- A new image is at once listed as not in the model, until its picture is chosen.
- Opening sample data switches to **Filled**, so designing on takes a click on **Design**.
- A new document's content has no spacing, so its parts touch; the guide says to set it.
- The banner that says why something was refused moves the panels down.
- An object, such as `Seller`, can't be dropped as a text of all its values.

### What building found: VD-7g, 2026-12-22

- **A mode change measures the page as it was last drawn,** so to absolute positioning each item gets the place and width it has there, to a tenth of a millimetre. A height is kept only for what stretches to its row, such as a border or an item aligned to the middle or the bottom, so that text can still grow. An item that isn't drawn goes under the one before it.
- **A change that can't keep its promise is refused,** with the reason under the property: items on more than one page can't be placed absolutely, and items with no room side by side can't be stacked horizontally.
- **Reading order** takes two items as being on one line when their tops are within half the height of the shorter. Items that fill the panel come first. An item as wide as the panel gets no width when it's stacked, so going to absolute positioning and back leaves text as it was.
- **Layers are gone as a behaviour, not only as a name.** A drop on a panel with absolute positioning always goes where it's dropped; **Fill the panel** is a property, and keeps the place it hides, so taking it away puts the item back.
- **A placed item has one size.** An image or a shape comes in a size of its own, which gave a placed one two widths to set, one doing nothing. The item now takes the size over, when it's put there, moved there or the mode is changed. A size with a least or a most, or one that's aligned in its item, stays.
- **A placed item with something around it couldn't be dragged or sized,** as only an undecorated one was taken for a placed item. An item is now found through its element's decorations.
- **Moving a placed item up or down lost its place,** as it was taken out and put in again. An item moved within its panel is now moved whole, in every mode.
- **A new panel is stacked vertically, with one text and 2 mm between its items,** the spacing a new row had.
- **A part's top panel is named by its part alone,** "Content", with its mode beside it. A part that isn't a panel is still "Header: Text".

### What building found: VD-7g's flows, 2026-12-22

Flow horizontally and Flow vertically added to the Panel's Mode, once ADR 0078's P2 was built, for the owner to review:

- **One width for an item in a flow:** the element's own, under Layout. A fixed slot width becomes it when a panel starts to flow, and an element moved into a flow keeps a fixed width it had the same way. **Slot width** shows in a flow only for an item that already has one, as from a template made in code.
- **Line spacing starts as the items' spacing** when a panel starts to flow, so a flow looks even until it's changed.
- **A drop finds its line first,** then its place along it, and the line drawn is as long as that line of the flow. The place between two lines is drawn at the end of the first when the pointer is on it, and otherwise at the start of the second.
- **A panel's box covers the space it's stretched to,** such as by a minimum height, its row or its line. It stopped at its last element, so a drop on a card's blank space went beside the card. Only the designer uses the box; pages print the same.
- **A decimal point and a decimal comma are both read** in every number box, whichever the computer uses, which is the one shown afterwards (owner: "Accept both"). Where it uses a comma, a length typed with a point, such as `0.5`, was refused, though the message gives `12.5` as its example. Thousands aren't grouped, so `1,000` is 1, and a number with two separators is refused.

## Amendment, 2026-12-26: typing on the pages, choosing several, aligning and blocks

Accepted (owner: "Go ahead"), as proposed the same day, with the owner's answers to four questions: parts of a text can be formatted, several elements show the properties they share, dragging into and out of absolute positioning is included, and the blocks are seven built in, "plus save your own". The aim, in the owner's words: "I'd like the designer to be as easy and intuitive to use as possible". It's the list plan.md kept for later since 2026-12-16 and 2026-12-18, as work package VD-9.

The `.lpdt` format doesn't change, as it already holds a style for each run of a text. The only new public API is for saved blocks.

0. **A trial first: several styles in one text box.** Avalonia's `TextBox` shows one style. Throwaway code finds out whether it can be made to show several, and a document's embedded fonts. If it can't, the options go back to the owner before step 5.
1. **Choosing several elements:**
   - **Adding to what's chosen:** Ctrl or Shift and a click, on the pages or in the outline, which takes out one that's chosen already. Ctrl+A chooses everything in the same panel. Ctrl and a drag still copies.
   - **A rectangle** dragged from the page's blank space, or from anywhere with Shift, chooses the elements wholly inside it.
   - **What works on all of them:** dragging, the arrow keys, cut, copy, paste, duplicate, delete, and move up and down, each one step to undo.
   - **Never an element and something inside it:** choosing a panel takes out what's chosen inside it, so nothing is moved or deleted twice.
   - A table's rows, columns and cells are still chosen one at a time.
2. **The properties they share:** the panel lists what all of them have, and says **Several values** where they differ. A new value goes to all of them, or, if one can't take it, to none, with why.
3. **Aligning,** with buttons on the toolbar that show when they apply, as the table's do, and on the right-click menu:
   - **placed items** to each other: left, centre, right, top, middle and bottom, evenly spaced, and the same width or height. One on its own aligns to its panel;
   - **elements in a stack** have no place of their own, so the same buttons set each one's alignment in its space;
   - **guide lines** show what a dragged item lines up with, which snapping has done without showing. It now snaps to centres too.
4. **Into and out of absolute positioning by drag:** in, an element lands where it's let go, at the size it had; out, once the pointer has left the panel, it goes where the drop line shows. Inside its own panel an item always moves freely, so putting one into a stack in that same panel is done with **Move to…**.
5. **Typing on the pages:**
   - **opened** by a double-click on a text, Enter or F2, and by placing a new text, with its words selected. It works in **Filled** too, showing the placeholders of the text being edited;
   - **as it's typed,** the pages follow; `{{` lists the model's properties; Tab goes to the next text, or a table's next cell;
   - **finished** by a click elsewhere or Esc, as one step to undo. **Esc keeps what was typed,** as word processors do, so a long edit isn't lost by accident; in the properties panel it still puts the old value back;
   - **parts of a text** take a style, with Ctrl+B, Ctrl+I, Ctrl+U or a small bar with the font, size and colour. A placeholder takes one style whole;
   - **other double-clicks:** an image opens **Choose image…**, and a barcode goes to its data;
   - **a limit:** the standard fonts are shown with the computer's nearest, so a line may break slightly differently until the text is finished.
6. **Ready-made blocks,** a group in the toolbox placed as any tile is: a heading, a "Label: value" row, an address, a totals row, a letterhead, two columns and a signature line. Once placed they're ordinary elements. A value from the model dropped on sample text replaces it.
7. **Your own blocks:** **Save as block…** on the right-click menu, for whatever's chosen, listed under **Your blocks**, where they can be renamed and deleted. Each is kept as a template, with its pictures and fonts. An application that hosts the designer keeps them, through a list and a changed event on `DocumentDesigner`, reviewed before it's built; it isn't offered until the application sets the list. Latiprimere Designer keeps them beside its settings.

**Accessible (D12):** each step works from the keyboard, and the status line says what's chosen and what was done.

**Testing (D13):** each step's edits, with a test for each rule above, and the clicks, drags and typing through `Avalonia.Headless`.

**The order:** as numbered, each shown before the next. Typing comes after choosing and aligning, as both it and the shared properties need the panel to show several values.

### What building found: the trial (step 0, 2026-12-26)

**It passed,** so step 5 goes ahead as planned:
- **`TextPresenter.CreateTextLayout()` can be overridden,** and is public API. A layout made there with a style for each part of the text shows bold, italic, underline, size, colour and several fonts in one `TextBox`.
- **The caret, the mouse and the keys follow it.** Clicking, typing, Shift+End, Up and Down, and Ctrl+Shift+Right did the same as in Avalonia's own box beside it.
- **An embedded font loads from its bytes,** through a font collection of its own.
- **Styles don't move with the text** as it's edited, so step 5 moves them.
- **Not tried:** input methods, as for Chinese, and Native AOT. Step 5 checks both.

### What building found: choosing several (step 1, 2026-12-26)

- **A rectangle chooses what it touches,** not only what's wholly inside it, which this amendment said. A text is as wide as its panel however short its words are, so a rectangle drawn round the words chose nothing. A panel or a table must still be wholly inside, or drawing in one would choose it. What would be chosen is outlined as it's drawn.
- **Shift and a click in the outline chooses the range,** as lists do, where this amendment said it adds one. Ctrl adds one there, and on the pages both do. An element in another panel is added, as there's no range to it.
- **A press with Ctrl or Shift waits until it's let go,** as it may be the start of a drag. Ctrl and a drag copies all that's chosen when it starts on one of them, and otherwise only the element under it.
- **With a panel or a table chosen, Ctrl and a click adds the one beside it,** not what's innermost there, so panels can be chosen together on the pages.
- **Copies of placed items keep their size and place,** 5 mm right and down, or exactly there where that doesn't fit. A copy went to its panel's corner at 30 mm wide, which would have put several on top of each other.
- **Placed items and flowing elements chosen together can't be dragged** until step 4, as one kind has a place and the other an order. Copying and deleting them works.
- **The outline isn't bound to what's chosen.** Its own steps on the way from several to one were taken for the user's choice, which chose nothing.
- **Undo chooses again what was chosen,** all of it.

### What building found: the properties they share (step 2, 2026-12-26)

- **What each element says isn't shared:** a text's words, a barcode's data and an image's picture and placeholder. This amendment said the panel lists what all of them have, but a box that puts the same words in every text chosen is easier to use by accident than on purpose.
- **Each element's own property does the reading and the writing,** so every rule it has still applies, such as where a decoration goes. The document with all of them changed is checked once, for room and for printing, so a refusal leaves none changed.
- **Up and down step each from its own number,** which keeps their differences. One with no size of its own starts from the one it has on the page, as it does alone.
- **A box showing several values is empty,** so leaving it changes nothing, and clearing it couldn't be told from that. Delete or Backspace in it takes the values away, shown by **Several values** going, and Enter commits it.
- **A tick box with different values turns them all on first.** Avalonia's goes from neither to off, the opposite of what other programs do.
- **A fallback font is shared only by texts of one family,** as it belongs to the family, wherever it's used.
- **Paths offered from the model are those that fit every element chosen,** as one in a repeated row can use paths another can't.

### What building found: aligning and spacing (step 3, 2026-12-26)

- **The same size is the widest's or the tallest's,** not that of the one chosen last. It's the same however they were chosen, as with a rectangle, and what's in the others always fits.
- **A panel only as tall as what's in it has no middle or bottom** for one item alone to go to, as moving the item changes the panel. The status line says to give it a height.
- **Items in different panels align among those in their own panel,** and one alone there to the panel. Placed items and flowing elements chosen together have no buttons, as the same one would do two different things.
- **The right-click menu's Alignment does what the toolbar's buttons do.** For a placed item it set the alignment inside the item, which is still under **Layout** in its properties.
- **The outline of a dragged item snaps too,** and not only the item once it's let go. A guide line beside an outline that wasn't on it would have been wrong.
- **Sizes come from laying the document out,** as a text usually has no height of its own. It's done once for each change to the document, so a drag doesn't repeat it.
- **Edges snap to edges and centres to centres.** An edge snapping to a centre too would leave few places between them. A centre's line is left out where an edge lines up with the same item.
- **Found on the way and fixed:** dragging the side of a placed item with no height gave it one of a millimetre.
- **A new element placed from the toolbox** snaps as before, with no guide lines, and to centres across only, as its height isn't known yet.

### What building found: into and out of absolute positioning (step 4, 2026-12-26)

- **Text with no width of its own becomes as wide as its words,** and isn't kept at the size it had. A line of text is as wide as the page, so at that size it could only go at the panel's left. With a border or a background, which show how wide it is, it keeps its width. It fits its content, so longer data makes it wider.
- **An alignment in the space it had stays behind.** An element aligned right in a stack is as big in the panel as it's drawn, not as its whole line.
- **A panel only as tall as its items keeps one dragged up to 20 mm below it,** over blank space, and grows. Leaving at its edge, as agreed, would have made it hard to make such a panel taller.
- **In the page's margins a placed item stays in its panel,** as there's nothing there to go into.
- **Out, an item keeps its width and height as a size,** as changing the panel's mode does, or its width as the slot's in a panel stacked horizontally. One as wide as where it goes, or wider, fills it.
- **Of several, those already in the panel keep their order there,** and all keep their distances from each other. Into a stack they go one after the other, in the document's order.
- **Ctrl copies placed items too.** It did nothing for them before, and does for any other element.
- **Move to… lists panels with absolute positioning too,** each once, at its top left, so this can all be done from the keyboard. The arrow keys then move the item.
- **What fills its panel can be dragged out,** though it still has nowhere to move inside it.
- **Where it would land is measured by laying the document out** with it there, once for each panel it's dragged over, so the outline is right whatever text style the panel has.

### What building found: typing on the pages (step 5, 2026-12-26)

- **A text's styles are kept letter by letter while it's edited,** and made into runs again when it's put in the document. The properties panel uses the same, so text in several styles is no longer read-only there. Only a page number in a format of its own can't be written as text, and is refused, saying so.
- **The page is laid out without the words being typed,** but with their box, and the text box is put over it. Everything after the text moves as it grows.
- **A text as wide as its words has room to grow** from the side it's aligned to, up to the width it could take, so typing doesn't wrap it early.
- **It opens as the second press is let go,** not as it's pressed, as a text clicked and then dragged at once is pressed twice too.
- **A double-click on a size handle with no size to take away opens the element.** The handles of a small text cover its ends, where its first letter is.
- **Typing has an undo of its own,** a word or a style at a time, and is one step once finished. Typed back to what it was, it leaves none.
- **A letter the font lacks isn't taken,** and the status line says why, as the properties panel does.
- **The bar keeps the typing open** while it, its font list or its colour picker has the focus, as does another window.
- **Letters an input method is composing are shown at the cursor, underlined,** and are only text once it's done. This was tested by giving the text box such letters, not with a real input method.
- **Lines of several sizes are as tall as the font says,** as Avalonia has one line height for a whole text, so they can be a few pixels taller than the page's until typing is finished.

### What reviewing found: typing on the pages (2026-12-26)

- **The bar's undo is the typing's,** as in the text box, and its keys never reach the element. Once its font list or colour picker closes, the focus goes back to the words.
- **A text on several pages is typed in on the page it was opened on,** such as a header, and one that runs over two pages has the cursor in the line clicked.
- **Of three braces, the first is a literal one,** so a brace written before a placeholder leaves it a placeholder. The file's format is as it was, as each run is written on its own there.
- **Tab and Esc wait for a paste under way,** as the clipboard can take a while to answer. Pressed again they don't, and then, or when something else finishes the typing, the paste isn't put in and the status line says so.
- **The status line says which property is chosen in the list after `{{`,** and of how many, as the focus stays in the text.

### What building found: ready-made blocks (step 6, 2026-12-26)

- **A block is one more kind the toolbox makes,** so it's dragged, clicked, placed from the keyboard and put in the outline as any tile is, and nothing in the template says it was a block.
- **After placing one, its first text is typed in,** with Tab to the others, so a letterhead or an address is filled in without touching the mouse.
- **Sample text is known by its words,** as nothing else marks it. They're chosen to read as samples, such as "Name or company", since a label that happened to say the same would be replaced too. A total's own label, "Total", isn't one: a value dropped on it goes after it.
- **A label and its value share the width, 1 to 3,** rather than the label having a fixed width, so several line up and they still fit on a narrow roll.
- **Two columns are two panels,** not two texts, so more can be put in each.
- **Bold and larger text starts from the document's text style,** as a new table's header does, so it's in the document's font. It doesn't follow that style if it's changed later.
- **In a panel with absolute positioning, elements beside each other are 80 mm wide,** as 30 mm, a new item's width, was too narrow for them.

### What building found: your own blocks (step 7, 2026-12-26)

The API was [reviewed first](../api-review-saved-blocks.md). The owner took four recommendations of five, and added blocks the user can't change now rather than later.

- **What's placed is either one of the toolbox's kinds or a saved block,** so a saved block is dragged, clicked and placed from the keyboard as any tile is.
- **A saved block isn't typed over once placed,** as a ready-made one is: its words are the ones wanted, not samples.
- **An absolute panel saved as a block is as wide as its items reach** when put in another absolute panel, not 30 mm.
- **The toolbox says how to save a block while there are none,** as nothing else shows it can be done.
- **Saving over a block is asked in the same prompt,** which says so as the name is typed and changes its button to **Replace**. Deleting asks first, with **Cancel** focused, as it can't be undone.
- **The folder of blocks is one class, in the demo,** used by Latiprimere Designer too, so other applications have an example under the samples' licence. A file is written beside the old one and then takes its place.
- **A block's name is its template's title,** unless someone renamed the file; then it's the file's name. So names a file can't have, such as "30/60 days", are kept.
- **A file marked read-only is a read-only block,** which gives the app's users company blocks without a setting for it.
