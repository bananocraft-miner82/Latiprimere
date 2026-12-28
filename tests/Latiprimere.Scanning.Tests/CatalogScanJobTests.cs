using System.Diagnostics;
using Latiprimere.Scanning.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Scanning.Tests;

/// <summary>
/// A scan started through the catalog: its documents, and what is traced and measured. Each test names its scan system
/// uniquely, as tests running at the same time hear each other's telemetry.
/// </summary>
public sealed class CatalogScanJobTests
{
	[Fact]
	public async Task GivenPagesWhenReadThenEachComesInOrderAndIsClosedBeforeTheNext()
	{
		// Arrange
		FakeScanJob fake = new FakeScanJob { Pages = 3 };
		await using IScanJob job = await CatalogScanJobTests.StartAsync("Fake", new FakeScanner { Job = fake });
		List<int> numbers = new List<int>();

		// Act
		await foreach (ScannedDocument document in job.GetDocumentsAsync(TestContext.Current.CancellationToken))
		{
			numbers.Add(document.Number);
			Assert.True(document.Content.CanRead);
			Assert.All(fake.Given.SkipLast(1), earlier => Assert.False(earlier.CanRead));
		}

		// Assert
		Assert.Equal([1, 2, 3], numbers);
		Assert.All(fake.Given, page => Assert.False(page.CanRead));
		Assert.True(fake.IsEnumeratorDisposed);
	}

	[Fact]
	public async Task GivenTheCallerStoppingEarlyWhenReadThenThePageIsClosedAndTheScanLetGo()
	{
		// Arrange
		FakeScanJob fake = new FakeScanJob { Pages = 3 };
		IScanJob job = await CatalogScanJobTests.StartAsync("Fake", new FakeScanner { Job = fake });

		// Act
		await foreach (ScannedDocument document in job.GetDocumentsAsync(TestContext.Current.CancellationToken))
		{
			Assert.Equal(1, document.Number);
			break;
		}

		await job.DisposeAsync();

		// Assert
		Assert.False(Assert.Single(fake.Given).CanRead);
		Assert.True(fake.IsEnumeratorDisposed);
		Assert.True(fake.IsDisposed);
	}

	[Fact]
	public async Task GivenDocumentsAskedForWhenAskedForAgainThenThrowsAtOnce()
	{
		// Arrange
		await using IScanJob job = await CatalogScanJobTests.StartAsync("Fake", new FakeScanner());
		_ = job.GetDocumentsAsync(TestContext.Current.CancellationToken);

		// Act
		Action again = () => job.GetDocumentsAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Throws<InvalidOperationException>(again);
	}

	[Fact]
	public async Task GivenAJamAfterTwoPagesWhenReadThenBothComeAndItsReasonIsThrown()
	{
		// Arrange
		ScanException jam = new ScanException("Paper is stuck") { Reason = ScanFailureReason.FeederJam };
		await using IScanJob job = await CatalogScanJobTests.StartAsync("Fake", new FakeScanner { Job = new FakeScanJob { Pages = 2, FailureAfterPages = jam } });
		int pages = 0;

		// Act
		Func<Task> read = async () =>
		{
			await foreach (ScannedDocument document in job.GetDocumentsAsync(TestContext.Current.CancellationToken))
			{
				pages = document.Number;
			}
		};

		// Assert
		ScanException exception = await Assert.ThrowsAsync<ScanException>(read);
		Assert.Equal(ScanFailureReason.FeederJam, exception.Reason);
		Assert.Equal(2, pages);
	}

	[Fact]
	public async Task GivenATokenFromWithCancellationWhenCancelledThenReadingStopsAndItIsntTracedAsAFailure()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogScanJobTests.UniqueName();
		await using IScanJob job = await CatalogScanJobTests.StartAsync(system, new FakeScanner { Job = new FakeScanJob { Pages = 3 } });
		using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

		// Act
		Func<Task> read = async () =>
		{
			await foreach (ScannedDocument document in job.GetDocumentsAsync(CancellationToken.None).WithCancellation(cancellation.Token))
			{
				await cancellation.CancelAsync();
			}
		};

