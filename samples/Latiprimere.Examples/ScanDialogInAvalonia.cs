using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Latiprimere;
using Latiprimere.Scanning;
using Latiprimere.Scanning.Dialogs.Avalonia;
using Microsoft.Extensions.DependencyInjection;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "A scan dialog in Avalonia", which an Avalonia app calls from its own window, such as when a Scan
/// button is pressed. They need that window, so this program can't run them; the demo app shows them at work.
/// </summary>
internal static class ScanDialogInAvalonia
{
	/// <summary>
	/// Registers scanning and the dialog, which the app keeps one of.
	/// </summary>
	/// <returns>The service provider, which the caller disposes when the app closes.</returns>
	public static ServiceProvider BuildServiceProvider()
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimereScanning();    // The scanner catalog
		services.AddLatiprimereEscl();        // Scanners on the network
		services.AddSingleton<ScanDialog>();  // One for the whole app, as it remembers the last scanner

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Shows the dialog, and saves what the user scans as one PDF.
	/// </summary>
	/// <param name="dialog">The app's scan dialog.</param>
	/// <param name="owner">The window the dialog belongs to.</param>
	/// <param name="path">Where the PDF goes.</param>
	/// <returns>Whether anything was scanned.</returns>
	public static async Task<bool> ScanToPdfAsync(ScanDialog dialog, Window owner, string path)
	{
		using ScannedPages? pages = await dialog.ScanAsync(owner);

		if (pages is null)
		{
			return false; // The user cancelled
		}

		await using FileStream pdf = File.Create(path);
		await pages.SaveAsPdfAsync(pdf);

		return true;
	}

	/// <summary>
	/// Shows the dialog, and saves each page as the JPEG the scanner sent.
	/// </summary>
	/// <param name="dialog">The app's scan dialog.</param>
	/// <param name="owner">The window the dialog belongs to.</param>
	/// <param name="folder">Where the files go.</param>
	/// <param name="cancellationToken">Closes the dialog.</param>
	/// <returns>The files, or none if the user cancelled.</returns>
	public static async Task<IReadOnlyList<string>> ScanToFilesAsync(ScanDialog dialog, Window owner, string folder, CancellationToken cancellationToken)
	{
		List<string> files = new List<string>();
		using ScannedPages? pages = await dialog.ScanAsync(owner, cancellationToken);

		if (pages is null)
		{
			return files;
		}

		foreach (ScannedPage page in pages)
		{
			string path = Path.Combine(folder, $"page-{files.Count + 1}.jpg");

			await using FileStream file = File.Create(path);
			await file.WriteAsync(page.Jpeg, cancellationToken);    // Not turned: page.Rotation says how far the user turned it
			files.Add(path);
		}

		return files;
	}

	/// <summary>
	/// Sets the dialog up for receipts: small, in grey, and no more of them than an email can take.
	/// </summary>
	/// <param name="dialog">The app's scan dialog.</param>
	public static void SetUpForReceipts(ScanDialog dialog)
	{
		// What the user starts from, and can change
		dialog.Options = new ScanOptions
		{
			Source     = ScanSource.Flatbed,
			ColorMode  = ScanColorMode.Grayscale,
			Resolution = 200,
			MediaSize  = MediaSize.A5
		};

		// All the pages together, in bytes. A scan that goes over it is stopped, and the pages before that stay
		dialog.MaxTotalBytes = 20 * 1024 * 1024;

		// Words on the buttons under a page, instead of icons
		dialog.PageButtons = PageButtonStyle.Text;
	}
}
