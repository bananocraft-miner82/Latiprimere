using System.Net.Sockets;
using Latiprimere.Scanning.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Latiprimere.Scanning.Tests;

public sealed class ScannerCatalogTests
{
	[Fact]
	public void GivenNullScanSystemsWhenConstructedThenThrowsArgumentNullException()
	{
		// Arrange
		IEnumerable<IScanSystem>? scanSystems = null;

		// Act — the null-forgiving operator is deliberate: the test checks the null guard
		Func<ScannerCatalog> create = () => new ScannerCatalog(scanSystems!);

		// Assert
		Assert.Throws<ArgumentNullException>(create);
	}

	[Fact]
	public async Task GivenNoSupportedScanSystemWhenUsedThenEveryCallThrowsAndItIsNeverAsked()
	{
		// Arrange
		FakeScanSystem unsupported = new FakeScanSystem("Unsupported", new FakeScanner()) { IsSupported = false };
		ScannerCatalog catalog = new ScannerCatalog([unsupported]);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		Func<Task> list = () => catalog.GetScannersAsync(cancellationToken);
		Func<Task> listing = () => catalog.GetScannerListingAsync(cancellationToken);
		Func<Task> get = () => catalog.GetScannerAsync("scanner-1", cancellationToken);

		// Assert
		await Assert.ThrowsAsync<ScanSystemUnavailableException>(list);
		await Assert.ThrowsAsync<ScanSystemUnavailableException>(listing);
		await Assert.ThrowsAsync<ScanSystemUnavailableException>(get);
		Assert.Equal(0, unsupported.RequestCount);
	}

	[Fact]
	public async Task GivenSlowScanSystemsWhenListedThenAskedAtOnceAndKeptInOrderEachNamed()
	{
		// Arrange — neither answers until both have been asked; one claims to be another
		TaskCompletionSource release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		FakeScanner claiming = new FakeScanner { Info = new ScannerInfo { Id = "b", Name = "B", ScanSystemName = "First" } };
		FakeScanSystem first = new FakeScanSystem("First", new FakeScanner("a")) { ListingGate = release.Task };
		FakeScanSystem second = new FakeScanSystem("Second", claiming) { ListingGate = release.Task };
		ScannerCatalog catalog = new ScannerCatalog([first, second]);

		// Act
		Task<IReadOnlyList<ScannerInfo>> listing = catalog.GetScannersAsync(TestContext.Current.CancellationToken);
		await Task.WhenAll(first.ListingStarted, second.ListingStarted).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
		release.SetResult();
		IReadOnlyList<ScannerInfo> scanners = await listing;

		// Assert
		Assert.Equal([("a", "First"), ("b", "Second")], scanners.Select(scanner => (scanner.Id, scanner.ScanSystemName)));
	}

	[Fact]
	public async Task GivenOneScanSystemFailingWhenListedThenTheOthersScannersComeAndItIsReportedAndLogged()
	{
		// Arrange — a network failure, not one of Latiprimere's own exceptions
		SocketException failure = new SocketException((int)SocketError.NetworkUnreachable);
		using RecordingLoggerFactory logging = new RecordingLoggerFactory();

		ScannerCatalog catalog = new ScannerCatalog
		(
			[new FakeScanSystem("Broken") { FailureToThrow = failure }, new FakeScanSystem("Working", new FakeScanner())],
			logging.CreateLogger<ScannerCatalog>()
		);

		// Act
		IReadOnlyList<ScannerInfo> scanners = await catalog.GetScannersAsync(TestContext.Current.CancellationToken);
		ScannerListing listing = await catalog.GetScannerListingAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("scanner-1", Assert.Single(scanners).Id);
		Assert.Equal("scanner-1", Assert.Single(listing.Scanners).Id);
		SkippedScanSystem skipped = Assert.Single(listing.SkippedScanSystems);
		Assert.Equal("Broken", skipped.ScanSystemName);
		Assert.Same(failure, skipped.Exception.InnerException);
		Assert.Contains("Broken", skipped.Exception.Message, StringComparison.Ordinal);
		Assert.Equal(2, logging.Logger.Entries.Count(entry => entry.Level == LogLevel.Warning));
	}

	[Fact]
	public async Task GivenTheOnlyScanSystemFailingWhenListedThenItsExceptionIsThrownAsItWas()
	{
		// Arrange
		ScanException failure = new ScanException("No answer") { NativeErrorCode = 500 };
		ScannerCatalog catalog = new ScannerCatalog([new FakeScanSystem("Broken") { FailureToThrow = failure }]);

		// Act
		Func<Task> list = () => catalog.GetScannersAsync(TestContext.Current.CancellationToken);
		ScannerListing listing = await catalog.GetScannerListingAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Same(failure, await Assert.ThrowsAsync<ScanException>(list));
		Assert.Empty(listing.Scanners);
		Assert.Same(failure, Assert.Single(listing.SkippedScanSystems).Exception);
	}

