using Avalonia.Headless;
using Latiprimere.Demo.Tests.Fixtures;
using Xunit;

[assembly: AssemblyFixture(typeof(HeadlessSessionFixture))]

namespace Latiprimere.Demo.Tests.Fixtures;

/// <summary>
/// Avalonia's headless platform with the demo's app, started once for every test that opens a window.
/// </summary>
/// <remarks>
/// <para>
/// Tests run their window code through <see cref="HeadlessUnitTestSession.Dispatch{TResult}(Func{Task{TResult}}, CancellationToken)"/>,
/// on Avalonia's UI thread. The session is used directly rather than through <c>Avalonia.Headless.XUnit</c>'s
/// <c>[AvaloniaFact]</c>, which is built for xUnit v3's 3.x releases and fails to find its tests under 4.x.
/// </para>
/// <para>
/// The session is never disposed, as <c>Avalonia.Headless.XUnit</c> doesn't dispose its own: disposing it waits for
/// its dispatcher's thread, which doesn't end, and hangs the test run. It ends with the test process.
/// </para>
/// </remarks>
public sealed class HeadlessSessionFixture
{
	/// <summary>
	/// Initialises a new instance of the <see cref="HeadlessSessionFixture"/> class, starting the session.
	/// </summary>
	public HeadlessSessionFixture()
	{
		this.Session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
	}

	/// <summary>Gets the session the window tests run in.</summary>
	public HeadlessUnitTestSession Session { get; }
}
