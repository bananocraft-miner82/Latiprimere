---
title: Designing documents
description: Design document templates by eye, in Latiprimere Designer or in your own Avalonia app with the designer control, placing your model's properties as placeholders, then save them as .lpdt, export them as PDF or print them.
sidebar:
  order: 8
---

A [document template](/docs/guides/document-templates/) can be written in code, or designed by eye. The visual designer shows the pages as they print and lets you insert, move and size what's on them. Your model's properties can be dragged onto the pages as placeholders, and the pages shown filled with sample data. What it saves is an ordinary `.lpdt` file, which your application loads and fills as any other.

The designer comes two ways:

- **Latiprimere Designer,** an app for Windows, Linux and macOS, for whoever designs the templates.
- **`Latiprimere.Documents.Designer`,** the same designer as an [Avalonia](https://avaloniaui.net/) control, for your own app, so its users can change their own templates.

The [demo app](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Demo) has a Designer page that hosts the control. Open the demo's samples there, then print what you design from a printer's Print tab.

## Latiprimere Designer

Each build of Latiprimere's main branch publishes the app for Windows, Linux and macOS, on x64 and Arm64. The builds are kept as the artifacts of the [designer workflow's runs](https://github.com/bananocraft-miner82/Latiprimere/actions/workflows/designer.yml). Each build carries the .NET runtime, so there's nothing to install. Its `README.txt` says how to start it on each system, as the builds aren't signed.

The File menu, whose commands but the last two are on the toolbar under it too, as icons:

| Item | Does |
| ---- | ---- |
| New… (Ctrl+N) | A new template, from a blank page or [an example](#start-from-an-example). |
| Open… (Ctrl+O), Save (Ctrl+S), Save as… (Ctrl+Shift+S) | Templates, as `.lpdt` files. A file given on the command line opens at start. |
| Export as PDF… (Ctrl+E) | Writes the document as the pages show it: filled, or with its placeholders. |
| Print… (Ctrl+P) | Prints the document as the pages show it, to any printer Latiprimere finds, choosing the paper, copies and pages. |
| Open model description… | A `.lpdm` file describing your model, [written when you build](#describe-your-model-for-the-designer). |
| Open sample data… | A JSON object to fill the pages with, and to guess the model from when there's no description. |

The app asks before closing, or opening another template, with changes not saved.

### Start from an example

**New…** shows what a new document can start from, each with a picture. Double-click one, or choose it with the arrow keys and press Enter:

- **Blank:** an empty A4 page.
- **Invoice:** a logo, who it's from and for, its lines as a table, VAT and the total, and how to pay.
- **Packing slip:** an address, what was ordered, a barcode and a note.
- **Label:** a shipping label, 102 × 152 mm, with a tracking barcode.

An example opens filled with sample data, with its model in the model panel, so you can change it and see the result at once. Choose **Design** to see its placeholders. To use your own logo, choose the image and press **Choose image…**; for another currency and other dates, change the document's **Culture**, such as `nl-NL`.

[Print an invoice from your own class](/docs/guides/print-an-invoice-from-your-own-class/) makes one from a blank page.

A template doesn't hold its model or sample data. When you open one you saved from an example, open the example's `.lpdm` and `.json` files too, from [its Templates folder](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Examples/Templates), or your own model's description. The [classes the examples print](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Examples), `Invoice`, `Order` and `Shipment`, are there as well, to start your own from.

## The designer

The designer has five parts:

- **The outline,** on the left, is the template as a tree: its header, content and footer, and every element in them. Its size, alignment, padding, border and the like are the element's properties, not items of their own; what an element is repeated over or shown when is said beside it, wherever it was set.
- **The model panel,** under the outline, lists the model's properties. **Open model…** and **Open sample data…** are there until each has been opened.
- **The toolbox,** beside the pages, has a tile for each kind of element.
- **The pages,** in the middle, are laid out by `Latiprimere.Documents` and drawn as they print.
- **The properties panel,** on the right, shows the chosen element's properties.

Choose an element by clicking it in the outline or on the pages. A click on its padding or border chooses the element, and Esc chooses what holds it, past them. Its properties are on the right, and a change that couldn't print, such as a negative size, is refused as it's typed, saying why.

To move, copy or delete several elements together, choose them together:

- **Click with Ctrl or Shift held** (Cmd or Shift on macOS) on the pages to add an element to those chosen, or to take one out.
- **Drag a rectangle** from the page's blank space, or from anywhere with Shift held to add to those chosen. It chooses each element it touches, and a panel or a table once it's wholly inside. They're outlined as you draw, and Esc stops.
- **In the outline,** Ctrl and a click adds one or takes it out, and Shift and a click, or Shift with the up and down arrows, chooses everything from one element to another in the same panel.
- **Ctrl+A** chooses everything in the same panel, as **Choose all in this panel** on the right-click menu does.

Then drag any one of them, or use the arrow keys, **Cut**, **Copy**, **Duplicate**, **Delete**, **Move up**, **Move down** or **Move to…**: it's done to them all, as one step to undo. Placed items keep their distances from each other. Click one of them to choose it alone. An element is never chosen together with one inside it, and a table's rows, columns and cells are chosen one at a time.

With several chosen, the properties are the ones they all have, and a change is made to every one of them, as one step to undo:

- **Several values** shows where they differ, and a box for on or off is filled in with a square. Type or choose a value to give it to them all; a box you only click in or pass through changes nothing.
- **Up and down** step each element from its own number, so two sizes that differ stay as far apart.
- **To take a value away** from all of them, such as their widths, press Delete in the empty box and then Enter. For a colour, choose **None** in its picker.
- **A side of a margin, a padding or a border** changes on its own, and each element keeps its other sides.
- **A change one of them can't take,** such as a width there's no room for, is made to none of them, and the panel says why.

What each element says isn't among them: a text's words, a barcode's data and an image's picture are set one at a time.

Each property has an editor for the kind of value it takes:

- **Numbers and lengths** have up and down buttons, and the Up and Down keys. A length is in millimetres, stepped by 0.5, or by 0.1 with Shift; you can type another unit, such as `1 in`. A decimal point and a decimal comma both work. Point at the box to see what's allowed. Holding a key or a button down is one step to undo.
- **The document's paper** is one of the usual sizes, or a roll for receipts and labels, whose pages are as long as what is on them. A roll has a **Roll width**, which you can change, in place of **Landscape**. While it's empty, it's shown with some room to drop the first element into.
- **Margins, paddings and borders** have one box while **Same on all sides** is ticked, or one for each side.
- **Colours** have a swatch, which opens a picker with the colours used before, and a box for the hexadecimal value. The colour picked is used when the picker closes, and Esc in the picker puts back the one before.
- **Paths,** such as what an element is repeated for, when it's shown, and an image's or a barcode's data, list the model's properties that fit there. You can type any other; one that isn't in the model is kept, and says so.
- **A placeholder's format** is chosen by example, such as "21 December 2026", from the sample data where there's some, in the document's culture. Choose **Your own…** to type a .NET format.
- **Fonts** are each named in their own face. The list has the standard fonts, then the document's own, then the fonts installed on your computer, which it finds as it starts. One of those is embedded in the template when it's chosen, so the template prints the same on another computer. A font whose licence doesn't allow embedding is greyed, and pointing at it says why. **Add font from file…** adds a font from anywhere: its faces join the family of their name, so a bold file added after a regular one makes that family's bold. **Fallback font** chooses a family to take the characters the font hasn't from, such as a Chinese font for a Latin one. Choosing a font, or a fallback, changes it everywhere that font is used.

What you type is checked as you type it. A value that isn't allowed is outlined, with why under it, and isn't used; Esc puts back the one before. Enter, or leaving the box, uses it.

The toolbox adds elements. Its tiles are in five groups: **Content** (text, an image, a barcode, a table, a page number), **Shapes** (a line, a box, an ellipse), **Layout** (a [panel](#panels), to hold others), **Flow** (a space, a page break) and **Blocks**, which are [ready made](#ready-made-blocks). Double-click a tile, or press Enter on it, to add its element after the chosen one, or into it when it holds a list. The new element is chosen, and a text's words are ready to type over [on the page](#type-on-the-pages), or a barcode's data in its properties.

- **From the keyboard,** the toolbox is one stop for Tab. The arrow keys, Home and End move between its tiles, and a letter goes to the next tile whose name starts with it. A tile's tooltip shows when the keyboard reaches it, and a screen reader reads its name and what it does.
- **Find an element** filters the tiles as you type, by their names, what they are or their groups.
- **Icons only,** the button at the toolbox's top, leaves more room for the pages. Latiprimere Designer remembers it for next time.

To put an element exactly where you want it:

- **Drag a tile** onto the pages or the outline. On the pages, a line shows where it will go, as when you drag an element there. Dropped on a panel with absolute positioning, it goes where you let go, snapped to the grid unless you hold Alt. In the outline it goes before, into or after the item, as a dragged item does. Dropped in a table's cell, it takes the place of the cell's text if that's empty, or goes below what's there; near the table's top or bottom edge, it goes above or below the table instead.
- **Click a tile, then click the pages** where it should go, with no drag needed. The tile stays outlined until you do; Esc puts it down.
- **Press Ctrl+Enter on a tile** to choose its place from the keyboard. The arrow keys step through every place it can go, in the document's order, each drawn on the pages; Home and End go to the first and the last. Enter puts it there, and Esc stops.

A page's blank space belongs to the content, so on a new, empty document you can drop or click anywhere on the page. Below the last element, a new one goes last.

The status line under the pages says where an element would go, or why it can't go there, and screen readers read it as it changes.

The designer's toolbar has its commands as icons: undo and redo; cut, copy, paste, duplicate and delete; move up and down; a header or a footer; **Design** and **Filled**; and, while a table or anything in it is chosen, **Table**, with the table's rows and columns. Point at one for its name and its key. Those for the chosen element are on the right-click menu too.

**From the keyboard,** F6 goes to the toolbar, the arrow keys, Home and End move along it, and F6 or Esc goes back to where you were. In Latiprimere Designer, F6 goes on to the app's own toolbar before it goes back.

Working on the chosen element:

- **What's around an element** is set in its properties, under three headings. Give one a value to add it, and clear it to take it away; the designer keeps them in one order, so a border is drawn around the background and inside the margin.
  - **Layout:** its **Width**, **Height** and **Least height**; its **Alignment** and **Vertical alignment**; its **Padding**, and once it has a border or a background, its **Margin** outside them.
  - **Appearance:** its **Border**, in millimetres, and once it has one, the **Border colour**; its **Background**; and, for anything but text, which has a style of its own, a **Text style for what's inside**.
  - **Behaviour:** **Keep together**, so it isn't split across pages, and **Show once**, so it's only on the first page it would be on.
  - **Repeat**, **When** and **Unless**, under **Data**, apply to the element with everything around it, so a hidden element's border is hidden too. A template made another way may have them further in, or things around an element in another order; the panel then says so and changes the nearest of each kind.
- **Duplicate** (Ctrl+D), **Move up** (Alt+Up), **Move down** (Alt+Down) and **Delete** (Del) do what they say. Elements can also be dragged in the outline, or copied there by dragging with Ctrl (Cmd on macOS).
- **Cut** (Ctrl+X), **Copy** (Ctrl+C) and **Paste** (Ctrl+V) work on elements, with everything set around them, such as their size and border. Paste puts a copy where **Insert** would put a new element: into the chosen panel, last, or after any other chosen element. A copy of a placed item keeps its size, and goes 5 mm right and down from the item it's a copy of. Each paste is a copy of its own, as the element was when it was cut or copied, and each is one step to undo. The designer keeps what's cut or copied itself, so it can't be pasted into another program or from one, and in a text box the keys work on its text as usual.
- **Move to…** (Ctrl+M), in the right-click menu, moves the chosen element from the keyboard, into another panel too, or out of one with absolute positioning into a stack inside it: the arrow keys choose where, as Ctrl+Enter on a tile does.
- **Header and footer** adds the parts that go on every page. A new footer has the page's number.
- **Page numbers** are part of text: `{{$page}}` is the page's number and `{{$pages}}` is how many there are, as in `Page {{$page}} of {{$pages}}`. **Page number** in the toolbox makes one.
- **Panels** hold other elements, and have a mode: see [Panels](#panels).
- **Tables** have commands of their own: see [Tables](#tables).

Undo (Ctrl+Z) and redo (Ctrl+Y or Ctrl+Shift+Z) keep 200 steps.

Right-click an element on the pages or in the outline, or press Shift+F10 or the Menu key, for a menu of the same commands for that element: **Insert before**, **Insert after** and **Insert into**, **Alignment**, **Cut**, **Copy**, **Paste**, **Duplicate**, **Delete**, **Move up**, **Move down** and **Move to…**, **Choose what holds it**, **Choose all in this panel**, for a placed item **Drawing order**, and, anywhere in a table, **Table**, with its rows and columns.

On the pages:

- **Drag** placed items, the edges of a table's columns, and any edge or corner of a chosen element to size it. Sizing an element changes the size element around it, or puts it in a new one. A placed item's left and top handles move it as well, its other edges staying put; an element that flows stays where its alignment puts it, so one aligned right grows to the left, one centred grows both ways, and one aligned left, or filling its space, grows to the right. They snap to a millimetre grid and to other items; hold Alt to place freely.
- **Guide lines** show what a placed item lines up with as you drag it: the edges and centres of the other items and of its panel. The dashed outline is where it will be when you let go.
- **Into a panel with absolute positioning:** drag an element from anywhere onto it and let go where you want it. It keeps the size it had, but for text with no width of its own, which becomes as wide as its words.
- **Out of one:** drag the item off the panel, and a line shows where it will go. It keeps its size, or fills the place it goes to if it was as wide as that. Until the pointer leaves the panel, the item moves freely in it. A panel only as tall as its items grows when you drag one up to 2 cm below it, into blank space.
- **Copy** a placed item by dragging it with Ctrl (Cmd on macOS), as you can any other element.
- **Align and space** with the buttons at the end of the toolbar, or **Alignment** on the right-click menu. They show when they apply to what's chosen:
  - **Several placed items** align to each other: left, centre, right, top, middle or bottom of the space they take together. **Same width** and **Same height** make them as big as the widest or the tallest, and with three or more, **Space evenly across** and **Space evenly down** put the same space between them, the outer ones staying put.
  - **One placed item** aligns to its panel. For its middle and bottom, the panel needs a height of its own.
  - **Elements that flow,** as in a stacked panel, each take that alignment in their own space.
- **Alignment in its space:** under **Layout** in the properties, or for an element that flows with the toolbar or the right-click menu, choose **Left**, **Centre** or **Right** to place an element in its cell or its panel at the width it has, or **Fill** to take its width away so it stretches with what holds it; an image set to fit inside then scales with it. **Vertical alignment** places it at the top, middle or bottom of a table's cell, or of a panel stacked horizontally, taller than it. The designer adds and takes away the align and size elements this needs.
- **Pictures:** choose an image and press **Choose image…** in its properties to pick a PNG or a JPEG, or drag one from your file manager onto the pages, where it becomes a new image. The picture is embedded in the template's file, so it travels with it. **Remove image** takes it away, putting back the "Image" placeholder that a template fills in from its data.
- **An image set to fit inside is sized from its corners only,** and keeps its picture's proportions, so its box is always the picture, with no white space beside it. Images set to cover or stretch, and placeholders, size from their edges too.
- **Double-click a handle** to take that size away again, so the element goes back to its natural size.
- **While you drag a handle,** the size it gives shows beside the pointer and on the status line, with what it changes, such as "Size around Image: 40 × 25 mm".
- **Ctrl+Shift with the arrow keys** sizes the chosen element by a millimetre, or a tenth with Alt as well; Right and Down make it larger. The status line says the size each time.
- **The properties panel** shows the chosen element's size under **Layout**, and its place in its panel under **Placement**, so you can type an exact size. In a panel stacked horizontally, an item's **Slot width** is a **Share** of the width the shared items have between them, **Fit content**, or **Fixed** at a width in millimetres, and **On the page** says how wide it is. Choosing **Fixed** fixes it at that width, so nothing moves.
- **Press Esc** to choose what holds the chosen element, such as the panel an item is in. In a table, it goes from what's in a cell to the cell, its row and then the table.
- **Edges and handles stop where there's no more room:** an item or column can't be dragged narrower than what's in it, and an element can't be sized wider than the space it's in. If a change on the pages still wouldn't fit, it isn't made, and the status line says why.
- **Drag the edge between the items of a panel stacked horizontally** to change their widths. A share stays a share and a fixed width stays fixed. The panel's bottom edge sets the least height it has, so what's in it is never cut off. Choose the panel by pressing Esc on something in it, in the outline, or by clicking between its items.
- **Drag any other element** to another place in a stacked panel. It takes its size, padding, border and any other decoration around it, and an item moved between panels stacked horizontally keeps its width. A line shows where it will go, with a mark across each end, and the panel it goes into is outlined. In the middle of a panel stacked horizontally it goes between the items; near its top or bottom edge, it goes above or below the panel instead. Where it can't go, the pointer says so. Hold Ctrl (Cmd on macOS) to put a copy there, and press Esc to leave it where it was. The other items of a panel stacked horizontally stay as wide as they were: an element put in halves the share of the item beside it, or fits its content where there's none; one taken out gives its share to the item before it; and one moved across keeps its width. The pages scroll when you drag near their edge. A click on the chosen element, with no drag, still chooses what's innermost under the pointer.
- **Nudge** a placed item with the arrow keys, half a millimetre at a time, or a tenth with Shift.
- **Zoom** from 25% to 800% with Ctrl and the mouse wheel, or fit the pages to the width or the page.

## Ready-made blocks

The toolbox's **Blocks** are a few elements that often go together, placed as any other tile is, or with **Blocks** in the right-click menu's **Insert** items:

| Block | What it is |
| ----- | ---------- |
| Heading | Bold text, larger than the document's |
| Label and value | A label in bold with its value beside it; several under one another line up |
| Address | Four lines: name, street, city and country |
| Total | A label and an amount on the right, under a line, to go below a table |
| Letterhead | A logo, with your company's name and details beside it on the right |
| Two columns | Two panels beside each other, to put elements in |
| Signature | A line to sign on, with the name and date under it, kept on one page |

Once placed, a block's first words are selected on the page: type over them, and press Tab for the next. Or drop a value from the model on any of its sample text, and it takes that text's place in the same style. A total's label, **Total**, is kept, as it's what the document says. For a letterhead's logo, double-click the picture.

A block is made of ordinary elements, so you can change it, add to it or take things out as you like.

### Your own blocks

Keep what you use often, such as your company's letterhead or your terms, and place it in any template:

1. Choose the elements, right-click them and pick **Save as block…**.
2. Give the block a name. It's then in the toolbox under **Your blocks**, and in the right-click menu's **Insert** items.

Several elements become one panel, arranged as they were, so the block moves as one thing. Its pictures and embedded fonts are saved with it. Text you haven't styled takes the style of the document you put it in.

To rename a block or delete it, right-click it in the toolbox, or press F2 or Delete there. To change what's in one, place it, change it, and save it again with the same name. Documents you've already used a block in don't change.

Latiprimere Designer keeps each block as an `.lpdt` file in a `Blocks` folder, beside its settings:

| System | Folder |
| ------ | ------ |
| Windows | `%APPDATA%\Latiprimere Designer\Blocks` |
| Linux | `~/.config/Latiprimere Designer/Blocks` |
| macOS | `~/Library/Application Support/Latiprimere Designer/Blocks` |

To share a block, copy its file into someone else's folder; the app lists it when it next starts. A block whose file is marked read-only can be placed, but not renamed, deleted or replaced.

## Type on the pages

Double-click a text to type in it where it is, with the cursor where you clicked. From the keyboard, press Enter on the pages, or F2, with the text chosen; **Edit** on the right-click menu does the same. The pages follow as you type.

- **Finish** with Esc or a click anywhere else. What you typed is kept, as one step to undo. To put the old words back, undo it.
- **Tab** goes to the next text, or a table's next cell, with its words selected, and Shift+Tab to the one before. Enter starts a new line.
- **Style part of a text:** select some words, then use the bar beside the text for their font, size and colour, or for bold, italic and underline (Ctrl+B, Ctrl+I and Ctrl+U, or Cmd on macOS). With nothing selected, it's the style of what you type next. F6 goes to the bar, and Esc comes back.
- **A value from the model:** type `{{` for a list of the model's properties, narrowed as you go on typing. Choose with the arrow keys and Enter, or click one. It takes one style as a whole. Esc closes the list.
- **While you type,** undo and redo take back what you typed a little at a time.
- **Filled,** the text you're typing in shows its placeholders, and the rest stays filled.

A double-click opens other elements too: on an image it's **Choose image…**, and on a barcode it goes to its data.

The properties panel edits a text's words as well, whatever styles it has, and its style is that of the whole text: where its parts differ it says **Several values**, and a new value is given to them all. The only text neither can edit has a page number in a format of its own, from a template made in code.

While you type, Helvetica, Times and Courier are shown in the nearest font your computer has, and lines with several sizes may be a little taller. So a line may break or sit slightly differently until you finish, when the page is drawn as it prints. Fonts embedded in the template are shown as they are.

## Panels

A **Panel** holds other elements. The page's content, header and footer are panels too. Its **Mode**, first in its properties, says how it places them:

| Mode | What it does |
| ---- | ------------ |
| **Stack vertically** | One under another, as wide as the panel. A new panel does this. |
| **Stack horizontally** | Side by side. Each item has a **Slot width**: a share of what's left, the width of its content, or a fixed one. |
| **Absolute positioning** | Each where you put it, **From the left** and **From the top**, at a **Width** and, if you like, a **Height**. Items can overlap. **Fill the panel** makes one as large as the panel, such as a background. |
| **Flow horizontally** | Along a line, each as wide as its content or its own **Width**, with a new line when the next doesn't fit. Each line is as tall as its tallest item. |
| **Flow vertically** | Down a column, with a new one to its right when the next doesn't fit the height: the panel's, if it has one, or what's left of the page. |

**Spacing** is the space between the items of a stacked or flowing panel, and **Line spacing** the space between a flow's lines, or its columns.

Changing the mode moves as little as it can, and is one step to undo:

- **To absolute positioning,** each item stays where it is on the page, at the size it has.
- **From absolute positioning,** the items are stacked in the order you'd read them, from the top and then from the left, and keep their sizes.
- **Between the two stacks,** fixed widths are kept, and the other items share the width or take all of it.
- **To a flow,** fixed widths are kept as each item's **Width**, and the other items fit their content.

A change that can't be made isn't, and the property says why: items on more than one page can't be placed absolutely, and items too wide to be side by side can't be stacked horizontally. A panel with absolute positioning isn't split over pages, so use a stacked or flowing one for anything that can grow past a page. A flow goes on on the next page with a whole line or column; an item is never split, so one taller than a page can't be laid out.

### Cards from a list

To make a card for each item of a list, such as shelf cards or badges:

1. Drag a **Panel** onto the page and set its **Mode** to **Flow horizontally**.
2. Drag another **Panel** onto the text in it. This is the card: give it a **Width**, a **Minimum height** with room for what goes in it, and a **Border**, and set **Repeat for each**, under **Data**, to the list.
3. Delete the text beside the card, and drag the list's values from the model panel into the card: the first onto its text, the others below it.

Choose **Filled** to see a card for each item of the sample data.

### Drawing order

In absolute positioning, later items are drawn over earlier ones, and the outline lists them in that order, the last on top. **Drawing order,** on the right-click menu, changes it:

| Command | Key |
| ------- | --- |
| **Bring to front** | Ctrl+Shift+] |
| **Bring forward** | Ctrl+] |
| **Send backward** | Ctrl+[ |
| **Send to back** | Ctrl+Shift+[ |

## Tables

A new table has two columns, a header row in bold and one body row, with lines around it and under the header. The outline shows its columns, then its rows, each with its cells, and each can be chosen there. On the pages, a click on what's in a cell chooses that, and a click in the space around it chooses the cell.

**Table**, on the toolbar and the right-click menu, works from anywhere in the table, against the cell, row or column you're in:

| Command | Key |
| ------- | --- |
| **Insert column left**, **Insert column right** | Alt+Shift+Left, Alt+Shift+Right |
| **Insert row above**, **Insert row below** | Alt+Shift+Up, Alt+Shift+Down |
| **Delete column** | Alt+Shift+Backspace |
| **Delete row** | Alt+Shift+Delete |
| **Choose column**, **Choose row**, **Choose table** | |

A new column takes half the width of the one beside it, unless the columns are all the same share, when they stay equal. Delete, with a row or a column chosen, deletes it; with a cell chosen, it empties the cell.

- **The table's properties** have its number of **Columns** and **Body rows**, to type; the **Header text**, its font, size, colour, bold and the rest, with a **Background**; and the **Lines**, around the table, under the header, between rows and between columns, with their thickness, colour and style. A heading's own text style goes before the table's, so one heading can look different.
- **A column's properties** are its **Column width**, a **Share** of the table, **Fit content**, or **Fixed** in millimetres, and its **Alignment**. Choose **Right** for amounts. Its edges can be dragged on the pages too.
- **A cell's properties** are how many columns and rows it spans.

### A table from a list

To make the table of an invoice's lines, open the model's description, then drag its list, such as `Lines`, onto the pages where the table should go; or choose the list and press **Make a table…**. Tick the values to have as columns, and press **Make the table**.

Each value becomes a column, with its name as the heading, such as "Unit price" for `UnitPrice`. Numbers go to the right, and numbers and dates are given a format, which you can change in the text's properties. The body row repeats for each item in the list.

## Placing the model's properties

The model panel shows what the template is for. A value shows its sort (text, number, date, time or yes or no), and a property's documentation, where your project has it, shows as you point at it. Put a property into the template in one of two ways:

- **Drag it** onto the outline or the pages.
- **Choose it,** choose an element, and press **Use**.

Where it goes depends on what it is:

| Property | Goes |
| -------- | ---- |
| A value | Into the text it's dropped on, as a placeholder at the end, such as `{{ShipTo.Name}}`, in the last run's style, or in place of a new text's "Text", a new table's "Cell" or a block's sample text; or into a barcode's data. Anywhere else, it's a text of its own, with a line showing where. Numbers and dates are given a format; the format box gives another, such as `D` for a long date or `C` for money. |
| An image | Into an image, which then shows the model's picture. Anywhere else, it's an image of its own. |
| A collection | Outside a table, [into a new table](#a-table-from-a-list), or, with **Repeat … instead**, onto the panel it's dropped in, which then repeats for each item. In a table, onto the row, which then repeats. |

Inside a repeat, paths are relative to the item: a line's `{{Quantity}}` rather than `{{Lines.Quantity}}`. The designer writes `$root.` before a root property used there. Using an item's property outside its repeat is refused, and the designer says where it can go. [The template file format](/docs/guides/template-file-format/#placeholders) has the whole syntax.

**Design** shows each placeholder as its path, in blue, and marks repeated elements with ↻ and conditional ones with ?. A path the model hasn't is in red and underlined, and listed under **Paths not in the model**; click one to choose where it's used.

**Filled** shows the pages as they'll print: filled with the sample data, or with values made up from the model when there's none. Made-up values are names, numbers, dates and times, a stand-in picture, and three items for each collection. Elements can still be chosen while the pages are filled, but nothing is dragged.

### Where the model comes from

The designer takes the model from the first of these it has:

1. **A model description** (`.lpdm`), written by the build from your `DocumentModelContext`. It has the whole model, with each property's kind, sort and documentation. Where a context describes several models, choose one. The template then names it, so loading it for another model fails.
2. **Your application's own model,** given to the control with `UseModel`.
3. **Sample data:** the model is guessed from the JSON's properties.
4. **The template's own placeholders,** when there's nothing else. Only the paths the template already uses are offered.

## Describe your model for the designer

The designer runs without your code, so it reads your model from a description the build writes. Set one property in the project that has your `DocumentModelContext`:

```xml
<PropertyGroup>
	<LatiprimereWriteDocumentModels>true</LatiprimereWriteDocumentModels>
</PropertyGroup>
```

Each build then writes `<context>.lpdm`, such as `OrderModels.lpdm`, to the output folder. Set `LatiprimereDocumentModelsPath` to write it somewhere else, such as a folder the designers share. The description holds the models' names and their properties' names, kinds, sorts and documentation summaries, with no values and no code. [The template file format](/docs/guides/template-file-format/#model-descriptions) describes it.

The source generator writes the file through the compiler's generated files, so the property turns on `EmitCompilerGeneratedFiles`. A property's documentation goes in only when the project generates documentation (`GenerateDocumentationFile`).

Give designers sample data too: a JSON object shaped like your model, such as one of your orders as your API returns it. The pages filled with it show long names, empty notes and long lists as they'll really print.

## The control in your own app

Add the package to an Avalonia app:

```sh
dotnet add package Latiprimere.Documents.Designer --prerelease
```

It needs Avalonia 12. Put the control where the designer goes:

```xml
<Window xmlns:designer="using:Latiprimere.Documents.Designer" ...>
	<designer:DocumentDesigner x:Name="Designer" />
</Window>
```

Open a template, let the user change it, and save it when they're done:

```csharp
// Open a template from your store, and offer your model's properties
this.Designer.Open(DocumentTemplate.Load(stream));
this.Designer.UseModel(OrderModels.Default.Order);

// Show it filled with an order of your own, as JSON
using Stream sample = File.OpenRead("order.json");
this.Designer.OpenSampleData(sample, "order.json");

// Save it once the user has changed it
if (this.Designer.IsModified)
{
	using FileStream file = File.Create(path);
	this.Designer.ToTemplate().Save(file);
	this.Designer.MarkSaved();
}
```

| Member | Does |
| ------ | ---- |
| `Open(template)` | Shows a template, with an empty history. |
| `ToTemplate()` | Gives the template as it now is, with its model name and culture. |
| `IsModified`, `MarkSaved()`, `DocumentChanged` | Follow the user's changes, to ask before they're lost. |
| `UseModel(model)` | Offers your model's properties, from its generated `DocumentModelType`. |
| `OpenModelDescription(stream)` | Offers the properties of a model in a `.lpdm` description. |
| `OpenSampleData(stream)` | Fills the pages with a JSON object, and shows them filled. |
| `IsFilled` | Whether the pages show the sample data, or the placeholders. |
| `IsToolboxCompact` | Whether the toolbox shows icons only. Your app can remember it between sessions. |
| `SavedBlocks`, `SavedBlocksChanged` | The user's own blocks, and what they change in them, for [your app to keep](#keep-the-users-own-blocks). |
| `ToDocument(filled)` | The document as it would print, filled or with its placeholders, to save as PDF, preview or print. |

To print what the user designed, pass `ToDocument(true)` to [`Document.WritePdf`](/docs/guides/making-documents/), then print the PDF as in [your first print job](/docs/getting-started/first-print-job/). Or fill `ToTemplate()` with real data, as in [Document templates](/docs/guides/document-templates/#fill-it-from-your-model). `ToDocument` throws `DocumentTemplateException` when the sample data doesn't fit the template.

The designer draws the pages with PDFium, from `Latiprimere.Rendering.Pdfium`, which the package brings with it. The [demo's Designer page](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Demo/Views/DesignerPageView.axaml) is a complete example.

Avalonia's packages include a build task, Avalonia.BuildServices, that sends Avalonia telemetry about each build. Latiprimere's own projects leave it out; to leave it out of yours, set the environment variable `AVALONIA_TELEMETRY_OPTOUT` to `1`, or see [Avalonia's documentation](https://docs.avaloniaui.net/).

### Keep the user's own blocks

The designer offers [saving blocks](#your-own-blocks) once your app gives it a list, as only your app knows where to keep them. An empty list is enough:

```csharp
// Give the designer the blocks kept so far, and one of your own that users can't change
this.Designer.SavedBlocks =
[
	.. store.All().Select(kept => new SavedBlock(kept.Name, kept.Template)),
	new SavedBlock("Company letterhead", letterhead) { IsReadOnly = true },
];

// Keep what the user changes
this.Designer.SavedBlocksChanged += (sender, e) =>
{
	if (e.Removed is SavedBlock removed)
	{
		store.Delete(removed.Name);
	}

	if (e.Added is SavedBlock added)
	{
		store.Save(added.Name, added.Template);
	}
};
```

Here `store` is your own, such as a folder or a database. Renaming a block, or saving over one, gives both `Removed` and `Added`. Names are unique whatever their case, so a list with the same name twice is refused with an `ArgumentException`. What a block puts in is its template's content; the template's page, header and footer aren't used. To keep blocks in a folder, see the demo's [`BlockFolder`](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Demo/Settings/BlockFolder.cs).

## Not in the designer yet

- **A placeholder is shown in colour,** not as a chip, as text has no background.
