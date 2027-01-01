using Avalonia;
using Avalonia.Headless;
using Latiprimere.Scanning.Dialogs.Avalonia.Decoding.Tests.Fixtures;
using Xunit;

[assembly: AssemblyFixture(typeof(SkiaFixture))]

namespace Latiprimere.Scanning.Dialogs.Avalonia.Decoding.Tests.Fixtures;

/// <summary>
/// An app without a screen, but with Skia, which every desktop app with Avalonia decodes and draws images with.
/// </summary>
/// <remarks>
/// As in the dialog's other tests, the session is used directly rather than through <c>Avalonia.Headless.XUnit</c>, and
/// never disposed, as its dispatcher's thread doesn't end.
/// </remarks>
public sealed class SkiaFixture
{
	/// <summary>The session the tests run in.</summary>
	private readonly HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(SkiaFixture), AvaloniaTestIsolationLevel.PerAssembly);

	/// <summary>
	/// Initialises a new instance of the <see cref="SkiaFixture"/> class, once Avalonia is there: the tests that only decode
	/// and save run beside this session, and need it too. That is also why it isn't started again for each test.
	/// </summary>
	public SkiaFixture()
	{
		this.session.Dispatch(() => { }, CancellationToken.None).GetAwaiter().GetResult();
	}

	/// <summary>
	/// Sets up Avalonia. <see cref="HeadlessUnitTestSession"/> finds it by this name.
	/// </summary>
	/// <returns>The app builder.</returns>
	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<Application>()
			.UseSkia()
			.UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
	}

	/// <summary>
	/// Runs a test on the UI thread, with a limit, as one that never finishes would otherwise hang the run.
	/// </summary>
	/// <param name="test">The test.</param>
	/// <returns>A task that completes with the test.</returns>
	public Task RunAsync(Func<Task> test)
	{
		return this.session.Dispatch
		(
			async () =>
			{
				await test().WaitAsync(TimeSpan.FromSeconds(30));

				return true;
			},
			TestContext.Current.CancellationToken
		);
	}
}
