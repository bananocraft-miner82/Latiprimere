using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Preview;
using Latiprimere.Rendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Previewing a print": each page as it would print, as PNG files, from a web endpoint, and drawn
/// in bands for a desktop control.
/// </summary>
internal static class PreviewingAPrint
{
	/// <summary>
	/// The largest document the endpoint accepts, in bytes.
	/// </summary>
	private const long MaxDocumentBytes = 20 * 1024 * 1024;

	/// <summary>
	/// The width of the endpoint's images, in pixels: chosen here, not by the client, so a request can't ask for an
	/// image too large to make.
	/// </summary>
	private const int PreviewWidth = 800;

	/// <summary>
	/// How many rows of a page to draw at a time, which keeps the renderer's memory small however large the page.
	/// </summary>
	private const int BandRows = 256;

	/// <summary>
	/// Registers Latiprimere, every print system and the preview.
	/// </summary>
	/// <returns>The service provider, which the caller disposes.</returns>
	public static ServiceProvider BuildServiceProvider()
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimereCups();
		services.AddLatiprimereWindows();
		services.AddLatiprimereIpp();
		services.AddLatiprimerePdfium();   // The renderer the preview draws with
		services.AddLatiprimerePreview();  // PrintPreview

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Saves each page of a PDF that would print on a printer as a PNG, on the paper and in the margins the printer
	/// gives it, without printing it.
	/// </summary>
	/// <param name="preview">Opens previews.</param>
	/// <param name="printer">The printer the job is for.</param>
	/// <param name="pdfPath">The PDF's path.</param>
	/// <param name="folder">The folder to save the pages in.</param>
	/// <returns>A task that completes when the pages have been saved.</returns>
	public static async Task SavePagesAsync(PrintPreview preview, IPrinter printer, string pdfPath, string folder)
	{
		using FileStream pdf = File.OpenRead(pdfPath);
		PrintOptions options = new PrintOptions { Orientation = PageOrientation.Landscape, PageRanges = [new PageRange(1, 2)] };

		// The printer's default paper, as no paper is given, and the margins it can't print in
		using PreviewDocument document = await preview.OpenAsync(PrintContent.FromPdf(pdf), printer, options, CancellationToken.None);

		Directory.CreateDirectory(folder);
		Console.WriteLine($"{document.PageCount} pages on {document.Paper.DisplayName}");

		for (int pageIndex = 0; pageIndex < document.PageCount; pageIndex++)
		{
			// Every page is in the preview; IsPrinted says which ones the page ranges include
			if (!document.IsPrinted(pageIndex))
			{
				Console.WriteLine($"Page {pageIndex + 1} doesn't print");
				continue;
			}

			// 800 pixels wide; the height follows from the page, shown upright
			PreviewImage image = document.RenderPage(pageIndex, 800);
			string path = Path.Combine(folder, $"page-{pageIndex + 1}.png");

			using FileStream output = File.Create(path);
			image.WritePng(output);

			Console.WriteLine($"Page {pageIndex + 1}: {image.Width} by {image.Height} pixels, {path}");
		}
	}

	/// <summary>
	/// Previews text before a printer is chosen, on A4 with no margins the printer would add.
	/// </summary>
	/// <param name="preview">Opens previews.</param>
	/// <param name="folder">The folder to save the first page in.</param>
	/// <returns>A task that completes when the page has been saved.</returns>
	public static async Task PreviewTextAsync(PrintPreview preview, string folder)
	{
		PrintContent content = PrintContent.FromText("Packing list\n\n3 x Blue mug\n1 x Teapot\n");
		PrintOptions options = new PrintOptions { MediaSize = MediaSize.A4 };

		// No printer, so no capabilities: the paper must be given
		using PreviewDocument document = await preview.OpenAsync(content, options, null, CancellationToken.None);

		Directory.CreateDirectory(folder);
		string path = Path.Combine(folder, "text-1.png");
		File.WriteAllBytes(path, document.RenderPage(0, 600).ToPng());

		// The same page drawn in bands, as a desktop control would fill its bitmap
		byte[] pixels = PreviewingAPrint.RenderInBands(document, 0, 600, out int height);

		Console.WriteLine($"{document.PageCount} page of text on {document.Paper.DisplayName}, {path}");
		Console.WriteLine($"Drawn in bands: 600 by {height} pixels, {pixels.Length} bytes of BGRA");
	}

