using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.AppSocket.Tests;

public sealed class AppSocketPrintSystemTests
{
	[Fact]
	public async Task GivenConfiguredPrintersWhenListedThenTheyAreGivenWithTheirSettingsAndAnUnknownState()
	{
		// Arrange — one named, with a location and model, and one with only an address
		AppSocketOptions options = new AppSocketOptions();

		options.Printers.Add(new AppSocketPrinterSettings
		{
			Address      = new Uri("socket://192.168.1.30"),
			Name         = "Dock 3 labels",
			Location     = "Warehouse",
			MakeAndModel = "Zebra ZD421"
		});

		options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://192.168.1.31:9101") });
		using IPrintSystem printSystem = AppSocketPrintSystemFactory.Create(options);

		// Act
		IReadOnlyList<PrinterInfo> printers = await printSystem.GetPrintersAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, printers.Count);
		Assert.Equal("socket://192.168.1.30:9100", printers[0].Id);
		Assert.Equal("Dock 3 labels", printers[0].Name);
		Assert.Equal("Warehouse", printers[0].Location);
		Assert.Equal("Zebra ZD421", printers[0].MakeAndModel);
		Assert.Equal(PrinterState.Unknown, printers[0].State);
		Assert.False(printers[0].IsDefault);
		Assert.Equal("socket://192.168.1.31:9101", printers[1].Id);
		Assert.Equal("192.168.1.31:9101", printers[1].Name);
		Assert.False(printers[1].IsDefault);
	}

	[Fact]
	public async Task GivenADefaultPrinterWhenLookedUpThenItIsFoundAndMarkedDefault()
	{
		// Arrange
		AppSocketOptions options = new AppSocketOptions { DefaultPrinterAddress = new Uri("socket://receipts:9100") };
		options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://labels") });
		options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://receipts") });
		using IPrintSystem printSystem = AppSocketPrintSystemFactory.Create(options);

		// Act
		IPrinter? printer = await printSystem.FindDefaultPrinterAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(printer);
		Assert.Equal("socket://receipts:9100", printer.Info.Id);
		Assert.True(printer.Info.IsDefault);
	}

	[Fact]
	public async Task GivenNoDefaultPrinterWhenLookedUpThenThereIsNone()
	{
		// Arrange
		AppSocketOptions options = new AppSocketOptions();
		options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://labels") });
		using IPrintSystem printSystem = AppSocketPrintSystemFactory.Create(options);

		// Act
		IPrinter? printer = await printSystem.FindDefaultPrinterAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(printer);
	}

	[Theory]
	[InlineData("socket://labels:9100")]
	[InlineData("socket://labels")]
	[InlineData("SOCKET://Labels:9100")]
	public async Task GivenAConfiguredPrintersAddressInAnyFormWhenLookedUpThenTheSamePrinterIsFound(string printerId)
	{
		// Arrange — printerId names the configured printer (provided by InlineData above)
		AppSocketOptions options = new AppSocketOptions();
		options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://labels"), Name = "Labels" });
		using IPrintSystem printSystem = AppSocketPrintSystemFactory.Create(options);
		IPrinter? first = await printSystem.FindPrinterAsync("socket://labels:9100", TestContext.Current.CancellationToken);

		// Act
		IPrinter? printer = await printSystem.FindPrinterAsync(printerId, TestContext.Current.CancellationToken);

		// Assert — the same printer, so its jobs and connection are shared
		Assert.Same(first, printer);
		Assert.Equal("Labels", printer!.Info.Name);
	}

	[Fact]
	public async Task GivenAnAddressThatIsNotConfiguredWhenLookedUpThenNothingIsFoundWithoutConnecting()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null);

		// Act
		IPrinter? printer = await printSystem.FindPrinterAsync(fake.PrinterId, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(printer);
		Assert.Empty(fake.Connections);
	}

	[Fact]
	public async Task GivenAnyAddressAllowedWhenAnAddressThatIsNotConfiguredIsLookedUpThenItIsFoundAndPrintedTo()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		using IPrintSystem printSystem = TestPrintSystems.Create(options => options.AllowAnyPrinterAddress = true);

		// Act
		IPrinter? printer = await printSystem.FindPrinterAsync(fake.PrinterId, TestContext.Current.CancellationToken);
		await printer!.SubmitAsync(TestPrintSystems.Raw([1, 2, 3]), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal($"127.0.0.1:{fake.Port}", printer.Info.Name);
		Assert.Same(printer, await printSystem.FindPrinterAsync(fake.PrinterId, TestContext.Current.CancellationToken));
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, TimeSpan.FromSeconds(10));
		Assert.Equal(new byte[] { 1, 2, 3 }, connections[0].Data);
	}

	[Theory]
	[InlineData("ipp:ipp://10.0.0.5/ipp/print")]
	[InlineData("windows:Labels")]
	[InlineData("socket://10.0.0.5/raw")]
	public async Task GivenAnIdentifierThatIsNotAnAddressWhenLookedUpThenNothingIsFound(string printerId)
	{
		// Arrange — even with any address allowed
		using IPrintSystem printSystem = TestPrintSystems.Create(options => options.AllowAnyPrinterAddress = true);

		// Act
		IPrinter? printer = await printSystem.FindPrinterAsync(printerId, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(printer);
	}

	[Fact]
	public async Task GivenManyAddressesLookedUpWhenTheLimitIsPassedThenIdlePrintersAreForgotten()
	{
		// Arrange
		using IPrintSystem printSystem = TestPrintSystems.Create(options => options.AllowAnyPrinterAddress = true);
		IPrinter? first = await printSystem.FindPrinterAsync("socket://10.0.0.1", TestContext.Current.CancellationToken);

		// Act
		for (int index = 2; index <= AppSocketPrintSystem.MaxUnconfiguredPrinters + 1; index++)
		{
			await printSystem.FindPrinterAsync($"socket://10.0.{index / 250}.{index % 250}", TestContext.Current.CancellationToken);
		}

		IPrinter? again = await printSystem.FindPrinterAsync("socket://10.0.0.1", TestContext.Current.CancellationToken);

		// Assert — found again, but as a new printer, the first having been forgotten
		Assert.NotNull(again);
		Assert.NotSame(first, again);
	}

	[Fact]
	public void GivenThePrintSystemWhenAskedThenItIsTheAppSocketOneAndSupported()
	{
		// Arrange
		using IPrintSystem printSystem = TestPrintSystems.Create(configure: null);

		// Act and assert
		Assert.Equal("AppSocket", printSystem.Name);
		Assert.True(printSystem.IsSupported);
	}

	[Fact]
	public async Task GivenADisposedPrintSystemWhenUsedThenItThrowsObjectDisposedException()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		IPrintSystem printSystem = TestPrintSystems.Create(configure: null, fake);
		IPrinter printer = await TestPrintSystems.GetPrinterAsync(printSystem, fake);

		// Act
		printSystem.Dispose();

		// Assert
		await Assert.ThrowsAsync<ObjectDisposedException>(() => printSystem.GetPrintersAsync(TestContext.Current.CancellationToken));
		await Assert.ThrowsAsync<ObjectDisposedException>(() => printSystem.FindPrinterAsync(fake.PrinterId, TestContext.Current.CancellationToken));
		await Assert.ThrowsAsync<ObjectDisposedException>(() => printer.SubmitAsync(TestPrintSystems.Raw([1]), PrintOptions.Default, TestContext.Current.CancellationToken));
	}
}
