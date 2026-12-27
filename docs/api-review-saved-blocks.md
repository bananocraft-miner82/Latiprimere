# API review of saved blocks in the designer

> Status: **Decided** (owner, 2026-12-26: "Accept all recommendations except 5; let's add the read only mode now too"), and built the same day. It's step 7 of VD-9 of the visual designer ([ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-26), which asks for this review first.

## What it's for

Someone designing a template chooses some elements, picks **Save as block…** on the right-click menu and gives them a name. The block is then in the toolbox under **Your blocks**, in every template they open, and is placed as any tile is.

The designer is a control, so it can't know where an application keeps such things: a folder, a database, or a store shared by a team. The application gives it the blocks, and is told when the user changes them.

## Why now

`Latiprimere.Documents.Designer` is a preview with no users, so this can still change freely. After 1.0, a rename waits for a major version ([ADR 0044](decisions/0044-room-to-grow-after-1-0.md)). The template format doesn't change.

## What it adds

All in `Latiprimere.Documents.Designer`:

| Type | Members |
|---|---|
| `SavedBlock`, new, sealed | `SavedBlock(string name, DocumentTemplate template)`; `Name`; `Template`; `IsReadOnly`, set with `init` |
| `SavedBlocksChangedEventArgs`, new, sealed | `SavedBlocksChangedEventArgs(SavedBlock? added, SavedBlock? removed)`; `Added`; `Removed` |
| `DocumentDesigner`, added to | `IReadOnlyList<SavedBlock>? SavedBlocks { get; set; }`; `event EventHandler<SavedBlocksChangedEventArgs>? SavedBlocksChanged` |

An application uses it like this, with a store of its own:

