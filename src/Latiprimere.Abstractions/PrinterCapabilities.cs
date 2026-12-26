namespace Latiprimere;

/// <summary>
/// What a printer can do, as reported by its print system.
/// </summary>
/// <remarks>
/// <para>
/// An empty list, or a <see langword="null"/> value, means the print system didn't say, not that the printer can't.
/// Lists never contain the <c>PrinterDefault</c> values.
/// </para>
/// <para>
/// Records compare lists by reference, so two capability records read separately are not equal even when they
/// describe the same printer. Compare the lists' contents instead, and compare paper sizes by
/// <see cref="MediaSize.Name"/>.
/// </para>
/// </remarks>
public sealed record PrinterCapabilities
{
	/// <summary>
	/// Gets the paper sizes the printer supports.
	/// </summary>
	public IReadOnlyList<MediaSize> MediaSizes { get; init; } = Array.Empty<MediaSize>();

	/// <summary>
	/// Gets the paper size used when a job doesn't choose one, or <see langword="null"/> if not reported.
	/// </summary>
	public MediaSize? DefaultMediaSize { get; init; }

	/// <summary>
	/// Gets the one- and two-sided modes the printer supports.
	/// </summary>
	public IReadOnlyList<DuplexMode> DuplexModes { get; init; } = Array.Empty<DuplexMode>();

	/// <summary>
	/// Gets the duplex mode used when a job doesn't choose one, or <see langword="null"/> if not reported.
	/// </summary>
	public DuplexMode? DefaultDuplexMode { get; init; }

	/// <summary>
	/// Gets the colour modes the printer supports.
	/// </summary>
	public IReadOnlyList<ColorMode> ColorModes { get; init; } = Array.Empty<ColorMode>();

	/// <summary>
	/// Gets the colour mode used when a job doesn't choose one, or <see langword="null"/> if not reported.
	/// </summary>
	public ColorMode? DefaultColorMode { get; init; }

	/// <summary>
	/// Gets the most copies one job can ask for, or <see langword="null"/> if not reported.
	/// </summary>
	public int? MaxCopies { get; init; }

	/// <summary>
	/// Gets the page orientations the printer supports.
	/// </summary>
	public IReadOnlyList<PageOrientation> Orientations { get; init; } = Array.Empty<PageOrientation>();

	/// <summary>
	/// Gets the printer's paper sources.
	/// </summary>
	public IReadOnlyList<InputTray> InputTrays { get; init; } = Array.Empty<InputTray>();

	/// <summary>
	/// Gets the ranges of custom paper sizes the printer takes, beyond <see cref="MediaSizes"/>: custom sheets, or
	/// lengths cut from a roll. Empty if it reports none.
	/// </summary>
	public IReadOnlyList<MediaSizeRange> CustomMediaSizes { get; init; } = Array.Empty<MediaSizeRange>();

	/// <summary>
	/// Gets where the printer can print on each of its <see cref="MediaSizes"/>, and whether it can print them to the
	/// edge: one entry for each size it gives margins for.
	/// </summary>
	/// <remarks>
	/// IPP printers and CUPS queues list them. Windows printers don't, as reading every paper from the driver takes
	/// seconds on some: use <see cref="IPrinter.GetPrintableAreaAsync"/> for the size a job prints on, which every
	/// printer answers. Custom sizes have no entries.
	/// </remarks>
	public IReadOnlyList<PrintableArea> PrintableAreas { get; init; } = Array.Empty<PrintableArea>();

	/// <summary>
	/// Gets the kinds of paper the printer takes, such as plain paper, labels or photo paper.
	/// </summary>
	public IReadOnlyList<MediaType> MediaTypes { get; init; } = Array.Empty<MediaType>();

	/// <summary>
	/// Gets the print qualities the printer offers. Never contains <see cref="PrintQuality.PrinterDefault"/>.
	/// </summary>
	public IReadOnlyList<PrintQuality> PrintQualities { get; init; } = Array.Empty<PrintQuality>();

	/// <summary>
	/// Gets the printer's default print quality, or <see langword="null"/> if it doesn't report one.
	/// </summary>
	public PrintQuality? DefaultPrintQuality { get; init; }

