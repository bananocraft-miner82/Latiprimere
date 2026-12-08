using Latiprimere.Cli.Resources;
using Latiprimere.Preview;
using Latiprimere.Rendering;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>preview</c> command: writes each page a file would print as a PNG, laid out as the printer would print it,
/// without printing it (ADR 0074).
/// </summary>
internal static class PreviewCommand
{
	/// <summary>The command name.</summary>
	internal const string Name = "preview";

	/// <summary>The resolution the pages are drawn at: enough to read small print on a screen.</summary>
	private const double DotsPerInch = 150.0;

	/// <summary>
	/// Previews a file for a printer, with the print command's options, into a folder.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="preview">Opens previews.</param>
	/// <param name="arguments">The printer ID, the file path, the folder to write to, and any print options.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunAsync(IPrinterCatalog catalog, PrintPreview preview, string[] arguments)
	{
		// The folder comes third; the rest are the print command's arguments, so the preview is of the same job
		if (arguments.Length < 3)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.MissingPreviewArguments);

			return ConsoleOutput.WriteUsage();
		}

		string folder = arguments[2];
		PrintArguments? printArguments = PrintArguments.Parse([arguments[0], arguments[1], .. arguments[3..]], out string? error);

		if (printArguments is null)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, error);

			return ConsoleOutput.WriteUsage();
		}

		if (printArguments.IsRaw)
		{
			// Raw data is the printer's own language, which only the printer can lay out
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.RawNotPreviewed);

			return ExitCodes.InvalidArguments;
		}

		IPrinter printer = await catalog.GetPrinterAsync(printArguments.PrinterId, CancellationToken.None);
		PrintArguments? resolved = await PrintCommand.ResolvePaperAndTrayAsync(printer, printArguments);

		if (resolved is null)
		{
			return ExitCodes.InvalidArguments;
		}

		using FileStream file = File.OpenRead(resolved.FilePath);
		PrintContent content = PrintCommand.ToContent(file, resolved.FilePath);

		// The printer's capabilities give the paper when none is asked for, and the margins it can't print in
		using PreviewDocument document = await preview.OpenAsync(content, printer, resolved.Options, CancellationToken.None);

		Directory.CreateDirectory(folder);
		ConsoleOutput.Write(CliMessages.PreviewHeading, document.Paper.Name, document.PageCount);

		for (int pageIndex = 0; pageIndex < document.PageCount; pageIndex++)
		{
			// Only the pages the job's page ranges include; the others wouldn't print
			if (!document.IsPrinted(pageIndex))
			{
				continue;
			}

			PageSize size = document.GetPageSize(pageIndex);
			int width = (int)Math.Round(size.WidthPoints / PageSize.PointsPerInch * PreviewCommand.DotsPerInch);
			PreviewImage image = document.RenderPage(pageIndex, width);
			string path = Path.Combine(folder, $"page-{pageIndex + 1}.png");

			using (FileStream output = File.Create(path))
			{
				image.WritePng(output);
			}

			ConsoleOutput.Write(CliMessages.PreviewPageLine, pageIndex + 1, image.Width, image.Height, path);
		}

		return ExitCodes.Success;
	}
}
