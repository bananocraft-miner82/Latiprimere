using Avalonia;

namespace Latiprimere.Demo;

/// <summary>
/// Starts the demo app.
/// </summary>
internal static class Program
{
	/// <summary>
	/// Runs the demo until its window closes.
	/// </summary>
	/// <param name="args">The command line, which the demo doesn't use.</param>
	/// <returns>The process exit code.</returns>
	[STAThread]
	public static int Main(string[] args)
	{
		return Program.BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
	}

	/// <summary>
	/// Sets up Avalonia with the demo's app. The XAML previewer calls it too, so it must keep this name.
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
