using System.Net;
using Latiprimere.AppSocket;
using Latiprimere.Cups;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Ipp;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Windows;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Latiprimere.Demo.Tests.Printing;

public sealed class PrintSystemSetupTests
{
	// A SHA-256 fingerprint, with and without colons, as the settings may hold one
	internal static readonly string Fingerprint = string.Join(':', Enumerable.Repeat("AB", 32));
	internal static readonly string OtherFingerprint = string.Concat(Enumerable.Repeat("cd", 32));

	private static readonly Uri PrinterUri = new Uri("ipps://192.168.1.20/ipp/print");
	private static readonly Uri OtherPrinterUri = new Uri("ipp://192.168.1.21:631/ipp/print");

	[Fact]
	public void GivenEveryCupsSettingWhenConfiguredThenEachReachesItsOption()
	{
		// Arrange
		CupsSettings settings = new CupsSettings
		{
			Server = " localhost:631 ",
			UserName = "jobs",
			SignInUserName = "latiprimere",
			Encryption = CupsEncryption.Always,
			AllowDocumentPasswordOverPlainIpp = true,
			ConnectTimeout = TimeSpan.FromSeconds(3),
			TrustedCertificateFingerprints = [PrintSystemSetupTests.Fingerprint],
		};
		SessionPasswords passwords = new SessionPasswords();
		CupsOptions options = new CupsOptions();
		OptionsCheck check = new OptionsCheck();

		passwords.Set(new PasswordKey(PrintSystemScope.CupsServer), "test-password");

		// Act
		PrintSystemSetup.ConfigureCups(options, settings, passwords, new CupsCertificateTrust(), check);

		// Assert
		Assert.False(check.HasErrors);
		Assert.Equal("localhost:631", options.Server);
		Assert.Equal("jobs", options.UserName);
		Assert.Equal("latiprimere", options.Credentials?.UserName);
		Assert.Equal("test-password", options.Credentials?.Password);
		Assert.Equal(CupsEncryption.Always, options.Encryption);
		Assert.True(options.AllowDocumentPasswordOverPlainIpp);
		Assert.Equal(TimeSpan.FromSeconds(3), options.ConnectTimeout);
		Assert.NotNull(options.ServerCertificateValidationCallback);
	}

	[Fact]
	public void GivenEveryWindowsSettingWhenConfiguredThenEachReachesItsOption()
	{
		// Arrange
		WindowsSettings settings = new WindowsSettings
		{
			AllowAnyPrinterName = true,
			PrintPdfOverIpp = true,
			IppPrinterUris = [new QueueUri { QueueName = "Office", PrinterUri = PrintSystemSetupTests.PrinterUri.AbsoluteUri }],
			FindWsdPrintersByUuid = true,
			RequireIppsForWsdPrinters = true,
			IppTrustedCertificateFingerprints = [PrintSystemSetupTests.Fingerprint],
			IppPrinterCertificateFingerprints = [new PrinterFingerprint { PrinterUri = PrintSystemSetupTests.PrinterUri.AbsoluteUri, Fingerprint = PrintSystemSetupTests.OtherFingerprint }],
			IppSignInUserName = "everyone",
			IppPrinterSignIns = [new PrinterSignIn { PrinterUri = PrintSystemSetupTests.OtherPrinterUri.AbsoluteUri, UserName = "office" }],
			IppAllowDocumentPasswordOverPlainIpp = true,
			IppRasterFormats = [IppRasterFormat.Pclm, IppRasterFormat.PwgRaster],
			MaxRenderDpi = 300,
			PdfRendering = WindowsPdfRendering.Vector,
		};
		SessionPasswords passwords = new SessionPasswords();
		WindowsOptions options = new WindowsOptions();
		OptionsCheck check = new OptionsCheck();

		passwords.Set(new PasswordKey(PrintSystemScope.WindowsIpp), "every-password");
		passwords.Set(new PasswordKey(PrintSystemScope.WindowsIpp, PrintSystemSetupTests.OtherPrinterUri.AbsoluteUri), "office-password");

		// Act
		PrintSystemSetup.ConfigureWindows(options, settings, passwords, check);

		// Assert
		Assert.False(check.HasErrors);
		Assert.True(options.AllowAnyPrinterName);
		Assert.True(options.PrintPdfOverIpp);
		Assert.True(options.FindWsdPrintersByUuid);
		Assert.True(options.RequireIppsForWsdPrinters);
		Assert.Equal(PrintSystemSetupTests.PrinterUri, options.IppPrinterUris["office"]);
		Assert.Equal([PrintSystemSetupTests.Fingerprint], options.IppTrustedCertificateFingerprints);
		Assert.Equal(PrintSystemSetupTests.OtherFingerprint, options.IppPrinterCertificateFingerprints[PrintSystemSetupTests.PrinterUri]);
		Assert.Equal("everyone", options.IppCredentials?.UserName);
		Assert.Equal("every-password", options.IppCredentials?.Password);
		Assert.Equal("office-password", options.IppPrinterCredentials[PrintSystemSetupTests.OtherPrinterUri].Password);
		Assert.True(options.IppAllowDocumentPasswordOverPlainIpp);
		Assert.Equal([IppRasterFormat.Pclm, IppRasterFormat.PwgRaster], options.IppRasterFormats);
		Assert.Equal(300, options.MaxRenderDpi);
		Assert.Equal(WindowsPdfRendering.Vector, options.PdfRendering);
	}

