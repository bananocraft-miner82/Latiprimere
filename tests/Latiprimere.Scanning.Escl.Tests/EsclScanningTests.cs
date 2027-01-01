using System.Diagnostics;
using Latiprimere.FakeEsclScanner;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Scanning.Escl.Tests.Fakes;
using Xunit;

namespace Latiprimere.Scanning.Escl.Tests;

/// <summary>
/// Scanning through the catalog from a fake scanner: the pages, how a scan ends, and what goes wrong on the way.
/// </summary>
public sealed class EsclScanningTests
{
	[Fact]
	public async Task GivenAPageOnTheGlassWhenScannedByDefaultThenOneJpegAndTheScannerIsAskedAsAppleDoes()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		IScanner scanner = await setup.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];

		// Act
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);
		await EsclSetup.ReadAllAsync(job, documents);

		// Assert
		(int number, ScanFormat format, byte[] bytes) = Assert.Single(documents);
		Assert.Equal((1, ScanFormat.Jpeg), (number, format));
		Assert.Equal([0xFF, 0xD8, 0xFF], bytes.Take(3));
		Assert.Equal([0xFF, 0xD9], bytes.TakeLast(2));
		FakeScanSettings asked = Assert.Single(fake.Requests, request => request.Method == "POST").Settings!;
		Assert.Equal(("Platen", "RGB24", "image/jpeg", 300, 300), (asked.InputSource, asked.ColorMode, asked.DocumentFormat, asked.XResolution, asked.YResolution));
		Assert.Equal((ScanSource.Flatbed, ScanColorMode.Color, 300), (job.Options.Source, job.Options.ColorMode, job.Options.Resolution));
		Assert.Equal("1001", job.Id);
	}

	[Theory]
	[InlineData(false, 3)]
	[InlineData(true, 6)]
	public async Task GivenSheetsInTheFeederWhenScannedThenEverySideInOrder(bool isDuplex, int expected)
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(new FakeScannerOptions { Profile = FakeScannerProfile.Different }, TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.SheetsInFeeder = 3;
		fake.Behaviour.NotReadyAnswersPerPage = 2;
		fake.Behaviour.HasRelativeJobLocation = true;
		IScanner scanner = await setup.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];

		// Act — a maker whose scans' addresses have colons, and that isn't ready at once
		await using (IScanJob job = await scanner.StartScanAsync(new ScanOptions { Duplex = isDuplex }, TestContext.Current.CancellationToken))
		{
			await EsclSetup.ReadAllAsync(job, documents);
			Assert.StartsWith("urn:uuid:", job.Id, StringComparison.Ordinal);
		}

		// Assert — and as it said it had completed, it isn't stopped as well
		Assert.Equal(Enumerable.Range(1, expected), documents.Select(document => document.Number));
		Assert.Equal(expected, documents.Select(document => Convert.ToBase64String(document.Bytes)).Distinct(StringComparer.Ordinal).Count());
		Assert.DoesNotContain(fake.Requests, request => request.Method == "DELETE");
	}

	[Fact]
	public async Task GivenSheetsInTheFeederWhenScannedAsPdfInA5AndGreyThenOnePdfOfThatSize()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.SheetsInFeeder = 2;
		IScanner scanner = await setup.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];

		// Act
		await using IScanJob job = await scanner.StartScanAsync
		(
			new ScanOptions { Format = ScanFormat.Pdf, ColorMode = ScanColorMode.Grayscale, MediaSize = MediaSize.A5, Resolution = 200 },
			TestContext.Current.CancellationToken
		);

		await EsclSetup.ReadAllAsync(job, documents);

		// Assert — 148 by 210 mm in 300ths of an inch
		Assert.Equal(ScanFormat.Pdf, Assert.Single(documents).Format);
		FakeScanSettings asked = Assert.Single(fake.Requests, request => request.Method == "POST").Settings!;
		Assert.Equal((1748, 2480, "Grayscale8", 200), (asked.Width, asked.Height, asked.ColorMode, asked.XResolution));
	}

	[Theory]
	[InlineData(ScanFormat.Jpeg, null, 3)]
	[InlineData(ScanFormat.Pdf, null, 3)]
	[InlineData(ScanFormat.Jpeg, 2, 2)]
	public async Task GivenSheetsInTheFeederWhenSavedAsPdfThenOnePdfOfThePagesThatCame(ScanFormat format, int? jamsAfter, int expected)
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.SheetsInFeeder = 3;
		fake.Behaviour.JamsAfterPages = jamsAfter;
		IScanner scanner = await setup.GetScannerAsync(fake);
		using MemoryStream output = new MemoryStream();

		// Act
		await using IScanJob job = await scanner.StartScanAsync(new ScanOptions { Format = format, MediaSize = MediaSize.A4 }, TestContext.Current.CancellationToken);
		Exception? failure = await Record.ExceptionAsync(() => job.SaveAsPdfAsync(output, TestContext.Current.CancellationToken));

		// Assert
		using IRasterDocument pdf = new PdfiumRasterizer().Open(new MemoryStream(output.ToArray()));
		Assert.Equal(jamsAfter is null, failure is null);
		Assert.True(failure is null or ScanException);
		Assert.Equal(expected, pdf.PageCount);
		Assert.InRange(pdf.GetPageSize(0).WidthPoints, 594, 597);
		Assert.InRange(pdf.GetPageSize(0).HeightPoints, 841, 843);
	}

	[Fact]
	public async Task GivenSheetsOnTheGlassOneByOneWhenPutInOnePdfThenAPageForEach()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		IScanner scanner = await setup.GetScannerAsync(fake);
		ScanOptions options = new ScanOptions { Source = ScanSource.Flatbed, MediaSize = MediaSize.A4 };
		using MemoryStream output = new MemoryStream();

		// Act — each scan ended before the next, as a scanner does one at a time
		await using (ScanPdfWriter writer = new ScanPdfWriter(output))
		{
			for (int sheet = 1; sheet <= 3; sheet++)
			{
				await using IScanJob job = await scanner.StartScanAsync(options, TestContext.Current.CancellationToken);
				await writer.AddAsync(job, TestContext.Current.CancellationToken);
			}

			await writer.CompleteAsync(TestContext.Current.CancellationToken);
		}

		// Assert
		using IRasterDocument pdf = new PdfiumRasterizer().Open(new MemoryStream(output.ToArray()));
		Assert.Equal(3, fake.Requests.Count(request => request.Method == "POST"));
		Assert.Equal(3, pdf.PageCount);
		Assert.InRange(pdf.GetPageSize(2).WidthPoints, 594, 597);
		Assert.InRange(pdf.GetPageSize(2).HeightPoints, 841, 843);
	}

	[Fact]
	public async Task GivenAnEmptyFeederWhenScannedFromItThenItIsRefusedWithoutAskingTheScanner()
	{
		// Arrange — a scanner that stops when asked to scan from an empty feeder
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.StopsOnEmptyFeeder = true;
		IScanner scanner = await setup.GetScannerAsync(fake);

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>
		(
			() => scanner.StartScanAsync(new ScanOptions { Source = ScanSource.Feeder }, TestContext.Current.CancellationToken)
		);

		// Assert
		Assert.Equal(ScanFailureReason.FeederEmpty, exception.Reason);
		Assert.False(fake.Behaviour.IsStopped);
		Assert.DoesNotContain(fake.Requests, request => request.Method == "POST");
	}

	[Fact]
	public async Task GivenPaperTakenOutAfterTheCheckWhenScannedThenAPageOfNothingIsAFailureNotADocument()
	{
		// Arrange — the status says loaded, as it did a moment ago
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.StopsOnEmptyFeeder = true;
		fake.Behaviour.StatusXml = "<ScannerStatus><State>Idle</State><AdfState>ScannerAdfLoaded</AdfState></ScannerStatus>";
		IScanner scanner = await setup.GetScannerAsync(fake);
		await using IScanJob job = await scanner.StartScanAsync(new ScanOptions { Source = ScanSource.Feeder }, TestContext.Current.CancellationToken);
		fake.Behaviour.StatusXml = null;
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => EsclSetup.ReadAllAsync(job, documents));

		// Assert
		Assert.Empty(documents);
		Assert.Equal(ScanFailureReason.FeederJam, exception.Reason);
	}

	[Theory]
	[InlineData(ScanSource.Flatbed, false, ScanFailureReason.ScannerStopped, 201)]
	[InlineData(ScanSource.Flatbed, true, ScanFailureReason.ScannerStopped, 503)]
	[InlineData(ScanSource.Feeder, false, ScanFailureReason.FeederJam, null)]
	public async Task GivenAStoppedScannerWhenScannedThenItIsRefusedAsStoppedWhateverItAnswers(ScanSource source, bool saysBusy, ScanFailureReason reason, int? answered)
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.IsStopped = true;
		fake.Behaviour.SaysBusyWhenStopped = saysBusy;
		fake.Behaviour.SheetsInFeeder = 1;
		IScanner scanner = await setup.GetScannerAsync(fake);

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>
		(
			() => scanner.StartScanAsync(new ScanOptions { Source = source }, TestContext.Current.CancellationToken)
		);

		// Assert
		Assert.Equal(reason, exception.Reason);
		Assert.Equal(answered, fake.Requests.SingleOrDefault(request => request.Method == "POST")?.HttpStatus);
		ScannerStatus status = await scanner.GetStatusAsync(TestContext.Current.CancellationToken);
		Assert.Equal((ScannerState.Stopped, ScanFeederState.Jammed), (status.State, status.FeederState));
	}

	[Theory]
	[InlineData(503)]
	[InlineData(409)]
	public async Task GivenAScanGoingOnWhenAnotherIsStartedThenBusyWhicheverWayItIsSaid(int busyStatus)
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.Guesses.BusyStatus = busyStatus;
		IScanner scanner = await setup.GetScannerAsync(fake);
		IScanJob first = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken));
		await first.DisposeAsync();
		await using IScanJob second = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Assert — and disposing the first stopped it
		Assert.Equal((ScanFailureReason.ScannerBusy, busyStatus), (exception.Reason, exception.NativeErrorCode));
		Assert.Equal("1002", second.Id);
	}

	[Fact]
	public async Task GivenAScannerThatLosesASecondScanWhenOneIsStartedThenBusyAndTheFirstGoesOn()
	{
		// Arrange — as a Canon TS7500i: it says the second has started, and lists it as given up
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.LosesScansWhenBusy = true;
		IScanner scanner = await setup.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];
		await using IScanJob first = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken));
		await EsclSetup.ReadAllAsync(first, documents);
		await using IScanJob third = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal((ScanFailureReason.ScannerBusy, 201), (exception.Reason, exception.NativeErrorCode));
		Assert.Single(documents);
	}

	[Fact]
	public async Task GivenSettingsTheScannerRefusesWhenScannedThenTheFailureHasItsAnswer()
	{
		// Arrange — it lists more than it takes
		await using FakeScanner fake = await FakeScanner.StartAsync(new FakeScannerOptions { Profile = FakeScannerProfile.GlassOnly }, TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.CapabilitiesXml = """
			<ScannerCapabilities><Version>2.5</Version><Platen><PlatenInputCaps><MaxWidth>9000</MaxWidth><MaxHeight>9000</MaxHeight></PlatenInputCaps></Platen></ScannerCapabilities>
			""";
		IScanner scanner = await setup.GetScannerAsync(fake);

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken));

		// Assert
		Assert.Equal((ScanFailureReason.Unknown, 409), (exception.Reason, exception.NativeErrorCode));
	}

	[Theory]
	[InlineData(null, ScanFailureReason.ScannerStopped)]
	[InlineData("ScannerAdfJam", ScanFailureReason.FeederJam)]
	public async Task GivenPaperJammingAfterTwoPagesWhenScannedThenTwoDocumentsThenTheFailure(string? feederState, ScanFailureReason reason)
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.SheetsInFeeder = 5;
		fake.Behaviour.JamsAfterPages = 2;
		fake.Behaviour.Guesses.StoppedFeederState = feederState;
		IScanner scanner = await setup.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => EsclSetup.ReadAllAsync(job, documents));

		// Assert
		Assert.Equal(2, documents.Count);
		Assert.Equal((reason, 500), (exception.Reason, exception.NativeErrorCode));
	}

	[Fact]
	public async Task GivenAJamSaidOnlyInTheScansStateWhenScannedThenTheEndIsAFailure()
	{
		// Arrange — no more pages, with 404, as after a good scan
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.SheetsInFeeder = 5;
		fake.Behaviour.JamsAfterPages = 2;
		fake.Behaviour.Guesses.JamStatus = 404;
		IScanner scanner = await setup.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Act
		await Assert.ThrowsAsync<ScanException>(() => EsclSetup.ReadAllAsync(job, documents));

		// Assert
		Assert.Equal(2, documents.Count);
	}

	[Theory]
	[InlineData("<ScannerStatus><State>Idle</State></ScannerStatus>")]
	[InlineData("<ScannerStatus><State>Processing</State><Jobs><JobInfo><JobUri>/eSCL/ScanJobs/1001</JobUri><JobState>Processing</JobState></JobInfo></Jobs></ScannerStatus>")]
	public async Task GivenAScannerThatNeverSaysTheScanCompletedWhenScannedThenItsPagesAreGivenAndThatIsLogged(string status)
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(new FakeScannerOptions { Profile = FakeScannerProfile.GlassOnly }, TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.StatusXml = status;
		IScanner scanner = await setup.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];

		// Act
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);
		await EsclSetup.ReadAllAsync(job, documents);

		// Assert
		Assert.Single(documents);
		Assert.Contains(setup.Logs.Logger.Entries, entry => entry.Message.Contains("didn't say the scan was complete", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenAStatusThatCantBeReadAtTheEndWhenScannedThenTheScanIsntTakenAsComplete()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(new FakeScannerOptions { Profile = FakeScannerProfile.GlassOnly }, TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.StatusXml = "not XML";
		IScanner scanner = await setup.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Act
		await Assert.ThrowsAsync<ScanException>(() => EsclSetup.ReadAllAsync(job, documents));

		// Assert
		Assert.Single(documents);
	}

	[Fact]
	public async Task GivenAScanGoingOnWhenCancelledThenItStopsOnceAndReadingItFails()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		IScanner scanner = await setup.GetScannerAsync(fake);
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Act
		bool isStopped = await job.CancelAsync(TestContext.Current.CancellationToken);
		bool isStoppedAgain = await job.CancelAsync(TestContext.Current.CancellationToken);
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => EsclSetup.ReadAllAsync(job, []));

		// Assert
		Assert.Equal((true, false), (isStopped, isStoppedAgain));
		Assert.Equal(ScanFailureReason.Canceled, exception.Reason);
	}

	[Fact]
	public async Task GivenAPageBeingReadWhenCancelledFromElsewhereThenReadingItSaysSo()
	{
		// Arrange — the page stops halfway, as when the scanner is told to
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake, EsclSetup.QuickTimings with { PageTimeout = TimeSpan.FromMilliseconds(500) });
		fake.Behaviour.StallsInPage = true;
		IScanner scanner = await setup.GetScannerAsync(fake);
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);
		await using IAsyncEnumerator<ScannedDocument> documents = job.GetDocumentsAsync(TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);
		await documents.MoveNextAsync();

		// Act
		Task reading = documents.Current.Content.CopyToAsync(Stream.Null, TestContext.Current.CancellationToken);
		bool isStopped = await job.CancelAsync(TestContext.Current.CancellationToken);
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => reading);

		// Assert — with what happened to the page as its cause
		Assert.True(isStopped);
		Assert.Equal(ScanFailureReason.Canceled, exception.Reason);
		Assert.IsType<ScanException>(exception.InnerException);
	}

	[Fact]
	public async Task GivenACallerThatGivesUpWhileTheScanStartsWhenItHasThenItIsStopped()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(new FakeScannerOptions { Profile = FakeScannerProfile.GlassOnly }, TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		EsclScanner scanner = (EsclScanner)(await setup.System.FindScannerAsync("escl:" + fake.ScannerUri, TestContext.Current.CancellationToken))!;
		ScanOptions options = new ScanOptions { Source = ScanSource.Flatbed, ColorMode = ScanColorMode.Color, Resolution = 300 };
		fake.Behaviour.ResponseDelay = TimeSpan.FromMilliseconds(300);
		using CancellationTokenSource giveUp = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

		// Act
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scanner.StartScanAsync(options, giveUp.Token));
		fake.Behaviour.ResponseDelay = TimeSpan.Zero;
		long started = Stopwatch.GetTimestamp();

		while (!fake.Requests.Any(request => request.Method == "DELETE") && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10))
		{
			await Task.Delay(20, TestContext.Current.CancellationToken);
		}

		// Assert
		Assert.Equal(200, Assert.Single(fake.Requests, request => request.Method == "DELETE").HttpStatus);
	}

	[Fact]
	public async Task GivenAScannerThatStopsHalfwayAPageWhenReadThenItFailsAfterTheLimitAndTheScanIsStopped()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake, EsclSetup.QuickTimings with { PageTimeout = TimeSpan.FromMilliseconds(500) });
		fake.Behaviour.StallsInPage = true;
		IScanner scanner = await setup.GetScannerAsync(fake);
		IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>(() => EsclSetup.ReadAllAsync(job, []));
		await job.DisposeAsync();

		// Assert
		Assert.Contains("0.5", exception.Message.Replace(',', '.'), StringComparison.Ordinal);
		Assert.Contains(fake.Requests, request => request is { Method: "DELETE", HttpStatus: 200 });
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAScannerThatNeverHasThePageWhenWaitedForThenItFailsAfterTheLimit(bool saysNotReady)
	{
		// Arrange — says so again and again, or says nothing
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake, EsclSetup.QuickTimings with { PageTimeout = TimeSpan.FromMilliseconds(400) });
		IScanner scanner = await setup.GetScannerAsync(fake);
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);
		fake.Behaviour.NotReadyAnswersPerPage = saysNotReady ? int.MaxValue : 0;
		fake.Behaviour.ResponseDelay = saysNotReady ? TimeSpan.Zero : TimeSpan.FromSeconds(2);

		// Act
		Func<Task> read = () => EsclSetup.ReadAllAsync(job, []);

		// Assert
		await Assert.ThrowsAsync<ScanException>(read);
	}

	[Fact]
	public async Task GivenAConnectionLostInAPageWhenReadThenItFailsAsAScan()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.DropsConnectionInPage = true;
		IScanner scanner = await setup.GetScannerAsync(fake);
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Act
		Func<Task> read = () => EsclSetup.ReadAllAsync(job, []);

		// Assert
		await Assert.ThrowsAsync<ScanException>(read);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenAPageOverTheLimitWhenReadThenItFailsBeforeMoreIsGiven(bool isEndless)
	{
		// Arrange — without end, or longer than the limit from the start
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.SendsEndlessPage = isEndless;
		long limit = isEndless ? 1_000_000 : 100;
		IScanner scanner = await setup.GetScannerAsync(fake);
		await using IScanJob job = await scanner.StartScanAsync(new ScanOptions { MaxDocumentBytes = limit }, TestContext.Current.CancellationToken);
		using MemoryStream copy = new MemoryStream();

		// Act
		ScanException exception = await Assert.ThrowsAsync<ScanException>
		(
			async () =>
			{
				await foreach (ScannedDocument document in job.GetDocumentsAsync(TestContext.Current.CancellationToken))
				{
					await document.Content.CopyToAsync(copy, TestContext.Current.CancellationToken);
				}
			}
		);

		// Assert
		Assert.Contains(nameof(ScanOptions.MaxDocumentBytes), exception.Message, StringComparison.Ordinal);
		Assert.True(copy.Length <= limit);
	}

	[Fact]
	public async Task GivenAScansAddressAtAnotherHostWhenFollowedThenOnlyItsPathIsAtTheScannerItself()
	{
		// Arrange — a scanner that would send the application elsewhere
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		await using FakeScanner other = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.JobLocation = other.ScannerUri + "/ScanJobs/1001";
		IScanner scanner = await setup.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];

		// Act
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);
		await EsclSetup.ReadAllAsync(job, documents);

		// Assert
		Assert.Single(documents);
		Assert.Empty(other.Requests);
	}

	[Fact]
	public async Task GivenNoUsableAddressForTheScanWhenStartedThenItFails()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.JobLocation = "ftp://somewhere/else";
		IScanner scanner = await setup.GetScannerAsync(fake);

		// Act
		Func<Task> start = () => scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ScanException>(start);
	}

	[Fact]
	public async Task GivenAScanLeftHalfwayWhenDisposedThenItsDocumentIsClosedAndItIsStopped()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.SheetsInFeeder = 3;
		EsclScanner scanner = (EsclScanner)(await setup.System.FindScannerAsync("escl:" + fake.ScannerUri, TestContext.Current.CancellationToken))!;
		IScanJob job = await scanner.StartScanAsync(new ScanOptions { Source = ScanSource.Feeder, ColorMode = ScanColorMode.Color, Resolution = 300 }, TestContext.Current.CancellationToken);
		IAsyncEnumerator<ScannedDocument> documents = job.GetDocumentsAsync(TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);
		await documents.MoveNextAsync();
		Stream content = documents.Current.Content;

		// Act
		await job.DisposeAsync();
		await job.DisposeAsync();

		// Assert
		await Assert.ThrowsAsync<ObjectDisposedException>(async () => await content.ReadExactlyAsync(new byte[1], TestContext.Current.CancellationToken));
		Assert.Single(fake.Requests, request => request.Method == "DELETE");
		Assert.Throws<InvalidOperationException>(() => job.GetDocumentsAsync(TestContext.Current.CancellationToken));
		await documents.DisposeAsync();
	}

	[Fact]
	public async Task GivenAScannerUsedWithoutTheCatalogWhenOptionsAreLeftToItThenRefused()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(new FakeScannerOptions { Profile = FakeScannerProfile.GlassOnly }, TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		IScanner scanner = (await setup.System.FindScannerAsync("escl:" + fake.ScannerUri, TestContext.Current.CancellationToken))!;
		ScanOptions fromFeeder = new ScanOptions { Source = ScanSource.Feeder, ColorMode = ScanColorMode.Color, Resolution = 300 };

		// Act and assert — as is a feeder it hasn't got
		await Assert.ThrowsAsync<NotSupportedException>(() => scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken));
		await Assert.ThrowsAsync<NotSupportedException>(() => scanner.StartScanAsync(fromFeeder, TestContext.Current.CancellationToken));
		Assert.Same(scanner, scanner.GetFeature<EsclScanner>());
	}
}
