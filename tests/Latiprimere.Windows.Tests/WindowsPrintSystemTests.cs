using System.Net;
using System.Runtime.Versioning;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using Xunit;

namespace Latiprimere.Windows.Tests;

public sealed class WindowsPrintSystemTests
{
	[Fact]
	public async Task GivenPrintersWhenGetPrintersThenReturnsPrefixedPrintersWithDefaultFlaggedIgnoringCase()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool { DefaultPrinterName = "microsoft print to pdf" };
		spool.AddPrinter(new WindowsPrinterRecord { Name = "Microsoft Print to PDF" });
		spool.AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		WindowsPrintSystem printSystem = WindowsPrintSystemTests.CreatePrintSystem(spool);

		// Act
		IReadOnlyList<PrinterInfo> printers = await printSystem.GetPrintersAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, printers.Count);
		Assert.Equal("windows:Microsoft Print to PDF", printers[0].Id);
		Assert.True(printers[0].IsDefault);
		Assert.Equal("windows:Office", printers[1].Id);
		Assert.False(printers[1].IsDefault);
	}

	[Theory]
	[InlineData("Office")]
	[InlineData("cups:Office")]
	[InlineData("windows:")]
	public async Task GivenIdNotFromWindowsWhenFindPrinterThenReturnsNull(string printerId)
	{
		// Arrange — printerID lacks the windows: prefix or a printer name (provided by InlineData above)
		FakeWinSpool spool = new FakeWinSpool();
		spool.AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		WindowsPrintSystem printSystem = WindowsPrintSystemTests.CreatePrintSystem(spool);

		// Act
		IPrinter? printer = await printSystem.FindPrinterAsync(printerId, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(printer);
	}

	[Theory]
	[InlineData(@"windows:\\attacker.example\x")]
	[InlineData("windows:,XcvMonitor Local Port")]
	[InlineData("windows:Office,Job 5")]
	public async Task GivenUnlistedNameThatReachesBeyondThisComputerWhenFindPrinterThenReturnsNullWithoutOpeningIt(string printerId)
	{
		// Arrange — printerId names another computer or a special spooler handle, and Windows lists no such
		// printer (provided by InlineData above)
		FakeWinSpool spool = new FakeWinSpool();
		spool.AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		WindowsPrintSystem printSystem = WindowsPrintSystemTests.CreatePrintSystem(spool);

		// Act
		IPrinter? printer = await printSystem.FindPrinterAsync(printerId, TestContext.Current.CancellationToken);

		// Assert — never opened, so OpenPrinter never contacts the host
		Assert.Null(printer);
		Assert.Empty(spool.OpenedPrinterNames);
	}

	[Fact]
	public async Task GivenAnyNameAllowedWhenUnlistedRemotePrinterLookedUpThenOpensIt()
	{
		// Arrange — the application trusts its identifiers and needs printers on servers not yet connected
		FakeWinSpool spool = new FakeWinSpool();
		spool.AddPrinter(new WindowsPrinterRecord { Name = @"\\printserver\Office" });
		WindowsPrintContext context = new WindowsPrintContextBuilder().WithSpool(spool).Build() with { AllowsAnyPrinterName = true };
		WindowsPrintSystem printSystem = new WindowsPrintSystem(context, isSupported: true);

		// Act — the fake lists the printer, but with any name allowed the list isn't consulted first
		IPrinter? printer = await printSystem.FindPrinterAsync(@"windows:\\printserver\Office", TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(printer);
		Assert.Equal(new[] { @"\\printserver\Office" }, spool.OpenedPrinterNames);
	}

	[Fact]
	public async Task GivenPrinterConnectionWindowsListsWhenFindPrinterThenReturnsIt()
	{
		// Arrange — a shared printer the user has connected to is listed under its UNC name
		FakeWinSpool spool = new FakeWinSpool();
		spool.AddPrinter(new WindowsPrinterRecord { Name = @"\\printserver\Office" });
		WindowsPrintSystem printSystem = WindowsPrintSystemTests.CreatePrintSystem(spool);

		// Act
		IPrinter? printer = await printSystem.FindPrinterAsync(@"windows:\\PRINTSERVER\office", TestContext.Current.CancellationToken);

		// Assert — checked against the names alone, not the details that ask every connected print server
		Assert.Equal(@"windows:\\printserver\Office", printer?.Info.Id);
		Assert.Equal(0, spool.FullEnumerationCount);
	}

	[Fact]
	public async Task GivenKnownPrinterWhenFindPrinterThenReturnsItWithSpoolerName()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool { DefaultPrinterName = "Office" };
		spool.AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		WindowsPrintSystem printSystem = WindowsPrintSystemTests.CreatePrintSystem(spool);

		// Act
		IPrinter? printer = await printSystem.FindPrinterAsync("windows:office", TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(printer);
		Assert.Equal("windows:Office", printer.Info.Id);
		Assert.True(printer.Info.IsDefault);
	}

	[Fact]
	public async Task GivenUnknownPrinterWhenFindPrinterThenReturnsNull()
	{
		// Arrange
		WindowsPrintSystem printSystem = WindowsPrintSystemTests.CreatePrintSystem(new FakeWinSpool());

		// Act
		IPrinter? printer = await printSystem.FindPrinterAsync
		(
			"windows:Missing",
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Null(printer);
	}

	[Fact]
	public async Task GivenDefaultPrinterWhenFindDefaultPrinterThenReturnsIt()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool { DefaultPrinterName = "Office" };
		spool.AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		WindowsPrintSystem printSystem = WindowsPrintSystemTests.CreatePrintSystem(spool);

		// Act
		IPrinter? printer = await printSystem.FindDefaultPrinterAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("windows:Office", printer?.Info.Id);
	}

	[Fact]
	public async Task GivenNoDefaultPrinterWhenFindDefaultPrinterThenReturnsNull()
	{
		// Arrange
		FakeWinSpool spool = new FakeWinSpool { DefaultPrinterName = null };
		WindowsPrintSystem printSystem = WindowsPrintSystemTests.CreatePrintSystem(spool);

		// Act
		IPrinter? printer = await printSystem.FindDefaultPrinterAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(printer);
	}

	[Fact]
	public void GivenNullContextWhenConstructedThenThrowsArgumentNullException()
	{
		// Arrange
		WindowsPrintContext? context = null;

		// Act
		// The null-forgiving operator is deliberate: the test checks the null guard
		Func<WindowsPrintSystem> create = () => new WindowsPrintSystem(context!, isSupported: true);

		// Assert
		Assert.Throws<ArgumentNullException>(create);
	}

	[Fact]
	public void GivenFactoryWhenCreateThenSupportedOnlyOnWindows()
	{
		// Arrange
		bool isWindows = OperatingSystem.IsWindows();

		// Act
		IPrintSystem printSystem = WindowsPrintSystemFactory.Create();

		// Assert
		Assert.Equal(isWindows, printSystem.IsSupported);
		Assert.Equal("Windows", printSystem.Name);
	}

	[Theory]
	[InlineData(null, GdiRenderSettings.UnlimitedRenderDpi)]
	[InlineData(300, 300)]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenRenderDpiOptionWhenCreateOnWindowsThenGdiPrinterRendersAtIt(int? maxRenderDpi, int expectedDpi)
	{
		// Arrange — the option, and the cap the GDI printer should get (provided by InlineData above)
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The GDI printer is only created on Windows.");
		WindowsOptions options = new WindowsOptions { MaxRenderDpi = maxRenderDpi };

		// Act
		IPrintSystem printSystem = WindowsPrintSystemFactory.Create(pdfRasterizer: null, options);

		// Assert
		WindowsPrintSystem windows = Assert.IsType<WindowsPrintSystem>(printSystem);
		Assert.Equal(expectedDpi, Assert.IsType<GdiRasterPrinter>(windows.Gdi).MaxRenderDpi);
	}

	[Theory]
	[InlineData(WindowsPdfRendering.Raster)]
	[InlineData(WindowsPdfRendering.Vector)]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenPdfRenderingOptionWhenCreateOnWindowsThenGdiPrinterDrawsSo(WindowsPdfRendering rendering)
	{
		// Arrange — rendering is the option under test (provided by InlineData above)
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The GDI printer is only created on Windows.");
		WindowsOptions options = new WindowsOptions { PdfRendering = rendering };

		// Act
		IPrintSystem printSystem = WindowsPrintSystemFactory.Create(pdfRasterizer: null, options);

		// Assert
		WindowsPrintSystem windows = Assert.IsType<WindowsPrintSystem>(printSystem);
		Assert.Equal(rendering, Assert.IsType<GdiRasterPrinter>(windows.Gdi).PdfRendering);
	}

	[Fact]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenPdfOverIppOffWhenCreateOnWindowsThenHasNoRoute()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The route is only created on Windows.");

		// Act
		using IPrintSystem printSystem = WindowsPrintSystemFactory.Create(pdfRasterizer: null, new WindowsOptions());

		// Assert — off by default
		Assert.Null(Assert.IsType<WindowsPrintSystem>(printSystem).IppRoute);
	}

	[Fact]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenPdfOverIppWithConfiguredUriWhenCreateOnWindowsThenRouteKnowsIt()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The route is only created on Windows.");
		WindowsOptions options = new WindowsOptions { PrintPdfOverIpp = true };
		options.IppPrinterUris["Office"] = new Uri("http://10.0.0.5:631/ipp/print");

		// Act
		using IPrintSystem printSystem = WindowsPrintSystemFactory.Create(pdfRasterizer: null, options);

		// Assert
		Latiprimere.Windows.DirectIpp.WindowsIppRoute? route = Assert.IsType<WindowsPrintSystem>(printSystem).IppRoute;
		Assert.NotNull(route);
		Assert.Equal(new Uri("ipp://10.0.0.5:631/ipp/print"), route.FindPrinterUri("office", portName: null));
		Assert.Equal("application/pdf", route.Context.DocumentFormats.GetMimeType(DocumentFormat.Pdf));
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, true)]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenPdfOverIppWhenCreateOnWindowsThenWsdQueuesAreMatchedByUuidOnlyWhenAskedFor(bool findByUuid, bool requireIpps)
	{
		// Arrange — a WSD queue whose port records a UUID (provided by InlineData above)
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The route is only created on Windows.");
		WindowsOptions options = new WindowsOptions { PrintPdfOverIpp = true, FindWsdPrintersByUuid = findByUuid, RequireIppsForWsdPrinters = requireIpps };
		Fakes.FakeWinSpool spool = new Fakes.FakeWinSpool();
		spool.WsdPrinterUuids["WSD-adb74ae8-1d57-46ea-9170-4b578f4949be"] = "00000000-0000-1000-8000-00117d58570e";

		// Act
		using IPrintSystem printSystem = WindowsPrintSystemFactory.Create(pdfRasterizer: null, options);

		// Assert — PrintPdfOverIpp alone routes only to URIs given, as matching by UUID trusts the network
		Latiprimere.Windows.DirectIpp.WindowsIppRoute? route = Assert.IsType<WindowsPrintSystem>(printSystem).IppRoute;
		Assert.NotNull(route);
		Assert.Equal(findByUuid, route.MayHaveTarget("Canon", "WSD-adb74ae8-1d57-46ea-9170-4b578f4949be", spool));
		Assert.Equal(requireIpps, route.RequiresIppsForWsdPrinters);
	}

	[Fact]
	public void GivenPdfOverIppWithUriIppCantUseWhenCreateThenThrowsArgumentException()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The route is only created on Windows.");
		WindowsOptions options = new WindowsOptions { PrintPdfOverIpp = true };
		options.IppPrinterUris["Office"] = new Uri("ftp://10.0.0.5/queue");

		// Act
		Func<IPrintSystem> create = () => WindowsPrintSystemFactory.Create(pdfRasterizer: null, options);

		// Assert
		Assert.Throws<ArgumentException>(create);
	}

	[Fact]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenPdfOverIppWithPinnedCertificateWhenCreateOnWindowsThenRoutePrefersIppsAndKeepsTheCredentials()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The route is only created on Windows.");
		WindowsOptions options = new WindowsOptions { PrintPdfOverIpp = true, IppCredentials = new NetworkCredential("ann", "secret") };
		options.IppTrustedCertificateFingerprints.Add(new string('A', 64));
		options.IppPrinterCredentials[new Uri("ipps://10.0.0.9/ipp/print")] = new NetworkCredential("bob", "other");

		// Act
		using IPrintSystem printSystem = WindowsPrintSystemFactory.Create(pdfRasterizer: null, options);

		// Assert — the shared password goes only over IPPS; the printer's own overrides it
		Latiprimere.Windows.DirectIpp.WindowsIppRoute? route = Assert.IsType<WindowsPrintSystem>(printSystem).IppRoute;
		Assert.NotNull(route);
		Assert.True(route.PrefersIpps);
		Assert.Null(route.Security.FindCredentialsToSend(new Uri("ipp://10.0.0.5/ipp/print")));
		Assert.Equal("ann", route.Security.FindCredentialsToSend(new Uri("ipps://10.0.0.5/ipp/print"))?.UserName);
		Assert.Equal("bob", route.Security.FindCredentialsToSend(new Uri("ipps://10.0.0.9:631/ipp/print"))?.UserName);
	}

	[Fact]
	[SupportedOSPlatform("windows")] // Skipped elsewhere
	public void GivenPdfOverIppWithOnlySystemTrustWhenCreateOnWindowsThenRouteDoesNotPreferIpps()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The route is only created on Windows.");
		WindowsOptions options = new WindowsOptions { PrintPdfOverIpp = true };

		// Act
		using IPrintSystem printSystem = WindowsPrintSystemFactory.Create(pdfRasterizer: null, options);

		// Assert
		Latiprimere.Windows.DirectIpp.WindowsIppRoute? route = Assert.IsType<WindowsPrintSystem>(printSystem).IppRoute;
		Assert.False(route?.PrefersIpps);
		Assert.False(route?.Security.HasCredentials);
	}

	[Theory]
	[InlineData("fingerprint")]
	[InlineData("no-user")]
	[InlineData("colon")]
	[InlineData("printer-uri")]
	[InlineData("password-in-uri")]
	public void GivenPdfOverIppWithSecuritySettingIppCantUseWhenCreateThenThrowsArgumentExceptionNamingWindowsOptions(string mistake)
	{
		// Arrange — a fingerprint too short, credentials without a user name or with a colon in it, or a printer's
		// credentials keyed by a URI that isn't ipp or ipps (provided by InlineData above)
		Assert.SkipUnless(OperatingSystem.IsWindows(), "The route is only created on Windows.");
		WindowsOptions options = new WindowsOptions { PrintPdfOverIpp = true };

		switch (mistake)
		{
			case "fingerprint":
				options.IppTrustedCertificateFingerprints.Add("3A:7F");
				break;

			case "no-user":
				options.IppCredentials = new NetworkCredential(string.Empty, "secret");
				break;

			case "colon":
				options.IppCredentials = new NetworkCredential("ann:admin", "secret");
				break;

			case "password-in-uri":
				options.IppPrinterUris["Office"] = new Uri("ipp://ann:S3cret@10.0.0.9/ipp/print");
				break;

			default:
				options.IppPrinterCredentials[new Uri("https://10.0.0.9/ipp/print")] = new NetworkCredential("bob", "other");
				break;
		}

		// Act
		Func<IPrintSystem> create = () => WindowsPrintSystemFactory.Create(pdfRasterizer: null, options);

		// Assert — the same check dependency injection makes when the options are registered
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Throws<ArgumentException>(() => WindowsPrintSystemFactory.ValidateOptions(options));

		if (mistake != "fingerprint")
		{
			Assert.Contains("WindowsOptions", exception.Message, StringComparison.Ordinal);
		}
	}

	/// <summary>
	/// Creates a supported print system over the given fake spooler.
	/// </summary>
	/// <param name="spool">The fake spooler.</param>
	/// <returns>The print system.</returns>
	private static WindowsPrintSystem CreatePrintSystem(FakeWinSpool spool)
	{
		return new WindowsPrintSystem(new WindowsPrintContextBuilder().WithSpool(spool).Build(), isSupported: true);
	}
}