	[Fact]
	public void GivenEveryIppSettingWhenConfiguredThenEachReachesItsOption()
	{
		// Arrange
		IppSettings settings = new IppSettings
		{
			EnableDiscovery = false,
			DiscoveryDuration = TimeSpan.FromSeconds(4),
			PrinterUris = [PrintSystemSetupTests.PrinterUri.AbsoluteUri],
			AllowAnyPrinterUri = true,
			ConnectTimeout = TimeSpan.FromSeconds(6),
			UploadStallTimeout = Timeout.InfiniteTimeSpan,
			BusyRetryDuration = TimeSpan.Zero,
			UserName = "jobs",
			ValidateJobs = false,
			RasterFormats = [IppRasterFormat.AppleRaster],
			MaxRenderDpi = 200,
			TrustedCertificateFingerprints = [PrintSystemSetupTests.Fingerprint],
			PrinterCertificateFingerprints = [new PrinterFingerprint { PrinterUri = PrintSystemSetupTests.PrinterUri.AbsoluteUri, Fingerprint = PrintSystemSetupTests.OtherFingerprint }],
			RequireEncryption = true,
			AllowPlainIppAfterIpps = true,
			AllowDocumentPasswordOverPlainIpp = true,
			AllowRememberedAddressWithoutUuid = true,
			SignInUserName = "everyone",
			PrinterSignIns = [new PrinterSignIn { PrinterUri = PrintSystemSetupTests.PrinterUri.AbsoluteUri, UserName = "office" }],
		};
		SessionPasswords passwords = new SessionPasswords();
		IppNetworkOptions options = new IppNetworkOptions();
		OptionsCheck check = new OptionsCheck();

		passwords.Set(new PasswordKey(PrintSystemScope.IppPrinters), "every-password");
		passwords.Set(new PasswordKey(PrintSystemScope.IppPrinters, PrintSystemSetupTests.PrinterUri.AbsoluteUri), "office-password");

		// Act
		PrintSystemSetup.ConfigureIpp(options, settings, passwords, "addresses.json", check);

		// Assert
		Assert.False(check.HasErrors);
		Assert.False(options.EnableDiscovery);
		Assert.Equal(TimeSpan.FromSeconds(4), options.DiscoveryDuration);
		Assert.Equal([PrintSystemSetupTests.PrinterUri], options.PrinterUris);
		Assert.True(options.AllowAnyPrinterUri);
		Assert.Equal(TimeSpan.FromSeconds(6), options.ConnectTimeout);
		Assert.Equal(Timeout.InfiniteTimeSpan, options.UploadStallTimeout);
		Assert.Equal(TimeSpan.Zero, options.BusyRetryDuration);
		Assert.Equal("jobs", options.UserName);
		Assert.False(options.ValidateJobs);
		Assert.Equal([IppRasterFormat.AppleRaster], options.RasterFormats);
		Assert.Equal(200, options.MaxRenderDpi);
		Assert.Equal([PrintSystemSetupTests.Fingerprint], options.TrustedCertificateFingerprints);
		Assert.Equal(PrintSystemSetupTests.OtherFingerprint, options.PrinterCertificateFingerprints[PrintSystemSetupTests.PrinterUri]);
		Assert.True(options.RequireEncryption);
		Assert.True(options.AllowPlainIppAfterIpps);
		Assert.True(options.AllowDocumentPasswordOverPlainIpp);
		Assert.True(options.AllowRememberedAddressWithoutUuid);
		Assert.Equal("every-password", options.Credentials?.Password);
		Assert.Equal("office", options.PrinterCredentials[PrintSystemSetupTests.PrinterUri].UserName);
		Assert.Equal("office-password", options.PrinterCredentials[PrintSystemSetupTests.PrinterUri].Password);
		Assert.Equal("addresses.json", options.AddressStorePath);
	}

