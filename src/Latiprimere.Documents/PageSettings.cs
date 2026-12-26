using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents;

/// <summary>
/// A document's page: the paper, which way round it is, and its margins, which every page of the document shares
/// (ADR 0078, D2).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ForPrinter"/> takes the margins the printer can't print in from its capabilities, and keeps the
/// document's margins at least that wide, so nothing falls where the printer can't reach. <see cref="For"/> is for a
/// document not made for one printer, such as a PDF to e-mail. <see cref="ForRoll"/> is for a receipt or a label on a
/// roll, whose pages are as long as what is on them.
/// </para>
/// <para>
/// Settings are immutable: each <c>With…</c> method gives new settings.
/// </para>
/// </remarks>
public sealed class PageSettings
{
	/// <summary>The margins a document has unless it asks for others: 10 mm, or the printer's, if wider.</summary>
	private static readonly Length DefaultMargin = Length.FromMillimeters(10);

	/// <summary>The margins assumed where the printer doesn't say: 5 mm, as most printers manage.</summary>
	private static readonly Length UnknownPrinterMargin = Length.FromMillimeters(5);

	/// <summary>The longest page of a roll, in millimetres: 200 inches, the longest page PDF readers commonly take.</summary>
	internal const double LongestRollPage = 5080;

	/// <summary>The margins a page of a roll has unless it asks for others: 5 mm.</summary>
	private static readonly Length DefaultRollMargin = Length.FromMillimeters(5);

	/// <summary>The printer's margins, in portrait, before the page is turned.</summary>
	private readonly Edges printerMargins;

	/// <summary>Whether the printer can print to the paper's edge.</summary>
	private readonly bool canPrintBorderless;

	/// <summary>
	/// Initialises a new instance of the <see cref="PageSettings"/> class.
	/// </summary>
	/// <param name="size">The paper.</param>
	/// <param name="isLandscape">Whether the page is turned.</param>
	/// <param name="margins">The margins.</param>
	/// <param name="printerMargins">The printer's margins, in portrait.</param>
	/// <param name="canPrintBorderless">Whether the printer can print to the edge.</param>
	/// <param name="isBorderless">Whether the page is to be printed to the edge.</param>
	private PageSettings(MediaSize size, bool isLandscape, Edges margins, Edges printerMargins, bool canPrintBorderless, bool isBorderless)
	{
		this.Size = size;
		this.IsLandscape = isLandscape;
		this.Margins = margins;
		this.printerMargins = printerMargins;
		this.canPrintBorderless = canPrintBorderless;
		this.IsBorderless = isBorderless;
	}

	/// <summary>
	/// Gets the paper. For a roll, it is as long as a page may be, 5,080 mm; each page is only as long as what is on it.
	/// </summary>
	public MediaSize Size { get; }

	/// <summary>
	/// Gets whether the paper is a roll, as <see cref="ForRoll"/> makes it: each page as long as its header, content,
	/// footer and margins.
	/// </summary>
	public bool IsRoll { get; private init; }