		// Assert
		await Assert.ThrowsAnyAsync<OperationCanceledException>(read);
		Activity last = recorder.FindSpans("latiprimere.scan.get_document", "latiprimere.scan_system", system)[^1];
		Assert.Equal(true, last.GetTagItem("latiprimere.caller_canceled"));
		Assert.Equal(ActivityStatusCode.Unset, last.Status);
	}

	[Fact]
	public async Task GivenAListenerWhenScannedThenTheScanItsDocumentsAndCancellingAreTracedAndMeasured()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogScanJobTests.UniqueName();
		FakeScanner scanner = new FakeScanner { Job = new FakeScanJob { Pages = 2 } };

		// Act
		await using IScanJob job = await CatalogScanJobTests.StartAsync(system, scanner, new ScanOptions { Source = ScanSource.Feeder });

		await foreach (ScannedDocument document in job.GetDocumentsAsync(TestContext.Current.CancellationToken))
		{
			// Read only to the end
		}

		bool isCanceled = await job.CancelAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.False(isCanceled);
		Activity start = Assert.Single(recorder.FindSpans("latiprimere.scan.start", "latiprimere.scan_system", system));
		Assert.Equal("scanner-1", start.GetTagItem("latiprimere.scanner.id"));
		Assert.Equal("scan-7", start.GetTagItem("latiprimere.scan.id"));
		Assert.Equal("feeder", start.GetTagItem("latiprimere.scan.source"));
		Assert.Equal("jpeg", start.GetTagItem("latiprimere.scan.format"));

		// The last is the one that found there were no more
		IReadOnlyList<Activity> documents = recorder.FindSpans("latiprimere.scan.get_document", "latiprimere.scan_system", system);
		Assert.Equal([1, 2, null], documents.Select(span => span.GetTagItem("latiprimere.scan.document.number") as int?));
		Assert.Equal(false, Assert.Single(recorder.FindSpans("latiprimere.scan.cancel", "latiprimere.scan_system", system)).GetTagItem("latiprimere.scan.canceled"));

		Assert.False(Assert.Single(recorder.FindMeasurements("latiprimere.scan.start.duration", "latiprimere.scan_system", system)).Tags.ContainsKey("error.type"));
		Assert.Equal(2, recorder.FindMeasurements("latiprimere.scan.documents", "latiprimere.scan_system", system).Count);
	}

	[Fact]
	public async Task GivenABusyScannerWhenStartedThenItsReasonIsThrownAndOnlyTheKindOfFailureIsRecorded()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogScanJobTests.UniqueName();
		FakeScanner scanner = new FakeScanner { StartFailure = new ScanException("Busy with Ann's contract") { Reason = ScanFailureReason.ScannerBusy } };

		// Act
		Func<Task> start = () => CatalogScanJobTests.StartAsync(system, scanner);

		// Assert
		Assert.Equal(ScanFailureReason.ScannerBusy, (await Assert.ThrowsAsync<ScanException>(start)).Reason);
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.scan.start", "latiprimere.scan_system", system));
		Assert.Equal("Latiprimere.Scanning.ScanException", span.GetTagItem("error.type"));
		Assert.Null(span.StatusDescription);
		Assert.DoesNotContain(span.Events.SelectMany(spanEvent => spanEvent.Tags), tag => tag.Value is string text && text.Contains("Ann", StringComparison.Ordinal));
		Assert.Equal("Latiprimere.Scanning.ScanException", Assert.Single(recorder.FindMeasurements("latiprimere.scan.start.duration", "latiprimere.scan_system", system)).Tags["error.type"]);
	}

	[Fact]
	public async Task GivenACatalogsScannerWhenAskedForFeaturesThenIScannerIsItselfAndTheRestTheScanSystems()
	{
		// Arrange
		FakeScanner fake = new FakeScanner();
		ScannerCatalog catalog = new ScannerCatalog([new FakeScanSystem("Fake", fake)]);
		IScanner scanner = await catalog.GetScannerAsync("scanner-1", TestContext.Current.CancellationToken);

		// Act
		IScanner? itself = scanner.GetFeature<IScanner>();
		FakeScanner? inner = scanner.GetFeature<FakeScanner>();

		// Assert — so nobody gets round the checks by accident
		Assert.Same(scanner, itself);
		Assert.Same(fake, inner);
		Assert.Null(scanner.GetFeature<string>());
	}

	[Fact]
	public async Task GivenACatalogsScanWhenAskedForFeaturesThenIScanJobIsItselfAndTheRestTheScanSystems()
	{
		// Arrange
		FakeScanner fake = new FakeScanner();
		ScannerCatalog catalog = new ScannerCatalog([new FakeScanSystem("Fake", fake)]);
		IScanner scanner = await catalog.GetScannerAsync("scanner-1", TestContext.Current.CancellationToken);
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);

		// Act
		IScanJob? itself = job.GetFeature<IScanJob>();
		FakeScanJob? inner = job.GetFeature<FakeScanJob>();

		// Assert
		Assert.Same(job, itself);
		Assert.NotNull(inner);
		Assert.Null(job.GetFeature<string>());
	}

	/// <summary>
	/// Starts a scan through a catalog.
	/// </summary>
	/// <param name="system">The scan system's name.</param>
	/// <param name="scanner">The scanner.</param>
	/// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
	/// <returns>The scan.</returns>
	private static async Task<IScanJob> StartAsync(string system, FakeScanner scanner, ScanOptions? options = null)
	{
		ScannerCatalog catalog = new ScannerCatalog([new FakeScanSystem(system, scanner)]);
		IScanner found = await catalog.GetScannerAsync(scanner.Info.Id, TestContext.Current.CancellationToken);

		return await found.StartScanAsync(options ?? ScanOptions.Default, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Makes a scan system's name no other test has.
	/// </summary>
	/// <returns>The name.</returns>
	private static string UniqueName()
	{
		return "Fake " + Guid.NewGuid().ToString("N");
	}
}