	/// <summary>
	/// Draws a page into a buffer a desktop control can show, such as a WPF <c>WriteableBitmap</c> or an Avalonia
	/// <c>WriteableBitmap</c>, a band of rows at a time.
	/// </summary>
	/// <param name="document">The preview.</param>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <param name="width">The width to draw at, in pixels.</param>
	/// <param name="height">The height the page is drawn at, in pixels.</param>
	/// <returns>The page's pixels, 32-bit BGRA, top row first.</returns>
	public static byte[] RenderInBands(PreviewDocument document, int pageIndex, int width, out int height)
	{
		PageSize size = document.GetPageSize(pageIndex);
		height = (int)Math.Round(width * size.HeightPoints / size.WidthPoints);

		// BGRA whatever the job's colour: a grey page is widened, so the bitmap's format never changes
		int stride = width * 4;
		byte[] pixels = new byte[stride * height];

		for (int top = 0; top < height; top += PreviewingAPrint.BandRows)
		{
			int rows = Math.Min(PreviewingAPrint.BandRows, height - top);
			RasterBand band = RasterBand.Create(width, height, top, rows, RasterPixelFormat.Bgra32);

			document.RenderBand(pageIndex, band, pixels.AsSpan(top * stride, rows * stride));
		}

		return pixels;
	}

	/// <summary>
	/// Runs a web app with an endpoint that previews a page of a PDF for a printer until it is stopped:
	/// <c>POST /preview/1?printer=ID</c>, with the PDF as the request body, answers with the page as a PNG and the
	/// number of pages in <c>X-Page-Count</c>.
	/// </summary>
	/// <param name="args">The command-line arguments, for the web app's own settings.</param>
	/// <returns>A task that completes when the web app has stopped.</returns>
	public static async Task RunWebAsync(string[] args)
	{
		WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

		builder.Services.AddLatiprimere();
		builder.Services.AddLatiprimereCups();
		builder.Services.AddLatiprimereWindows();
		builder.Services.AddLatiprimerePdfium();
		builder.Services.AddLatiprimerePreview();

		await using WebApplication app = builder.Build();

		app.MapPost("/preview/{page:int}", PreviewingAPrint.PreviewPageAsync);

		await app.RunAsync();
	}

	/// <summary>
	/// Previews a page of the PDF in the request body.
	/// </summary>
	/// <param name="page">The page number, counted from 1.</param>
	/// <param name="printer">The ID of the printer the job is for.</param>
	/// <param name="request">The HTTP request, whose body is the PDF.</param>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="preview">Opens previews.</param>
	/// <param name="response">The HTTP response, for the page count.</param>
	/// <param name="cancellationToken">Cancelled if the client goes away.</param>
	/// <returns>The page as a PNG, or an error status.</returns>
	private static async Task<IResult> PreviewPageAsync(int page, string printer, HttpRequest request, IPrinterCatalog catalog, PrintPreview preview, HttpResponse response, CancellationToken cancellationToken)
	{
		// Check the document before reading it: the renderer parses whatever it's given
		if (request.ContentType?.StartsWith("application/pdf", StringComparison.OrdinalIgnoreCase) != true)
		{
			return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
		}

		if (request.ContentLength is not long length || length > PreviewingAPrint.MaxDocumentBytes)
		{
			return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
		}

		using MemoryStream pdf = new MemoryStream();
		await request.Body.CopyToAsync(pdf, cancellationToken);
		pdf.Position = 0;

		IPrinter target;

		try
		{
			target = await catalog.GetPrinterAsync(printer, cancellationToken);
		}
		catch (PrinterNotFoundException)
		{
			return Results.NotFound();
		}

		using PreviewDocument document = await preview.OpenAsync(PrintContent.FromPdf(pdf), target, PrintOptions.Default, cancellationToken);

		if (page < 1 || page > document.PageCount)
		{
			return Results.NotFound();
		}

		response.Headers["X-Page-Count"] = document.PageCount.ToString(System.Globalization.CultureInfo.InvariantCulture);

		return Results.File(document.RenderPage(page - 1, PreviewingAPrint.PreviewWidth).ToPng(), "image/png");
	}
}
