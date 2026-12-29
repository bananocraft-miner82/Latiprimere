using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Fixtures;

/// <summary>
/// Double-clicks in a headless window, however slow the machine. Avalonia counts two presses as a double-click only
/// when they're close enough together by the clock, and everything the first one sets off runs before the second: the
/// first time, on a busy build server, that alone can take too long.
/// </summary>
internal static class DoubleClicks
{
	/// <summary>The most presses to try before giving up.</summary>
	private const int MostPresses = 10;

	/// <summary>
	/// Double-clicks with the left button.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="at">Where in it.</param>
	public static void DoubleClick(this Window window, Point at)
	{
		window.PressTwice(at);
		window.MouseUp(at, MouseButton.Left);
		Dispatcher.UIThread.RunJobs();
	}

	/// <summary>
	/// Clicks with the left button and presses it again, without letting go. A second press that came too late counts
	/// as a first one, so it's let go and pressed once more, which is quick now that the slow work is done.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="at">Where in it.</param>
	public static void PressTwice(this Window window, Point at)
	{
		int count = 0;

		void onPressed(object? sender, PointerPressedEventArgs e)
		{
			count = e.ClickCount;
		}

		window.AddHandler(InputElement.PointerPressedEvent, onPressed, RoutingStrategies.Tunnel, handledEventsToo: true);

		try
		{
			window.MouseDown(at, MouseButton.Left);

			for (int presses = 1; presses < DoubleClicks.MostPresses && count != 2; presses++)
			{
				window.MouseUp(at, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				window.MouseDown(at, MouseButton.Left);
			}
		}
		finally
		{
			window.RemoveHandler(InputElement.PointerPressedEvent, onPressed);
		}

		Assert.Equal(2, count);
	}
}
