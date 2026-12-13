using Latiprimere.Cups;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Ipp;
using Latiprimere.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Demo.Tests.Printing;

public sealed class SettingsChangesTests
{
	[Fact]
	public async Task GivenSettingsTheLibraryRefusesWhenAppliedThenNothingIsSavedOrBuilt()
	{
		// Arrange
		FakeSettingsStore store = new FakeSettingsStore();
		FakePrintServices printServices = new FakePrintServices();
		SettingsChanges changes = TestPrinters.Changes(TestPrinters.Settings(store), printServices);
		DemoSettings refused = new DemoSettings { Ipp = new IppSettings { ConnectTimeout = TimeSpan.FromSeconds(-5) } };

		// Act
		OptionsCheck check = await changes.ApplyAsync(refused, TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains(SettingsField.IppConnectTimeout, check.Errors.Keys);
		Assert.Empty(store.Saved);
		Assert.Empty(printServices.Applied);
	}

	[Fact]
	public async Task GivenSettingsTheLibraryAcceptsWhenAppliedThenTheyAreSavedAndThePrintSystemsBuilt()
	{
		// Arrange
		FakeSettingsStore store = new FakeSettingsStore();
		FakePrintServices printServices = new FakePrintServices();
		CurrentSettings settings = TestPrinters.Settings(store);
		SettingsChanges changes = TestPrinters.Changes(settings, printServices);
		DemoSettings accepted = new DemoSettings { Cups = new CupsSettings { Server = "localhost:631" } };

		// Act
		OptionsCheck check = await changes.ApplyAsync(accepted, TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(check.Errors);
		Assert.Same(accepted, Assert.Single(store.Saved));
		Assert.Same(accepted, Assert.Single(printServices.Applied));
		Assert.Same(accepted, settings.Current);
	}

	[Fact]
	public async Task GivenEveryOptionWhenSavedAndReadAgainThenEachIsKept()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		JsonSettingsStore store = new JsonSettingsStore(new DemoPaths(folder.FullPath), NullLogger<JsonSettingsStore>.Instance);
		DemoSettings settings = SettingsChangesTests.EveryOption();

		// Act
		await store.SaveAsync(settings, TestContext.Current.CancellationToken);
		SettingsLoadResult loaded = await store.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(SettingsLoadOutcome.Loaded, loaded.Outcome);
		Assert.Equivalent(settings, loaded.Settings, strict: true);
	}

	[Fact]
	public async Task GivenPasswordsGivenThisSessionWhenTheSettingsAreSavedThenNoneIsInTheFile()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		DemoPaths paths = new DemoPaths(folder.FullPath);
		JsonSettingsStore store = new JsonSettingsStore(paths, NullLogger<JsonSettingsStore>.Instance);
		CurrentSettings settings = new CurrentSettings(store, NullLogger<CurrentSettings>.Instance);
		SessionPasswords passwords = new SessionPasswords();
		SettingsChanges changes = new SettingsChanges(settings, new FakePrintServices(), passwords, new CupsCertificateTrust(), paths);

		passwords.Set(new PasswordKey(PrintSystemScope.CupsServer), "cups-secret");
		passwords.Set(new PasswordKey(PrintSystemScope.IppPrinters), "ipp-secret");
		passwords.Set(new PasswordKey(PrintSystemScope.IppPrinters, "ipps://192.168.1.20/ipp/print"), "printer-secret");

		// Act
		OptionsCheck check = await changes.ApplyAsync(SettingsChangesTests.EveryOption(), TestContext.Current.CancellationToken);
		string json = await File.ReadAllTextAsync(paths.SettingsFile, TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(check.Errors);
		Assert.Contains("latiprimere", json, StringComparison.Ordinal);
		Assert.DoesNotContain("secret", json, StringComparison.Ordinal);
	}

	/// <summary>
	/// Makes settings with every option away from its default.
	/// </summary>
	/// <returns>The settings.</returns>
	internal static DemoSettings EveryOption()
	{
		return new DemoSettings
		{
			PrintSystems = new PrintSystemSettings { UseCups = false, UseWindows = false, UseIpp = true, UsePdfium = false },
			Cups = new CupsSettings
			{
				Server = "localhost:631",
				UserName = "jobs",
				SignInUserName = "latiprimere",
				Encryption = CupsEncryption.Always,
				AllowDocumentPasswordOverPlainIpp = true,
				ConnectTimeout = TimeSpan.FromSeconds(3),
				TrustedCertificateFingerprints = [PrintSystemSetupTests.Fingerprint],
			},
			Windows = new WindowsSettings
			{
				AllowAnyPrinterName = true,
				PrintPdfOverIpp = true,
				IppPrinterUris = [new QueueUri { QueueName = "Office", PrinterUri = "ipp://192.168.1.20/ipp/print" }],
				FindWsdPrintersByUuid = true,
				RequireIppsForWsdPrinters = true,
				IppTrustedCertificateFingerprints = [PrintSystemSetupTests.Fingerprint],
				IppPrinterCertificateFingerprints = [new PrinterFingerprint { PrinterUri = "ipps://192.168.1.20/ipp/print", Fingerprint = PrintSystemSetupTests.OtherFingerprint }],
				IppSignInUserName = "everyone",
				IppPrinterSignIns = [new PrinterSignIn { PrinterUri = "ipps://192.168.1.20/ipp/print", UserName = "office" }],
				IppAllowDocumentPasswordOverPlainIpp = true,
				IppRasterFormats = [IppRasterFormat.Pclm],
				MaxRenderDpi = 300,
				PdfRendering = WindowsPdfRendering.Vector,
			},
			Ipp = new IppSettings
			{
				EnableDiscovery = false,
				DiscoveryDuration = TimeSpan.FromSeconds(4),
				PrinterUris = ["ipps://192.168.1.20/ipp/print"],
				AllowAnyPrinterUri = true,
				ConnectTimeout = TimeSpan.FromSeconds(6),
				UploadStallTimeout = Timeout.InfiniteTimeSpan,
				BusyRetryDuration = TimeSpan.Zero,
				UserName = "jobs",
				ValidateJobs = false,
				RasterFormats = [IppRasterFormat.AppleRaster, IppRasterFormat.PwgRaster],
				MaxRenderDpi = 200,
				TrustedCertificateFingerprints = [PrintSystemSetupTests.Fingerprint],
				PrinterCertificateFingerprints = [new PrinterFingerprint { PrinterUri = "ipps://192.168.1.20/ipp/print", Fingerprint = PrintSystemSetupTests.Fingerprint }],
				RequireEncryption = true,
				AllowPlainIppAfterIpps = true,
				AllowDocumentPasswordOverPlainIpp = true,
				AllowRememberedAddressWithoutUuid = true,
				SignInUserName = "everyone",
				PrinterSignIns = [new PrinterSignIn { PrinterUri = "ipps://192.168.1.20/ipp/print", UserName = "office" }],
			},
			Pdfium = new PdfiumSettings
			{
				MaxDocumentBytes = 1_048_576,
				MaxOpenDocumentBytes = 8_388_608,
				RenderTimeout = Timeout.InfiniteTimeSpan,
			},
			StatusPollInterval = TimeSpan.FromSeconds(2),
			LastPrinterId = "ipp:ipps://192.168.1.20/ipp/print",
		};
	}
}
