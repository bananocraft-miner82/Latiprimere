using Latiprimere.Scanning.Dialogs.Avalonia.Pages;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <summary>
/// What a <see cref="ScanDialogModel"/> is made from.
/// </summary>
internal sealed record ScanDialogSetup
{
	/// <summary>The default of <see cref="MaxTotalBytes"/>: 512 MiB.</summary>
	public const long DefaultMaxTotalBytes = 512L * 1024 * 1024;

	/// <summary>Gets where the scanners are found.</summary>
	public required IScannerCatalog Catalog { get; init; }

	/// <summary>Gets what makes a page again that the user has adjusted.</summary>
	public required IPageMaker Maker { get; init; }

	/// <summary>Gets the app's options.</summary>
	public ScanOptions Options { get; init; } = ScanOptions.Default;

	/// <summary>Gets the most the pages may take together, in bytes.</summary>
	public long MaxTotalBytes { get; init; } = ScanDialogSetup.DefaultMaxTotalBytes;

	/// <summary>Gets how often a scan is asked for again when the scanner says it is busy: some still are for 2 seconds
	/// after a scan.</summary>
	public int BusyRetries { get; init; } = 10;

	/// <summary>Gets how long to wait before each of those.</summary>
	public TimeSpan BusyInterval { get; init; } = TimeSpan.FromMilliseconds(500);

	/// <summary>Gets what is kept from one time to the next.</summary>
	public required ScanDialogMemory Memory { get; init; }
}
