using Avalonia.Headless;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Xunit;

[assembly: AssemblyFixture(typeof(HeadlessSessionFixture))]

namespace Latiprimere.Documents.Designer.Tests.Fixtures;

/// <summary>
/// Avalonia's headless platform, started once for every test that shows the designer in a window. As in the demo's
/// tests, the session is used directly rather than through <c>Avalonia.Headless.XUnit</c>, and never disposed, as
/// disposing it waits for a dispatcher thread that doesn't end.
/// </summary>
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
