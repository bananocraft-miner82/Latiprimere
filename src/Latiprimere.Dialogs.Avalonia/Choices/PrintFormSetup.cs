namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// What a <see cref="PrintForm"/> is made from: the printer, what the app wants offered, and the values to start from.
/// </summary>
internal sealed record PrintFormSetup
{
	/// <summary>Gets the printer's ID.</summary>
	public string PrinterId { get; init; } = string.Empty;

	/// <summary>Gets what the printer can do.</summary>
	public required PrinterCapabilities Capabilities { get; init; }

	/// <summary>Gets the settings its print system applies (<see cref="IPrinter.AppliedOptions"/>).</summary>
	public required PrintOptionKinds Applied { get; init; }

	/// <summary>Gets the settings the app wants offered.</summary>
	public PrintOptionKinds Offered { get; init; } = OptionGroups.Usual;

	/// <summary>Gets the values to start from.</summary>
	public PrintOptions Start { get; init; } = PrintOptions.Default;

	/// <summary>Gets the pages as the user typed them, where they can't be read, to show in place of those in
	/// <see cref="Start"/>; or <see langword="null"/>.</summary>
	public string? MistypedPages { get; init; }

	/// <summary>Gets the document's format, or <see langword="null"/> when the dialog has no document.</summary>
	public DocumentFormat? Format { get; init; }

	/// <summary>Gets a value indicating whether the printer is a Windows queue.</summary>
	public bool IsWindowsQueue
	{
		get
		{
			return this.PrinterId.StartsWith(PrintSystemPrefixes.Windows, StringComparison.Ordinal);
		}
	}

	/// <summary>
	/// Says whether the app wants a setting offered. One it doesn't keeps the value the app gave it, whatever the printer.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <returns>Whether it does.</returns>
	public bool IsAskedFor(PrintOptionKinds kind)
	{
		return (this.Offered & OptionGroups.All).HasFlag(kind);
	}

	/// <summary>
	/// Says whether a job for this document can have a setting at all on this print system.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <returns>Whether it can; a job that sets it anyway is refused.</returns>
	public bool IsPossible(PrintOptionKinds kind)
	{
		bool isRefused = this.Format == DocumentFormat.Raw && (OptionGroups.NeverForRawData & kind) != 0;

		return this.Applied.HasFlag(kind) && !isRefused;
	}

	/// <summary>
	/// Says whether a setting makes a difference to this document: only copies do to raw data, and only images are
	/// scaled.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <returns>Whether it does.</returns>
	public bool IsRelevant(PrintOptionKinds kind)
	{
		return this.Format switch
		{
			DocumentFormat.Raw => kind == PrintOptionKinds.Copies,
			DocumentFormat.Jpeg or DocumentFormat.Png => true,
			_ => kind != PrintOptionKinds.Scaling
		};
	}
}
