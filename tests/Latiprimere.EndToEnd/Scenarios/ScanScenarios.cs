using System.Security.Cryptography;
using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeEsclScanner;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Scanning;
using Latiprimere.Testing.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// Scanning over eSCL with <c>Latiprimere.Scanning.Escl</c>, against the scripted scanner (ADR 0091).
/// </summary>
public static class ScanScenarios
{
	/// <summary>
	/// A stack of paper scanned to one PDF and printed: a copier.
	/// </summary>
	public static readonly Scenario Copier = new Scenario
	{
		Id = "scan.feeder-to-pdf-to-printer",
		Area = ScenarioArea.Scanning,
		Title = "Three sheets in a feeder are scanned to one PDF of three A4 pages, which PDFium opens and an IPP printer gets byte for byte, as a copier does; the scanner is asked for the size, colours and resolution given",
		Needs = TargetNeeds.None,
		RunAsync = ScanScenarios.CopierAsync
	};

	/// <summary>
	/// A scanner that is empty, busy, or jams.
	/// </summary>
	public static readonly Scenario Faults = new Scenario
	{
		Id = "scan.faults",
		Area = ScenarioArea.Scanning,
		Title = "An empty feeder is refused before the scanner is asked, a busy scanner is reported as busy, and a jam after two sheets leaves a PDF of those two pages and says it was a jam",
		Needs = TargetNeeds.None,
		RunAsync = ScanScenarios.FaultsAsync
	};

	/// <summary>
	/// A scanner's own certificate, refused and then trusted by its fingerprint.
	/// </summary>
	public static readonly Scenario PinnedCertificate = new Scenario
	{
		Id = "scan.security.pinned-certificate",
		Area = ScenarioArea.Scanning,
		Title = "A scanner over HTTPS with its own certificate is refused, giving the certificate's fingerprint; with that fingerprint trusted, a page is scanned, and the wrong fingerprint is refused",
		Needs = TargetNeeds.None,
		RunAsync = ScanScenarios.PinnedCertificateAsync
	};

	/// <summary>A4's width in points.</summary>
	private const double A4WidthPoints = 595.3;

	/// <summary>A4's height in points.</summary>
	private const double A4HeightPoints = 841.9;

	/// <summary>How far a page's size may be off, in points: a pixel or two at the lowest resolution.</summary>
	private const double SizeTolerance = 2;

	private static async Task CopierAsync(ScenarioContext context)
	{
		await using FakeScanner fake = await FakeScanners.StartAsync(context);
		await using ServiceProvider services = FakeScanners.CreateServices(fake.ScannerUri);
		fake.Behaviour.SheetsInFeeder = 3;

		IScanner scanner = await FakeScanners.GetOnlyScannerAsync(context, services);
		ScannerStatus status = await scanner.GetStatusAsync(context.CancellationToken);
		ScannerCapabilities capabilities = await scanner.GetCapabilitiesAsync(context.CancellationToken);
		context.CheckEqual("the scanner says there is paper in its feeder", ScanFeederState.Loaded, status.FeederState);
		context.Require("and has a feeder that takes A4", capabilities.Feeder?.Fits(MediaSize.A4) == true);

		int resolution = capabilities.Feeder!.Resolutions.Min();
		string path = context.GetEvidencePath("scanned.pdf");
		ScanOptions options = new ScanOptions { Source = ScanSource.Feeder, ColorMode = ScanColorMode.Grayscale, Resolution = resolution, MediaSize = MediaSize.A4 };

		await using (IScanJob job = await scanner.StartScanAsync(options, context.CancellationToken))
		{
			await using FileStream output = File.Create(path);
			await job.SaveAsPdfAsync(output, context.CancellationToken);
		}

		context.AddEvidence(path, "The PDF scanned");
		await FakeScanners.SaveRequestsAsync(context, fake);

		FakeScanSettings? asked = fake.Requests.Select(request => request.Settings).OfType<FakeScanSettings>().SingleOrDefault();
		context.Require("the scanner is asked for one scan", asked is not null);
		context.CheckEqual("from the feeder", "Feeder", asked!.InputSource);
		context.CheckEqual("in grey", "Grayscale8", asked.ColorMode);
		context.CheckEqual("at the resolution given", resolution, asked.XResolution);

		byte[] pdf = await File.ReadAllBytesAsync(path, context.CancellationToken);
		ScanScenarios.CheckPages(context, pdf, 3);

		// The other half of a copier
		await using FakePrinter printer = await FakePrinters.StartAsync(context);
		await using CatalogFixture printing = FakePrinters.CreateCatalog(printer.PrinterUri);
		IPrinter target = await printing.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(printer), context.CancellationToken);
		using MemoryStream content = new MemoryStream(pdf);
		await target.SubmitAsync(PrintContent.FromPdf(content), new PrintOptions { JobName = "Copy" }, context.CancellationToken);

