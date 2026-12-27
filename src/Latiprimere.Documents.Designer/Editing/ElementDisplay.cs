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
	/// <returns>Its kind's name, such as "Text", with a panel's mode, such as "Panel, stacked vertically".</returns>
	public static string Name(DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(element);

		return element switch
		{
			PanelElement panel      => DesignerStrings.FormatPanelName(ElementDisplay.Mode(panel)),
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
	/// Gets how a panel places its items, as it reads after its name.
	/// </summary>
	/// <param name="panel">The panel.</param>
	/// <returns>The words, such as "stacked vertically".</returns>
	public static string Mode(PanelElement panel)
	{
		ArgumentNullException.ThrowIfNull(panel);

		return panel.Mode switch
		{
			PanelMode.StackHorizontally => DesignerStrings.PanelStackedHorizontally,
			PanelMode.Absolute          => DesignerStrings.PanelAbsolute,
			PanelMode.FlowHorizontally  => DesignerStrings.PanelFlowingHorizontally,
			PanelMode.FlowVertically    => DesignerStrings.PanelFlowingVertically,
			_                           => DesignerStrings.PanelStackedVertically,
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
			TextElement text       => ElementDisplay.Shorten(TextRuns.Format(text.Runs).ReplaceLineEndings(" ")),
			BarcodeElement barcode => DesignerStrings.FormatBarcodeSummary(EnumChoices.Name(barcode.Kind), ElementDisplay.Shorten(TextRuns.FormatSingle(barcode.Data, barcode.DataPlaceholder))),
			ImageElement image     => image.ImagePlaceholder is Placeholder placeholder
				? placeholder.ToString()
				: image.Image is DocumentImage picture ? DesignerStrings.FormatImageSummary(picture.PixelWidth, picture.PixelHeight) : string.Empty,
			PanelElement panel     => ElementDisplay.Count(panel.Items.Count),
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
	/// Names a table's row by its section and its number in it.
	/// </summary>
	/// <param name="section">The section.</param>
	/// <param name="row">Its index in the section.</param>
	/// <returns>The name, such as "Header row 1".</returns>
	public static string RowName(TableSection section, int row)
	{
		return section switch
		{
			TableSection.Header => DesignerStrings.FormatTableHeaderRow(row + 1),
			TableSection.Footer => DesignerStrings.FormatTableFooterRow(row + 1),
			_                   => DesignerStrings.FormatTableRow(row + 1),
		};
	}

	/// <summary>
	/// Says how wide a table's column is, and its alignment.
	/// </summary>
	/// <param name="column">The column.</param>
	/// <returns>The words.</returns>
	public static string Column(TableColumn column)
	{
		ArgumentNullException.ThrowIfNull(column);

		string width = column.Width.Sizing switch
		{
			ItemSizing.Fixed => DesignerStrings.FormatOnThePageWidth(PropertyValues.FormatLength(column.Width.FixedWidth)),
			ItemSizing.Auto  => DesignerStrings.SlotFitContent,
			_                => DesignerStrings.FormatColumnShare(PropertyValues.FormatNumber(column.Width.Share)),
		};

		return column.Alignment is HorizontalAlignment alignment ? width + " · " + EnumChoices.Name(alignment) : width;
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
