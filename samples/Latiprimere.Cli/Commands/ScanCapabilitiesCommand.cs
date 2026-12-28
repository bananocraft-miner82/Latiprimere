using System.Globalization;
using Latiprimere.Cli.Resources;
using Latiprimere.Scanning;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>scan-caps</c> command: shows a scanner's state, and what it can do from its glass and its feeder (ADR 0091).
/// </summary>
internal static class ScanCapabilitiesCommand
{
	/// <summary>The command name.</summary>
	internal const string Name = "scan-caps";

	/// <summary>
	/// Reads and shows a scanner's status and capabilities.
	/// </summary>
	/// <param name="catalog">The scanner catalog.</param>
	/// <param name="arguments">The arguments after the command name: the scanner ID.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunAsync(IScannerCatalog catalog, string[] arguments)
	{
		if (arguments.Length != 1)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.MissingScanCapabilitiesArguments);

			return ExitCodes.InvalidArguments;
		}

		IScanner scanner = await catalog.GetScannerAsync(arguments[0], CancellationToken.None);
		ScannerStatus status = await scanner.GetStatusAsync(CancellationToken.None);
		ScannerCapabilities capabilities = await scanner.GetCapabilitiesAsync(CancellationToken.None);

		ConsoleOutput.Write(CliMessages.CapabilitiesHeading, scanner.Info.Name, scanner.Info.Id);
		ConsoleOutput.Write(CliMessages.CapabilityLine, CliMessages.ScannerStateLabel, status.State);

		if (capabilities.Feeder is not null || capabilities.FeederDuplex is not null)
		{
			ConsoleOutput.Write(CliMessages.CapabilityLine, CliMessages.ScannerFeederState, status.FeederState);
			ConsoleOutput.Write(CliMessages.CapabilityLine, CliMessages.ScannerFeederCapacity, capabilities.FeederCapacity?.ToString(CultureInfo.InvariantCulture) ?? CliMessages.NotReported);
		}

		ScanCapabilitiesCommand.WriteSource(CliMessages.ScannerFlatbed, capabilities.Flatbed);
		ScanCapabilitiesCommand.WriteSource(CliMessages.ScannerFeeder, capabilities.Feeder);
		ScanCapabilitiesCommand.WriteSource(CliMessages.ScannerFeederDuplex, capabilities.FeederDuplex);

		return ExitCodes.Success;
	}

	/// <summary>
	/// Writes what a scanner does from one place, or nothing if it hasn't got it.
	/// </summary>
	/// <param name="label">The place.</param>
	/// <param name="source">What it does there.</param>
	private static void WriteSource(string label, ScanSourceCapabilities? source)
	{
		if (source is null)
		{
			return;
		}

		ConsoleOutput.Write(CliMessages.ScanSourceLine, label, source.MaximumWidthMillimeters, source.MaximumHeightMillimeters);
		ScanCapabilitiesCommand.WriteList(CliMessages.ScanColours, source.ColorModes);
		ScanCapabilitiesCommand.WriteList(CliMessages.ScanResolutions, source.Resolutions);
		ScanCapabilitiesCommand.WriteList(CliMessages.ScanFormats, source.Formats);
	}

	/// <summary>
	/// Writes a list of what is offered, or says it isn't reported.
	/// </summary>
	/// <typeparam name="T">What is listed.</typeparam>
	/// <param name="label">Its label.</param>
	/// <param name="values">The list.</param>
	private static void WriteList<T>(string label, IReadOnlyList<T> values)
	{
		ConsoleOutput.Write(CliMessages.CapabilityLine, label, values.Count > 0 ? string.Join(", ", values) : CliMessages.NotReported);
	}
}
