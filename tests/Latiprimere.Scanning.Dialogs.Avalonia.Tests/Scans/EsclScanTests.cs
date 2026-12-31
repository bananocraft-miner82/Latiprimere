using Latiprimere.FakeEsclScanner;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fixtures;
using Latiprimere.Scanning.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Scans;

/// <summary>
/// The dialog's logic over the network, with the fake eSCL scanner and the services an app registers.
/// </summary>
/// <param name="headless">Runs each test on a UI thread.</param>
public sealed class EsclScanTests(HeadlessSessionFixture headless)
{
	[Fact]
	public async Task GivenAGlassWhenScannedThreeTimesThenOnePdfHasThreePages()
	{
		await using FakeScanner scanner = await FakeScanner.StartAsync
		(
			new FakeScannerOptions { Profile = FakeScannerProfile.GlassOnly },
			TestContext.Current.CancellationToken
		);

		await using ServiceProvider services = EsclScanTests.MakeServices(scanner);

		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await EsclScanTests.OpenAsync(services, scanner);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);
			model.Pages.TurnLeftCommand.Execute(null);
			model.DoneCommand.Execute(null);

			// Assert
			Assert.Null(model.Message);
			Assert.NotNull(model.Result);
			using ScannedPages pages = model.Result;
			using MemoryStream pdf = new MemoryStream();
			await pages.SaveAsPdfAsync(pdf, TestContext.Current.CancellationToken);
			List<(int Width, int Height)> sizes = ScannedPdf.GetPageSizes(pdf.ToArray());
			Assert.Equal(3, sizes.Count);
			Assert.Equal((sizes[0].Height, sizes[0].Width), sizes[2]);
		});
	}

	[Fact]
	public async Task GivenAFeederThatJamsWhenScannedThenTheRestCanFollow()
	{
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		await using ServiceProvider services = EsclScanTests.MakeServices(scanner);

		await headless.RunAsync(async () =>
		{
			// Arrange
			scanner.Behaviour.SheetsInFeeder = 4;
			scanner.Behaviour.JamsAfterPages = 2;
			scanner.Behaviour.Guesses.StoppedFeederState = "ScannerAdfJam";
			ScanDialogModel model = await EsclScanTests.OpenAsync(services, scanner);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			(string?, int) jammed = (model.Message?.Title, model.Pages.Items.Count);
			scanner.Behaviour.JamsAfterPages = null;
			scanner.Behaviour.SheetsInFeeder = 2;
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(("Paper is stuck in the feeder.", 2), jammed);
			Assert.Null(model.Message);
			Assert.Equal(4, model.Pages.Items.Count);
		});
	}

	[Fact]
	public async Task GivenAOneSidedFeederWhenBothSidesAreScannedThenItIsAskedForOneSideTwice()
	{
		await using FakeScanner scanner = await FakeScanner.StartAsync
		(
			new FakeScannerOptions { Profile = FakeScannerProfile.Office with { FeederDuplex = null } },
			TestContext.Current.CancellationToken
		);

		await using ServiceProvider services = EsclScanTests.MakeServices(scanner);

		await headless.RunAsync(async () =>
		{
			// Arrange
			scanner.Behaviour.SheetsInFeeder = 3;
			ScanDialogModel model = await EsclScanTests.OpenAsync(services, scanner);
			model.Form!.IsDuplex = true;

			// Act — the second time the feeder is still empty
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);
			(string?, TwoPassStep) empty = (model.Message?.Title, model.TwoPass);
			scanner.Behaviour.SheetsInFeeder = 3;
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(("There is no paper in the feeder.", TwoPassStep.Backs), empty);
			Assert.Equal((null, TwoPassStep.InOrder, 6), (model.Message, model.TwoPass, model.Pages.Items.Count));
		});
	}

	[Fact]
	public async Task GivenABusyScannerWhenScannedThenItWaitsForIt()
	{
		await using FakeScanner scanner = await FakeScanner.StartAsync
		(
			new FakeScannerOptions { Profile = FakeScannerProfile.GlassOnly },
			TestContext.Current.CancellationToken
		);

		await using ServiceProvider services = EsclScanTests.MakeServices(scanner);

		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await EsclScanTests.OpenAsync(services, scanner);
			scanner.Behaviour.BusyScans = 2;

			// Act
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Null(model.Message);
			Assert.Single(model.Pages.Items);
			Assert.Equal(0, scanner.Behaviour.BusyScans);
		});
	}

	[Fact]
	public async Task GivenAPageThatStallsWhenCancelledThenTheScannerIsToldToStop()
	{
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		await using ServiceProvider services = EsclScanTests.MakeServices(scanner);

		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await EsclScanTests.OpenAsync(services, scanner);
			scanner.Behaviour.StallsInPage = true;
			model.ScanCommand.Execute(null);

			while (!scanner.Requests.Any(request => request.Path.EndsWith("/NextDocument", StringComparison.Ordinal)))
			{
				await Task.Delay(5, TestContext.Current.CancellationToken);
			}

			// Act
			model.CancelCommand.Execute(null);
			await model.Scanning;

			// Assert
			Assert.Contains(scanner.Requests, request => request.Method == "DELETE");
			Assert.Null(model.Message);
			Assert.Empty(model.Pages.Items);
		});
	}

	/// <summary>Registers scanning as an app does, for one scanner by its address.</summary>
	private static ServiceProvider MakeServices(FakeScanner scanner)
	{
		ServiceCollection services = new ServiceCollection();
		services.AddLatiprimereScanning();
		services.AddLatiprimereEscl(options => options.ScannerUris.Add(scanner.ScannerUri));

		return services.BuildServiceProvider();
	}

	/// <summary>Opens the dialog's logic on the scanner, without waiting for the search of the real network.</summary>
	private static async Task<ScanDialogModel> OpenAsync(ServiceProvider services, FakeScanner scanner)
	{
		ScanDialogModel model = new ScanDialogModel(new ScanDialogSetup
		{
			Catalog      = services.GetRequiredService<IScannerCatalog>(),
			Maker        = new FakePageMaker(),
			Memory       = new ScanDialogMemory { ScannerId = "escl:" + scanner.ScannerUri.AbsoluteUri },
			Options      = new ScanOptions { MediaSize = MediaSize.A5 },
			BusyInterval = TimeSpan.FromMilliseconds(20)
		});

		_ = model.StartAsync(); // It never fails

		while (!model.ScanCommand.CanExecute(null))
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}

		return model;
	}
}
