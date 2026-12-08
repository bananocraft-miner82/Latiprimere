using Latiprimere.Testing.Fakes;
using Latiprimere.Testing.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Latiprimere.AppSocket.Tests;

public sealed class AppSocketCatalogTests
{
	[Fact]
	public async Task GivenAnAppSocketPrinterRegisteredWhenTheCatalogListsPrintersThenItIsListedUnderItsPrintSystem()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		await using CatalogFixture fixture = AppSocketCatalogTests.CreateCatalog(fake);

		// Act
		IReadOnlyList<PrinterInfo> printers = await fixture.Catalog.GetPrintersAsync(TestContext.Current.CancellationToken);

		// Assert
		PrinterInfo printer = Assert.Single(printers, printer => printer.Id == fake.PrinterId);
		Assert.Equal("Labels", printer.Name);
		Assert.Equal("AppSocket", printer.PrintSystemName);
		Assert.Empty(fake.Connections);
	}

	[Fact]
	public async Task GivenACatalogPrinterWhenAJobIsSubmittedThenItIsSentAndCanBeFoundAgain()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		await using CatalogFixture fixture = AppSocketCatalogTests.CreateCatalog(fake);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(fake.PrinterId, TestContext.Current.CancellationToken);

		// Act
		IPrintJob job = await printer.SubmitAsync(TestPrintSystems.Raw("^XA^XZ"u8.ToArray()), new PrintOptions { JobName = "Label" }, TestContext.Current.CancellationToken);
		IPrintJob? found = await printer.GetJobAsync(job.Id, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		Assert.NotNull(found);
		IReadOnlyList<FakeSocketConnection> connections = await fake.WaitForEndedConnectionsAsync(1, TimeSpan.FromSeconds(15));
		Assert.Equal("^XA^XZ"u8.ToArray(), connections[0].Data);
	}

	[Fact]
	public async Task GivenCopiesWhenSubmittedThroughTheCatalogThenTheJobIsRefusedBeforeConnecting()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		await using CatalogFixture fixture = AppSocketCatalogTests.CreateCatalog(fake);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(fake.PrinterId, TestContext.Current.CancellationToken);

		// Act and assert — a label's own count, ZPL's ^PQ, is the way
		await Assert.ThrowsAsync<NotSupportedException>(() => printer.SubmitAsync(TestPrintSystems.Raw([1]), new PrintOptions { Copies = 2 }, TestContext.Current.CancellationToken));
		Assert.Empty(fake.Connections);
	}

	[Fact]
	public async Task GivenACatalogPrinterThatAnswersWhenItsStatusIsReadThenItIsIdle()
	{
		// Arrange
		await using FakeSocketPrinter fake = FakeSocketPrinter.Start();
		await using CatalogFixture fixture = AppSocketCatalogTests.CreateCatalog(fake);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(fake.PrinterId, TestContext.Current.CancellationToken);

		// Act
		PrinterStatus status = await printer.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrinterState.Idle, status.State);
	}

	/// <summary>
	/// Builds a catalog with the AppSocket print system and one scripted printer, named "Labels".
	/// </summary>
	/// <param name="fake">The scripted printer.</param>
	/// <returns>The catalog.</returns>
	private static CatalogFixture CreateCatalog(FakeSocketPrinter fake)
	{
		return new CatalogFixture(services => services.AddLatiprimereAppSocket(options =>
		{
			options.Printers.Add(new AppSocketPrinterSettings { Address = fake.Address, Name = "Labels" });
			options.CloseTimeout = TimeSpan.FromSeconds(5);
		}));
	}
}
