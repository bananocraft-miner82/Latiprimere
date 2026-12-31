using Latiprimere.Demo.Presentation;
using Latiprimere.Scanning;
using Latiprimere.Scanning.Dialogs.Avalonia;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A scan dialog that answers as told, recording which scanner it started from.
/// </summary>
internal sealed class FakeScanDialogs : IScanDialogs
{
	/// <summary>Gets or sets the pages the user scans, or null when the user cancels.</summary>
	public ScannedPages? Pages { get; set; }

	/// <summary>Gets the scanner each time it was shown.</summary>
	public List<string?> Shown { get; } = [];

	/// <inheritdoc/>
	public Task<ScannedPages?> ScanAsync(IScannerCatalog catalog, string? scannerId, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		this.Shown.Add(scannerId);

		return Task.FromResult(this.Pages);
	}
}
