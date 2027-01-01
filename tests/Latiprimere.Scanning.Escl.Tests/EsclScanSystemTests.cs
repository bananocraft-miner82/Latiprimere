using System.Net;
using System.Net.Sockets;
using Latiprimere.FakeEsclScanner;
using Latiprimere.Scanning.Escl.Tests.Fakes;
using Xunit;

namespace Latiprimere.Scanning.Escl.Tests;

/// <summary>
/// Listing scanners and looking them up: by address and by name, encrypted or not.
/// </summary>
public sealed class EsclScanSystemTests
{
	private const string OfficeId = "escl:dnssd:Office"; // The scanner EsclSetup.Announce describes

	private static readonly Uri PlainUri = new Uri("http://192.168.1.20/eSCL"); // Never contacted

	[Fact]
	public async Task GivenScannersFoundAndConfiguredWhenListedThenEachOnceWithoutBeingAsked()
	{
		// Arrange — one found, one configured, and one both
		EsclOptions options = new EsclOptions();
		options.ScannerUris.Add(new Uri("http://192.168.1.20"));
		options.ScannerUris.Add(new Uri("https://scanner.example:9096/eSCL/"));
		using EsclSetup setup = new EsclSetup(options);
		setup.Discovery.Scanners.Add(EsclSetup.Announce(EsclScanSystemTests.PlainUri));
		setup.Discovery.Scanners.Add(EsclSetup.Announce(new Uri("http://192.168.1.21/eSCL")) with { InstanceName = "Hall" });

		// Act
		IReadOnlyList<ScannerInfo> scanners = await setup.System.GetScannersAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal
		(
			[("escl:dnssd:Hall", "Hall"), ("escl:http://192.168.1.20/eSCL", "Office"), ("escl:https://scanner.example:9096/eSCL", "scanner.example")],
			scanners.Select(scanner => (scanner.Id, scanner.Name))
		);

		Assert.Equal(("Second floor", "Announced"), (scanners[0].Location, scanners[0].MakeAndModel));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenANetworkThatCantBeSearchedWhenListedThenTheConfiguredScannersAre(bool isDiscoveryEnabled)
	{
		// Arrange
		EsclOptions options = new EsclOptions { EnableDiscovery = isDiscoveryEnabled };
		options.ScannerUris.Add(EsclScanSystemTests.PlainUri);
		using EsclSetup setup = new EsclSetup(options);
		setup.Discovery.Failure = new SocketException((int)SocketError.NetworkUnreachable);

		// Act
		IReadOnlyList<ScannerInfo> scanners = await setup.System.GetScannersAsync(TestContext.Current.CancellationToken);

		// Assert — logged only if it was searched
		Assert.Single(scanners);
		Assert.Equal(isDiscoveryEnabled ? 1 : 0, setup.Logs.Logger.Entries.Count);
		await Assert.ThrowsAsync<ScanException>(() => setup.System.FindScannerAsync(EsclScanSystemTests.OfficeId, TestContext.Current.CancellationToken));
	}

	[Theory]
	[InlineData("ipp:http://127.0.0.1/eSCL")]
	[InlineData("escl:")]
	[InlineData("escl:dnssd:")]
	[InlineData("escl:nonsense")]
	[InlineData("escl:ftp://127.0.0.1/eSCL")]
	[InlineData("escl:http://ann:secret@127.0.0.1/eSCL")]
	[InlineData("escl:dnssd:Nobody")]
	public async Task GivenAnIdentifierOfNoScannerWhenLookedUpThenNone(string id)
	{
		// Arrange
		using EsclSetup setup = new EsclSetup(new EsclOptions { AllowAnyScannerUri = true });

		// Act
		IScanner? scanner = await setup.System.FindScannerAsync(id, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(scanner);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAnAddressNobodyNamedWhenLookedUpThenItIsContactedOnlyIfAnyIsAllowed(bool isAnyAllowed)
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = new EsclSetup(new EsclOptions { AllowAnyScannerUri = isAnyAllowed });

		// Act
		IScanner? scanner = await setup.System.FindScannerAsync("escl:" + fake.ScannerUri, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(isAnyAllowed ? "Latiprimere Fake Office Scanner" : null, scanner?.Info.Name);
		Assert.Equal(isAnyAllowed ? 1 : 0, fake.Requests.Count);
	}

	[Fact]
	public async Task GivenNoScannerAtAnAddressWhenLookedUpThenNoneOrUnreachable()
	{
		// Arrange — something answers there, and then nothing does
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = new EsclSetup(new EsclOptions { AllowAnyScannerUri = true });
		string elsewhere = "escl:" + fake.ScannerUri + "/other";

		// Act
		IScanner? scanner = await setup.System.FindScannerAsync(elsewhere, TestContext.Current.CancellationToken);
		await fake.DisposeAsync();
		Func<Task> lookUp = () => setup.System.FindScannerAsync(elsewhere, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(scanner);
		await Assert.ThrowsAsync<ScannerUnreachableException>(lookUp);
	}

	[Fact]
	public async Task GivenAScannerFoundByNameWhenLookedUpThenItHasThatNameAndWhatItCanDo()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(new FakeScannerOptions { Profile = FakeScannerProfile.Different }, TestContext.Current.CancellationToken);
		using EsclSetup setup = new EsclSetup(new EsclOptions());
		setup.Discovery.Scanners.Add(EsclSetup.Announce(fake.ScannerUri));

		// Act
		IScanner scanner = (await setup.System.FindScannerAsync(EsclScanSystemTests.OfficeId, TestContext.Current.CancellationToken))!;
		ScannerCapabilities capabilities = await scanner.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert — resolutions that aren't square are left out
		Assert.Equal((EsclScanSystemTests.OfficeId, "Office", "Second floor", "Latiprimere Fake Different Scanner"), (scanner.Info.Id, scanner.Info.Name, scanner.Info.Location, scanner.Info.MakeAndModel));
		Assert.Equal([200, 300, 600], capabilities.Flatbed!.Resolutions);
		Assert.Equal([ScanColorMode.BlackAndWhite, ScanColorMode.Grayscale, ScanColorMode.Color], capabilities.Flatbed.ColorModes);
		Assert.Equal([ScanFormat.Jpeg, ScanFormat.Pdf], capabilities.Flatbed.Formats.Order());
		Assert.True(capabilities.Flatbed.Fits(MediaSize.A4));
		Assert.True(capabilities.SupportsDuplex);
		Assert.Equal(50, capabilities.FeederCapacity);
	}

	[Fact]
	public async Task GivenAScannerSeenBeforeWhenLookedUpAgainThenItIsSearchedForOnlyIfAnotherIsThere()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = new EsclSetup(new EsclOptions());
		setup.Discovery.Scanners.Add(EsclSetup.Announce(fake.ScannerUri, uuid: "aaaa"));
		fake.Behaviour.CapabilitiesXml = "<ScannerCapabilities><UUID>AAAA</UUID></ScannerCapabilities>";
		await setup.System.GetScannersAsync(TestContext.Current.CancellationToken);

		// Act
		await setup.System.FindScannerAsync(EsclScanSystemTests.OfficeId, TestContext.Current.CancellationToken);
		int searchesWhileThere = setup.Discovery.Lookups.Count;
		fake.Behaviour.CapabilitiesXml = "<ScannerCapabilities><UUID>bbbb</UUID></ScannerCapabilities>";
		await setup.System.FindScannerAsync(EsclScanSystemTests.OfficeId, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal((0, 1), (searchesWhileThere, setup.Discovery.Lookups.Count));
	}

	[Fact]
	public async Task GivenACertificateNotTrustedWhenLookedUpThenItsFingerprintIsGivenAndPinningItWorks()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(new FakeScannerOptions { UseTls = true }, TestContext.Current.CancellationToken);
		using EsclSetup untrusting = EsclSetup.For(fake);
		using EsclSetup elsewhere = EsclSetup.For(fake, configure: options => options.ScannerCertificateFingerprints.Add(new Uri("https://other.example/eSCL"), fake.CertificateFingerprint!));
		using EsclSetup trusting = EsclSetup.For(fake, configure: options => options.ScannerCertificateFingerprints.Add(fake.ScannerUri, fake.CertificateFingerprint!));

		// Act
		ScanCertificateException exception = await Assert.ThrowsAsync<ScanCertificateException>(() => untrusting.GetScannerAsync(fake));
		IScanner scanner = await trusting.GetScannerAsync(fake);
		List<(int Number, ScanFormat Format, byte[] Bytes)> documents = [];
		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, TestContext.Current.CancellationToken);
		await EsclSetup.ReadAllAsync(job, documents);

		// Assert — one pinned at another host isn't trusted at this one
		Assert.Equal(fake.CertificateFingerprint, exception.CertificateFingerprint);
		Assert.Single(documents);
		await Assert.ThrowsAsync<ScanCertificateException>(() => elsewhere.GetScannerAsync(fake));
	}

	[Fact]
	public async Task GivenAPasswordWhenTheScannerNeedsOneThenItIsSentOverHttpsOnly()
	{
		// Arrange
		NetworkCredential credentials = new NetworkCredential("ann", "secret");
		await using FakeScanner secure = await FakeScanner.StartAsync(new FakeScannerOptions { UseTls = true, RequiredCredentials = credentials }, TestContext.Current.CancellationToken);
		await using FakeScanner plain = await FakeScanner.StartAsync(new FakeScannerOptions { RequiredCredentials = credentials }, TestContext.Current.CancellationToken);
		using EsclSetup without = EsclSetup.For(secure, configure: options => options.TrustedCertificateFingerprints.Add(secure.CertificateFingerprint!));

		using EsclSetup with = EsclSetup.For
		(
			secure,
			configure: options =>
			{
				options.TrustedCertificateFingerprints.Add(secure.CertificateFingerprint!);
				options.ScannerUris.Add(plain.ScannerUri);
				options.Credentials = new NetworkCredential("ann", "wrong");
				options.ScannerCredentials.Add(secure.ScannerUri, credentials);
			}
		);

		// Act
		ScanAuthenticationException needed = await Assert.ThrowsAsync<ScanAuthenticationException>(() => without.GetScannerAsync(secure));
		IScanner scanner = await with.GetScannerAsync(secure);
		ScanAuthenticationException needsHttps = await Assert.ThrowsAsync<ScanAuthenticationException>(() => with.GetScannerAsync(plain));

		// Assert
		Assert.Equal(401, needed.NativeErrorCode);
		Assert.NotNull(scanner);
		Assert.Contains("https://", needsHttps.Message, StringComparison.Ordinal);
		Assert.All(plain.Requests, request => Assert.False(request.HasAuthorization));
	}

	[Fact]
	public async Task GivenACertificatePinnedWhenAScannerHasBothAddressesThenHttpsIsUsedAndPlainIsRefusedAfterwards()
	{
		// Arrange
		await using FakeScanner secure = await FakeScanner.StartAsync(new FakeScannerOptions { UseTls = true }, TestContext.Current.CancellationToken);
		await using FakeScanner plain = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		EsclOptions options = new EsclOptions();
		options.TrustedCertificateFingerprints.Add(secure.CertificateFingerprint!);
		using EsclSetup setup = new EsclSetup(options);
		setup.Discovery.Scanners.Add(EsclSetup.Announce(plain.ScannerUri, secure.ScannerUri));

		// Act — then something announces only a plain address under its name, and then its HTTPS address is gone
		await setup.System.FindScannerAsync(EsclScanSystemTests.OfficeId, TestContext.Current.CancellationToken);
		setup.Discovery.Scanners[0] = EsclSetup.Announce(plain.ScannerUri);
		ScanException downgraded = await Assert.ThrowsAsync<ScanException>(() => setup.System.FindScannerAsync(EsclScanSystemTests.OfficeId, TestContext.Current.CancellationToken));
		setup.Discovery.Scanners[0] = EsclSetup.Announce(plain.ScannerUri, secure.ScannerUri);
		await secure.DisposeAsync();
		Func<Task> lookUp = () => setup.System.FindScannerAsync(EsclScanSystemTests.OfficeId, TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains("HTTPS", downgraded.Message, StringComparison.Ordinal);
		await Assert.ThrowsAsync<ScannerUnreachableException>(lookUp);
		Assert.Empty(plain.Requests);
		Assert.All(setup.Discovery.Lookups, Assert.True);
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, false)]
	[InlineData(true, true)]
	public async Task GivenAnHttpsAddressNotTrustedWhenLookedUpThenPlainIsUsedUnlessEncryptionIsRequired(bool isPreferred, bool isRequired)
	{
		// Arrange — another certificate is pinned, or none
		await using FakeScanner secure = await FakeScanner.StartAsync(new FakeScannerOptions { UseTls = true }, TestContext.Current.CancellationToken);
		await using FakeScanner plain = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		EsclOptions options = new EsclOptions { RequireEncryption = isRequired };

		if (isPreferred)
		{
			options.TrustedCertificateFingerprints.Add(new string('A', 64));
		}

		using EsclSetup setup = new EsclSetup(options);
		setup.Discovery.Scanners.Add(EsclSetup.Announce(plain.ScannerUri, secure.ScannerUri));

		// Act
		Task<IScanner?> lookUp = setup.System.FindScannerAsync(EsclScanSystemTests.OfficeId, TestContext.Current.CancellationToken);

		// Assert — a fallback is logged; the default, which never tried HTTPS, isn't
		if (isRequired)
		{
			await Assert.ThrowsAsync<ScanCertificateException>(() => lookUp);
			Assert.Empty(plain.Requests);
		}
		else
		{
			Assert.NotNull(await lookUp);
			Assert.Equal(isPreferred ? 1 : 0, setup.Logs.Logger.Entries.Count);
		}
	}

	[Fact]
	public async Task GivenEncryptionRequiredWhenOnlyAPlainAddressIsKnownThenItIsNotContacted()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = new EsclSetup(new EsclOptions { RequireEncryption = true, AllowAnyScannerUri = true });
		setup.Discovery.Scanners.Add(EsclSetup.Announce(fake.ScannerUri));

		// Act and assert
		await Assert.ThrowsAsync<ScanException>(() => setup.System.FindScannerAsync(EsclScanSystemTests.OfficeId, TestContext.Current.CancellationToken));
		await Assert.ThrowsAsync<ScanException>(() => setup.System.FindScannerAsync("escl:" + fake.ScannerUri, TestContext.Current.CancellationToken));
		Assert.Empty(fake.Requests);
	}

