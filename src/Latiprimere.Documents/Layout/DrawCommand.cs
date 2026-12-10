namespace Latiprimere.Documents.Layout;

/// <summary>
/// Something to draw on a page, placed in points from the page's top left.
/// </summary>
internal abstract record DrawCommand
{
	/// <summary>
	/// Gives the command moved down the page.
	/// </summary>
	/// <param name="dy">How far, in points.</param>
	/// <returns>The command.</returns>
	public abstract DrawCommand MovedDown(double dy);
}
