using Latiprimere.Cli.Resources;
using Latiprimere.Scanning;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>scanners</c> command: lists the scanners on the network (ADR 0091).
/// </summary>
internal static class ScannersCommand
{
	/// <summary>The command name.</summary>
	internal const string Name = "scanners";

	/// <summary>
	/// Lists the scanners with their details, and the scan systems skipped because they failed.
	/// </summary>
	/// <param name="catalog">The scanner catalog.</param>
	/// <returns>The process exit code: a failure if no scanner was found and a scan system failed.</returns>
	internal static async Task<int> RunAsync(IScannerCatalog catalog)
	{
		ScannerListing listing = await catalog.GetScannerListingAsync(CancellationToken.None);

		foreach (SkippedScanSystem skipped in listing.SkippedScanSystems)
		{
			ConsoleOutput.WriteError(CliMessages.PrintSystemSkipped, skipped.ScanSystemName, skipped.Exception.Message);
		}

		if (listing.Scanners.Count == 0)
		{
			Console.WriteLine(CliMessages.NoScanners);

			return listing.SkippedScanSystems.Count > 0 ? ExitCodes.PrintFailed : ExitCodes.Success;
		}

		Console.WriteLine(CliMessages.ScannersHeading);

		foreach (ScannerInfo scanner in listing.Scanners)
		{
			ConsoleOutput.Write(CliMessages.ScannerLine, scanner.Name, scanner.Id, scanner.ScanSystemName);

			foreach (string? detail in (string?[])[scanner.Location, scanner.MakeAndModel])
			{
				if (!string.IsNullOrWhiteSpace(detail))
				{
					ConsoleOutput.Write(CliMessages.PrinterDetailLine, detail);
				}
			}
		}

		return ExitCodes.Success;
	}
}
