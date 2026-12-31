using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// The settings always in view: copies, pages, paper, orientation, colour and sides.
/// </summary>
internal sealed class MainOptions
{
	/// <summary>The most copies offered when the printer doesn't say.</summary>
	public const int UsualMaxCopies = 999;

	/// <summary>
	/// Initialises a new instance of the <see cref="MainOptions"/> class.
	/// </summary>
	/// <param name="setup">What the form is made from.</param>
	/// <param name="builder">Makes each setting.</param>
	public MainOptions(PrintFormSetup setup, FormBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(setup);
		ArgumentNullException.ThrowIfNull(builder);

		PrinterCapabilities printer = setup.Capabilities;
		PrintOptions start = setup.Start;
		int maxCopies = printer.MaxCopies ?? MainOptions.UsualMaxCopies;

		// Copies, collating, pages and orientation are offered whether or not the printer mentions them (D5). A printer that
		// makes no copies, as many that write files, has nothing to collate
		ListValues<bool> collate = new ListValues<bool>([], OptionNames.GetCollateName)
		{
			Usual = maxCopies > 1 ? [true, false] : [],
			DefaultLabel = DialogStrings.CollateDefault
		};

		ListValues<PageOrientation> orientations = new ListValues<PageOrientation>(printer.Orientations, OptionNames.GetName)
		{
			Usual = [PageOrientation.Portrait, PageOrientation.Landscape]
		};

		ListValues<ColorMode> colors = new ListValues<ColorMode>(printer.ColorModes, OptionNames.GetName)
		{
			PrinterDefault = printer.DefaultColorMode
		};

		ListValues<DuplexMode> sides = new ListValues<DuplexMode>(printer.DuplexModes, OptionNames.GetName)
		{
			PrinterDefault = printer.DefaultDuplexMode
		};

		this.Copies = builder.MakeNumber(PrintOptionKinds.Copies, maxCopies > 1, (1, maxCopies), start.Copies, unset: 1);
		this.Collate = builder.MakeList(PrintOptionKinds.Collate, collate, start.Collate);
		this.Pages = builder.MakePages();
		this.Paper = builder.MakePaper();
		this.Orientation = builder.MakeList(PrintOptionKinds.Orientation, orientations, ValueDefaults.NullIfDefault(start.Orientation));
		this.Color = builder.MakeList(PrintOptionKinds.ColorMode, colors, ValueDefaults.NullIfDefault(start.ColorMode));
		this.Sides = builder.MakeList(PrintOptionKinds.Duplex, sides, ValueDefaults.NullIfDefault(start.Duplex));
	}

	/// <summary>Gets the copies.</summary>
	public NumberOption Copies { get; }

	/// <summary>Gets whether copies are collated.</summary>
	public ListOption Collate { get; }

	/// <summary>Gets the pages to print.</summary>
	public PagesOption Pages { get; }

	/// <summary>Gets the paper size.</summary>
	public PaperOption Paper { get; }

	/// <summary>Gets the orientation.</summary>
	public ListOption Orientation { get; }

	/// <summary>Gets the colour mode.</summary>
	public ListOption Color { get; }

	/// <summary>Gets one or two sides.</summary>
	public ListOption Sides { get; }

	/// <summary>Gets all of them, in the order they are shown.</summary>
	public IReadOnlyList<FormOption> All
	{
		get
		{
			return [this.Copies, this.Collate, this.Pages, this.Paper, this.Orientation, this.Color, this.Sides];
		}
	}

	/// <summary>
	/// Puts the choices into a job's options.
	/// </summary>
	/// <param name="options">The options so far.</param>
	/// <returns>The options with these.</returns>
	public PrintOptions AddTo(PrintOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		return options with
		{
			Copies = this.Copies.Whole ?? PrintOptions.MinimumCopies,
			Collate = this.Collate.Value as bool?,
			PageRanges = this.Pages.Ranges,
			MediaSize = this.Paper.Size,
			Orientation = ValueDefaults.GetValueOr(this.Orientation.Value, PageOrientation.PrinterDefault),
			ColorMode = ValueDefaults.GetValueOr(this.Color.Value, ColorMode.PrinterDefault),
			Duplex = ValueDefaults.GetValueOr(this.Sides.Value, DuplexMode.PrinterDefault)
		};
	}
}
