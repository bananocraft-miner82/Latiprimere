using System.Globalization;
using Latiprimere.Cli.Resources;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>jobs</c> command: lists the jobs in a printer's queue (ADR 0070).
/// </summary>
internal static class JobsCommand
{
	/// <summary>The command name.</summary>
	internal const string Name = "jobs";
	/// <summary>The '--all' argument.</summary>
	internal const string ArgumentAll = "--all";
	/// <summary>The '--mine' argument.</summary>
	internal const string ArgumentMine = "--mine";

	/// <summary>
	/// Lists a printer's jobs.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="arguments">The arguments after the command name: the printer ID, then <c>--all</c> for finished
	/// jobs too and <c>--mine</c> for the user's own only.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunAsync(IPrinterCatalog catalog, string[] arguments)
	{
		string[] switches = arguments.Skip(1).ToArray();

		if (arguments.Length == 0 || switches.Any(argument => argument is not (ArgumentAll or ArgumentMine)))
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.MissingJobsArguments);

			return ExitCodes.InvalidArguments;
		}

		PrintJobQuery query = new PrintJobQuery
		{
			IncludeFinished = switches.Contains(ArgumentAll),
			OnlyOwnJobs     = switches.Contains(ArgumentMine)
		};

		IPrinter printer = await catalog.GetPrinterAsync(arguments[0], CancellationToken.None);
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(query, CancellationToken.None);

		ConsoleOutput.Write(CliMessages.CapabilitiesHeading, printer.Info.Name, printer.Info.Id);

		if (jobs.Count == 0)
		{
			ConsoleOutput.Write(CliMessages.NoJobs);

			return ExitCodes.Success;
		}

		foreach (PrintJobInfo job in jobs)
		{
			ConsoleOutput.Write
			(
				CliMessages.JobLine,
				job.JobId,
				job.Status.State,
				job.Name ?? CliMessages.NotReported,
				job.UserName ?? CliMessages.NotReported,
				job.SubmittedAt?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? CliMessages.NotReported,
				job.Priority?.ToString(CultureInfo.CurrentCulture) ?? CliMessages.NotReported
			);
		}

		return ExitCodes.Success;
	}
}
