using Avalonia;

namespace Latiprimere.Designer;

/// <summary>
/// Starts Latiprimere Designer.
/// </summary>
internal static class Program
{
	/// <summary>
	/// Runs the designer until its window closes. A path on the command line is opened.
	/// </summary>
	/// <param name="args">The command line: a template to open, or nothing.</param>
	/// <returns>The process exit code.</returns>
	[STAThread]
	public static int Main(string[] args)
	{
		return Program.BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
	}

	/// <summary>
	/// Sets up Avalonia with the designer's app. The XAML previewer calls it too, so it must keep this name.
	/// </summary>
	/// <returns>The app builder.</returns>
	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<App>()
			.UsePlatformDetect()
			.WithInterFont()
			.LogToTrace();
	}
}
