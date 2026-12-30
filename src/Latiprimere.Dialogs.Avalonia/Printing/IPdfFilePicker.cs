namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// The system's save window, for the dialog's logic, which uses no UI framework's types (ADR 0098, D4).
/// </summary>
internal interface IPdfFilePicker
{
	/// <summary>Gets a value indicating whether the system has a save window.</summary>
	bool CanPick { get; }

	/// <summary>
	/// Asks the user where to save a PDF, and before replacing a file.
	/// </summary>
	/// <param name="suggestedName">The file name to start from, with its extension.</param>
	/// <returns>The file, or <see langword="null"/> if the user cancelled.</returns>
	Task<IPdfFile?> PickAsync(string suggestedName);
}
