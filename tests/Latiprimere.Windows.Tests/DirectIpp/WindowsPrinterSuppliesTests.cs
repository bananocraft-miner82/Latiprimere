using Latiprimere.Ipp;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Windows.DirectIpp;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using SharpIpp.Protocol.Models;
using Xunit;
using IppPrinterState = SharpIpp.Protocol.Models.PrinterState;

namespace Latiprimere.Windows.Tests.DirectIpp;

/// <summary>
/// A Windows queue's supplies in its status: from its IPP printer, or its driver through bidirectional communication,
/// kept for a minute (ADR 0066).
/// </summary>
public sealed class WindowsPrinterSuppliesTests : IDisposable
{
	private const string PrinterName = "Office";                                          // The queue's name
	private const string PortName = "http://printer.local:631/ipp/print";                  // A queue added by URL
	private static readonly Uri PrinterUri = new Uri("ipp://printer.local:631/ipp/print"); // Its IPP printer

	private readonly FakeIppClient client = new FakeIppClient();               // The printer, over IPP
	private readonly FakeWinSpool spool = new FakeWinSpool();                  // The spooler and the driver
	private readonly ManualTimeProvider clock = new ManualTimeProvider();      // Moved on to expire what is kept
	private readonly WindowsIppRoute route;                                    // The queue's route to its printer

	/// <summary>
	/// Initialises a new instance of the <see cref="WindowsPrinterSuppliesTests"/> class.
	/// </summary>
	public WindowsPrinterSuppliesTests()
	{
		this.route = new WindowsIppRoute(new IppPrintContextBuilder().WithClient(this.client).WithDocumentFormats(IppDocumentFormats.Standard).Build(), []);
		this.spool.AddPrinter(new WindowsPrinterRecord { Name = WindowsPrinterSuppliesTests.PrinterName });
	}

	[Fact]
	public async Task GivenADriverReportingItsConsumablesWhenStatusIsReadThenTheyAreItsSupplies()
	{
		// Arrange — as the Canon's WSD queue answered on 2026-12-01
		this.spool.Consumables[WindowsPrinterSuppliesTests.PrinterName] =
		[
			new WindowsConsumableRecord { Name = "Black", Type = "Ink", Level = 70, Color = "Black", IsInstalled = true },
			new WindowsConsumableRecord { Name = "Color", Type = "Ink", Level = 80, Color = "Color", IsInstalled = true },
		];

		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		PrinterSupply[] expected =
		[
			new PrinterSupply { Name = "Black", Type = "ink", Level = 70, Colors = ["#000000"] },
			new PrinterSupply { Name = "Color", Type = "ink", Level = 80, Colors = ["#00FFFF", "#FF00FF", "#FFFF00"] },
		];

		Assert.Equal(expected, status.Supplies);
	}

