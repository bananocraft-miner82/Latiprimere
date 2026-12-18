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
- **Print** through Latiprimere, in the app, to any printer the catalog finds, with the demo's print options left to the demo: the app's print dialog has the printer, paper, copies and page range only.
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
