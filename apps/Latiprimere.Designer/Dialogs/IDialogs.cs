namespace Latiprimere.Designer.Dialogs;

/// <summary>
/// What the designer asks the user: which file to open or save, and what to do with changes that aren't saved.
/// </summary>
internal interface IDialogs
{
	/// <summary>
	/// Asks what a new document starts from.
	/// </summary>
	/// <returns>What was chosen, or <see langword="null"/> if the user cancelled.</returns>
	Task<Starters.Starter?> PickStarterAsync();

	/// <summary>
	/// Asks for a template to open.
	/// </summary>
	/// <returns>Its path, or <see langword="null"/> if none was chosen.</returns>
	Task<string?> PickTemplateToOpenAsync();

	/// <summary>
	/// Asks where to save a template.
	/// </summary>
	/// <param name="suggestedName">The file name to suggest.</param>
	/// <returns>The path, or <see langword="null"/> if none was chosen.</returns>
	Task<string?> PickTemplateToSaveAsync(string suggestedName);

	/// <summary>
	/// Asks what to do with changes that aren't saved.
	/// </summary>
	/// <param name="documentName">The document's name, as the title shows it.</param>
	/// <returns>The choice.</returns>
	Task<UnsavedChoice> AskToSaveAsync(string documentName);

	/// <summary>
	/// Asks for a model description to open, an <c>.lpdm</c> file.
	/// </summary>
	/// <returns>Its path, or <see langword="null"/> if the user cancelled.</returns>
	Task<string?> PickModelDescriptionAsync();

	/// <summary>
	/// Asks where to export a PDF.
	/// </summary>
	/// <param name="suggestedName">The name offered.</param>
	/// <returns>The path, or <see langword="null"/> if the user cancelled.</returns>
	Task<string?> PickPdfToSaveAsync(string suggestedName);

	/// <summary>
	/// Shows the print dialog, which prints when the user asks.
	/// </summary>
	/// <param name="viewModel">The dialog's view model.</param>
	/// <returns>Whether the document was sent to a printer.</returns>
	Task<bool> ShowPrintAsync(Printing.PrintDialogViewModel viewModel);

	/// <summary>
	/// Asks for sample data to open, a JSON file.
	/// </summary>
	/// <returns>Its path, or <see langword="null"/> if the user cancelled.</returns>
	Task<string?> PickSampleDataAsync();
}
