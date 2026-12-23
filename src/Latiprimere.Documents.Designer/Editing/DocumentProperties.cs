using System.Globalization;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The document's own properties, shown when the outline's document is chosen (ADR 0081, D8): its page, its title,
/// author and subject, the culture its values are formatted in, its model, and its default text style.
/// </summary>
internal static class DocumentProperties
{
	/// <summary>
	/// Gets the paper sizes offered, the ones built into <see cref="MediaSize"/>.
	/// </summary>
	public static IReadOnlyList<MediaSize> PaperSizes { get; } =
	[
		MediaSize.A3,
		MediaSize.A4,
		MediaSize.A5,
		MediaSize.A6,
		MediaSize.Letter,
		MediaSize.Legal,
		MediaSize.Tabloid,
		MediaSize.Executive,
		MediaSize.EnvelopeDL,
		MediaSize.EnvelopeC5,
		MediaSize.Envelope10,
		MediaSize.Photo4x6,
		MediaSize.Photo5x7,
	];

	/// <summary>
	/// Gets the document's properties.
	/// </summary>
	/// <param name="document">The document, whose paper is offered among the sizes if it isn't a built-in one.</param>
	/// <returns>Its properties, in the order shown.</returns>
	public static IReadOnlyList<DesignProperty> For(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		string page = DesignerStrings.GroupPage;
		string details = DesignerStrings.GroupDocument;
		List<MediaSize> sizes = DocumentProperties.PaperSizes.ToList();

		if (!sizes.Any(size => size.Name == document.Page.Size.Name))
		{
			sizes.Insert(0, document.Page.Size);
		}

		List<DesignProperty> properties =
		[
			new ChoiceDesignProperty(
				page,
				DesignerStrings.PropertyPaper,
				sizes.Select(size => size.DisplayName).ToArray(),
				d => sizes.FindIndex(size => size.Name == d.Page.Size.Name),
				(d, index) => d with { Page = DocumentProperties.Page(sizes[index], d.Page.IsLandscape, d.Page.Margins, d.Page.IsBorderless) }),
			new BooleanDesignProperty(
				page,
				DesignerStrings.PropertyLandscape,
				d => d.Page.IsLandscape,
				(d, value) => d with { Page = value ? d.Page.Landscape() : d.Page.Portrait() }),
			new TextDesignProperty(
				page,
				DesignerStrings.PropertyMargins,
				DesignerStrings.HintEdges,
				d => PropertyValues.FormatEdges(d.Page.Margins),
				(d, text) => d with { Page = d.Page.WithMargins(PropertyValues.ParseEdges(text)) })
			{
				Input = new EdgesInput(),
			},
			new TextDesignProperty(details, DesignerStrings.PropertyTitle, null, d => PropertyValues.FormatOptionalText(d.Title), (d, text) => d with { Title = PropertyValues.ParseOptionalText(text) }),
			new TextDesignProperty(details, DesignerStrings.PropertyAuthor, null, d => PropertyValues.FormatOptionalText(d.Author), (d, text) => d with { Author = PropertyValues.ParseOptionalText(text) }),
			new TextDesignProperty(details, DesignerStrings.PropertySubject, null, d => PropertyValues.FormatOptionalText(d.Subject), (d, text) => d with { Subject = PropertyValues.ParseOptionalText(text) }),
			new TextDesignProperty(
				details,
				DesignerStrings.PropertyCulture,
				DesignerStrings.HintCulture,
				d => d.Culture.Name,
				(d, text) => d with { Culture = DocumentProperties.Culture(text) }),
			new TextDesignProperty(details, DesignerStrings.PropertyModel, DesignerStrings.HintModel, d => d.ModelName ?? DesignerStrings.ModelNone, null),
		];

		properties.AddRange(TextStyleProperties.For(
			DesignerStrings.GroupDefaultTextStyle,
			d => d.DefaultTextStyle,
			(d, change) => d with { DefaultTextStyle = change(d.DefaultTextStyle) }));

		return properties;
	}

	/// <summary>
	/// Makes page settings for another paper, turned, with margins and printed to the edge as before. A printer's
	/// smallest margins, which the settings had if they were made for a printer, aren't kept.
	/// </summary>
	/// <param name="size">The paper.</param>
	/// <param name="isLandscape">Whether it's turned to landscape.</param>
	/// <param name="margins">The margins, as the page is turned.</param>
	/// <param name="isBorderless">Whether it's printed to the edge.</param>
	/// <returns>The settings.</returns>
	private static PageSettings Page(MediaSize size, bool isLandscape, Edges margins, bool isBorderless)
	{
		PageSettings page = PageSettings.For(size);
		page = isLandscape ? page.Landscape() : page;

		return isBorderless ? page.Borderless() : page.WithMargins(margins);
	}

	/// <summary>
	/// Reads a culture's name.
	/// </summary>
	/// <param name="text">The name, such as <c>en-GB</c>, or nothing for the invariant culture.</param>
	/// <returns>The culture.</returns>
	/// <exception cref="CultureNotFoundException">There is no culture of that name.</exception>
	private static CultureInfo Culture(string text)
	{
		string name = text.Trim();

		return name.Length == 0 ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(name, predefinedOnly: true);
	}
}