	/// <summary>
	/// Gets the resolutions the printer offers, for <see cref="PrintOptions.Resolution"/>.
	/// </summary>
	public IReadOnlyList<PrintResolution> Resolutions { get; init; } = Array.Empty<PrintResolution>();

	/// <summary>
	/// Gets the printer's default resolution, or <see langword="null"/> if it doesn't report one.
	/// </summary>
	public PrintResolution? DefaultResolution { get; init; }

	/// <summary>
	/// Gets the numbers of pages per sheet the printer places itself, for a document it is sent as it is, such as a
	/// PDF; empty if it doesn't say.
	/// </summary>
	/// <remarks>
	/// Where Latiprimere places the pages itself, any count to <see cref="MaxPagesPerSheet"/> works, listed here or
	/// not.
	/// </remarks>
	public IReadOnlyList<int> PagesPerSheet { get; init; } = Array.Empty<int>();

	/// <summary>
	/// Gets the most pages per sheet that work for every document the printer takes, as Latiprimere places them
	/// itself, any count from 1 to this; or <see langword="null"/> where it doesn't, when only
	/// <see cref="PagesPerSheet"/> work.
	/// </summary>
	/// <remarks>
	/// It is <see cref="PrintOptions.MaximumPagesPerSheet"/> for a Windows queue that takes PDFs, images or text, and
	/// for a network printer whose PDFs Latiprimere can render, through a PDF rasteriser and a raster format the
	/// printer takes. A CUPS queue doesn't say which formats it takes, so only its own <see cref="PagesPerSheet"/>
	/// work.
	/// </remarks>
	public int? MaxPagesPerSheet { get; init; }

	/// <summary>
	/// Gets the finishings the printer offers, such as staples, of those <see cref="Finishing"/> names.
	/// </summary>
	public IReadOnlyList<Finishing> Finishings { get; init; } = Array.Empty<Finishing>();

	/// <summary>
	/// Gets where the printer can deliver the printed sheets.
	/// </summary>
	public IReadOnlyList<OutputBin> OutputBins { get; init; } = Array.Empty<OutputBin>();

	/// <summary>
	/// Gets whether the printer itself prints only some pages of a document it is sent, or <see langword="null"/>
	/// if it doesn't say.
	/// </summary>
	/// <remarks>
	/// <see cref="PrintOptions.PageRanges"/> works on every printer: where Latiprimere renders the pages, as on the
	/// Windows spooler or for raster, it renders only those asked for.
	/// </remarks>
	public bool? SupportsPageRanges { get; init; }

	/// <summary>
	/// Gets whether several documents can be printed in one job, through
	/// <see cref="IPrinter.SubmitAsync(IReadOnlyList{PrintContent}, PrintOptions, CancellationToken)"/>, or
	/// <see langword="null"/> if it can't be told.
	/// </summary>
	/// <remarks>
	/// PDFs, images and text are combined into one PDF, so this is true where a PDF combiner such as the
	/// Latiprimere.Rendering.Pdfium package is registered. Raw data goes one document after another in one job, combiner
	/// or not, on every print system that takes raw data.
	/// </remarks>
	public bool? SupportsMultipleDocuments { get; init; }

	/// <summary>
	/// Gets whether the printer holds jobs until they're released, through <see cref="PrintOptions.Hold"/>,
	/// <see cref="IPrintJob.HoldAsync"/> and <see cref="IPrintJob.ReleaseAsync"/>, or <see langword="null"/> if it
	/// doesn't say.
	/// </summary>
	/// <remarks>
	/// CUPS queues and the Windows spooler hold jobs, except a Windows queue set to print directly to the printer. A
	/// network printer does when it lists <c>indefinite</c> among its <c>job-hold-until-supported</c> values and
	/// Hold-Job and Release-Job among its operations; many don't.
	/// </remarks>
	public bool? SupportsHoldingJobs { get; init; }

