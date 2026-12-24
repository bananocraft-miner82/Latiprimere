using Latiprimere.Cli.Resources;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>list</c> command: lists the available printers.
/// </summary>
internal static class ListCommand
{
	/// <summary>The command name.</summary>
	internal const string Name = "list";

	/// <summary>
	/// Lists the available printers with their details, and the print systems skipped because they failed.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <returns>The process exit code: a failure if no printer was found and a print system failed.</returns>
	internal static async Task<int> RunAsync(IPrinterCatalog catalog)
	{
		PrinterListing listing = await catalog.GetPrinterListingAsync(CancellationToken.None);
		IReadOnlyList<PrinterInfo> printers = listing.Printers;

		// Say why printers may be missing, such as a CUPS server that didn't answer
		foreach (SkippedPrintSystem skipped in listing.SkippedPrintSystems)
		{
			ConsoleOutput.WriteError(CliMessages.PrintSystemSkipped, skipped.PrintSystemName, skipped.Exception.Message);
			ConsoleOutput.WriteCupsCertificateHint(skipped.Exception);
		}

		// Say so plainly when there is nothing to list, failing if a print system that might have had printers failed
		if (printers.Count == 0)
		{
			Console.WriteLine(CliMessages.NoPrinters);

			return listing.SkippedPrintSystems.Count > 0 ? ExitCodes.PrintFailed : ExitCodes.Success;
		}

		// One entry per printer, marking the default and naming its print system, with whatever details it gave
		Console.WriteLine(CliMessages.PrintersHeading);

		foreach (PrinterInfo printer in printers)
		{
			string defaultMarker = printer.IsDefault ? CliMessages.DefaultMarker : string.Empty;

			ConsoleOutput.Write(CliMessages.PrinterLine, printer.Name, defaultMarker, printer.Id, printer.State, printer.PrintSystemName);

			ListCommand.WriteDetails(printer.Description, printer.Location, printer.MakeAndModel);
		}

		return ExitCodes.Success;
	}

	/// <summary>
	/// Writes each detail that has a value on its own indented line.
	/// </summary>
	/// <param name="details">The details to write.</param>
	private static void WriteDetails(params string?[] details)
	{
		foreach (string? detail in details)
		{
			if (!string.IsNullOrWhiteSpace(detail))
			{
				ConsoleOutput.Write(CliMessages.PrinterDetailLine, detail);
			}
		}
	}
}
