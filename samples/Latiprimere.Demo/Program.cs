using Avalonia;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo;

/// <summary>
/// Starts the demo app.
/// </summary>
internal static class Program
{
	/// <summary>
	/// Runs the demo until its window closes, or, with <c>--startup-check</c>, runs the start-up check and exits with
	/// its result.
	/// </summary>
	/// <param name="args">The command line.</param>
	/// <returns>The process exit code.</returns>
	[STAThread]
	public static int Main(string[] args)
	{
		if (StartupCheck.IsRequested(args))
		{
			return Program.RunStartupCheck(args);
		}

		return Program.BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
	}

	/// <summary>
	/// Sets up Avalonia with the demo's app. The XAML previewer calls it too, so it must keep this name.
	/// </summary>
	/// <returns>The app builder.</returns>
	public static AppBuilder BuildAvaloniaApp()
	{
		return Program.Configure(AppBuilder.Configure<App>());
	}

	/// <summary>
	/// Runs the start-up check, with the demo's settings in a new temporary folder, so neither the user's settings nor
	/// an earlier run's change what it finds; the folder is deleted afterwards.
	/// </summary>
	/// <param name="args">The command line.</param>
	/// <returns>The check's exit code.</returns>
	private static int RunStartupCheck(string[] args)
	{
		string folder = Path.Combine(Path.GetTempPath(), "Latiprimere.Demo.StartupCheck", Guid.NewGuid().ToString("N"));

		Directory.CreateDirectory(folder);

		try
		{
			StartupCheck check = new StartupCheck(Console.Out, Console.Error);

			// The app owns the host from here, and disposes it when it closes
			return Program.Configure(AppBuilder.Configure(() => new App(DemoHost.Create(new DemoPaths(folder)), check)))
				.StartWithClassicDesktopLifetime(args);
		}
		finally
		{
			Program.DeleteFolder(folder);
		}
	}

	/// <summary>
	/// Applies the demo's Avalonia settings to a builder.
	/// </summary>
	/// <param name="builder">The builder.</param>
	/// <returns>The same builder.</returns>
	private static AppBuilder Configure(AppBuilder builder)
	{
		return builder
			.UsePlatformDetect()
			.WithInterFont()
			.LogToTrace();
	}

	/// <summary>
	/// Deletes the start-up check's folder; one that can't be deleted is left for the system to clear.
	/// </summary>
	/// <param name="folder">The folder.</param>
	private static void DeleteFolder(string folder)
	{
		try
		{
			Directory.Delete(folder, recursive: true);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
