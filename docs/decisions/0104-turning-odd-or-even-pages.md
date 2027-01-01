# 0104: Turning the odd or the even pages in the scan dialog

- Status: Accepted (owner, 2027-01-01: "Accepted, proceed"), every decision as recommended
- Date: 2027-01-01

## Context

Owner, 2027-01-01: the scan dialog's two turn buttons should become drop-downs. A click on the button does what it does now. Its menu has "Turn Odds" and "Turn Evens", with an icon like the button's, but with "1, 3, 5..." and "2, 4, 6...". With only one page, a standard button would be ideal.

**Where it stands** ([ADR 0099](0099-scan-dialog-for-avalonia.md), [ADR 0103](0103-page-tools-in-the-scan-dialog.md)):
- **Turn left and Turn right turn the page chosen,** by a quarter. The only other way to turn pages together is **Turn the backs upside down** ([ADR 0102](0102-both-sides-on-a-one-sided-feeder.md)), for a stack scanned in two passes.
- **Turning is cheap.** It only changes how a page is shown and placed in the PDF, so no quality is lost, and turning it back undoes it.
- **The buttons are icons of 18 pixels,** or words if the app chose those.

**What it's for:** a stack scanned on both sides, where the fronts or the backs are all on their side. In 20 sheets, that is now 20 pages to choose and turn one by one.

**What was tried** with Avalonia 12.2.2 and its Fluent theme, without a screen:

| | Avalonia's `SplitButton` | A button, and a narrow one beside it |
|---|---|---|
| Width, with the same icon | 68 pixels | 36 and 20 pixels |
| Alt+Down, this dialog's key for **Move later** | Moves the page, and opens the menu too | Moves the page |
| The menu from the keyboard | F4, or Alt+Down | Tab to the arrow, then Enter |
| Is a `Button`, as the dialog's code for tips and held keys expects | No | Yes, both |

- **Swapping one control for another loses the keyboard.** When a plain button that had it was hidden, nothing had it any more. That would happen whenever a second page comes in while the user is on **Turn left**.
- **Numbers inside the turned arrow can't be read.** At 18 pixels they are a smudge, and at 32 barely more. Beside the arrow, at 12 pixels, they are clear in light and dark.

## Decision

Accepted 2027-01-01, each point as recommended.

### D1. An arrow beside each turn button (Q1)

- **Turn left and Turn right stay the buttons they are,** with the same icon, tip and key, and turn the page chosen.
- **A narrow button with a small arrow is against each,** and opens its menu. Together they look and work as one drop-down.
- **The menu opens upwards,** as the buttons are at the bottom of the window.
- *Alternative:* `SplitButton`, as **Save as PDF…** has in the print dialog. It is one control instead of two, but here Alt+Down would do two things at once, and it would have to be swapped for a plain button, or have its arrow hidden through the theme's own parts.

### D2. Only with more than one page

- **With one page there is no arrow,** so what is left is the standard button. It comes with the second page, and goes when only one is left.
- **Its room stays free,** so the other buttons don't move under the pointer. Otherwise a click meant for one button could land on another as the second page comes in.
- **If the arrow goes while the keyboard is on it,** the keyboard goes to the page, as it does now when a button can no longer be used.

### D3. What is in the menu (Q2)

| | Icon | Text | A screen reader says |
|---|---|---|---|
| Under **Turn left** | The left arrow, then "1, 3, 5…" | Turn odds | Turn odds left |
| | The left arrow, then "2, 4, 6…" | Turn evens | Turn evens left |
| Under **Turn right** | The right arrow, then "1, 3, 5…" | Turn odds | Turn odds right |
| | The right arrow, then "2, 4, 6…" | Turn evens | Turn evens right |

- **The arrow is the one on the button,** so the direction is plain, and the numbers are beside it, where they can be read.
- **The numbers are text, not a drawing.** They follow the theme's font and colour, and a screen reader passes them by.
- **Only the first word has a capital,** as on the dialog's other buttons.
- **Also when the app chose words** for the buttons, as the menu has both anyway.

### D4. Which pages, and how far

- **Odd and even go by the number under each page,** as it is at that moment. In a stack scanned on both sides, the odd pages are the fronts, unless an odd number of pages was scanned before it.
- **Each page is turned a quarter from how it is now,** as the button does for one. So pages that were turned differently stay different.
- **The page chosen stays chosen,** and is only turned if it is one of them.
- **Only pages that are there:** those scanned later aren't turned, as with "Use on every page".
- **Nothing is remembered** for the next stack. **Turn the backs upside down** is, and it stays as it is.
- **The other button's menu undoes it.** No question is asked first.

