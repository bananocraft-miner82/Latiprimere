using System.Globalization;
using Latiprimere.Cli.Resources;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>hold</c>, <c>release</c>, <c>restart</c> and <c>priority</c> commands: change a job already sent (ADR 0077).
/// </summary>
internal static class JobCommand
{
	/// <summary>The command that holds a job.</summary>
	internal const string HoldName = "hold";

	/// <summary>The command that releases a held job.</summary>
	internal const string ReleaseName = "release";

	/// <summary>The command that prints a job again.</summary>
	internal const string RestartName = "restart";

	/// <summary>The command that changes a job's priority.</summary>
	internal const string PriorityName = "priority";

	/// <summary>
	/// Holds, releases or restarts a job.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="command">The command: <see cref="HoldName"/>, <see cref="ReleaseName"/> or
	/// <see cref="RestartName"/>.</param>
	/// <param name="arguments">The arguments after the command name: the printer ID, then the job ID.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunAsync(IPrinterCatalog catalog, string command, string[] arguments)
	{
		if (arguments.Length != 2)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.FormatMissingJobArguments(command));

			return ExitCodes.InvalidArguments;
		}

		IPrintJob? job = await JobCommand.FindJobAsync(catalog, arguments[0], arguments[1]);

		if (job is null)
		{
			return ExitCodes.InvalidArguments;
		}

		(bool isChanged, string changed, string unchanged) = command switch
		{
			HoldName    => (await job.HoldAsync(CancellationToken.None), CliMessages.JobHeld, CliMessages.JobNotHeld),
			ReleaseName => (await job.ReleaseAsync(CancellationToken.None), CliMessages.JobReleased, CliMessages.JobNotReleased),
			_           => (await job.RestartAsync(CancellationToken.None), CliMessages.JobRestarted, CliMessages.JobNotRestarted),
		};

		ConsoleOutput.Write(isChanged ? changed : unchanged, job.Id);

		// A script can tell "released" from "wasn't held" without reading the message
		return isChanged ? ExitCodes.Success : ExitCodes.NotChanged;
	}

	/// <summary>
	/// Changes a job's priority.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="arguments">The arguments after the command name: the printer ID, the job ID, then the priority
	/// from 1 to 100.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunPriorityAsync(IPrinterCatalog catalog, string[] arguments)
	{
		bool isValid = arguments.Length == 3
					   && int.TryParse(arguments[2], NumberStyles.None, CultureInfo.InvariantCulture, out int priority)
					   && priority >= PrintOptions.MinimumPriority
					   && priority <= PrintOptions.MaximumPriority;

		if (!isValid)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.MissingPriorityArguments);

			return ExitCodes.InvalidArguments;
		}

		IPrintJob? job = await JobCommand.FindJobAsync(catalog, arguments[0], arguments[1]);

		if (job is null)
		{
			return ExitCodes.InvalidArguments;
		}

		int newPriority = int.Parse(arguments[2], NumberStyles.None, CultureInfo.InvariantCulture);
		bool isSet = await job.SetPriorityAsync(newPriority, CancellationToken.None);

		ConsoleOutput.Write(isSet ? CliMessages.JobPrioritySet : CliMessages.JobPriorityNotSet, job.Id, newPriority);

		return isSet ? ExitCodes.Success : ExitCodes.NotChanged;
	}

	/// <summary>
	/// Finds a job by its printer and ID, reporting it if there is none.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="printerId">The printer's ID.</param>
	/// <param name="jobId">The job's ID, as <c>print</c> and <c>jobs</c> give it.</param>
	/// <returns>The job, or <see langword="null"/> if the printer doesn't have it, which has been reported.</returns>
	private static async Task<IPrintJob?> FindJobAsync(IPrinterCatalog catalog, string printerId, string jobId)
	{
		IPrinter printer = await catalog.GetPrinterAsync(printerId, CancellationToken.None);
		IPrintJob? job = await printer.GetJobAsync(jobId, CancellationToken.None);

		if (job is null)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.FormatJobNotFound(jobId, printer.Info.Name));
		}

		return job;
	}
}
