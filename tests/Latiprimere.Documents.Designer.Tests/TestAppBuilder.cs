using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// Starts an app with the Fluent theme and no screen, for the tests that show the designer.
/// </summary>
public static class TestAppBuilder
{
	/// <summary>
	/// Sets up Avalonia's headless platform. <see cref="HeadlessUnitTestSession"/> finds it by this name.
	/// </summary>
	/// <returns>The app builder.</returns>
	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<TestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
	}

	/// <summary>
	/// An app with the Fluent theme, as an app hosting the designer has.
	/// </summary>
	public sealed class TestApp : Application
	{
		/// <inheritdoc/>
		public override void Initialize()
		{
			this.Styles.Add(new FluentTheme());
		}
	}
}
