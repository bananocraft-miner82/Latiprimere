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

	/// <summary>Gets what was on the buttons under a page each time.</summary>
	public List<PageButtonStyle> Buttons { get; } = [];

	/// <inheritdoc/>
	public Task<ScannedPages?> ScanAsync(IScannerCatalog catalog, string? scannerId, PageButtonStyle buttons, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		this.Shown.Add(scannerId);
		this.Buttons.Add(buttons);

		return Task.FromResult(this.Pages);
	}
}
