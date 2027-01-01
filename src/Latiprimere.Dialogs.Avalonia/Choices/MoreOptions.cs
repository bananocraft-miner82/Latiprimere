using System.Globalization;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// The settings under More settings: where the paper comes from and goes, how the pages are placed and how finely they
/// are printed.
/// </summary>
internal sealed class MoreOptions
{
	/// <summary>
	/// Initialises a new instance of the <see cref="MoreOptions"/> class.
	/// </summary>
	/// <param name="setup">What the form is made from.</param>
	/// <param name="builder">Makes each setting.</param>
	public MoreOptions(PrintFormSetup setup, FormBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(setup);
		ArgumentNullException.ThrowIfNull(builder);

		PrinterCapabilities printer = setup.Capabilities;
		PrintOptions start = setup.Start;

		// Trays, paper types and output trays are told apart by the printer's own IDs
		ListValues<InputTray> trays = new ListValues<InputTray>(printer.InputTrays, tray => tray.Name) { Key = tray => tray.Id };
		ListValues<MediaType> types = new ListValues<MediaType>(printer.MediaTypes, type => type.Name) { Key = type => type.Id };
		ListValues<OutputBin> bins = new ListValues<OutputBin>(printer.OutputBins, bin => bin.Name) { Key = bin => bin.Id };

		ListValues<PrintQuality> qualities = new ListValues<PrintQuality>(printer.PrintQualities, OptionNames.GetName)
		{
			PrinterDefault = printer.DefaultPrintQuality
		};

		ListValues<PrintResolution> resolutions = new ListValues<PrintResolution>(printer.Resolutions, OptionNames.GetName)
		{
			PrinterDefault = printer.DefaultResolution
		};

		ListValues<ScalingMode> scalings = new ListValues<ScalingMode>([], OptionNames.GetName)
		{
			Usual = [ScalingMode.Fit, ScalingMode.Fill, ScalingMode.None]
		};

		int? pagesPerSheet = start.PagesPerSheet > 1 ? start.PagesPerSheet : null;
		bool? takesBooklets = MoreOptions.IsBookletRuledOut(setup) ? false : printer.SupportsBooklet;

		this.Tray = builder.MakeList(PrintOptionKinds.InputTray, trays, start.InputTray);
		this.PaperType = builder.MakeList(PrintOptionKinds.MediaType, types, start.MediaType);
		this.Quality = builder.MakeList(PrintOptionKinds.Quality, qualities, ValueDefaults.NullIfDefault(start.Quality));
		this.Resolution = builder.MakeList(PrintOptionKinds.Resolution, resolutions, start.Resolution);
		this.PagesPerSheet = builder.MakeList(PrintOptionKinds.PagesPerSheet, MoreOptions.ListPagesPerSheet(setup), pagesPerSheet);
		this.Booklet = builder.MakeFlag(PrintOptionKinds.Booklet, takesBooklets, start.Booklet);
		this.Borderless = builder.MakeFlag(PrintOptionKinds.Borderless, true, start.Borderless);
		this.Scaling = builder.MakeList(PrintOptionKinds.Scaling, scalings, ValueDefaults.NullIfDefault(start.Scaling));
		this.Finishings = builder.MakeFinishings();
		this.Bin = builder.MakeList(PrintOptionKinds.OutputBin, bins, start.OutputBin);
	}

	/// <summary>Gets the tray the paper comes from.</summary>
	public ListOption Tray { get; }

	/// <summary>Gets the kind of paper.</summary>
	public ListOption PaperType { get; }

	/// <summary>Gets the quality.</summary>
	public ListOption Quality { get; }

	/// <summary>Gets the resolution.</summary>
	public ListOption Resolution { get; }

	/// <summary>Gets the pages on each sheet.</summary>
	public ListOption PagesPerSheet { get; }

	/// <summary>Gets whether to print a booklet.</summary>
	public FlagOption Booklet { get; }

	/// <summary>Gets whether to print to the edge.</summary>
	public FlagOption Borderless { get; }

	/// <summary>Gets how an image is sized.</summary>
	public ListOption Scaling { get; }

	/// <summary>Gets the finishings.</summary>
	public TicksOption Finishings { get; }

	/// <summary>Gets where the printed sheets come out.</summary>
	public ListOption Bin { get; }

	/// <summary>Gets all of them, in the order they are shown.</summary>
	public IReadOnlyList<FormOption> All
	{
		get
		{
			return
			[
				this.Tray, this.PaperType, this.Quality, this.Resolution, this.PagesPerSheet, this.Booklet, this.Borderless, this.Scaling,
				this.Finishings, this.Bin
			];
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
			InputTray = this.Tray.Value as InputTray,
			MediaType = this.PaperType.Value as MediaType,
			Quality = ValueDefaults.GetValueOr(this.Quality.Value, PrintQuality.PrinterDefault),
			Resolution = this.Resolution.Value as PrintResolution?,
			PagesPerSheet = ValueDefaults.GetValueOr(this.PagesPerSheet.Value, 1),
			Booklet = this.Booklet.IsSet,
			Borderless = this.Borderless.IsSet,
			Scaling = ValueDefaults.GetValueOr(this.Scaling.Value, ScalingMode.PrinterDefault),
			Finishings = this.Finishings.GetValues<Finishing>(),
			OutputBin = this.Bin.Value as OutputBin
		};
	}

	/// <summary>
	/// Lists the counts of pages on each sheet, one page being the default.
	/// </summary>
	/// <param name="setup">What the form is made from.</param>
	/// <returns>The counts above one, smallest first, and how they are named.</returns>
	private static ListValues<int> ListPagesPerSheet(PrintFormSetup setup)
	{
		IEnumerable<int> counts = PrinterChoices.ListPagesPerSheet(setup.Capabilities, setup.Start.PagesPerSheet);

		return new ListValues<int>(counts, MoreOptions.NameCount) { PrinterDefault = 1, DefaultLabel = MoreOptions.NameCount(1) };
	}

	/// <summary>
	/// Names a count of pages.
	/// </summary>
	/// <param name="count">The count.</param>
	/// <returns>Its name.</returns>
	private static string NameCount(int count)
	{
		return count.ToString(CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// Says whether a value the app gave, and the user can't change, rules out a booklet: every printer refuses the two
	/// together (ADR 0084).
	/// </summary>
	/// <param name="setup">What the form is made from.</param>
	/// <returns>Whether one does.</returns>
	private static bool IsBookletRuledOut(PrintFormSetup setup)
	{
		PrintOptions start = setup.Start;

		return (!setup.IsAskedFor(PrintOptionKinds.PagesPerSheet) && start.PagesPerSheet > 1)
			   || (!setup.IsAskedFor(PrintOptionKinds.Duplex) && start.Duplex is not (DuplexMode.PrinterDefault or DuplexMode.ShortEdge))
			   || (!setup.IsAskedFor(PrintOptionKinds.Collate) && start.Collate == false);
	}
}
