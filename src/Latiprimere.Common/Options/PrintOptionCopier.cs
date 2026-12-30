namespace Latiprimere;

/// <summary>
/// Copies settings from one <see cref="PrintOptions"/> to another, as when a print screen keeps some of what was chosen.
/// </summary>
internal static class PrintOptionCopier
{
	/// <summary>
	/// Gives options with some of their settings taken from others.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="source">Where the settings are taken from.</param>
	/// <param name="kinds">The settings to take, those left at their default included.</param>
	/// <returns>The options with those settings.</returns>
	public static PrintOptions Take(PrintOptions options, PrintOptions source, PrintOptionKinds kinds)
	{
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(source);

		return options with
		{
			JobName          = kinds.HasFlag(PrintOptionKinds.JobName) ? source.JobName : options.JobName,
			Copies           = kinds.HasFlag(PrintOptionKinds.Copies) ? source.Copies : options.Copies,
			PageRanges       = kinds.HasFlag(PrintOptionKinds.PageRanges) ? source.PageRanges : options.PageRanges,
			Collate          = kinds.HasFlag(PrintOptionKinds.Collate) ? source.Collate : options.Collate,
			Quality          = kinds.HasFlag(PrintOptionKinds.Quality) ? source.Quality : options.Quality,
			Finishings       = kinds.HasFlag(PrintOptionKinds.Finishings) ? source.Finishings : options.Finishings,
			OutputBin        = kinds.HasFlag(PrintOptionKinds.OutputBin) ? source.OutputBin : options.OutputBin,
			MediaType        = kinds.HasFlag(PrintOptionKinds.MediaType) ? source.MediaType : options.MediaType,
			Borderless       = kinds.HasFlag(PrintOptionKinds.Borderless) ? source.Borderless : options.Borderless,
			Hold             = kinds.HasFlag(PrintOptionKinds.Hold) ? source.Hold : options.Hold,
			Priority         = kinds.HasFlag(PrintOptionKinds.Priority) ? source.Priority : options.Priority,
			Resolution       = kinds.HasFlag(PrintOptionKinds.Resolution) ? source.Resolution : options.Resolution,
			PagesPerSheet    = kinds.HasFlag(PrintOptionKinds.PagesPerSheet) ? source.PagesPerSheet : options.PagesPerSheet,
			ReleasePin       = kinds.HasFlag(PrintOptionKinds.ReleasePin) ? source.ReleasePin : options.ReleasePin,
			AccountId        = kinds.HasFlag(PrintOptionKinds.AccountId) ? source.AccountId : options.AccountId,
			AccountingUserId = kinds.HasFlag(PrintOptionKinds.AccountingUserId) ? source.AccountingUserId : options.AccountingUserId,
			BannerPages      = kinds.HasFlag(PrintOptionKinds.BannerPages) ? source.BannerPages : options.BannerPages,
			OptimizeFor      = kinds.HasFlag(PrintOptionKinds.OptimizeFor) ? source.OptimizeFor : options.OptimizeFor,
			Booklet          = kinds.HasFlag(PrintOptionKinds.Booklet) ? source.Booklet : options.Booklet,
			Darkness         = kinds.HasFlag(PrintOptionKinds.Darkness) ? source.Darkness : options.Darkness,
			PrintSpeed       = kinds.HasFlag(PrintOptionKinds.PrintSpeed) ? source.PrintSpeed : options.PrintSpeed,
			MediaTracking    = kinds.HasFlag(PrintOptionKinds.MediaTracking) ? source.MediaTracking : options.MediaTracking,
			Duplex           = kinds.HasFlag(PrintOptionKinds.Duplex) ? source.Duplex : options.Duplex,
			Orientation      = kinds.HasFlag(PrintOptionKinds.Orientation) ? source.Orientation : options.Orientation,
			MediaSize        = kinds.HasFlag(PrintOptionKinds.MediaSize) ? source.MediaSize : options.MediaSize,
			ColorMode        = kinds.HasFlag(PrintOptionKinds.ColorMode) ? source.ColorMode : options.ColorMode,
			Scaling          = kinds.HasFlag(PrintOptionKinds.Scaling) ? source.Scaling : options.Scaling,
			InputTray        = kinds.HasFlag(PrintOptionKinds.InputTray) ? source.InputTray : options.InputTray,
			VendorOptions    = kinds.HasFlag(PrintOptionKinds.VendorOptions) ? source.VendorOptions : options.VendorOptions,
			OutputFile       = kinds.HasFlag(PrintOptionKinds.OutputFile) ? source.OutputFile : options.OutputFile
		};
	}
}
