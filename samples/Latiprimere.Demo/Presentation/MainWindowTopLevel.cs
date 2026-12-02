using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Finds the main window's top level, through which Avalonia gives the launcher and the clipboard.
/// </summary>
internal static class MainWindowTopLevel
{
	/// <summary>
	/// Gets the main window's top level.
	/// </summary>
	/// <returns>The top level, or null before the window has opened or without a desktop.</returns>
	public static TopLevel? Get()
	{
		return Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: Window window }
			? TopLevel.GetTopLevel(window)
			: null;
	}
}
