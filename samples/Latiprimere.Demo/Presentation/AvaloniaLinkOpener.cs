using Avalonia.Controls;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Opens web pages through Avalonia's launcher, which uses the operating system's browser.
/// </summary>
internal sealed class AvaloniaLinkOpener : ILinkOpener
{
	/// <inheritdoc/>
	public async Task<bool> OpenAsync(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		// Only web pages: a printer could give any address, and the launcher would open files and programs too
		if (!uri.IsAbsoluteUri || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
		{
			return false;
		}

		TopLevel? topLevel = MainWindowTopLevel.Get();

		return topLevel != null && await topLevel.Launcher.LaunchUriAsync(uri);
	}
}
