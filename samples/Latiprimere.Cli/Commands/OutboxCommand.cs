using System.Globalization;
using Latiprimere.Cli.Resources;
using Latiprimere.Outbox;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>outbox</c> command: jobs that wait on disk for a printer that is off, and are sent when it is back
/// (ADR 0088). <c>outbox print</c> queues a job and sends it, <c>outbox run</c> sends what is waiting, both until
/// every job has finished or Ctrl+C, and <c>outbox list</c> and <c>outbox cancel</c> show and cancel jobs.
/// </summary>
internal static class OutboxCommand
{
	/// <summary>
	/// The command's name.
	/// </summary>
	internal const string Name = "outbox";

	/// <summary>
	/// The environment variable naming the outbox's folder.
	/// </summary>
	internal const string FolderVariable = "LATIPRIMERE_OUTBOX";

	/// <summary>
	/// Runs the command.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="arguments">What to do, and its arguments.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunAsync(IPrinterCatalog catalog, string[] arguments)
	{
		string action = arguments.Length > 0 ? arguments[0] : string.Empty;
		string[] rest = arguments.Skip(1).ToArray();

		// Checked before the folder is opened, which another process may be using
		PrintArguments? toQueue = null;

		switch (action)
		{
			case "print":
				toQueue = PrintArguments.Parse(rest, out string? error, takesMoreFiles: true);

				if (toQueue is null)
				{
					ConsoleOutput.WriteError(CliMessages.InvalidArguments, error);

					return ConsoleOutput.WriteUsage();
				}

				if (OutboxCommand.FindRefusedOption(toQueue) is string refused)
				{
					ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.FormatOutboxOptionRefused(refused));

					return ExitCodes.InvalidArguments;
				}

				break;

			case "cancel" when rest.Length != 1:
				ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.MissingOutboxCancelArguments);

				return ExitCodes.InvalidArguments;

			case "run" or "list" or "cancel":
				break;

