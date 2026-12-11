namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Asks the user for a file, through the operating system's dialogs.
/// </summary>
internal interface IFileDialogs
{
	/// <summary>
	/// Asks for a file to print.
	/// </summary>
	/// <returns>The file's path, or null when the user cancelled or picked something that isn't a local file.</returns>
	Task<string?> PickFileToPrintAsync();

	/// <summary>
	/// Asks where to print to a file.
	/// </summary>
	/// <param name="suggestedName">The file name to suggest.</param>
	/// <returns>The file's path, or null when the user cancelled.</returns>
	Task<string?> PickOutputFileAsync(string suggestedName);

	/// <summary>
	/// Asks for a JSON file to fill a document template from.
	/// </summary>
	/// <returns>The file's path, or null when the user cancelled or picked something that isn't a local file.</returns>
	Task<string?> PickTemplateDataAsync();

	/// <summary>
	/// Asks where to save a document template.
	/// </summary>
	/// <param name="suggestedName">The file name to suggest.</param>
	/// <returns>The file's path, or null when the user cancelled.</returns>
	Task<string?> PickTemplateSaveFileAsync(string suggestedName);
}
