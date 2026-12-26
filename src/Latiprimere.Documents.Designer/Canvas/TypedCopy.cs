using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// The text being typed in on the pages (ADR 0081 as amended on 2026-12-26, step 5). Its box is laid out, but its words
/// aren't drawn, as the text box over it shows them.
/// </summary>
/// <param name="Path">The text's path in the design.</param>
/// <param name="Copy">Which of its copies, from 0, as a filled list has one for each of its items.</param>
/// <param name="Page">The page it was opened on, from 0, as a header is on each and a long text can be on two, or
/// <see langword="null"/> for the first it's on.</param>
internal sealed record TypedCopy(ElementPath Path, int Copy, int? Page = null)
{
	/// <summary>
	/// Finds where the text is: on the page it was opened on, or the first it's on when it isn't there, as after an
	/// edit that moved it.
	/// </summary>
	/// <param name="pages">The pages.</param>
	/// <returns>The page, from 0, and its box there, or <see langword="null"/> when it isn't on them.</returns>
	public (int Page, ElementBox Box)? FindIn(IReadOnlyList<CanvasPage> pages)
	{
		ArgumentNullException.ThrowIfNull(pages);

		if (this.Page is int opened && opened < pages.Count && this.BoxOn(pages[opened]) is ElementBox there)
		{
			return (opened, there);
		}

		for (int index = 0; index < pages.Count; index++)
		{
			if (this.BoxOn(pages[index]) is ElementBox box)
			{
				return (index, box);
			}
		}

		return null;
	}

	/// <summary>
	/// Finds the text's box on a page.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The box, or <see langword="null"/> when it isn't on it.</returns>
	public ElementBox? BoxOn(CanvasPage page)
	{
		ArgumentNullException.ThrowIfNull(page);

		return page.Boxes.FirstOrDefault(box => box.Copy == this.Copy && box.Path.Equals(this.Path));
	}
}