	[Fact]
	public async Task GivenEveryScanSystemFailingWhenListedThenAllTheFailuresAreInside()
	{
		// Arrange
		ScanException[] failures = [new ScanException("One"), new ScanException("Two")];
		ScannerCatalog catalog = new ScannerCatalog(failures.Select(failure => new FakeScanSystem(failure.Message) { FailureToThrow = failure }));

		// Act
		Func<Task> list = () => catalog.GetScannersAsync(TestContext.Current.CancellationToken);

		// Assert
		ScanException exception = await Assert.ThrowsAsync<ScanException>(list);
		Assert.Equal(failures, Assert.IsType<AggregateException>(exception.InnerException).InnerExceptions);
	}

	[Fact]
	public async Task GivenAScanSystemWithABugWhenListedThenTheBugIsSeen()
	{
		// Arrange
		FakeScanSystem buggy = new FakeScanSystem("Buggy") { FailureToThrow = new InvalidOperationException("A bug") };
		ScannerCatalog catalog = new ScannerCatalog([buggy, new FakeScanSystem("Working", new FakeScanner())]);

		// Act
		Func<Task> list = () => catalog.GetScannersAsync(TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<InvalidOperationException>(list);
	}

	[Fact]
	public async Task GivenTheCallerCancellingWhenListedThenItIsCancelledAndNothingIsLoggedAsFailed()
	{
		// Arrange
		TaskCompletionSource never = new TaskCompletionSource();
		FakeScanSystem slow = new FakeScanSystem("Slow") { ListingGate = never.Task };
		using RecordingLoggerFactory logging = new RecordingLoggerFactory();
		ScannerCatalog catalog = new ScannerCatalog([slow], logging.CreateLogger<ScannerCatalog>());
		using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

		// Act
		Task<ScannerListing> listing = catalog.GetScannerListingAsync(cancellation.Token);
		await slow.ListingStarted.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
		await cancellation.CancelAsync();

		// Assert
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listing);
		Assert.DoesNotContain(logging.Logger.Entries, entry => entry.Level >= LogLevel.Warning);
	}

	[Fact]
	public async Task GivenAScannerInTheSecondScanSystemWhenLookedUpThenItIsFoundAndNamed()
	{
		// Arrange
		ScannerCatalog catalog = new ScannerCatalog([new FakeScanSystem("First", new FakeScanner("a")), new FakeScanSystem("Second", new FakeScanner("b"))]);

		// Act
		IScanner scanner = await catalog.GetScannerAsync("b", TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("b", scanner.Info.Id);
		Assert.Equal("Second", scanner.Info.ScanSystemName);
	}

	[Fact]
	public async Task GivenAnUnknownScannerIdWithAPasswordWhenLookedUpThenTheMessageLeavesThePasswordOut()
	{
		// Arrange
		ScannerCatalog catalog = new ScannerCatalog([new FakeScanSystem("Fake")]);
		const string id = "escl:https://ann:secret@192.168.1.20/eSCL";

		// Act
		Func<Task> get = () => catalog.GetScannerAsync(id, TestContext.Current.CancellationToken);

		// Assert
		ScannerNotFoundException exception = await Assert.ThrowsAsync<ScannerNotFoundException>(get);
		Assert.Equal(id, exception.ScannerId);
		Assert.Contains("192.168.1.20", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("secret", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("")]
	[InlineData("  ")]
	public async Task GivenABlankScannerIdWhenLookedUpThenThrowsArgumentException(string scannerId)
	{
		// Arrange
		FakeScanSystem system = new FakeScanSystem("Fake");
		ScannerCatalog catalog = new ScannerCatalog([system]);

		// Act
		Func<Task> get = () => catalog.GetScannerAsync(scannerId, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ArgumentException>(get);
		Assert.Equal(0, system.RequestCount);
	}

	[Fact]
	public async Task GivenAScannerThatIsOffWhenLookedUpThenThatIsThrownNotThatItIsUnknown()
	{
		// Arrange
		ScannerCatalog catalog = new ScannerCatalog([new FakeScanSystem("Fake") { FailureToThrow = new ScannerUnreachableException() }]);

		// Act
		Func<Task> get = () => catalog.GetScannerAsync("scanner-1", TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ScannerUnreachableException>(get);
	}
}
