using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// A configured printer that is off, over a real connection to a port that refuses it (ADR 0088).
/// </summary>
public sealed class IppUnreachablePrinterTests
{
	[Fact]
	public async Task GivenAConfiguredPrinterThatIsOffWhenLookedUpThenThrowsPrinterUnreachableExceptionNotNotFound()
	{
		// Arrange — a port held without listening, so the system refuses the connection
		await using FakeSocketPrinter off = FakeSocketPrinter.StartRefusing();
		Uri printerUri = new Uri($"ipp://127.0.0.1:{off.Port}/ipp/print");
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false, ConnectTimeout = TimeSpan.FromSeconds(5) };
		options.PrinterUris.Add(printerUri);
		using IPrintSystem printSystem = IppNetworkPrintSystemFactory.Create(options);

		// Act
		Func<Task> lookup = () => printSystem.FindPrinterAsync("ipp:" + printerUri.AbsoluteUri, TestContext.Current.CancellationToken);

		// Assert
		PrinterUnreachableException exception = await Assert.ThrowsAsync<PrinterUnreachableException>(lookup);
		Assert.Contains(printerUri.Authority, exception.Message, StringComparison.Ordinal);
	}
}