### D5. When it can't be used (Q3)

- **While a page is adjusted or the pages are made,** as with the other buttons.
- **Until a stack in two passes is in order.** Until then the fronts are numbered 1, 2, 3, and the second becomes page 3 once the backs are in. "Evens" would turn every other front, and not the backs the user means. The arrow is greyed out then. The button itself still works, as now.

### D6. Keyboard, screen readers and language

- **Tab reaches the arrow after its button,** and Enter or Space opens the menu. Escape closes only the menu.
- **No new keys.** Ctrl+L and Ctrl+R still turn one page.
- **The arrow has a name and a tip:** "Turn left: more choices".
- **The dialog says what it did,** such as "Pages turned left: 10", where it now says "Pages adjusted: 3". Without that, a user who can't see the pages hears nothing if the page chosen isn't one of them. The line is cleared as the menu opens, so that it is said again the second time.
- **About ten new texts,** in English and Dutch. In Dutch, "Even draaien" can also be read as "turn it for a moment", so "Even pagina's draaien" and "Oneven pagina's draaien" are better. Someone fluent has to check them before release.

### D7. No new public API

`ScannedPage.Rotation` already says how far a page is turned, and the PDF goes by it. An app changes nothing, and can't switch the menus off.

### D8. Tests

- **The logic:** odds and evens, left and right, with 2, 3 and many pages; pages already turned or cropped; after a page is moved or deleted; during the two passes and after them.
- **The arrow:** not there with one page, there with two, gone again after deleting one, and the other buttons stay where they are.
- **The keyboard:** it stays on **Turn left** when a second page comes in. With the menu open, Delete deletes no page and Escape doesn't cancel the dialog. Enter held on the arrow opens the menu without choosing from it.
- **What a screen reader is told,** also when the same choice is made twice.
- **The window at its smallest,** with icons and with words, in both languages. The words in Dutch already take the most rows.

### Work packages

| | What | Size |
|---|---|---|
| **OE-1** | The logic (D4, D5) and the window (D1 to D3, D6), with their tests. **Built 2027-01-01** | S |
| **OE-2** | The guide's table of what the user can do, the changelog, and trying it on a stack by hand. **Built 2027-01-01**, except for trying it by hand | S |

**To watch for in OE-1:** `LabelButtons` in `ScanDialogWindow` takes every button in the row for one with an icon and a name. Once a button and its arrow are kept together in a panel, it no longer finds the turn buttons, and it must not put words on an arrow.

### As built (2027-01-01)

- **The arrow is 20 pixels wide and 1 from its button,** and as high, also when the app chose words.
- **An open menu is a window of its own on a desktop,** so the dialog doesn't get its keys. Without more, holding Enter on the arrow also chose the first entry, and holding Escape closed the menu and then began to cancel the dialog. The guard against held keys now follows the menus too.
- **The dialog leaves the keyboard to an open menu,** as when a page arrives or a scan ends meanwhile. Without that, it took the keyboard away from the menu. The tests can't show this, as without a screen the menu is part of the dialog's window.
- **Space opens a menu but chooses nothing from it,** as Avalonia's menus take only Enter for that.
- **At the window's normal size the icons fit on one row,** and the words in Dutch on three. At its smallest, that is two and four.
- **Tried on real windows on Windows,** kept off the screen, with keys sent by a program. Not tried: a real mouse and keyboard, a screen reader, Linux, a Mac, or a real stack.

### Suggestions, not in this ADR

- **Turn every page,** as a third choice in the same menu. It suits a stack that went in sideways, and costs one line in each menu.
- **Delete the odd or the even pages,** such as the blank backs of a stack printed on one side. Deleting can't be undone, so it would need a question first.

## Questions for the owner

Answered 2027-01-01, each as recommended (owner: "Accepted, proceed").

1. **Q1. A button with a narrow arrow beside it, rather than Avalonia's `SplitButton`?** *Recommended: yes (D1). It looks much the same, leaves Alt+Down alone, and the button never has to be swapped.*
2. **Q2. The numbers beside the turned arrow, rather than inside it?** *Recommended: yes (D3), as they can't be read inside it.*
3. **Q3. No odds and evens until both sides of a stack are in order?** *Recommended: yes (D5), as the numbers still change until then.*

## Consequences

- **All the fronts or all the backs are turned in two clicks,** however many there are.
- **The row of buttons is about 40 pixels wider,** also with one page. By the sizes in the window's layout, the icons still fit on one row at its normal size, and take two at its smallest, as they do now.
- **These drop-downs are built differently from the one in the print dialog,** which stays a `SplitButton`. Alt+Down does nothing else there.
