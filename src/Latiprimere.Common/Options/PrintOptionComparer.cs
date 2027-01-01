namespace Latiprimere;

/// <summary>
/// Finds which settings of two <see cref="PrintOptions"/> differ. Against <see cref="PrintOptions.Default"/>, these are
/// the ones a job sets.
/// </summary>
internal static class PrintOptionComparer
{
	/// <summary>
	/// Finds the settings that differ.
	/// </summary>
	/// <param name="first">Some options.</param>
	/// <param name="second">Others.</param>
	/// <returns>The settings.</returns>
	public static PrintOptionKinds FindDifferences(PrintOptions first, PrintOptions second)
	{
		ArgumentNullException.ThrowIfNull(first);
		ArgumentNullException.ThrowIfNull(second);

		PrintOptionKinds different = PrintOptionKinds.None;

		different |= first.JobName != second.JobName ? PrintOptionKinds.JobName : PrintOptionKinds.None;
		different |= first.Copies != second.Copies ? PrintOptionKinds.Copies : PrintOptionKinds.None;
		different |= first.Duplex != second.Duplex ? PrintOptionKinds.Duplex : PrintOptionKinds.None;
		different |= first.Orientation != second.Orientation ? PrintOptionKinds.Orientation : PrintOptionKinds.None;
		different |= first.MediaSize != second.MediaSize ? PrintOptionKinds.MediaSize : PrintOptionKinds.None;
		different |= first.ColorMode != second.ColorMode ? PrintOptionKinds.ColorMode : PrintOptionKinds.None;
		different |= first.Scaling != second.Scaling ? PrintOptionKinds.Scaling : PrintOptionKinds.None;
		different |= first.InputTray != second.InputTray ? PrintOptionKinds.InputTray : PrintOptionKinds.None;
		different |= !PrintOptionComparer.HasSameValues(first.VendorOptions, second.VendorOptions)
			? PrintOptionKinds.VendorOptions
			: PrintOptionKinds.None;
		different |= first.OutputFile != second.OutputFile ? PrintOptionKinds.OutputFile : PrintOptionKinds.None;
		different |= !first.PageRanges.SequenceEqual(second.PageRanges) ? PrintOptionKinds.PageRanges : PrintOptionKinds.None;
		different |= first.Collate != second.Collate ? PrintOptionKinds.Collate : PrintOptionKinds.None;
		different |= first.Quality != second.Quality ? PrintOptionKinds.Quality : PrintOptionKinds.None;
		different |= !first.Finishings.SequenceEqual(second.Finishings) ? PrintOptionKinds.Finishings : PrintOptionKinds.None;
		different |= first.OutputBin != second.OutputBin ? PrintOptionKinds.OutputBin : PrintOptionKinds.None;
		different |= first.MediaType != second.MediaType ? PrintOptionKinds.MediaType : PrintOptionKinds.None;
		different |= first.Borderless != second.Borderless ? PrintOptionKinds.Borderless : PrintOptionKinds.None;
		different |= first.Hold != second.Hold ? PrintOptionKinds.Hold : PrintOptionKinds.None;
		different |= first.Priority != second.Priority ? PrintOptionKinds.Priority : PrintOptionKinds.None;
		different |= first.Resolution != second.Resolution ? PrintOptionKinds.Resolution : PrintOptionKinds.None;
		different |= first.PagesPerSheet != second.PagesPerSheet ? PrintOptionKinds.PagesPerSheet : PrintOptionKinds.None;
		different |= first.ReleasePin != second.ReleasePin ? PrintOptionKinds.ReleasePin : PrintOptionKinds.None;
		different |= first.AccountId != second.AccountId ? PrintOptionKinds.AccountId : PrintOptionKinds.None;
		different |= first.AccountingUserId != second.AccountingUserId ? PrintOptionKinds.AccountingUserId : PrintOptionKinds.None;
		different |= first.BannerPages != second.BannerPages ? PrintOptionKinds.BannerPages : PrintOptionKinds.None;
		different |= first.OptimizeFor != second.OptimizeFor ? PrintOptionKinds.OptimizeFor : PrintOptionKinds.None;
		different |= first.Booklet != second.Booklet ? PrintOptionKinds.Booklet : PrintOptionKinds.None;
		different |= first.Darkness != second.Darkness ? PrintOptionKinds.Darkness : PrintOptionKinds.None;
		different |= first.PrintSpeed != second.PrintSpeed ? PrintOptionKinds.PrintSpeed : PrintOptionKinds.None;
		different |= first.MediaTracking != second.MediaTracking ? PrintOptionKinds.MediaTracking : PrintOptionKinds.None;

		return different;
	}

	/// <summary>
	/// Compares printers' own settings, in whatever order they are given.
	/// </summary>
	/// <param name="first">Some settings.</param>
	/// <param name="second">Others.</param>
	/// <returns>Whether they have the same keys, with the same values.</returns>
	private static bool HasSameValues(IReadOnlyDictionary<string, string> first, IReadOnlyDictionary<string, string> second)
	{
		return first.Count == second.Count
			   && first.All
			   (
				   pair => second.TryGetValue(pair.Key, out string? value) && string.Equals(pair.Value, value, StringComparison.Ordinal)
			   );
	}
}