	/// <summary>Gives answers that aren't a scanner's capabilities.</summary>
	/// <returns>The answers.</returns>
	public static TheoryData<string> Hostile()
	{
		return new TheoryData<string>
		{
			string.Empty,
			"not XML",
			"<Other/>",
			"<ScannerCapabilities>",
			"<!DOCTYPE a [<!ENTITY x SYSTEM \"file:///c:/windows/win.ini\">]><ScannerCapabilities><MakeAndModel>&x;</MakeAndModel></ScannerCapabilities>",
			"<ScannerCapabilities>" + new string(' ', EsclClient.MaxAnswerBytes) + "</ScannerCapabilities>"
		};
	}

	[Theory]
	[MemberData(nameof(EsclScanSystemTests.Hostile))]
	public async Task GivenAnAnswerThatCantBeTrustedWhenLookedUpThenItFailsAsAScan(string answer)
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake);
		fake.Behaviour.CapabilitiesXml = answer;

		// Act
		Func<Task> lookUp = () => setup.System.FindScannerAsync("escl:" + fake.ScannerUri, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ScanException>(lookUp);
	}

	[Fact]
	public async Task GivenAScannerThatAnswersTooSlowlyWhenLookedUpThenItFailsAndTheCallersCancellingIsItsOwn()
	{
		// Arrange
		await using FakeScanner fake = await FakeScanner.StartAsync(cancellationToken: TestContext.Current.CancellationToken);
		using EsclSetup setup = EsclSetup.For(fake, EsclSetup.QuickTimings with { ResponseTimeout = TimeSpan.FromMilliseconds(300) });
		fake.Behaviour.ResponseDelay = TimeSpan.FromSeconds(5);
		using CancellationTokenSource cancelled = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

		// Act and assert
		await Assert.ThrowsAsync<ScanException>(() => setup.System.FindScannerAsync("escl:" + fake.ScannerUri, TestContext.Current.CancellationToken));
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => setup.System.FindScannerAsync("escl:" + fake.ScannerUri, cancelled.Token));
	}
}
