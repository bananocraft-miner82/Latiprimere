using Avalonia.Headless;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fixtures;
using Xunit;

[assembly: AssemblyFixture(typeof(HeadlessSessionFixture))]

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fixtures;

/// <summary>
/// Avalonia's headless platform, started once for every test of the dialog.
/// </summary>
/// <remarks>
/// As in the demo's and the designer's tests, the session is used directly rather than through
/// <c>Avalonia.Headless.XUnit</c>, and never disposed, as its dispatcher's thread doesn't end.
/// </remarks>
public sealed class HeadlessSessionFixture
{
	/// <summary>Gets the session the tests run in.</summary>
	public HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));

	/// <summary>
	/// Runs a test on the UI thread, with a limit, as a scan that never finishes would otherwise hang the run.
	/// </summary>
	/// <param name="test">The test.</param>
	/// <returns>A task that completes with the test.</returns>
	public Task RunAsync(Func<Task> test)
	{
		return this.Session.Dispatch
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
