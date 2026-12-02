using Avalonia.Input.Platform;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Puts text on the clipboard through Avalonia.
/// </summary>
internal sealed class AvaloniaClipboardWriter : IClipboardWriter
{
	/// <inheritdoc/>
	public async Task SetTextAsync(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		IClipboard? clipboard = MainWindowTopLevel.Get()?.Clipboard;

		if (clipboard != null)
		{
			await clipboard.SetTextAsync(text);
		}
	}
}