		IReadOnlyList<RecordedRequest> jobs = printer.GetRequests(IppOperation.PrintJob);
		context.CheckEqual("the printer gets one job", 1, jobs.Count);
		context.Check("with the PDF scanned, byte for byte", jobs.Count == 1 && jobs[0].Document.AsSpan().SequenceEqual(pdf));
	}

	private static async Task FaultsAsync(ScenarioContext context)
	{
		await using FakeScanner fake = await FakeScanners.StartAsync(context);
		await using ServiceProvider services = FakeScanners.CreateServices(fake.ScannerUri);
		IScanner scanner = await FakeScanners.GetOnlyScannerAsync(context, services);
		ScanOptions options = new ScanOptions { Source = ScanSource.Feeder, MediaSize = MediaSize.A4, Resolution = 75 };

		ScanException? empty = await ScanScenarios.TryScanAsync(scanner, options, Stream.Null, context.CancellationToken);
		context.CheckEqual("an empty feeder is refused as empty", ScanFailureReason.FeederEmpty, empty?.Reason);
		context.Check("without asking the scanner to scan", fake.Requests.All(request => request.Settings is null));

		fake.Behaviour.SheetsInFeeder = 5;
		fake.Behaviour.BusyScans = int.MaxValue;
		ScanException? busy = await ScanScenarios.TryScanAsync(scanner, options, Stream.Null, context.CancellationToken);
		context.CheckEqual("a busy scanner is reported as busy", ScanFailureReason.ScannerBusy, busy?.Reason);

		fake.Behaviour.BusyScans = 0;
		fake.Behaviour.JamsAfterPages = 2;
		fake.Behaviour.Guesses.StoppedFeederState = "ScannerAdfJam";
		using MemoryStream output = new MemoryStream();
		ScanException? jam = await ScanScenarios.TryScanAsync(scanner, options, output, context.CancellationToken);
		await FakeScanners.SaveRequestsAsync(context, fake);
		context.CheckEqual("a jam is reported as a jam", ScanFailureReason.FeederJam, jam?.Reason);
		ScanScenarios.CheckPages(context, output.ToArray(), 2);
	}

	private static async Task PinnedCertificateAsync(ScenarioContext context)
	{
		await using FakeScanner fake = await FakeScanners.StartAsync(context, new FakeScannerOptions { UseTls = true });
		string fingerprint = fake.CertificateFingerprint!;
		context.CheckEqual("the scanner's URI is https", "https", fake.ScannerUri.Scheme);

		ScanCertificateException? refused = await ScanScenarios.TryPageAsync(context, fake, null);
		context.CheckEqual("its own certificate is refused, giving its fingerprint", fingerprint, refused?.CertificateFingerprint);
		context.CheckEqual("without a request reaching it", 0, fake.Requests.Count);

		ScanCertificateException? wrong = await ScanScenarios.TryPageAsync(context, fake, Convert.ToHexString(SHA256.HashData([1])));
		context.CheckEqual("another certificate's fingerprint doesn't let it in", fingerprint, wrong?.CertificateFingerprint);

		ScanCertificateException? trusted = await ScanScenarios.TryPageAsync(context, fake, fingerprint);
		await FakeScanners.SaveRequestsAsync(context, fake);
		context.Check("with its fingerprint trusted, a page is scanned", trusted is null && fake.Requests.Any(request => request.Settings is not null), trusted?.Message);
	}

	/// <summary>
	/// Scans a page from the glass, with a fingerprint trusted or none.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <param name="fake">The scanner.</param>
	/// <param name="fingerprint">The fingerprint, or <see langword="null"/>.</param>
	/// <returns>How its certificate was refused, or <see langword="null"/> once the page is scanned.</returns>
	private static async Task<ScanCertificateException?> TryPageAsync(ScenarioContext context, FakeScanner fake, string? fingerprint)
	{
		await using ServiceProvider services = FakeScanners.CreateServices
		(
			fake.ScannerUri,
			options =>
			{
				if (fingerprint is not null)
				{
					options.TrustedCertificateFingerprints.Add(fingerprint);
				}
			}
		);

		try
		{
			IScanner scanner = await FakeScanners.GetOnlyScannerAsync(context, services);
			await using IScanJob job = await scanner.StartScanAsync(new ScanOptions { Source = ScanSource.Flatbed, Resolution = 75 }, context.CancellationToken);
			await job.SaveAsPdfAsync(Stream.Null, context.CancellationToken);

			return null;
		}
		catch (ScanCertificateException exception)
		{
			return exception;
		}
	}

	/// <summary>
	/// Scans to a PDF, expecting it to fail.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="options">How to scan.</param>
	/// <param name="output">Where the PDF goes.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>How it failed, or <see langword="null"/> if it didn't.</returns>
	private static async Task<ScanException?> TryScanAsync(IScanner scanner, ScanOptions options, Stream output, CancellationToken cancellationToken)
	{
		try
		{
			await using IScanJob job = await scanner.StartScanAsync(options, cancellationToken);
			await job.SaveAsPdfAsync(output, cancellationToken);

			return null;
		}
		catch (ScanException exception)
		{
			return exception;
		}
	}

	/// <summary>
	/// Checks that PDFium opens a PDF, and that it has so many A4 pages.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <param name="pdf">The PDF.</param>
	/// <param name="count">How many pages.</param>
	private static void CheckPages(ScenarioContext context, byte[] pdf, int count)
	{
		using IRasterDocument document = new PdfiumRasterizer().Open(new MemoryStream(pdf));
		context.RequireEqual("the PDF has a page for each sheet", count, document.PageCount);

		for (int index = 0; index < count; index++)
		{
			PageSize size = document.GetPageSize(index);
			bool isA4 = Math.Abs(size.WidthPoints - ScanScenarios.A4WidthPoints) <= ScanScenarios.SizeTolerance
				         && Math.Abs(size.HeightPoints - ScanScenarios.A4HeightPoints) <= ScanScenarios.SizeTolerance;

			context.Check($"page {index + 1} is A4", isA4, $"{size.WidthPoints:0.0} x {size.HeightPoints:0.0} pt");
		}
	}
}
