namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Puts text on the clipboard.
/// </summary>
internal interface IClipboardWriter
{
	/// <summary>
	/// Copies the text to the clipboard.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>A task that completes once it is copied.</returns>
	Task SetTextAsync(string text);
}
