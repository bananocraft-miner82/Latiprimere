using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Cups.Tests;

/// <summary>
/// A CUPS server that is off, over a real connection to a port that refuses it (ADR 0088).
/// </summary>
public sealed class CupsUnreachableServerTests
{
	[Fact]
	public async Task GivenAServerThatIsOffWhenAQueueIsLookedUpThenThrowsPrinterUnreachableExceptionNotNotFound()
	{
		// Arrange — a port held without listening, so the system refuses the connection
		await using FakeSocketPrinter off = FakeSocketPrinter.StartRefusing();
		using IPrintSystem printSystem = CupsPrintSystemFactory.Create(new CupsOptions { Server = $"127.0.0.1:{off.Port}", ConnectTimeout = TimeSpan.FromSeconds(5) });

		// Act
		Func<Task> lookup = () => printSystem.FindPrinterAsync("cups:Raw", TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<PrinterUnreachableException>(lookup);
	}
}
