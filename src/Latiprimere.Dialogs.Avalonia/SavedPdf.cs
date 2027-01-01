namespace Latiprimere.Dialogs.Avalonia;

/// <summary>
/// The file the user saved instead of printing, from <see cref="IPrintJob.GetFeature{T}"/> on the job
/// <see cref="PrintDialog.PrintAsync"/> gives (ADR 0098, D5). A job sent to a printer has none.
/// </summary>
public sealed class SavedPdf
{
	/// <summary>Gets the file's name, without its folder, such as <c>Invoice 1042.pdf</c>.</summary>
	public required string FileName { get; init; }

	/// <summary>
	/// Gets where the file is on this computer, or <see langword="null"/> where the system gives an app no path, as it may
	/// in a sandbox.
	/// </summary>
	public string? LocalPath { get; init; }
}