			default:
				ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.MissingOutboxArguments);

				return ConsoleOutput.WriteUsage();
		}

		string folder = OutboxCommand.GetFolder();
		await using PrintOutbox outbox = new PrintOutbox(catalog, new PrintOutboxOptions { Directory = folder });

		try
		{
			return action switch
			{
				"print"  => await OutboxCommand.PrintAsync(outbox, folder, toQueue!),
				"run"    => await OutboxCommand.SendAsync(outbox, folder),
				"list"   => await OutboxCommand.ListAsync(outbox, folder),
				_        => await OutboxCommand.CancelAsync(outbox, folder, rest[0]),
			};
		}
		catch (IOException exception)
		{
			// Most likely another process using the folder: the outbox's message says so
			ConsoleOutput.WriteError(CliMessages.PrintFailed, exception.Message);

			return ExitCodes.PrintFailed;
		}
	}

	/// <summary>
	/// The outbox's folder: <c>LATIPRIMERE_OUTBOX</c>, or Latiprimere\Outbox in the user's local application data.
	/// </summary>
	/// <returns>The folder.</returns>
	private static string GetFolder()
	{
		string? configured = Environment.GetEnvironmentVariable(OutboxCommand.FolderVariable);

		if (!string.IsNullOrWhiteSpace(configured))
		{
			return Path.GetFullPath(configured);
		}

		// Not verified, as .NET otherwise gives an empty path for a folder that doesn't exist, such as a new Linux
		// user's ~/.local/share, and each folder the CLI is run from would have an outbox of its own
		string applicationData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);

		return Path.Combine(applicationData, "Latiprimere", "Outbox");
	}

	/// <summary>
	/// Finds an option of <c>print</c> that a queued job can't have: the paper and tray, which are chosen from what
	/// the printer reports, while it may be off; and those that follow the job on the printer, which the outbox does
	/// in their place.
	/// </summary>
	/// <param name="arguments">The arguments given.</param>
	/// <returns>The option refused, or <see langword="null"/> for none.</returns>
	private static string? FindRefusedOption(PrintArguments arguments)
	{
		return arguments switch
		{
			{ PaperName: not null }       => "--paper",
			{ TrayId: not null }          => "--tray",
			{ CancelAfterSubmit: true }   => "--cancel",
			{ ShowStatistics: true }      => "--stats",
			{ Options.Hold: true }        => "--hold",
			_                             => null,
		};
	}

	/// <summary>
	/// Queues a job, then sends it and anything else waiting.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	/// <param name="folder">Its folder.</param>
	/// <param name="arguments">The job.</param>
	/// <returns>The process exit code.</returns>
	private static async Task<int> PrintAsync(PrintOutbox outbox, string folder, PrintArguments arguments)
	{
		List<FileStream> files = [];
		OutboxJob job;

		try
		{
			List<PrintContent> contents = [];

			foreach (string path in arguments.FilePaths)
			{
				FileStream document = File.OpenRead(path);
				files.Add(document);
				contents.Add(arguments.IsRaw ? PrintContent.FromRaw(document) : PrintCommand.ToContent(document, path));
			}

			// The documents are copied to the folder before this returns, so the files can be closed at once
			job = contents.Count == 1
				? await outbox.EnqueueAsync(arguments.PrinterId, contents[0], arguments.Options, CancellationToken.None)
				: await outbox.EnqueueAsync(arguments.PrinterId, contents, arguments.Options, CancellationToken.None);
		}
		finally
		{
			foreach (FileStream file in files)
			{
				await file.DisposeAsync();
			}
		}

		ConsoleOutput.Write(CliMessages.OutboxJobQueued, job.Id, job.PrinterId, folder);

		return await OutboxCommand.SendAsync(outbox, folder);
	}

	/// <summary>
	/// Sends the jobs waiting, writing each change, until all have finished or Ctrl+C is pressed.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	/// <param name="folder">Its folder.</param>
	/// <returns>0 once every job is sent, 1 if any failed, expired or is unknown.</returns>
	private static async Task<int> SendAsync(PrintOutbox outbox, string folder)
	{
		using CancellationTokenSource stopping = new CancellationTokenSource();

		void onCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
		{
			// Stops following; the outbox then stops, letting a job being sent finish
			e.Cancel = true;
			stopping.Cancel();
		}

		Console.CancelKeyPress += onCancelKeyPress;

		try
		{
			await outbox.StartAsync(CancellationToken.None);

			List<OutboxJob> toFollow = [];

			foreach (OutboxJob job in await outbox.GetJobsAsync(CancellationToken.None))
			{
				OutboxJobStatus status = await job.GetStatusAsync(CancellationToken.None);

				if (!status.IsFinished && status.State != OutboxJobState.Unknown)
				{
					toFollow.Add(job);
				}
			}

			if (toFollow.Count == 0)
			{
				ConsoleOutput.Write(CliMessages.OutboxNothingToSend, folder);

				return ExitCodes.Success;
			}

			OutboxJobStatus[] last = await Task.WhenAll(toFollow.Select(job => OutboxCommand.FollowAsync(job, stopping.Token)));
			int waiting = last.Count(status => !status.IsFinished && status.State != OutboxJobState.Unknown);

			if (waiting > 0)
			{
				ConsoleOutput.Write(CliMessages.OutboxLeftWaiting, waiting, folder);

				return ExitCodes.Success;
			}

			return last.All(status => status.State == OutboxJobState.Sent) ? ExitCodes.Success : ExitCodes.PrintFailed;
		}
		finally
		{
			Console.CancelKeyPress -= onCancelKeyPress;
			await outbox.StopAsync(CancellationToken.None);
		}
	}

	/// <summary>
	/// Writes each change to a job until it has finished, is unknown, or following stops.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="stopping">Stops following.</param>
	/// <returns>Its status last seen.</returns>
	private static async Task<OutboxJobStatus> FollowAsync(OutboxJob job, CancellationToken stopping)
	{
		OutboxJobStatus last = await job.GetStatusAsync(CancellationToken.None);

		try
		{
			await foreach (OutboxJobStatus status in job.WatchStatusAsync(stopping))
			{
				last = status;
				OutboxCommand.WriteLine(status);
			}
		}
		catch (OperationCanceledException) when (stopping.IsCancellationRequested)
		{
			// Ctrl+C: the job stays in the folder for the next run
		}

		return last;
	}

	/// <summary>
	/// Lists the jobs in the outbox, oldest first.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	/// <param name="folder">Its folder.</param>
	/// <returns>The process exit code.</returns>
	private static async Task<int> ListAsync(PrintOutbox outbox, string folder)
	{
		IReadOnlyList<OutboxJob> jobs = await outbox.GetJobsAsync(CancellationToken.None);

		if (jobs.Count == 0)
		{
			ConsoleOutput.Write(CliMessages.OutboxEmpty, folder);

			return ExitCodes.Success;
		}

		foreach (OutboxJob job in jobs)
		{
			OutboxCommand.WriteLine(await job.GetStatusAsync(CancellationToken.None));
		}

		return ExitCodes.Success;
	}

	/// <summary>
	/// Cancels a job that is waiting or unknown.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	/// <param name="folder">Its folder.</param>
	/// <param name="jobId">The job's ID.</param>
	/// <returns>0 once canceled, 3 if it was being sent or had finished, 1 if there is no such job.</returns>
	private static async Task<int> CancelAsync(PrintOutbox outbox, string folder, string jobId)
	{
		OutboxJob? job = await outbox.GetJobAsync(jobId, CancellationToken.None);

		if (job is null)
		{
			ConsoleOutput.WriteError(CliMessages.OutboxJobNotFound, jobId, folder);

			return ExitCodes.PrintFailed;
		}

		if (!await job.CancelAsync(CancellationToken.None))
		{
			ConsoleOutput.Write(CliMessages.OutboxJobNotCanceled, jobId);

			return ExitCodes.NotChanged;
		}

		ConsoleOutput.Write(CliMessages.OutboxJobCanceled, jobId);

		return ExitCodes.Success;
	}

	/// <summary>
	/// Writes a line for a job's status.
	/// </summary>
	/// <param name="status">The status.</param>
	private static void WriteLine(OutboxJobStatus status)
	{
		string detail = status.State switch
		{
			OutboxJobState.Waiting when status.NextAttemptAt is DateTimeOffset next
				=> string.Format(CultureInfo.CurrentCulture, CliMessages.OutboxWaitingDetail, status.Attempts, next.ToLocalTime(), status.Reason),
			OutboxJobState.Sent
				=> string.Format(CultureInfo.CurrentCulture, CliMessages.OutboxSentDetail, status.PrinterJobId ?? CliMessages.NotReported),
			_   => status.Reason ?? string.Empty,
		};

		ConsoleOutput.Write(CliMessages.OutboxJobLine, status.JobId, status.State, status.PrinterId, detail);
	}
}