	/// <summary>
	/// Gets whether the printer puts jobs in order by <see cref="PrintOptions.Priority"/>, or <see langword="null"/>
	/// if it doesn't say.
	/// </summary>
	/// <remarks>
	/// <para>
	/// CUPS queues and the Windows spooler order jobs. A network printer does when its <c>job-priority-supported</c>
	/// gives more than one level; many give one, so every job has the same priority.
	/// </para>
	/// <para>
	/// Changing a waiting job's priority with <see cref="IPrintJob.SetPriorityAsync"/> needs more: CUPS queues and the
	/// Windows spooler can, and network printers only when they list Set-Job-Attributes and let it change
	/// <c>job-priority</c>.
	/// </para>
	/// </remarks>
	public bool? SupportsJobPriority { get; init; }

	/// <summary>
	/// Gets whether the printer prints a job again with <see cref="IPrintJob.RestartAsync"/>, or
	/// <see langword="null"/> if it doesn't say.
	/// </summary>
	/// <remarks>
	/// CUPS queues and the Windows spooler restart the jobs they still have; few network printers restart jobs.
	/// </remarks>
	public bool? SupportsRestartingJobs { get; init; }

	/// <summary>
	/// Gets the longest <see cref="PrintOptions.ReleasePin"/> the printer takes, in bytes, or <see langword="null"/>
	/// where it takes none or doesn't say.
	/// </summary>
	/// <remarks>
	/// From IPP's <c>job-password-supported</c>. A Windows queue takes one when its IPP printer does, as it applies
	/// the PIN only through that printer, and only to a job that goes to it, as for <see cref="SupportsAccountId"/>.
	/// </remarks>
	public int? MaxReleasePinLength { get; init; }

	/// <summary>
	/// Gets whether the printer takes <see cref="PrintOptions.AccountId"/>, or <see langword="null"/> if it doesn't
	/// say.
	/// </summary>
	/// <remarks>
	/// On Windows, this and the other settings of a PIN, accounting, banner pages, what the pages hold and a label
	/// printer come from the queue's IPP printer, and apply only to a job that goes to it. A job goes through the queue
	/// instead, and is refused with these settings, when it is raw data, prints to
	/// <see cref="PrintOptions.OutputFile"/>, picks <see cref="PrintOptions.InputTray"/>, sets a <c>windows:</c>
	/// vendor option, or asks for something that printer can't do, such as a <see cref="PrintOptions.Hold"/> or a
	/// <see cref="PrintOptions.Booklet"/> it doesn't make itself. The refusal names what kept the job off the printer.
	/// </remarks>
	public bool? SupportsAccountId { get; init; }

	/// <summary>
	/// Gets whether the printer takes <see cref="PrintOptions.AccountingUserId"/>, or <see langword="null"/> if it
	/// doesn't say.
	/// </summary>
	/// <remarks>
	/// On Windows, this applies only to a job that goes to the queue's IPP printer, as for
	/// <see cref="SupportsAccountId"/>.
	/// </remarks>
	public bool? SupportsAccountingUserId { get; init; }

	/// <summary>
	/// Gets the banner pages the printer prints, for <see cref="PrintOptions.BannerPages"/>; empty if it doesn't say.
	/// Never contains <see cref="Latiprimere.BannerPages.PrinterDefault"/>.
	/// </summary>
	/// <remarks>
	/// From IPP's <c>job-sheets-supported</c>. A CUPS queue that prints banners prints them before, after or both.
	/// On Windows, this applies only to a job that goes to the queue's IPP printer, as for
	/// <see cref="SupportsAccountId"/>.
	/// </remarks>
	public IReadOnlyList<BannerPages> BannerPages { get; init; } = Array.Empty<BannerPages>();

	/// <summary>
	/// Gets what the printer can render pages to suit, for <see cref="PrintOptions.OptimizeFor"/>; empty if it doesn't
	/// say. Never contains <see cref="ContentOptimization.PrinterDefault"/>.
	/// </summary>
	/// <remarks>
	/// On Windows, this applies only to a job that goes to the queue's IPP printer, as for
	/// <see cref="SupportsAccountId"/>.
	/// </remarks>
	public IReadOnlyList<ContentOptimization> ContentOptimizations { get; init; } = Array.Empty<ContentOptimization>();

