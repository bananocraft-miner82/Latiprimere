using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The toolbox's ready-made blocks (ADR 0081 as amended on 2026-12-26, step 6): each a few ordinary elements that go
/// together, with sample text to type over or to drop a value from the model on. Once placed, nothing says it was a
/// block.
/// </summary>
internal static class Blocks
{
	/// <summary>The words that only show where something goes, which a value from the model takes the place of. A
	/// total's own label isn't one, as it's what the document says.</summary>
	private static readonly HashSet<string> Samples = new HashSet<string>(StringComparer.Ordinal)
	{
		DesignerStrings.SampleHeading,
		DesignerStrings.SampleLabel,
		DesignerStrings.SampleValue,
		DesignerStrings.SampleName,
		DesignerStrings.SampleStreet,
		DesignerStrings.SampleCity,
		DesignerStrings.SampleCountry,
		DesignerStrings.SampleAmount,
		DesignerStrings.SampleCompany,
		DesignerStrings.SampleCompanyAddress,
		DesignerStrings.SampleCompanyContact,
		DesignerStrings.SampleLeft,
		DesignerStrings.SampleRight,
		DesignerStrings.SampleSignature
	};

	/// <summary>
	/// Gets whether a kind of element is a block.
	/// </summary>
	/// <param name="kind">The kind.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsBlock(NewElementKind kind)
	{
		return kind >= NewElementKind.Heading;
	}

	/// <summary>
	/// Gets whether words are a block's sample text.
	/// </summary>
	/// <param name="text">The words.</param>
	/// <returns>Whether they are.</returns>
	public static bool IsSample(string text)
	{
		return Blocks.Samples.Contains(text);
	}

	/// <summary>
	/// Makes a block.
	/// </summary>
	/// <param name="kind">Which.</param>
	/// <param name="document">The document it's for, whose text style its bold and larger text starts from, and whose
	/// page a signature's line fits on; or <see langword="null"/>.</param>
	/// <returns>Its elements, in the one that holds them.</returns>
	public static DocumentElement Make(NewElementKind kind, DesignDocument? document)
	{
		TextStyle plain = document?.DefaultTextStyle ?? TextStyle.Default;
		TextStyle bold = plain with { IsBold = true };

		return kind switch
		{
			NewElementKind.Heading    => Blocks.Text(DesignerStrings.SampleHeading, Blocks.Larger(bold, 1.6)),
			NewElementKind.LabelValue => Blocks.Beside(
				Length.FromMillimeters(2),
				(ItemWidth.Relative(1), Blocks.Text(DesignerStrings.SampleLabel, bold)),
				(ItemWidth.Relative(3), Blocks.Text(DesignerStrings.SampleValue))),
			NewElementKind.Address    => PanelElement.Stacked(
			[
				Blocks.Text(DesignerStrings.SampleName),
				Blocks.Text(DesignerStrings.SampleStreet),
				Blocks.Text(DesignerStrings.SampleCity),
				Blocks.Text(DesignerStrings.SampleCountry)
			]),
			NewElementKind.Total      => new BorderElement
			{
				Thickness = new Edges(Length.Zero, Length.FromMillimeters(0.25), Length.Zero, Length.Zero),
				Content   = new PaddingElement
				{
					Padding = new Edges(Length.Zero, Length.FromMillimeters(1), Length.Zero, Length.FromMillimeters(1)),
					Content = Blocks.Beside(
						Length.FromMillimeters(4),
						(ItemWidth.Relative(3), Blocks.Text(DesignerStrings.BlockTotalLabel, bold, TextAlignment.Right)),
						(ItemWidth.Relative(1), Blocks.Text(DesignerStrings.SampleAmount, bold, TextAlignment.Right)))
				},
			},
			NewElementKind.Letterhead => Blocks.Beside(
				Length.FromMillimeters(5),
				(ItemWidth.Fixed(Length.FromMillimeters(30)), new ImageElement { ImagePlaceholder = Placeholder.For("Logo") }),
				(ItemWidth.Relative(1), PanelElement.Stacked(
				[
					Blocks.Text(DesignerStrings.SampleCompany, Blocks.Larger(bold, 1.4), TextAlignment.Right),
					Blocks.Text(DesignerStrings.SampleCompanyAddress, null, TextAlignment.Right),
					Blocks.Text(DesignerStrings.SampleCompanyContact, null, TextAlignment.Right)
				]))),
			NewElementKind.TwoColumns => Blocks.Beside(
				Length.FromMillimeters(5),
				(ItemWidth.Relative(1), PanelElement.Stacked([Blocks.Text(DesignerStrings.SampleLeft)], Length.FromMillimeters(2))),
				(ItemWidth.Relative(1), PanelElement.Stacked([Blocks.Text(DesignerStrings.SampleRight)], Length.FromMillimeters(2)))),
			NewElementKind.Signature  => new KeepTogetherElement
			{
				Content = new SizeElement
				{
					Width   = Length.FromMillimeters(Math.Min(70, document?.Page.ContentWidth.Millimeters ?? 70)),
					Content = PanelElement.Stacked(
					[
						new SpacerElement { Height = Length.FromMillimeters(15) },
						new LineElement { Thickness = Length.FromPoints(0.5) },
						Blocks.Text(DesignerStrings.SampleSignature)
					],
					Length.FromMillimeters(1)),
				},
			},
			_ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
		};
	}

	/// <summary>
	/// Makes a style larger, to a whole point.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <param name="by">How many times.</param>
	/// <returns>The style.</returns>
	private static TextStyle Larger(TextStyle style, double by)
	{
		return style with { Size = Math.Round(style.Size * by) };
	}

	/// <summary>
	/// Makes text of one run.
	/// </summary>
	/// <param name="text">The words.</param>
	/// <param name="style">Their style, or <see langword="null"/> for the document's.</param>
	/// <param name="alignment">Its alignment.</param>
	/// <returns>The element.</returns>
	private static TextElement Text(string text, TextStyle? style = null, TextAlignment alignment = TextAlignment.Left)
	{
		return new TextElement { Runs = [new PlainTextRun { Text = text, Style = style }], Alignment = alignment };
	}

	/// <summary>
	/// Puts elements beside each other.
	/// </summary>
	/// <param name="spacing">The space between them.</param>
	/// <param name="items">Each one's width, and what it is.</param>
	/// <returns>The panel.</returns>
	private static PanelElement Beside(Length spacing, params (ItemWidth Width, DocumentElement Content)[] items)
	{
		return new PanelElement
		{
			Mode    = PanelMode.StackHorizontally,
			Spacing = spacing,
			Items   = items.Select(item => new PanelItem { Width = item.Width, Content = item.Content }).ToList()
		};
	}
}
