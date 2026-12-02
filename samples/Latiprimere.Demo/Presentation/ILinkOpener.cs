namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Opens a web page in the user's browser.
/// </summary>
internal interface ILinkOpener
{
	/// <summary>
	/// Opens the page, if it is an <c>http</c> or <c>https</c> address; anything else is ignored, as printers give
	/// these addresses and the demo trusts them no more than the printer.
	/// </summary>
	/// <param name="uri">The page's address.</param>
	/// <returns>Whether the browser was asked to open it.</returns>
	Task<bool> OpenAsync(Uri uri);
}
