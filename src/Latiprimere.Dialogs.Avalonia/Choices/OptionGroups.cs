namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// The parts of the dialog, and the settings in each (ADR 0096, D5).
/// </summary>
internal static class OptionGroups
{
	/// <summary>The settings always in view.</summary>
	public const PrintOptionKinds Main = PrintOptionKinds.Copies
										 | PrintOptionKinds.Collate
										 | PrintOptionKinds.PageRanges
										 | PrintOptionKinds.MediaSize
										 | PrintOptionKinds.Orientation
										 | PrintOptionKinds.ColorMode
										 | PrintOptionKinds.Duplex;

	/// <summary>The settings a page's look depends on, which a PDF saved with the print settings has (ADR 0098, D2).
	/// The others are for the printer only.</summary>
	public const PrintOptionKinds OnPages = PrintOptionKinds.PageRanges
											| PrintOptionKinds.MediaSize
											| PrintOptionKinds.Orientation
											| PrintOptionKinds.PagesPerSheet
											| PrintOptionKinds.Booklet
											| PrintOptionKinds.Borderless
											| PrintOptionKinds.Scaling
											| PrintOptionKinds.ColorMode;

	/// <summary>The settings under More settings.</summary>
	public const PrintOptionKinds More = PrintOptionKinds.InputTray
										 | PrintOptionKinds.MediaType
										 | PrintOptionKinds.Quality
										 | PrintOptionKinds.Resolution
										 | PrintOptionKinds.PagesPerSheet
										 | PrintOptionKinds.Booklet
										 | PrintOptionKinds.Borderless
										 | PrintOptionKinds.Scaling
										 | PrintOptionKinds.Finishings
										 | PrintOptionKinds.OutputBin;

	/// <summary>The office settings, shown only when the app asks.</summary>
	public const PrintOptionKinds Office = PrintOptionKinds.ReleasePin
										   | PrintOptionKinds.AccountId
										   | PrintOptionKinds.AccountingUserId
										   | PrintOptionKinds.BannerPages
										   | PrintOptionKinds.OptimizeFor
										   | PrintOptionKinds.Hold
										   | PrintOptionKinds.Priority;

	/// <summary>A label printer's settings, shown only when the app asks.</summary>
	public const PrintOptionKinds Label = PrintOptionKinds.Darkness
										  | PrintOptionKinds.PrintSpeed
										  | PrintOptionKinds.MediaTracking;

	/// <summary>What is offered when the app doesn't say.</summary>
	public const PrintOptionKinds Usual = OptionGroups.Main | OptionGroups.More;

	/// <summary>
	/// Every setting the dialog can offer. The job's name and the file to print to aren't among them: the app sets those.
	/// </summary>
	public const PrintOptionKinds All = OptionGroups.Usual | OptionGroups.Office | OptionGroups.Label | PrintOptionKinds.VendorOptions;

	/// <summary>
	/// The settings a Windows queue applies only through its IPP printer, and refuses for a job that has to go through
	/// the queue (<see cref="PrinterCapabilities.SupportsAccountId"/>).
	/// </summary>
	public const PrintOptionKinds OverIppOnly = OptionGroups.Label
												| PrintOptionKinds.ReleasePin
												| PrintOptionKinds.AccountId
												| PrintOptionKinds.AccountingUserId
												| PrintOptionKinds.BannerPages
												| PrintOptionKinds.OptimizeFor;

	/// <summary>The settings every printer refuses for raw data, whose pages can't be seen.</summary>
	public const PrintOptionKinds NeverForRawData = PrintOptionKinds.PageRanges
													| PrintOptionKinds.PagesPerSheet
													| PrintOptionKinds.Booklet;
}
