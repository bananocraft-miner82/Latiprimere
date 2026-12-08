namespace Latiprimere.Testing.Fakes;

/// <summary>
/// How a <see cref="FakeSocketPrinter"/> ends a connection once the client has sent everything.
/// </summary>
public enum FakeSocketClose
{
	/// <summary>It closes the connection, as many printers do.</summary>
	Close = 0,

	/// <summary>It keeps the connection open until the client closes it, as many printers do too.</summary>
	Never = 1,

	/// <summary>It resets the connection.</summary>
	Reset = 2,
}
