using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using Xunit;

namespace Latiprimere.Designer.Tests.Fakes;

/// <summary>
/// Avalonia's headless platform, started once for all the tests with windows, as Avalonia has one UI thread. The tests
/// that use it are in its collection, so they take turns.
/// </summary>
[CollectionDefinition(HeadlessSession.Name)]
public sealed class HeadlessSession : ICollectionFixture<HeadlessSession>
{
	/// <summary>The collection's name.</summary>
	public const string Name = "Headless";

	/// <summary>Gets the session.</summary>
	public HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew(typeof(HeadlessSession));

	/// <summary>
	/// Sets up Avalonia without a screen, which the headless session looks for by this name.
	/// </summary>
	/// <returns>The app's builder.</returns>
	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<TestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
	}

	/// <summary>
	/// An app with the theme only.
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
