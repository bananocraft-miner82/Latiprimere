using Avalonia;
using Avalonia.Headless;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.Tests;

/// <summary>
/// Starts the demo's app without a screen, for the tests that open its windows.
/// </summary>
public static class TestAppBuilder
{
	/// <summary>
	/// Sets up Avalonia's headless platform with the demo's app, its files in a folder of the tests' own.
	/// <see cref="HeadlessUnitTestSession"/> finds it by this name.
	/// </summary>
	/// <returns>The app builder.</returns>
	public static AppBuilder BuildAvaloniaApp()
	{
		string dataDirectory = Path.Combine(Path.GetTempPath(), "Latiprimere.Demo.Tests", "app");

		return AppBuilder.Configure(() => new App(DemoHost.Create(new DemoPaths(dataDirectory))))
			.UseHeadless(new AvaloniaHeadlessPlatformOptions());
	}
}
