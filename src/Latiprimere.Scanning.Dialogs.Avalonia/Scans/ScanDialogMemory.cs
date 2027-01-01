namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <summary>
/// What a dialog keeps for the next time it is opened, while the app runs (ADR 0099, D7). Never a page.
/// </summary>
internal sealed class ScanDialogMemory
{
	/// <summary>Gets or sets the scanners found last, or <see langword="null"/> before the first search.</summary>
	public ScannerListing? Listing { get; set; }

	/// <summary>Gets or sets the ID of the scanner used last, or that the app gave, or <see langword="null"/>.</summary>
	public string? ScannerId { get; set; }

	/// <summary>Gets or sets the settings chosen last, or <see langword="null"/> to start from the app's.</summary>
	public ScanOptions? Choices { get; set; }

	/// <summary>Gets how the backs come out of each scanner, by its ID, where the user has said so.</summary>
	public Dictionary<string, BacksPlacement> Backs { get; } = new Dictionary<string, BacksPlacement>(StringComparer.Ordinal);

	/// <summary>
	/// Gives the settings to start from.
	/// </summary>
	/// <param name="options">The app's options.</param>
	/// <returns>The settings chosen last, where no paper size means everything the scanner sees; or the app's, on the paper
	/// usual where the user is if they give none.</returns>
	public ScanOptions GetStart(ScanOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		return this.Choices ?? options with { MediaSize = options.MediaSize ?? UsualPaper.GetForThisComputer() };
	}
}
