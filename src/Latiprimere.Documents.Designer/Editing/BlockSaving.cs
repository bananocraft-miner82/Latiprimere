using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Saves elements as blocks, and makes elements of them (ADR 0081 as amended on 2026-12-26, step 7). A block is kept as a
/// template, whose content is the elements: one as it is, and several in a panel that keeps how they were arranged.
/// </summary>
internal static class BlockSaving
{
	/// <summary>The most characters of a name suggested for a block.</summary>
	private const int SuggestedLength = 40;

	/// <summary>The space between elements that weren't in one panel.</summary>
	private static readonly Length Spacing = Length.FromMillimeters(2);

	/// <summary>
	/// Saves elements as a block.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <param name="name">The block's name, which is its template's title too.</param>
	/// <returns>The block.</returns>
	/// <exception cref="ArgumentException">An element can't be saved.</exception>
	/// <exception cref="InvalidOperationException">Two different fonts in it have one name.</exception>
	public static SavedBlock Save(DesignDocument document, IReadOnlyList<ElementPath> paths, string name)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);

		// The page, the text's style, the model and the culture are kept for opening it as a template; a block uses none
		DesignDocument block = document with { Content = BlockSaving.Together(document, paths), Header = null, Footer = null, Title = name, Author = null, Subject = null };

		return new SavedBlock(name, block.ToTemplate());
	}

	/// <summary>
	/// Gives a block another name.
	/// </summary>
	/// <param name="block">The block.</param>
	/// <param name="name">The name.</param>
	/// <returns>The block with the name.</returns>
	public static SavedBlock Rename(SavedBlock block, string name)
	{
		ArgumentNullException.ThrowIfNull(block);

		return new SavedBlock(name, (DesignDocument.FromTemplate(block.Template) with { Title = name }).ToTemplate());
	}

	/// <summary>
	/// Makes a new element of a block, for a document. Where the document has a different font of the same name as one in
	/// the block, the element has the document's, as a document can't be saved with both.
	/// </summary>
	/// <param name="block">The block.</param>
	/// <param name="document">The document.</param>
	/// <returns>The element.</returns>
	public static DocumentElement Element(SavedBlock block, DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(block);
		ArgumentNullException.ThrowIfNull(document);

		// Only the content's fonts matter, not those of the template's own text style
		DesignDocument source = new DesignDocument { Page = block.Template.Page, Content = block.Template.Content };
		IReadOnlyList<FontFamily> families = DesignFonts.Families(document);

		// Looked up again each time, as changing one changes those that fall back to it
		foreach (string name in DesignFonts.Families(source).Select(family => family.Name).ToList())
		{
			if (DesignFonts.Families(source).FirstOrDefault(family => family.Name == name) is FontFamily own
				&& families.FirstOrDefault(family => family.Name == name) is FontFamily theirs
				&& !own.Equals(theirs) && !DesignFonts.IsPlain(own) && !DesignFonts.IsPlain(theirs))
			{
				source = DesignFonts.Replace(source, own, theirs);
			}
		}

		return ElementTree.Copy(source.Content);
	}

	/// <summary>
	/// Suggests a name for a block: its first words, or what its first element is.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements to be saved, in order.</param>
	/// <param name="taken">Gets whether a block has a name already.</param>
	/// <returns>A name no block has.</returns>
	public static string SuggestName(DesignDocument document, IReadOnlyList<ElementPath> paths, Func<string, bool> taken)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(taken);

		DocumentElement first = document.Get(Decorations.ElementOf(document, paths[0]));
		string name = paths.Select(path => BlockSaving.Words(document.Get(path))).FirstOrDefault(words => words.Length > 0) ?? ElementDisplay.Name(first);
		string suggested = name;

		for (int number = 2; taken(suggested); number++)
		{
			suggested = name + " " + number.ToString(System.Globalization.CultureInfo.CurrentCulture);
		}

		return suggested;
	}

	/// <summary>
	/// Gets the first words in an element, without placeholders, as a name.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>The words, or an empty string.</returns>
	private static string Words(DocumentElement element)
	{
		if (element is TextElement text)
		{
			string line = string.Concat(text.Runs.OfType<PlainTextRun>().Select(run => run.Text)).Split('\n').Select(part => part.Trim()).FirstOrDefault(part => part.Any(char.IsLetterOrDigit)) ?? string.Empty;
			line = line.TrimEnd(':', ',', ';', ' ');

			if (line.Length <= BlockSaving.SuggestedLength)
			{
				return line;
			}

			// Whole words, as many as fit
			int space = line.LastIndexOf(' ', BlockSaving.SuggestedLength);

			return space > 0 ? line[..space].TrimEnd() : line[..(char.IsHighSurrogate(line[BlockSaving.SuggestedLength - 1]) ? BlockSaving.SuggestedLength - 1 : BlockSaving.SuggestedLength)];
		}

		return ElementTree.Children(element).Select(BlockSaving.Words).FirstOrDefault(words => words.Length > 0) ?? string.Empty;
	}

	/// <summary>
	/// Makes one element of those to be saved: the only one, or a panel of them. Those in one panel keep its mode, its
	/// spacing, and their widths, or their places among each other; others are stacked, as they're read.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <returns>The element.</returns>
	private static DocumentElement Together(DesignDocument document, IReadOnlyList<ElementPath> paths)
	{
		List<ElementPath> units = paths.Select(path => EditCommands.Wrapped(document, path)).ToList();

		if (units.Count == 1)
		{
			return BlockSaving.Alone(document, units[0]);
		}

		if (units.Any(unit => unit.IsRoot || !unit.Parent().Equals(units[0].Parent())) || document.Get(units[0].Parent()) is not PanelElement panel)
		{
			return PanelElement.Stacked(units.Select(unit => BlockSaving.Alone(document, unit)), BlockSaving.Spacing);
		}

		List<PanelItem> items = units.Select(unit => panel.Items[unit.Indexes[^1]]).ToList();

		if (Panels.IsPlaced(panel) && items.Where(item => !item.Fill).ToList() is { Count: > 0 } placed)
		{
			// From the top left of them all, so there's no empty space there
			Length left = placed.Min(item => item.X ?? Length.Zero);
			Length top = placed.Min(item => item.Y ?? Length.Zero);
			items = items.Select(item => item.Fill ? item : item with { X = (item.X ?? Length.Zero) - left, Y = (item.Y ?? Length.Zero) - top }).ToList();
		}

		return new PanelElement { Mode = panel.Mode, Spacing = panel.Spacing, LineSpacing = panel.LineSpacing, Items = items };
	}

	/// <summary>
	/// Takes an element out of its panel, with the fixed width, and the height, it had there.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="unit">The element, with its decorations.</param>
	/// <returns>The element, in a size if it had one there.</returns>
	private static DocumentElement Alone(DesignDocument document, ElementPath unit)
	{
		DocumentElement element = document.Get(unit);

		if (unit.IsRoot || document.Get(unit.Parent()) is not PanelElement panel || panel.Items[unit.Indexes[^1]] is not { Fill: false } item)
		{
			return element;
		}

		Length? width = item.Width is { Sizing: ItemSizing.Fixed } own ? own.FixedWidth : null;

		if (width is null && item.Height is null)
		{
			return element;
		}

		DesignDocument alone = document with { Content = element };

		return Decorations.Set(alone, ElementPath.Root(DesignPart.Content), DecorationSlot.Size, decoration =>
		{
			SizeElement size = decoration as SizeElement ?? new SizeElement { Content = Decorations.Nothing };

			return size with { Width = size.Width ?? width, Height = size.Height ?? item.Height };
		}).Document.Content;
	}
}
