using Latiprimere.Cli.Resources;
using Latiprimere.Scanning;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>scan</c> command: scans to one PDF, or to a folder with a file for each page (ADR 0091).
/// </summary>
internal static class ScanCommand
{
	/// <summary>The command name.</summary>
	internal const string Name = "scan";

	/// <summary>
	/// Scans what is on the glass or in the feeder. Ctrl+C stops the scanner too.
	/// </summary>
	/// <param name="catalog">The scanner catalog.</param>
	/// <param name="arguments">The scanner ID, the PDF or folder, and any options.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunAsync(IScannerCatalog catalog, string[] arguments)
	{
		ScanArguments? scan = ScanArguments.Parse(arguments, out string? error);

		if (scan is null)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, error);

			return ConsoleOutput.WriteUsage();
		}

		using CancellationTokenSource stop = new CancellationTokenSource();

		void onCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
		{
			// Goes on running just long enough to stop the scanner
			e.Cancel = true;
			stop.Cancel();
		}

		Console.CancelKeyPress += onCancelKeyPress;

		try
		{
			IScanner scanner = await catalog.GetScannerAsync(scan.ScannerId, stop.Token);

			// Disposing it ends it at the scanner, whatever happens here
			await using IScanJob job = await scanner.StartScanAsync(scan.Options, stop.Token);

			ConsoleOutput.Write(CliMessages.ScanStarted, scanner.Info.Name, job.Options.Source, job.Options.ColorMode, job.Options.Resolution);
			await (scan.IsPdf ? ScanCommand.SavePdfAsync(job, scan.OutputPath, stop.Token) : ScanCommand.SavePagesAsync(job, scan.OutputPath, stop.Token));

			return ExitCodes.Success;
		}
		catch (OperationCanceledException) when (stop.IsCancellationRequested)
		{
			ConsoleOutput.WriteError(CliMessages.ScanStopped);

			return ExitCodes.PrintFailed;
		}
		finally
		{
			Console.CancelKeyPress -= onCancelKeyPress;
		}
	}

	/// <summary>
	/// Saves everything scanned as one PDF. If the scan fails partway, the PDF has the pages before the failure.
	/// </summary>
	/// <param name="job">The scan.</param>
	/// <param name="path">The PDF.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is saved.</returns>
	private static async Task SavePdfAsync(IScanJob job, string path, CancellationToken cancellationToken)
	{
		// Beside the PDF until it is written, so a scan that gives no page doesn't cost the file that was there
		string unfinished = path + ".part";

		try
		{
			await using (FileStream output = File.Create(unfinished))
			{
				await job.SaveAsPdfAsync(output, cancellationToken);
			}

			File.Move(unfinished, path, overwrite: true);
			ConsoleOutput.Write(CliMessages.ScanSaved, path);
		}
		catch (ScanException) when (job.Options.Format == ScanFormat.Jpeg && new FileInfo(unfinished).Length > 0)
		{
			// The pages before the failure, in a whole PDF; one the scanner was making would be cut short
			File.Move(unfinished, path, overwrite: true);
			ConsoleOutput.WriteError(CliMessages.ScanPartlySaved, path);

			throw;
		}
		finally
		{
			File.Delete(unfinished);
		}
	}

	/// <summary>
	/// Saves each page as a file of its own, page-1.jpg and on.
	/// </summary>
	/// <param name="job">The scan.</param>
	/// <param name="folder">The folder, made if it isn't there.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when they are saved.</returns>
	private static async Task SavePagesAsync(IScanJob job, string folder, CancellationToken cancellationToken)
	{
		Directory.CreateDirectory(folder);

		await foreach (ScannedDocument document in job.GetDocumentsAsync(cancellationToken))
		{
			string path = Path.Combine(folder, $"page-{document.Number}{(document.Format == ScanFormat.Pdf ? ".pdf" : ".jpg")}");

			await using (FileStream output = File.Create(path))
			{
				await document.Content.CopyToAsync(output, cancellationToken);
			}

			ConsoleOutput.Write(CliMessages.ScanSaved, path);
		}
	}
}