	[Fact]
	public void GivenEveryPdfiumSettingWhenConfiguredThenEachReachesItsOption()
	{
		// Arrange
		PdfiumSettings settings = new PdfiumSettings
		{
			MaxDocumentBytes = 1_048_576,
			MaxOpenDocumentBytes = 8_388_608,
			RenderTimeout = Timeout.InfiniteTimeSpan,
		};
		PdfiumOptions options = new PdfiumOptions();
		OptionsCheck check = new OptionsCheck();

		// Act
		PrintSystemSetup.ConfigurePdfium(options, settings, check);

		// Assert
		Assert.False(check.HasErrors);
		Assert.Equal(1_048_576, options.MaxDocumentBytes);
		Assert.Equal(8_388_608, options.MaxOpenDocumentBytes);
		Assert.Equal(Timeout.InfiniteTimeSpan, options.RenderTimeout);
	}

	[Fact]
	public void GivenEveryAppSocketSettingWhenConfiguredThenEachReachesItsOption()
	{
		// Arrange
		AppSocketSettings settings = new AppSocketSettings
		{
			Printers =
			[
				new SocketPrinter { Address = " socket://192.168.1.30 ", Name = "Dock 3 labels" },
				new SocketPrinter { Address = "socket://192.168.1.31:9101", Name = " " },
			],
			DefaultPrinterAddress = "socket://192.168.1.30",
			AllowAnyPrinterAddress = true,
			ConnectTimeout = TimeSpan.FromSeconds(3),
			BusyRetryDuration = TimeSpan.Zero,
			UploadStallTimeout = TimeSpan.FromSeconds(30),
			CloseTimeout = TimeSpan.FromSeconds(1),
			CheckConnectionForStatus = false,
		};

		AppSocketOptions options = new AppSocketOptions();
		OptionsCheck check = new OptionsCheck();

		// Act
		PrintSystemSetup.ConfigureAppSocket(options, settings, check);

		// Assert
		Assert.False(check.HasErrors);
		Assert.Equal(2, options.Printers.Count);
		Assert.Equal(new Uri("socket://192.168.1.30"), options.Printers[0].Address);
		Assert.Equal("Dock 3 labels", options.Printers[0].Name);
		Assert.Equal(new Uri("socket://192.168.1.31:9101"), options.Printers[1].Address);
		Assert.Null(options.Printers[1].Name);
		Assert.Equal(new Uri("socket://192.168.1.30"), options.DefaultPrinterAddress);
		Assert.True(options.AllowAnyPrinterAddress);
		Assert.Equal(TimeSpan.FromSeconds(3), options.ConnectTimeout);
		Assert.Equal(TimeSpan.Zero, options.BusyRetryDuration);
		Assert.Equal(TimeSpan.FromSeconds(30), options.UploadStallTimeout);
		Assert.Equal(TimeSpan.FromSeconds(1), options.CloseTimeout);
		Assert.False(options.CheckConnectionForStatus);
	}

	[Fact]
	public void GivenAnAddressThatIsntASocketUriWhenConfiguredThenItsRowIsRefused()
	{
		// Arrange
		AppSocketSettings settings = new AppSocketSettings
		{
			Printers = [new SocketPrinter { Address = "socket://192.168.1.30" }, new SocketPrinter { Address = "192.168.1.31" }],
			DefaultPrinterAddress = "ipp://192.168.1.30/ipp/print",
		};

		AppSocketOptions options = new AppSocketOptions();
		OptionsCheck check = new OptionsCheck();

		// Act
		PrintSystemSetup.ConfigureAppSocket(options, settings, check);

		// Assert
		Assert.Single(options.Printers);
		Assert.Equal(DemoStrings.FormatSocketAddressInvalid("192.168.1.31"), check.Errors[OptionsCheck.Row(SettingsField.AppSocketPrinters, 1)]);
		Assert.Equal(DemoStrings.FormatSocketAddressInvalid("ipp://192.168.1.30/ipp/print"), check.Errors[SettingsField.AppSocketDefaultPrinter]);
	}

	[Fact]
	public void GivenAnAddressTheLibraryRefusesWhenAddedThenTheSectionSaysWhyAndNothingIsRegistered()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();
		AppSocketSettings settings = new AppSocketSettings { Printers = [new SocketPrinter { Address = "socket://192.168.1.30/labels" }] };

		// Act
		OptionsCheck check = PrintSystemSetup.AddAppSocket(services, settings);