```csharp
// Give the designer the user's blocks; an empty list is enough to turn the feature on
this.Designer.SavedBlocks = store.All()
	.Select(kept => new SavedBlock(kept.Name, DocumentTemplate.Load(kept.OpenRead())))
	.ToList();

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

| The user | `Added` | `Removed` |
|---|---|---|
| Saves a block | the block | `null` |
| Saves over one with the same name | the new one | the old one |
| Renames one | it, with its new name | it, with its old name |
| Deletes one | `null` | the block |

## How it behaves

- **It's off until `SavedBlocks` is set.** While it's `null`, as it starts, there's no **Save as block…** and no **Your blocks**, so nobody saves a block that then disappears.
- **The event is for the user's changes only.** Setting `SavedBlocks` doesn't raise it. By the time it's raised, `SavedBlocks` gives the list with the change made. The list the application gave isn't changed, and later changes to it aren't seen; set the property again to show them.
- **Names are unique, whatever their case,** so a name can be a store's key. `SavedBlock` refuses a blank name, and `SavedBlocks` refuses two with one name, each with an `ArgumentException`. The user is asked before a block is replaced or deleted, as neither can be undone.
- **The toolbox lists blocks by name,** whatever order they're given in.
- **A block is an ordinary template.** What it puts in is its `Content`. Its page, header, footer, model name and culture aren't used. So an application can also supply blocks made in code or designed as templates, such as a company's letterhead.
- **The designer also writes the block's name as the template's `Title`,** so a store that keeps only the `.lpdt` files still has the names.
- **A read-only block can be placed, but not renamed, deleted or replaced.** So `Added` and `Removed` never give one. The user can't save a block with its name either, and is told why.
- **Pictures and embedded fonts go with it.** Tried with the current format: a block of plain text is about 600 bytes, and one using one face of Noto Sans about 320 kB.
- **Placeholders are kept as they are.** Where the template's model hasn't got them, they're listed under **Paths not in the model**, as after any change of model.
- **A font that clashes gives way to the document's.** A document can't be saved with two different fonts of the same name, so if it has one by that name already, the block's text uses that.
- **Failing to save is the application's to report.** The block stays in the toolbox until the designer closes, and the application says what went wrong in its own way.
- **It's used on the UI thread,** as the control's other members are.

## Overall

Checked and fine as they are:

- **`SavedBlocks` follows `IsToolboxCompact`:** a plain property the application sets at start and keeps between sessions.
- **`DocumentTemplate` is reused** for what a block holds, so there's no second format, its limits on files from elsewhere apply, and a block can be opened and edited as a template.
- **Blocks can't be changed once made,** so an application can keep one, or save it on another thread, while the user goes on.

## Decisions

| # | Question | Decided |
|---|---|---|
| 1 | A type for a block, or templates named by their title | A: `SavedBlock` |
| 2 | What the event says | A: what was added and removed |
| 3 | What several elements become | A: one panel holding them |
| 4 | Text with no style of its own | A: it takes the style where it's put |
| 5 | Blocks the user can't change | A: `IsReadOnly`, now |

### 1. A type for a block, or templates named by their title

- **Option A, recommended:** `SavedBlock`, with a name and a template. The name is plainly required, and the type has room to grow, for a group or a picture, without breaking anyone.
- **Option B:** `IReadOnlyList<DocumentTemplate>`, each named by its `Title`. It saves a type, but a template without a title has to be refused or shown without a name, and there's nowhere to add anything later.
- **Option C:** an interface the application implements, with methods to load, save and delete. Loading and saving could then wait on a server, but every application has to write a class, even to keep blocks in memory, and the designer has to show progress and failures.

### 2. What the event says

- **Option A, recommended:** the block added and the one removed. An application keeps just the change, so a block with a large picture isn't written again when another is renamed, and people sharing a store don't overwrite each other's.
- **Option B:** nothing, as with `DocumentChanged`. It saves a type, and the application keeps the whole list each time, or compares it with the last to find what changed.

### 3. What several elements become

- **Option A, recommended:** one panel, in the mode of the panel they were in, with their widths, or their places and the distances between them. A block is always one thing to move, copy or delete, and looks the same wherever it's put. A block of one element is just that element.
- **Option B:** separate elements each time, as pasting gives. There's one panel fewer, but in another kind of panel they'd lose how they were arranged.

### 4. Text with no style of its own

Text that nobody has styled follows the document's text style, or that of a panel around it.

- **Option A, recommended:** it goes on doing so, taking the style where the block is put, as pasted text does. A block fits in with each document, and what was styled on purpose stays as it was.
- **Option B:** the style it had is written into it when it's saved. It looks the same everywhere, but then never follows a document's font, and an address in Times lands in a Helvetica letter.

### 5. Blocks the user can't change

An application may want to give everyone a company letterhead that they can place but not rename or delete.

- **Option A:** add `IsReadOnly` to `SavedBlock` now.
- **Option B, recommended:** leave it until someone asks. It can be added without breaking anything. Until then an application can ignore `Removed` for its own blocks, and they're back the next time it sets the list.

**Recommendation:** 1A, 2A, 3A, 4A and 5B. **Decided:** 1A, 2A, 3A, 4A and 5A. `IsReadOnly` is set as `new SavedBlock(name, template) { IsReadOnly = true }`.

## What's built with it

Not part of the API, and changeable later:

- **In the designer:** **Save as block…** for whatever's chosen, with a name suggested from its first words; **Your blocks** in the toolbox, after **Blocks**, and in the **Insert** menus; and **Rename…** and **Delete…** on a tile's right-click menu, with F2 and Delete from the keyboard.
- **In Latiprimere Designer:** a `Blocks` folder beside its settings, with an `.lpdt` file for each block, named after it with any characters a file name can't have replaced. Files dropped in by hand are listed at the next start. One that can't be read is skipped and left where it is, and one marked read-only in the file system is a read-only block. A file is written in full before it takes the old one's place, so a crash doesn't lose a block.
- **In the demo:** the same, beside the demo's own settings.
- **Tests and docs:** each row and rule above, the control and both apps, the guide's section on hosting the control, and the changelog.
