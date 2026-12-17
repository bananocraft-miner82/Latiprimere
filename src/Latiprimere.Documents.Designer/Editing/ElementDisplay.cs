using System.Globalization;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What the outline shows for an element: its kind's name, and a short summary of what it holds.
/// </summary>
internal static class ElementDisplay
{
	/// <summary>The most characters of text a summary shows before it's shortened.</summary>
	private const int SummaryLength = 40;

	/// <summary>
	/// Gets the name of an element's kind.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Its kind's name, such as "Text" or "Column".</returns>
	public static string Name(DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(element);

		return element switch
		{
			ColumnElement           => DesignerStrings.ElementColumn,
			RowElement              => DesignerStrings.ElementRow,
			LayersElement           => DesignerStrings.ElementLayers,
			AbsoluteElement         => DesignerStrings.ElementAbsolute,
			TableElement            => DesignerStrings.ElementTable,
			TextElement             => DesignerStrings.ElementText,
			ImageElement            => DesignerStrings.ElementImage,
			BarcodeElement          => DesignerStrings.ElementBarcode,
			LineElement             => DesignerStrings.ElementLine,
			BoxElement              => DesignerStrings.ElementBox,
			EllipseElement          => DesignerStrings.ElementEllipse,
			SpacerElement           => DesignerStrings.ElementSpacer,
			PageBreakElement        => DesignerStrings.ElementPageBreak,
			PaddingElement          => DesignerStrings.ElementPadding,
			BorderElement           => DesignerStrings.ElementBorder,
			BackgroundElement       => DesignerStrings.ElementBackground,
			SizeElement             => DesignerStrings.ElementSize,
			AlignElement            => DesignerStrings.ElementAlign,
			KeepTogetherElement     => DesignerStrings.ElementKeepTogether,
			ShowOnceElement         => DesignerStrings.ElementShowOnce,
			DefaultTextStyleElement => DesignerStrings.ElementDefaultTextStyle,
			_                       => element.GetType().Name,
		};
	}

	/// <summary>
	/// Gets a short summary of what an element holds, such as the start of its text.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>The summary, or an empty string if it has nothing to say.</returns>
	public static string Summary(DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(element);

		string summary = element switch
		{
			TextElement text       => ElementDisplay.Shorten(TextRuns.Format(text.Runs).Replace('\n', ' ')),
			BarcodeElement barcode => DesignerStrings.FormatBarcodeSummary(EnumChoices.Name(barcode.Kind), ElementDisplay.Shorten(TextRuns.FormatSingle(barcode.Data, barcode.DataPlaceholder))),
			ImageElement image     => image.ImagePlaceholder is Placeholder placeholder
				? placeholder.ToString()
				: image.Image is DocumentImage picture ? DesignerStrings.FormatImageSummary(picture.PixelWidth, picture.PixelHeight) : string.Empty,
			ColumnElement column   => ElementDisplay.Count(column.Children.Count),
			RowElement row         => ElementDisplay.Count(row.Items.Count),
			LayersElement layers   => ElementDisplay.Count(layers.Layers.Count),
			AbsoluteElement items  => ElementDisplay.Count(items.Items.Count),
			TableElement table     => DesignerStrings.FormatTableSummary(table.Columns.Count, table.Header.Count + table.Rows.Count + table.Footer.Count),
			_                      => string.Empty,
		};

		string? data = ElementDisplay.Data(element.Repeat, element.When, element.Unless);

		return data is null ? summary : (summary.Length == 0 ? data : summary + " · " + data);
	}

	/// <summary>
	/// Describes what an element or a row is repeated over and shown when, for the outline.
	/// </summary>
	/// <param name="repeat">The collection it repeats over, or <see langword="null"/>.</param>
	/// <param name="when">The value it's shown when, or <see langword="null"/>.</param>
	/// <param name="unless">The value it's hidden when, or <see langword="null"/>.</param>
	/// <returns>The description, or <see langword="null"/> if it has none of them.</returns>
	public static string? Data(string? repeat, string? when, string? unless)
	{
		List<string> parts = new List<string>();

		if (repeat is not null)
		{
			parts.Add(DesignerStrings.FormatRepeatSummary(repeat));
		}

		if (when is not null)
		{
			parts.Add(DesignerStrings.FormatWhenSummary(when));
		}

		if (unless is not null)
		{
			parts.Add(DesignerStrings.FormatUnlessSummary(unless));
		}

		return parts.Count == 0 ? null : string.Join(" · ", parts);
	}

	/// <summary>
	/// Describes how many children a container has.
	/// </summary>
	/// <param name="count">How many.</param>
	/// <returns>The description.</returns>
	private static string Count(int count)
	{
		return count == 1 ? DesignerStrings.OneItem : DesignerStrings.FormatItems(count.ToString(CultureInfo.CurrentCulture));
	}

	/// <summary>
	/// Shortens text for a summary.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>It, or its start with an ellipsis.</returns>
	private static string Shorten(string text)
	{
		return text.Length <= ElementDisplay.SummaryLength ? text : text[..ElementDisplay.SummaryLength] + "…";
	}
}
