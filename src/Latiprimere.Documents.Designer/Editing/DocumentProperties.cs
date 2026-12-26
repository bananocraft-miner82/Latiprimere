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
	/// Gets the widths of the rolls offered, in millimetres: the two receipt printers take, and shipping labels'.
	/// </summary>
	public static IReadOnlyList<double> RollWidths { get; } = [80, 58, 102];

	/// <summary>
	/// Gets a page's paper as it's shown: the size's name, or a roll's width.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The name.</returns>
	public static string PaperName(PageSettings page)
	{
		ArgumentNullException.ThrowIfNull(page);

		return page.IsRoll ? DesignerStrings.FormatPaperRoll(PropertyValues.FormatLength(page.Width)) : page.Size.DisplayName;
	}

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
		List<PageSettings> papers = DocumentProperties.PaperSizes.Select(PageSettings.For).ToList();
		papers.AddRange(DocumentProperties.RollWidths.Select(width => PageSettings.ForRoll(Length.FromMillimeters(width))));

		if (!papers.Any(paper => DocumentProperties.IsSamePaper(paper, document.Page)))
		{
			papers.Insert(0, document.Page);
		}

		// A roll's page has no landscape, and its width may be any
		DesignProperty shape = document.Page.IsRoll
			? new TextDesignProperty(
				page,
				DesignerStrings.PropertyRollWidth,
				DesignerStrings.HintLength,
				d => PropertyValues.FormatLength(d.Page.Width),
				(d, text) => d with { Page = DocumentProperties.Page(PageSettings.ForRoll(PropertyValues.ParseLength(text)), d.Page) })
			{
				Input = new NumberInput { Unit = DesignerStrings.UnitMillimetres, IsLength = true, Least = 0, IsLeastExcluded = true, Step = 1, FineStep = 0.1 },
			}
			: new BooleanDesignProperty(
				page,
				DesignerStrings.PropertyLandscape,
				d => d.Page.IsLandscape,
				(d, value) => d with { Page = value ? d.Page.Landscape() : d.Page.Portrait() });

		List<DesignProperty> properties =
		[
			new ChoiceDesignProperty(
				page,
				DesignerStrings.PropertyPaper,
				papers.Select(DocumentProperties.PaperName).ToArray(),
				d => papers.FindIndex(paper => DocumentProperties.IsSamePaper(paper, d.Page)),
				(d, index) => d with { Page = DocumentProperties.Page(DocumentProperties.New(papers[index]), d.Page) }),
			shape,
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
	/// Makes page settings for another paper, turned, with margins and printed to the edge as before. Margins that were
	/// the paper's own to start with become the new one's, as a roll's are smaller. A printer's smallest margins, which
	/// the settings had if they were made for a printer, aren't kept.
	/// </summary>
	/// <param name="paper">The paper, as it is to start with.</param>
	/// <param name="before">The page before.</param>
	/// <returns>The settings.</returns>
	private static PageSettings Page(PageSettings paper, PageSettings before)
	{
		PageSettings page = before.IsLandscape && !paper.IsRoll ? paper.Landscape() : paper;

		if (before.IsBorderless)
		{
			return page.Borderless();
		}

		bool isUnchanged = before.IsRoll != paper.IsRoll && before.Margins == DocumentProperties.New(before).Margins;

		return isUnchanged ? page : page.WithMargins(before.Margins);
	}

	/// <summary>
	/// Makes the settings a page's paper starts with, upright.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The settings.</returns>
	private static PageSettings New(PageSettings page)
	{
		return page.IsRoll ? PageSettings.ForRoll(page.Width) : PageSettings.For(page.Size);
	}

	/// <summary>
	/// Gets whether two pages are on the same paper, whatever their margins.
	/// </summary>
	/// <param name="one">One.</param>
	/// <param name="other">The other.</param>
	/// <returns><see langword="true"/> if they are.</returns>
	private static bool IsSamePaper(PageSettings one, PageSettings other)
	{
		return one.IsRoll == other.IsRoll && (one.IsRoll ? one.Size.WidthMillimeters == other.Size.WidthMillimeters : one.Size.Name == other.Size.Name);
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
