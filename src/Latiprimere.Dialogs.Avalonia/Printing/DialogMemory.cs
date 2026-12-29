namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// What a dialog keeps for the next time it is opened, while the app runs (ADR 0096, D9).
/// </summary>
internal sealed class DialogMemory
{
	/// <summary>
	/// The settings that are one job's own, so they start from the app's again: the pages, the copies and the PIN, and
	/// those the user never sees.
	/// </summary>
	private const PrintOptionKinds OneJobOnly = PrintOptionKinds.PageRanges
												| PrintOptionKinds.Copies
												| PrintOptionKinds.ReleasePin
												| PrintOptionKinds.JobName
												| PrintOptionKinds.OutputFile
												| PrintOptionKinds.VendorOptions;

	/// <summary>Gets or sets the printers found last, or <see langword="null"/> before the first search.</summary>
	public PrinterListing? Listing { get; set; }

	/// <summary>Gets or sets the ID of the printer used last, or that the app gave, or <see langword="null"/>.</summary>
	public string? PrinterId { get; set; }

	/// <summary>Gets or sets the settings chosen last, or <see langword="null"/> to start from the app's.</summary>
	public PrintOptions? Choices { get; set; }

	/// <summary>Gets the values chosen for printers' own settings, by the printer's ID. What was chosen in a driver's
	/// window isn't here: a PIN typed there would go with the next job.</summary>
	public Dictionary<string, IReadOnlyDictionary<string, string>> VendorOptions { get; } =
		new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);

	/// <summary>
	/// Forgets the settings chosen, as the app has set others.
	/// </summary>
	public void ForgetChoices()
	{
		this.Choices = null;
		this.VendorOptions.Clear();
	}

	/// <summary>
	/// Gives the settings to start from.
	/// </summary>
	/// <param name="options">The app's options.</param>
	/// <returns>The settings chosen last, but for those that are one job's own; or the app's.</returns>
	public PrintOptions GetStart(PrintOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		return this.Choices is PrintOptions chosen ? PrintOptionCopier.Take(chosen, options, DialogMemory.OneJobOnly) : options;
	}
}
