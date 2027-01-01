namespace Latiprimere;

/// <summary>
/// How large a dialog may open on a screen, as with large scaling there may be less room than it asks for.
/// </summary>
internal static class DialogRoom
{
	/// <summary>The most a window's borders take beside its content, which isn't known until it is shown.</summary>
	private const double FrameWidth = 16;

	/// <summary>The most a window's title bar and border take above and below its content.</summary>
	private const double FrameHeight = 48;

	/// <summary>
	/// Finds the room for a window's content.
	/// </summary>
	/// <param name="screenWidth">The width of the screen, without a taskbar, in the window's own units.</param>
	/// <param name="screenHeight">Its height, likewise.</param>
	/// <returns>The most its content can take, or 0 where there is no room.</returns>
	public static (double Width, double Height) Find(double screenWidth, double screenHeight)
	{
		return (Math.Max(screenWidth - DialogRoom.FrameWidth, 0), Math.Max(screenHeight - DialogRoom.FrameHeight, 0));
	}
}
