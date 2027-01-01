namespace Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;

/// <summary>
/// Reads one setting of a job's options, so a test can go through them all.
/// </summary>
internal static class OptionReader
{
	/// <summary>Writes a setting's value as text, lists and dictionaries by their contents.</summary>
	public static string Read(PrintOptions options, PrintOptionKinds kind)
	{
		IEnumerable<string> vendor = options.VendorOptions.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value}");

		object? value = kind switch
		{
			PrintOptionKinds.Copies => options.Copies,
			PrintOptionKinds.Collate => options.Collate,
			PrintOptionKinds.PageRanges => string.Join(";", options.PageRanges),
			PrintOptionKinds.MediaSize => options.MediaSize,
			PrintOptionKinds.Orientation => options.Orientation,
			PrintOptionKinds.ColorMode => options.ColorMode,
			PrintOptionKinds.Duplex => options.Duplex,
			PrintOptionKinds.InputTray => options.InputTray,
			PrintOptionKinds.MediaType => options.MediaType,
			PrintOptionKinds.Quality => options.Quality,
			PrintOptionKinds.Resolution => options.Resolution,
			PrintOptionKinds.PagesPerSheet => options.PagesPerSheet,
			PrintOptionKinds.Booklet => options.Booklet,
			PrintOptionKinds.Borderless => options.Borderless,
			PrintOptionKinds.Scaling => options.Scaling,
			PrintOptionKinds.Finishings => string.Join(";", options.Finishings),
			PrintOptionKinds.OutputBin => options.OutputBin,
			PrintOptionKinds.ReleasePin => options.ReleasePin,
			PrintOptionKinds.AccountId => options.AccountId,
			PrintOptionKinds.AccountingUserId => options.AccountingUserId,
			PrintOptionKinds.BannerPages => options.BannerPages,
			PrintOptionKinds.OptimizeFor => options.OptimizeFor,
			PrintOptionKinds.Hold => options.Hold,
			PrintOptionKinds.Priority => options.Priority,
			PrintOptionKinds.Darkness => options.Darkness,
			PrintOptionKinds.PrintSpeed => options.PrintSpeed,
			PrintOptionKinds.MediaTracking => options.MediaTracking,
			PrintOptionKinds.VendorOptions => string.Join(";", vendor),
			_ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
		};

		return value?.ToString() ?? string.Empty;
	}
}
