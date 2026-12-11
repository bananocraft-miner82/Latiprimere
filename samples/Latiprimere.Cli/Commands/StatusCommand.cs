using System.Globalization;
using Latiprimere.Cli.Resources;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>status</c> command: shows a printer's state, its reasons and its supplies (ADR 0066).
/// </summary>
internal static class StatusCommand
{
	/// <summary>The command name.</summary>
	internal const string Name = "status";

	/// <summary>
	/// Reads and shows a printer's status.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="arguments">The arguments after the command name: the printer ID.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunAsync(IPrinterCatalog catalog, string[] arguments)
	{
		if (arguments.Length != 1)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.MissingStatusArguments);

			return ExitCodes.InvalidArguments;
		}

		IPrinter printer = await catalog.GetPrinterAsync(arguments[0], CancellationToken.None);
		PrinterStatus status = await printer.GetStatusAsync(CancellationToken.None);

		ConsoleOutput.Write(CliMessages.CapabilitiesHeading, printer.Info.Name, printer.Info.Id);
		ConsoleOutput.Write(CliMessages.CapabilityLine, CliMessages.StatusState, status.State);
		StatusCommand.WriteLine(CliMessages.StatusMessage, status.StateMessage is null ? [] : [status.StateMessage]);
		StatusCommand.WriteLine(CliMessages.StatusReasons, status.StateReasons);
		StatusCommand.WriteLine
		(
			CliMessages.StatusAcceptingJobs,
			status.IsAcceptingJobs switch
			{
				true  => [CliMessages.YesValue],
				false => [CliMessages.NoValue],
				null  => [],
			}
		);

		if (status.Supplies.Count == 0)
		{
			ConsoleOutput.Write(CliMessages.CapabilityLine, CliMessages.StatusSupplies, CliMessages.NotReported);
		}
		else
		{
			ConsoleOutput.Write(CliMessages.CapabilityLine, CliMessages.StatusSupplies, string.Empty);

			foreach (PrinterSupply supply in status.Supplies)
			{
				ConsoleOutput.Write
				(
					CliMessages.SupplyLine,
					supply.Name,
					supply.Level is int level ? level.ToString(CultureInfo.InvariantCulture) + "%" : CliMessages.NotReported,
					supply.Type,
					supply.IsReceptacle ? CliMessages.ReceptacleSuffix : string.Empty
				);
			}
		}

		return ExitCodes.Success;
	}

	/// <summary>
	/// Writes one part of the status with its values, or says it isn't reported.
	/// </summary>
	/// <param name="label">The part's label.</param>
	/// <param name="values">The values to list.</param>
	private static void WriteLine(string label, IEnumerable<string> values)
	{
		string text = string.Join(", ", values);

		ConsoleOutput.Write(CliMessages.CapabilityLine, label, text.Length > 0 ? text : CliMessages.NotReported);
	}
}