	/// <summary>
	/// Gets the printer's margins, in portrait, before the page is turned, which a template saves.
	/// </summary>
	internal Edges PrinterMargins
	{
		get
		{
			return this.printerMargins;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the printer can print to the paper's edge, which a template saves.
	/// </summary>
	internal bool CanPrintBorderless
	{
		get
		{
			return this.canPrintBorderless;
		}
	}

	/// <summary>
	/// Gets whether the page is turned, its long side across.
	/// </summary>
	public bool IsLandscape { get; }

	/// <summary>
	/// Gets the margins, as the page is read: in landscape, the left is the left of the turned page.
	/// </summary>
	public Edges Margins { get; }

	/// <summary>
	/// Gets whether the page is printed to the paper's edge, as <see cref="Borderless"/> chose. Print it with
	/// <c>PrintOptions.Borderless</c> on.
	/// </summary>
	public bool IsBorderless { get; }

	/// <summary>
	/// Gets the least each margin may be: the printer's margins, as the page is read, or zero for a borderless page or
	/// one not made for a printer. In landscape each side takes the widest of the printer's four, as printers turn
	/// pages either way.
	/// </summary>
	public Edges MinimumMargins
	{
		get
		{
			if (this.IsBorderless)
			{
				return Edges.Zero;
			}

			if (!this.IsLandscape)
			{
				return this.printerMargins;
			}

			Length widest = Length.Max(Length.Max(this.printerMargins.Left, this.printerMargins.Right), Length.Max(this.printerMargins.Top, this.printerMargins.Bottom));

			return Edges.All(widest);
		}
	}

	/// <summary>
	/// Gets the page's width, as it is read.
	/// </summary>
	public Length Width
	{
		get
		{
			return Length.FromMillimeters(this.IsLandscape ? this.Size.HeightMillimeters : this.Size.WidthMillimeters);
		}
	}

	/// <summary>
	/// Gets the page's height, as it is read, or for a roll the longest a page may be.
	/// </summary>
	public Length Height
	{
		get
		{
			return Length.FromMillimeters(this.IsLandscape ? this.Size.WidthMillimeters : this.Size.HeightMillimeters);
		}
	}

	/// <summary>
	/// Gets the width between the margins.
	/// </summary>
	public Length ContentWidth
	{
		get
		{
			return this.Width - this.Margins.Horizontal;
		}
	}

	/// <summary>
	/// Gets the height between the margins, or for a roll the most there may be.
	/// </summary>
	public Length ContentHeight
	{
		get
		{
			return this.Height - this.Margins.Vertical;
		}
	}

	/// <summary>
	/// Makes settings for a paper size, not for a particular printer: portrait, with 10 mm margins, and any margins
	/// allowed.
	/// </summary>
	/// <param name="size">The paper.</param>
	/// <returns>The settings.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="size"/> is <see langword="null"/>.</exception>
	public static PageSettings For(MediaSize size)
	{
		ArgumentNullException.ThrowIfNull(size);

		return PageSettings.Checked(new PageSettings(size, false, Edges.All(PageSettings.DefaultMargin), Edges.Zero, true, false));
	}

	/// <summary>
	/// Makes settings for a paper size on a printer: portrait, with 10 mm margins, widened to the printer's where it
	/// can't print that close to the edge. Where the printer doesn't list its margins for the size, 5 mm is assumed.
	/// </summary>
	/// <param name="capabilities">The printer's capabilities.</param>
	/// <param name="size">The paper.</param>
	/// <returns>The settings.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="capabilities"/> or <paramref name="size"/> is
	/// <see langword="null"/>.</exception>
	public static PageSettings ForPrinter(PrinterCapabilities capabilities, MediaSize size)
	{
		ArgumentNullException.ThrowIfNull(capabilities);
		ArgumentNullException.ThrowIfNull(size);

		PrintableArea? area = capabilities.FindPrintableArea(size);
		Edges printer = area is null
			? Edges.All(PageSettings.UnknownPrinterMargin)
			: new Edges(Length.FromMillimeters(area.Margins.LeftMillimeters), Length.FromMillimeters(area.Margins.TopMillimeters), Length.FromMillimeters(area.Margins.RightMillimeters), Length.FromMillimeters(area.Margins.BottomMillimeters));
		Edges margins = new Edges
		(
			Length.Max(PageSettings.DefaultMargin, printer.Left),
			Length.Max(PageSettings.DefaultMargin, printer.Top),
			Length.Max(PageSettings.DefaultMargin, printer.Right),
			Length.Max(PageSettings.DefaultMargin, printer.Bottom)
		);

		return PageSettings.Checked(new PageSettings(size, false, margins, printer, area?.CanPrintBorderless ?? false, false));
	}

	/// <summary>
	/// Makes settings for paper on a roll, such as a receipt printer's: each page as long as its header, content, footer
	/// and margins, with 5 mm margins, and any margins allowed. The document is one page, unless it has a page break or
	/// is longer than 5,080 mm, when it goes on on another.
	/// </summary>
	/// <remarks>
	/// A receipt printer prints less than its paper's width: often 72 mm of 80 mm paper, and 48 mm of 58 mm. Keep the
	/// side margins at least as wide as what it leaves, 4 or 5 mm on each side for those.
	/// </remarks>
	/// <param name="width">The paper's width, such as 80 mm.</param>
	/// <returns>The settings.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> leaves no room between the
	/// margins.</exception>
	public static PageSettings ForRoll(Length width)
	{
		if (width.Points <= PageSettings.DefaultRollMargin.Points * 2)
		{
			throw new ArgumentOutOfRangeException(nameof(width), width, ExceptionMessages.FormatPageRollTooNarrow(width, PageSettings.DefaultRollMargin * 2));
		}

		MediaSize size = MediaSize.Custom(width.Millimeters, PageSettings.LongestRollPage);

		return PageSettings.Checked(new PageSettings(size, false, Edges.All(PageSettings.DefaultRollMargin), Edges.Zero, true, false) { IsRoll = true });
	}

	/// <summary>
	/// Gives settings with other margins.
	/// </summary>
	/// <param name="margins">The margins, as the page is read.</param>
	/// <returns>The settings.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A margin is narrower than <see cref="MinimumMargins"/>, or the
	/// margins leave no room on the page.</exception>
	public PageSettings WithMargins(Edges margins)
	{
		return PageSettings.Checked(new PageSettings(this.Size, this.IsLandscape, margins, this.printerMargins, this.canPrintBorderless, this.IsBorderless) { IsRoll = this.IsRoll });
	}

	/// <summary>
	/// Gives settings with the same margin on every side.
	/// </summary>
	/// <param name="margin">The margin.</param>
	/// <returns>The settings.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The margin is narrower than <see cref="MinimumMargins"/>, or
	/// leaves no room on the page.</exception>
	public PageSettings WithMargins(Length margin)
	{
		return this.WithMargins(Edges.All(margin));
	}

	/// <summary>
	/// Gives settings for the page turned, its long side across. Margins narrower than the printer's are widened to
	/// them.
	/// </summary>
	/// <returns>The settings.</returns>
	/// <exception cref="InvalidOperationException">The paper is a roll, whose pages can't be turned.</exception>
	public PageSettings Landscape()
	{
		if (this.IsRoll)
		{
			throw new InvalidOperationException(ExceptionMessages.PageRollLandscape);
		}

		return this.Turned(true);
	}

	/// <summary>
	/// Gives settings for the page upright, its short side across. Margins narrower than the printer's are widened to
	/// them.
	/// </summary>
	/// <returns>The settings.</returns>
	public PageSettings Portrait()
	{
		return this.Turned(false);
	}

	/// <summary>
	/// Gives settings for a page printed to the paper's edge, with no margins. Print it with
	/// <c>PrintOptions.Borderless</c> on. Margins can be given again with <see cref="WithMargins(Edges)"/>, now of
	/// any width.
	/// </summary>
	/// <returns>The settings.</returns>
	/// <exception cref="InvalidOperationException">The settings are for a printer that doesn't list borderless
	/// printing for the paper.</exception>
	public PageSettings Borderless()
	{
		if (!this.canPrintBorderless)
		{
			throw new InvalidOperationException(ExceptionMessages.FormatPageBorderlessUnsupported(this.Size.DisplayName));
		}

		return new PageSettings(this.Size, this.IsLandscape, Edges.Zero, this.printerMargins, true, true) { IsRoll = this.IsRoll };
	}

	/// <summary>
	/// Gives the settings turned one way or the other.
	/// </summary>
	/// <param name="isLandscape">Whether the page is to be turned.</param>
	/// <returns>The settings.</returns>
	private PageSettings Turned(bool isLandscape)
	{
		PageSettings turned = new PageSettings(this.Size, isLandscape, this.Margins, this.printerMargins, this.canPrintBorderless, this.IsBorderless);
		Edges minimum = turned.MinimumMargins;
		Edges margins = new Edges
		(
			Length.Max(this.Margins.Left, minimum.Left),
			Length.Max(this.Margins.Top, minimum.Top),
			Length.Max(this.Margins.Right, minimum.Right),
			Length.Max(this.Margins.Bottom, minimum.Bottom)
		);

		return PageSettings.Checked(new PageSettings(this.Size, isLandscape, margins, this.printerMargins, this.canPrintBorderless, this.IsBorderless) { IsRoll = this.IsRoll });
	}

	/// <summary>
	/// Makes settings again from what a template saved, checked as when they were made (ADR 0079, T2).
	/// </summary>
	/// <param name="size">The paper.</param>
	/// <param name="isLandscape">Whether the page is turned.</param>
	/// <param name="margins">The margins.</param>
	/// <param name="printerMargins">The printer's margins, in portrait.</param>
	/// <param name="canPrintBorderless">Whether the printer can print to the edge.</param>
	/// <param name="isBorderless">Whether the page is printed to the edge, which only a printer that can may be.</param>
	/// <param name="isRoll">Whether the paper is a roll.</param>
	/// <returns>The settings.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A margin is narrower than the printer's, or the margins leave
	/// no room.</exception>
	internal static PageSettings Restore(MediaSize size, bool isLandscape, Edges margins, Edges printerMargins, bool canPrintBorderless, bool isBorderless, bool isRoll)
	{
		if (isRoll && isLandscape)
		{
			throw new ArgumentException(ExceptionMessages.PageRollLandscape, nameof(isLandscape));
		}

		if (isRoll && Math.Abs(size.HeightMillimeters - PageSettings.LongestRollPage) > 0.005)
		{
			throw new ArgumentException(ExceptionMessages.FormatPageRollHeight(size.HeightMillimeters, PageSettings.LongestRollPage), nameof(size));
		}

		return PageSettings.Checked(new PageSettings(size, isLandscape, margins, printerMargins, canPrintBorderless, isBorderless && canPrintBorderless) { IsRoll = isRoll });
	}

	/// <summary>
	/// Checks settings: each margin at least the least allowed, and room left on the page.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <returns>The settings.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A margin is narrower than the printer's, or the margins leave
	/// no room.</exception>
	private static PageSettings Checked(PageSettings settings)
	{
		Edges margins = settings.Margins;
		Edges minimum = settings.MinimumMargins;

		foreach ((string side, Length margin, Length least) in new[] { ("left", margins.Left, minimum.Left), ("top", margins.Top, minimum.Top), ("right", margins.Right, minimum.Right), ("bottom", margins.Bottom, minimum.Bottom) })
		{
			// A millionth of a point's leeway, for millimetres turned into points and back
			if (margin.Points < least.Points - 1e-6 || margin.Points < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(settings), ExceptionMessages.FormatPageMarginTooNarrow(side, margin, Length.Max(least, Length.Zero)));
			}
		}

		if (settings.ContentWidth.Points <= 0 || settings.ContentHeight.Points <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(settings), ExceptionMessages.FormatPageMarginsTooWide(settings.ContentWidth, settings.ContentHeight));
		}

		return settings;
	}
}