	/// <summary>
	/// Gets whether a job can be printed as a booklet (<see cref="PrintOptions.Booklet"/>): the printer makes booklets
	/// itself, or Latiprimere lays them out for it and it prints two-sided on the short edge; <see langword="null"/> if
	/// it isn't known.
	/// </summary>
	/// <remarks>
	/// <see langword="false"/> for a printer that prints one side only, as its sides would come out on sheets of their
	/// own, which can't be folded. On Windows such a queue can still write a booklet's sides to
	/// <see cref="PrintOptions.OutputFile"/>, to be printed two-sided later.
	/// </remarks>
	public bool? SupportsBooklet { get; init; }

	/// <summary>
	/// Gets the number of darkness steps a label printer has, across the whole range of
	/// <see cref="PrintOptions.Darkness"/>; <see langword="null"/> if it doesn't take a darkness.
	/// </summary>
	/// <remarks>
	/// From IPP's <c>print-darkness-supported</c>, as the printer gives it. A darkness between two steps is printed at
	/// the nearest.
	/// On Windows, this applies only to a job that goes to the queue's IPP printer, as for
	/// <see cref="SupportsAccountId"/>.
	/// </remarks>
	public int? DarknessLevels { get; init; }

	/// <summary>
	/// Gets the speeds the printer takes, for <see cref="PrintOptions.PrintSpeed"/>; empty if it doesn't take one.
	/// </summary>
	/// <remarks>
	/// From IPP's <c>print-speed-supported</c>, which may list single speeds and ranges together.
	/// On Windows, this applies only to a job that goes to the queue's IPP printer, as for
	/// <see cref="SupportsAccountId"/>.
	/// </remarks>
	public IReadOnlyList<PrintSpeedRange> PrintSpeeds { get; init; } = Array.Empty<PrintSpeedRange>();

	/// <summary>
	/// Gets how the printer can find where each label starts, for <see cref="PrintOptions.MediaTracking"/>; empty if it
	/// doesn't say. Never contains <see cref="MediaTracking.PrinterDefault"/>.
	/// </summary>
	/// <remarks>
	/// On Windows, this applies only to a job that goes to the queue's IPP printer, as for
	/// <see cref="SupportsAccountId"/>.
	/// </remarks>
	public IReadOnlyList<MediaTracking> MediaTrackings { get; init; } = Array.Empty<MediaTracking>();

	/// <summary>
	/// Gets the document formats the printer can be sent, whether it takes them itself or Latiprimere converts them.
	/// </summary>
	/// <remarks>
	/// A format whose conversion needs a PDF rasteriser, such as a PDF to the Windows spooler, is listed only when
	/// one is registered. A format that isn't listed is refused by <see cref="IPrinter.SubmitAsync(PrintContent, PrintOptions, CancellationToken)"/> with
	/// <see cref="NotSupportedException"/>.
	/// </remarks>
	public IReadOnlyList<DocumentFormat> DocumentFormats { get; init; } = Array.Empty<DocumentFormat>();

	/// <summary>
	/// Gets the printer's other settings, such as print quality, finishing or a driver's own settings, with the keys
	/// and values to set them through <see cref="PrintOptions.VendorOptions"/>.
	/// </summary>
	/// <remarks>
	/// IPP printers and CUPS queues list the job attributes they accept with their supported values, under
	/// <c>ipp:</c> keys. Windows printers list their driver's Print Capabilities features and parameters, under
	/// <c>windows:feature:</c> and <c>windows:parameter:</c> keys. Settings the typed options cover aren't listed.
	/// </remarks>
	public IReadOnlyList<VendorOption> VendorOptions { get; init; } = Array.Empty<VendorOption>();

	/// <summary>
	/// Finds the printable area of a paper size in <see cref="PrintableAreas"/>, matched by
	/// <see cref="MediaSize.Name"/>.
	/// </summary>
	/// <param name="size">The paper size.</param>
	/// <returns>The size's printable area, or <see langword="null"/> if the printer didn't give one.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="size"/> is <see langword="null"/>.</exception>
	public PrintableArea? FindPrintableArea(MediaSize size)
	{
		ArgumentNullException.ThrowIfNull(size);

		return this.PrintableAreas.FirstOrDefault(area => string.Equals(area.Size.Name, size.Name, StringComparison.Ordinal));
	}
}
