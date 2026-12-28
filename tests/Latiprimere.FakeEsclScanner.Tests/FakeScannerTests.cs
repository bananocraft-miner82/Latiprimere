using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;
using Xunit;

namespace Latiprimere.FakeEsclScanner.Tests;

public sealed class FakeScannerTests
{
	private static readonly TimeSpan PatienceLimit = TimeSpan.FromSeconds(10); // Far longer than any answer takes
	private static readonly TimeSpan StallWait = TimeSpan.FromMilliseconds(300); // How long nothing arrives, to call it stalled

	[Fact]
	public async Task GivenAnOfficeScannerWhenAskedWhatItCanDoThenEachSourceIsListedAsScannersDo()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);

		// Act
		XDocument capabilities = await client.ReadAsync("ScannerCapabilities");

		// Assert
		XNamespace scan = "http://schemas.hp.com/imaging/escl/2011/05/03";
		XElement platen = Assert.Single(capabilities.Descendants(scan + "PlatenInputCaps"));
		Assert.Equal("1200", platen.Descendants(scan + "XResolution").Last().Value);
		Assert.Equal("300", Assert.Single(capabilities.Descendants(scan + "AdfDuplexInputCaps")).Descendants(scan + "XResolution").Last().Value);
		Assert.Equal("50", Assert.Single(capabilities.Descendants(scan + "FeederCapacity")).Value);
		Assert.Equal(["Grayscale8", "RGB24"], platen.Descendants(scan + "ColorMode").Select(mode => mode.Value));
	}

	[Fact]
	public async Task GivenADifferentMakersScannerWhenAskedWhatItCanDoThenItsNamesAndResolutionsDiffer()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(new FakeScannerOptions { Profile = FakeScannerProfile.Different }, TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);

		// Act
		XDocument capabilities = await client.ReadAsync("ScannerCapabilities");

		// Assert
		XNamespace pwg = "http://www.pwg.org/schemas/2010/12/sm";
		Assert.Contains(capabilities.Descendants(), element => element.Name.LocalName == "SupportedIntent");
		Assert.NotEmpty(capabilities.Descendants(pwg + "ContentType"));
		Assert.Contains(capabilities.Descendants(), element => element.Name.LocalName == "DiscreteResolution" && element.Value == "200100");
	}

	[Fact]
	public async Task GivenAPageOnTheGlassWhenScannedThenOneJpegOfTheSizeAskedForThenNoMore()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);

		// Act
		Uri scan = await client.StartScanAsync(PlainClient.WriteSettings(resolution: 200));
		string stateDuring = await client.ReadStatusAsync("State");
		(List<byte[]> documents, int lastStatus) = await client.GetAllAsync(scan);

		// Assert — 1,200 by 600 300ths of an inch is 4 by 2 inches
		byte[] page = Assert.Single(documents);
		Assert.Equal((800, 400), FakeScannerTests.ReadJpegSize(page));
		Assert.Equal(404, lastStatus);
		Assert.Equal("Processing", stateDuring);
		Assert.Equal("Idle", await client.ReadStatusAsync("State"));
		Assert.Equal("Completed", await client.ReadStatusAsync("JobState"));
		Assert.Equal("JobCompletedSuccessfully", await client.ReadStatusAsync("JobStateReason"));
	}

	[Theory]
	[InlineData(false, 3)]
	[InlineData(true, 6)]
	public async Task GivenSheetsInTheFeederWhenScannedThenAPageForEachSideAndTheFeederEmpties(bool isDuplex, int expected)
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.SheetsInFeeder = 3;
		string before = await client.ReadStatusAsync("AdfState");

		// Act
		Uri scan = await client.StartScanAsync(PlainClient.WriteSettings("Feeder", isDuplex));
		(List<byte[]> documents, _) = await client.GetAllAsync(scan);

		// Assert — each page is another shade, so it is another file
		Assert.Equal(expected, documents.Select(Convert.ToBase64String).Distinct(StringComparer.Ordinal).Count());
		Assert.Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), await client.ReadStatusAsync("ImagesCompleted"));
		Assert.Equal("ScannerAdfLoaded", before);
		Assert.Equal("ScannerAdfEmpty", await client.ReadStatusAsync("AdfState"));
	}

	[Fact]
	public async Task GivenSheetsInTheFeederWhenScannedAsPdfThenOneFileWithAPageForEach()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.SheetsInFeeder = 3;

		// Act
		Uri scan = await client.StartScanAsync(PlainClient.WriteSettings("Feeder", format: "application/pdf", color: "RGB24"));
		(List<byte[]> documents, int lastStatus) = await client.GetAllAsync(scan);

		// Assert
		string pdf = Encoding.Latin1.GetString(Assert.Single(documents));
		Assert.StartsWith("%PDF-", pdf, StringComparison.Ordinal);
		Assert.Contains("/Count 3", pdf, StringComparison.Ordinal);
		Assert.Equal(404, lastStatus);
	}

	[Fact]
	public async Task GivenASlowScannerWhenAskedForAPageThenItAnswersNotReadyFirstForEach()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.NotReadyAnswersPerPage = 2;
		Uri scan = await client.StartScanAsync(PlainClient.WriteSettings());

		// Act
		List<int> statuses = new List<int>();

		while (statuses.Count < 6)
		{
			statuses.Add((await client.GetNextAsync(scan, TestContext.Current.CancellationToken)).Status);
		}

		// Assert
		Assert.Equal([503, 503, 200, 503, 503, 404], statuses);
	}

	[Fact]
	public async Task GivenPaperJammingAfterTwoPagesWhenScannedThenTheThirdFailsAndTheScannerIsStoppedUntilCleared()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.SheetsInFeeder = 5;
		scanner.Behaviour.JamsAfterPages = 2;

		// Act
		Uri scan = await client.StartScanAsync(PlainClient.WriteSettings("Feeder"));
		(List<byte[]> documents, int lastStatus) = await client.GetAllAsync(scan);
		string stateJammed = await client.ReadStatusAsync("State");
		scanner.Behaviour.JamsAfterPages = null;

		// Assert
		Assert.Equal(2, documents.Count);
		Assert.Equal(500, lastStatus);
		Assert.Equal("Aborted", await client.ReadStatusAsync("JobState"));
		Assert.Equal("Stopped", stateJammed);
		Assert.Equal("Idle", await client.ReadStatusAsync("State"));
		Assert.Equal(3, scanner.Behaviour.SheetsInFeeder);
	}

	[Fact]
	public async Task GivenAScanGoingOnWhenAnotherIsAskedForThenBusyUntilTheFirstIsEnded()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		Uri first = await client.StartScanAsync(PlainClient.WriteSettings());

		// Act
		using HttpResponseMessage busy = await client.StartAsync(PlainClient.WriteSettings());
		int ended = await client.EndAsync(first);
		int endedAgain = await client.EndAsync(first);
		string state = await client.ReadStatusAsync("JobState");
		string reason = await client.ReadStatusAsync("JobStateReason");
		using HttpResponseMessage after = await client.StartAsync(PlainClient.WriteSettings());

		// Assert
		Assert.Equal(HttpStatusCode.ServiceUnavailable, busy.StatusCode);
		Assert.Equal((200, 404), (ended, endedAgain));
		Assert.Equal("Canceled", state);
		Assert.Equal("JobCanceledByUser", reason);
		Assert.Equal(HttpStatusCode.Created, after.StatusCode);
	}

	[Fact]
	public async Task GivenAScannerAnEmptyFeederStopsWhenScannedThenAPageOfNothingAndItIsStopped()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.StopsOnEmptyFeeder = true;

		// Act
		Uri scan = await client.StartScanAsync(PlainClient.WriteSettings("Feeder"));
		(List<byte[]> documents, int lastStatus) = await client.GetAllAsync(scan);

		// Assert — as the owner's Canon did
		Assert.Empty(Assert.Single(documents));
		Assert.Equal(404, lastStatus);
		Assert.Equal(("Stopped", "ScannerAdfJam"), (await client.ReadStatusAsync("State"), await client.ReadStatusAsync("AdfState")));
		Assert.Equal(("Aborted", "JobCanceledAtDevice"), (await client.ReadStatusAsync("JobState"), await client.ReadStatusAsync("JobStateReason")));
	}

	[Fact]
	public async Task GivenAStoppedScannerWhenAScanIsAskedForThenItIsGivenUpAtOnceUntilCleared()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.IsStopped = true;

		// Act
		Uri lost = await client.StartScanAsync(PlainClient.WriteSettings());
		XDocument status = await client.ReadAsync("ScannerStatus");
		int ended = await client.EndAsync(lost);
		scanner.Behaviour.IsStopped = false;
		(List<byte[]> documents, _) = await client.GetAllAsync(await client.StartScanAsync(PlainClient.WriteSettings()));

		// Assert
		Assert.Equal("Aborted", Assert.Single(status.Descendants(), element => element.Name.LocalName == "JobState").Value);
		Assert.Equal(404, ended);
		Assert.NotEmpty(Assert.Single(documents));
	}

	[Fact]
	public async Task GivenTheGuessesChangedWhenTheyApplyThenTheAnswersAreTheOnesSet()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.BusyScans = 1;
		scanner.Behaviour.Guesses.BusyStatus = 409;
		scanner.Behaviour.Guesses.EmptyFeederStatus = 418;

		// Act
		using HttpResponseMessage busy = await client.StartAsync(PlainClient.WriteSettings());
		using HttpResponseMessage empty = await client.StartAsync(PlainClient.WriteSettings("Feeder"));
		scanner.Behaviour.Guesses.EmptyFeederStatus = null;
		(List<byte[]> documents, int lastStatus) = await client.GetAllAsync(await client.StartScanAsync(PlainClient.WriteSettings("Feeder")));

		// Assert
		Assert.Equal(409, (int)busy.StatusCode);
		Assert.Equal(418, (int)empty.StatusCode);
		Assert.Empty(documents);
		Assert.Equal(404, lastStatus);
	}

	/// <summary>Gives requests an office scanner turns down, and the status it answers.</summary>
	/// <returns>The request and the status.</returns>
	public static TheoryData<string, int> Refused()
	{
		return new TheoryData<string, int>
		{
			{ PlainClient.WriteSettings("Feeder", resolution: 1200), 409 },
			{ PlainClient.WriteSettings(duplex: true), 409 },
			{ PlainClient.WriteSettings(color: "BlackAndWhite1"), 409 },
			{ PlainClient.WriteSettings(format: "image/tiff"), 409 },
			{ PlainClient.WriteSettings(width: 2552), 409 },
			{ PlainClient.WriteSettings(height: 1), 409 },
			{ "<ScanSettings/>", 400 },
			{ "<Other/>", 400 },
			{ "not XML", 400 }
		};
	}

	[Theory]
	[MemberData(nameof(FakeScannerTests.Refused))]
	public async Task GivenARequestItCantDoWhenAskedThenItIsTurnedDownAndRecorded(string settings, int expected)
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);

		// Act
		using HttpResponseMessage response = await client.StartAsync(settings);

		// Assert
		Assert.Equal(expected, (int)response.StatusCode);
		Assert.Null(response.Headers.Location);
		RecordedScanRequest recorded = Assert.Single(scanner.Requests);
		Assert.Equal(("POST", "/eSCL/ScanJobs", settings, expected), (recorded.Method, recorded.Path, recorded.Body, recorded.HttpStatus));
	}

	[Fact]
	public async Task GivenJobAddressesSetWhenAScanStartsThenTheyAreGivenAsTheyAre()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(new FakeScannerOptions { Profile = FakeScannerProfile.Different }, TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);

		// Act — its own, then only a path, then another host's
		Uri own = await client.StartScanAsync(PlainClient.WriteSettings(resolution: 200));
		await client.EndAsync(own);
		scanner.Behaviour.HasRelativeJobLocation = true;
		using HttpResponseMessage relative = await client.StartAsync(PlainClient.WriteSettings(resolution: 200));
		await client.EndAsync(new Uri(scanner.ScannerUri, relative.Headers.Location!));
		scanner.Behaviour.JobLocation = "http://169.254.169.254/latest";
		using HttpResponseMessage elsewhere = await client.StartAsync(PlainClient.WriteSettings(resolution: 200));

		// Assert
		Assert.Contains("/eSCL/ScanJobs/urn:uuid:", own.AbsoluteUri, StringComparison.Ordinal);
		Assert.StartsWith("/eSCL/ScanJobs/urn:uuid:", relative.Headers.Location!.OriginalString, StringComparison.Ordinal);
		Assert.Equal("http://169.254.169.254/latest", elsewhere.Headers.Location!.OriginalString);
	}

	[Fact]
	public async Task GivenAnswersReplacedWhenReadThenTheyComeAsSet()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.CapabilitiesXml = "<a/>";
		scanner.Behaviour.StatusXml = "<b/>";

		// Act
		XDocument capabilities = await client.ReadAsync("ScannerCapabilities");
		XDocument status = await client.ReadAsync("ScannerStatus");

		// Assert
		Assert.Equal(("a", "b"), (capabilities.Root!.Name.LocalName, status.Root!.Name.LocalName));
	}

	[Fact]
	public async Task GivenAPageThatStopsHalfwayWhenReadThenNothingMoreArrivesAndTheScannerStillStops()
	{
		// Arrange
		FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.StallsInPage = true;
		Uri scan = await client.StartScanAsync(PlainClient.WriteSettings());

		// Act — the scanner is stopped while the page is still being waited for
		Task<(int Status, byte[] Document)> page = client.GetNextAsync(scan, TestContext.Current.CancellationToken);
		Task first = await Task.WhenAny(page, Task.Delay(FakeScannerTests.StallWait, TestContext.Current.CancellationToken));
		await scanner.DisposeAsync().AsTask().WaitAsync(FakeScannerTests.PatienceLimit, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotSame(page, first);
		await Assert.ThrowsAsync<HttpRequestException>(() => page);
	}

	[Fact]
	public async Task GivenAConnectionDroppedInAPageWhenReadThenItFails()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.DropsConnectionInPage = true;
		Uri scan = await client.StartScanAsync(PlainClient.WriteSettings());

		// Act
		Func<Task> read = () => client.GetNextAsync(scan, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<HttpRequestException>(read);
	}

	[Fact]
	public async Task GivenAPageWithoutEndWhenReadThenItGoesOnPastItsSize()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using PlainClient client = new PlainClient(scanner);
		scanner.Behaviour.SendsEndlessPage = true;
		Uri scan = await client.StartScanAsync(PlainClient.WriteSettings());
		using HttpClient http = new HttpClient();
		byte[] twoMegabytes = new byte[2 * 1024 * 1024];

		// Act
		using HttpResponseMessage response = await http.GetAsync(new Uri(scan + "/NextDocument"), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
		await using Stream page = await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
		await page.ReadExactlyAsync(twoMegabytes, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(response.Content.Headers.ContentLength);
	}

	[Fact]
	public async Task GivenAPasswordRequiredWhenAskedWithoutItThenItIsAskedForAndWithItAnswered()
	{
		// Arrange
		FakeScannerOptions options = new FakeScannerOptions { RequiredCredentials = new NetworkCredential("ann", "test-only") };
		await using FakeScanner scanner = await FakeScanner.StartAsync(options, TestContext.Current.CancellationToken);
		using HttpClient http = new HttpClient();
		Uri status = new Uri(scanner.ScannerUri + "/ScannerStatus");

		// Act
		using HttpResponseMessage without = await http.GetAsync(status, TestContext.Current.CancellationToken);
		http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String("ann:test-only"u8));
		using HttpResponseMessage with = await http.GetAsync(status, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HttpStatusCode.Unauthorized, without.StatusCode);
		Assert.Equal("Basic", Assert.Single(without.Headers.WwwAuthenticate).Scheme);
		Assert.Equal(HttpStatusCode.OK, with.StatusCode);
		Assert.Equal([false, true], scanner.Requests.Select(request => request.HasAuthorization));
	}

	[Fact]
	public async Task GivenTlsWhenConnectedThenItsCertificateIsTheOneItsFingerprintNames()
	{
		// Arrange
		await using FakeScanner scanner = await FakeScanner.StartAsync(new FakeScannerOptions { UseTls = true }, TestContext.Current.CancellationToken);
		using SocketsHttpHandler handler = new SocketsHttpHandler { UseProxy = false };
		string? expected = scanner.CertificateFingerprint?.Replace(":", string.Empty, StringComparison.Ordinal);
		handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, _) =>
			certificate?.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256) == expected;
		using PlainClient client = new PlainClient(scanner, handler);

		// Act
		string state = await client.ReadStatusAsync("State");

		// Assert
		Assert.Equal("https", scanner.ScannerUri.Scheme);
		Assert.Equal("Idle", state);
	}

	/// <summary>
	/// Reads a JPEG's size from its frame header.
	/// </summary>
	/// <param name="jpeg">The file.</param>
	/// <returns>The width and height in pixels.</returns>
	private static (int Width, int Height) ReadJpegSize(byte[] jpeg)
	{
		Assert.Equal([0xFF, 0xD8], jpeg[..2]);
		Assert.Equal([0xFF, 0xD9], jpeg[^2..]);
		int frame = jpeg.AsSpan().IndexOf([(byte)0xFF, (byte)0xC0]);

		return ((jpeg[frame + 7] << 8) | jpeg[frame + 8], (jpeg[frame + 5] << 8) | jpeg[frame + 6]);
	}
}