	[Fact]
	public async Task GivenSuppliesReadWithinAMinuteWhenStatusIsReadAgainThenTheDriverIsAskedOnlyOnceAMinute()
	{
		// Arrange
		this.spool.Consumables[WindowsPrinterSuppliesTests.PrinterName] = [new WindowsConsumableRecord { Name = "Black", Type = "Toner", Level = 40 }];
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);
		_ = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Act
		this.clock.Advance(TimeSpan.FromSeconds(59));
		PrinterStatus kept = await printer.GetStatusAsync(TestContext.Current.CancellationToken);
		int askedWithinAMinute = this.spool.ConsumablesReadCount;
		this.clock.Advance(TimeSpan.FromSeconds(2));
		_ = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(40, Assert.Single(kept.Supplies).Level);
		Assert.Equal(1, askedWithinAMinute);
		Assert.Equal(2, this.spool.ConsumablesReadCount);
	}

	[Fact]
	public async Task GivenADriverThatCantBeAskedWhenStatusIsReadThenItHasNoSuppliesAndTheFailureIsKept()
	{
		// Arrange
		this.spool.ConsumablesFailure = new PrintException("Bidirectional communication isn't available.");
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		PrinterStatus first = await printer.GetStatusAsync(TestContext.Current.CancellationToken);
		PrinterStatus second = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert — the spooler's status is still given
		Assert.Equal(PrinterState.Idle, first.State);
		Assert.Empty(first.Supplies);
		Assert.Empty(second.Supplies);
		Assert.Equal(1, this.spool.ConsumablesReadCount);
	}

	[Fact]
	public async Task GivenAReadThatFailsUnexpectedlyWhenStatusIsReadTwiceThenOnlyTheFirstFailsAndTheSecondHasNoSupplies()
	{
		// Arrange — a fault rather than a driver that can't answer
		this.spool.ConsumablesFailure = new InvalidOperationException("Not expected.");
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		Func<Task> first = () => printer.GetStatusAsync(TestContext.Current.CancellationToken);
		await Assert.ThrowsAsync<InvalidOperationException>(first);
		PrinterStatus second = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert — the failed read is forgotten, and none is tried again within the minute
		Assert.Empty(second.Supplies);
		Assert.Equal(1, this.spool.ConsumablesReadCount);
	}

	[Fact]
	public async Task GivenTheIppRouteWhenStatusIsReadThenTheIppPrintersSuppliesAreGivenAndTheDriverIsntAsked()
	{
		// Arrange
		this.AddIppPrinter("type=toner;unit=percent;maxcapacity=100;level=55;colorantname=black;", "Black Toner");
		this.spool.Consumables[WindowsPrinterSuppliesTests.PrinterName] = [new WindowsConsumableRecord { Name = "Black", Type = "Toner", Level = 50 }];
		WindowsPrinter printer = this.CreatePrinter(withRoute: true);

		// Act
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(new PrinterSupply { Name = "Black Toner", Type = "toner", Level = 55, Colors = ["#000000"] }, Assert.Single(status.Supplies));
		Assert.Equal(0, this.spool.ConsumablesReadCount);
	}

	[Fact]
	public async Task GivenTheIppPrinterCantBeReachedWhenStatusIsReadThenTheDriversSuppliesAreGiven()
	{
		// Arrange
		this.client.AddUnreachable(WindowsPrinterSuppliesTests.PrinterUri);
		this.AddIppPrinter("type=toner;level=55;", "Black Toner");
		this.spool.Consumables[WindowsPrinterSuppliesTests.PrinterName] = [new WindowsConsumableRecord { Name = "Black", Type = "Toner", Level = 50 }];
		WindowsPrinter printer = this.CreatePrinter(withRoute: true);

		// Act
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(new PrinterSupply { Name = "Black", Type = "toner", Level = 50 }, Assert.Single(status.Supplies));
	}

	/// <summary>
	/// Disposes the route and its fake client.
	/// </summary>
	public void Dispose()
	{
		this.route.Dispose();
		this.client.Dispose();
	}

	/// <summary>
	/// Makes the queue's IPP printer report one supply.
	/// </summary>
	/// <param name="supply">Its <c>printer-supply</c> value.</param>
	/// <param name="description">Its description.</param>
	private void AddIppPrinter(string supply, string description)
	{
		this.client.AddPrinter(WindowsPrinterSuppliesTests.PrinterUri, new PrinterAttributesBuilder().WithState(IppPrinterState.Idle).Build());
		this.client.SetAttributeList
		(
			WindowsPrinterSuppliesTests.PrinterUri,
			[
				new IppAttribute(Tag.Enum, "printer-state", (int)IppPrinterState.Idle),
				new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, "printer-supply", supply),
				new IppAttribute(Tag.TextWithoutLanguage, "printer-supply-description", description),
			]
		);
	}

	/// <summary>
	/// Creates the queue under test.
	/// </summary>
	/// <param name="withRoute">Whether it has an IPP route.</param>
	/// <returns>The queue.</returns>
	private WindowsPrinter CreatePrinter(bool withRoute)
	{
		WindowsPrintContextBuilder builder = new WindowsPrintContextBuilder().WithSpool(this.spool).WithTimeProvider(this.clock);

		if (withRoute)
		{
			builder.WithIppRoute(this.route);
		}

		PrinterInfo info = new PrinterInfo { Id = "windows:" + WindowsPrinterSuppliesTests.PrinterName, Name = WindowsPrinterSuppliesTests.PrinterName };

		return new WindowsPrinter(builder.Build(), WindowsPrinterSuppliesTests.PrinterName, driverName: null, WindowsPrinterSuppliesTests.PortName, info);
	}
}