		// Assert
		Assert.Contains("socket://192.168.1.30/labels", check.Errors[SettingsField.AppSocket], StringComparison.Ordinal);
		Assert.Empty(services);
	}

	[Theory]
	[InlineData(" HTTP/cups.example.com ", "HTTP/cups.example.com")]
	[InlineData("", null)]
	public void GivenKerberosForCupsWhenConfiguredThenItsPrincipalAndTheSignInReachTheOptions(string principal, string? expected)
	{
		// Arrange — principal is as typed, and expected as the options hold it (provided by InlineData above); the
		// sign-in then gets the ticket
		CupsSettings settings = new CupsSettings { UseKerberos = true, KerberosPrincipal = principal, SignInUserName = "latiprimere" };
		SessionPasswords passwords = new SessionPasswords();
		CupsOptions options = new CupsOptions();
		OptionsCheck check = new OptionsCheck();

		passwords.Set(new PasswordKey(PrintSystemScope.CupsServer), "test-password");

		// Act
		PrintSystemSetup.ConfigureCups(options, settings, passwords, new CupsCertificateTrust(), check);

		// Assert
		Assert.False(check.HasErrors);
		Assert.NotNull(options.Kerberos);
		Assert.Equal(expected, options.Kerberos.ServicePrincipalName);
		Assert.Equal("latiprimere", options.Credentials?.UserName);
	}

	[Fact]
	public void GivenKerberosForNetworkPrintersWhenConfiguredThenItReachesTheOptions()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions();
		OptionsCheck check = new OptionsCheck();

		// Act
		PrintSystemSetup.ConfigureIpp(options, new IppSettings { UseKerberos = true }, new SessionPasswords(), "addresses.json", check);

		// Assert
		Assert.False(check.HasErrors);
		Assert.NotNull(options.Kerberos);
		Assert.Null(options.Kerberos.ServicePrincipalName);
	}

	[Fact]
	public void GivenKerberosOffWhenConfiguredThenThePrincipalTypedIsLeftAlone()
	{
		// Arrange — a principal kept from before, which isn't even one
		IppNetworkOptions options = new IppNetworkOptions();
		OptionsCheck check = new OptionsCheck();

		// Act
		PrintSystemSetup.ConfigureIpp(options, new IppSettings { KerberosPrincipal = "printer" }, new SessionPasswords(), "addresses.json", check);

		// Assert
		Assert.False(check.HasErrors);
		Assert.Null(options.Kerberos);
	}

	[Fact]
	public void GivenAKerberosPrincipalThatIsntOneWhenConfiguredThenItsFieldIsRefused()
	{
		// Arrange
		CupsSettings settings = new CupsSettings { UseKerberos = true, KerberosPrincipal = "cups.example.com" };
		OptionsCheck check = new OptionsCheck();

		// Act
		PrintSystemSetup.ConfigureCups(new CupsOptions(), settings, new SessionPasswords(), new CupsCertificateTrust(), check);

		// Assert
		string error = Assert.Contains(SettingsField.CupsKerberosPrincipal, check.Errors);

		Assert.Contains("cups.example.com", error, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenKerberosForACupsServerByAddressWithoutAPrincipalWhenAddedThenTheSectionSaysWhy()
	{
		// Arrange — an address has no principal of its own (ADR 0086)
		CupsSettings settings = new CupsSettings { Server = "192.168.1.5:631", UseKerberos = true };

		// Act
		OptionsCheck check = PrintSystemSetup.AddCups(new ServiceCollection(), settings, new SessionPasswords(), new CupsCertificateTrust());

		// Assert
		string error = Assert.Contains(SettingsField.Cups, check.Errors);

		Assert.Contains("192.168.1.5", error, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAUserNameButNoPasswordThisSessionWhenConfiguredThenSendsNoCredentials()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions();
		OptionsCheck check = new OptionsCheck();

		// Act
		PrintSystemSetup.ConfigureIpp(options, new IppSettings { SignInUserName = "everyone" }, new SessionPasswords(), "addresses.json", check);

		// Assert
		Assert.False(check.HasErrors);
		Assert.Null(options.Credentials);
	}

	[Fact]
	public void GivenAPrinterUriThatIsNotOneWhenAddedThenItsRowIsRefused()
	{
		// Arrange
		IppSettings settings = new IppSettings { PrinterUris = [PrintSystemSetupTests.PrinterUri.AbsoluteUri, "printer.local"] };

		// Act
		OptionsCheck check = PrintSystemSetup.AddIpp(new ServiceCollection(), settings, new SessionPasswords(), "addresses.json");

		// Assert
		string error = Assert.Single(check.Errors).Value;

		Assert.Equal("Ipp.PrinterUris[1]", Assert.Single(check.Errors).Key);
		Assert.Contains("printer.local", error, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenANegativeDiscoveryDurationWhenAddedThenGivesTheLibrarysReasonForItsField()
	{
		// Arrange
		IppSettings settings = new IppSettings { DiscoveryDuration = TimeSpan.FromSeconds(-1) };

		// Act
		OptionsCheck check = PrintSystemSetup.AddIpp(new ServiceCollection(), settings, new SessionPasswords(), "addresses.json");

		// Assert
		string error = Assert.Contains(SettingsField.IppDiscoveryDuration, check.Errors);

		Assert.DoesNotContain("Parameter", error, StringComparison.Ordinal);
		Assert.DoesNotContain("\n", error, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAFingerprintThatIsNotOneWhenAddedThenItsRowIsRefused()
	{
		// Arrange
		CupsSettings settings = new CupsSettings { TrustedCertificateFingerprints = [PrintSystemSetupTests.Fingerprint, "AB:CD"] };

		// Act
		OptionsCheck check = PrintSystemSetup.AddCups(new ServiceCollection(), settings, new SessionPasswords(), new CupsCertificateTrust());

		// Assert
		Assert.Equal("Cups.TrustedCertificateFingerprints[1]", Assert.Single(check.Errors).Key);
	}

	[Fact]
	public void GivenAWindowsQueueWithoutANameWhenAddedThenItsRowIsRefused()
	{
		// Arrange
		WindowsSettings settings = new WindowsSettings { IppPrinterUris = [new QueueUri { QueueName = " ", PrinterUri = PrintSystemSetupTests.PrinterUri.AbsoluteUri }] };

		// Act
		OptionsCheck check = PrintSystemSetup.AddWindows(new ServiceCollection(), settings, new SessionPasswords());

		// Assert
		Assert.Equal("Windows.IppPrinterUris[0]", Assert.Single(check.Errors).Key);
	}

	[Fact]
	public void GivenAPrinterSignInWithoutAUserNameWhenAddedThenItsRowIsRefused()
	{
		// Arrange
		IppSettings settings = new IppSettings { PrinterSignIns = [new PrinterSignIn { PrinterUri = PrintSystemSetupTests.PrinterUri.AbsoluteUri }] };

		// Act
		OptionsCheck check = PrintSystemSetup.AddIpp(new ServiceCollection(), settings, new SessionPasswords(), "addresses.json");

		// Assert
		Assert.Equal("Ipp.PrinterSignIns[0]", Assert.Single(check.Errors).Key);
	}

	[Fact]
	public void GivenAZeroPollIntervalWhenCheckedThenItIsRefused()
	{
		// Act
		OptionsCheck check = PrintSystemSetup.CheckDemo(new DemoSettings { StatusPollInterval = TimeSpan.Zero });

		// Assert
		Assert.Equal(SettingsField.StatusPollInterval, Assert.Single(check.Errors).Key);
	}

	[Fact]
	public void GivenTheDefaultsWhenEveryPrintSystemIsAddedThenNothingIsRefused()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();
		SessionPasswords passwords = new SessionPasswords();

		// Act
		OptionsCheck check = new OptionsCheck();

		check.Add(PrintSystemSetup.AddCups(services, new CupsSettings(), passwords, new CupsCertificateTrust()));
		check.Add(PrintSystemSetup.AddWindows(services, new WindowsSettings(), passwords));
		check.Add(PrintSystemSetup.AddIpp(services, new IppSettings(), passwords, "addresses.json"));
		check.Add(PrintSystemSetup.AddAppSocket(services, new AppSocketSettings()));
		check.Add(PrintSystemSetup.AddPdfium(services, new PdfiumSettings()));
		check.Add(PrintSystemSetup.CheckDemo(new DemoSettings()));

		// Assert
		Assert.Empty(check.Errors);
	}

	[Fact]
	public void GivenNetworkCredentialsWhenMadeThenNeedBothAUserNameAndAPassword()
	{
		// Arrange
		SessionPasswords passwords = new SessionPasswords();
		IppNetworkOptions withoutUser = new IppNetworkOptions();
		IppNetworkOptions withBoth = new IppNetworkOptions();

		passwords.Set(new PasswordKey(PrintSystemScope.IppPrinters), "every-password");

		// Act
		PrintSystemSetup.ConfigureIpp(withoutUser, new IppSettings(), passwords, "addresses.json", new OptionsCheck());
		PrintSystemSetup.ConfigureIpp(withBoth, new IppSettings { SignInUserName = " everyone " }, passwords, "addresses.json", new OptionsCheck());

		// Assert
		Assert.Null(withoutUser.Credentials);
		Assert.Equal(new NetworkCredential("everyone", "every-password").UserName, withBoth.Credentials?.UserName);
	}
}
