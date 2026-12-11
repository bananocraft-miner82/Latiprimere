using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Hangfire;
using Latiprimere;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;

namespace LatiprimereScheduledPrinting;

/// <summary>
/// Schedules a PDF to print later, and runs until stopped so Hangfire can carry it out:
/// <c>dotnet run -- print-at &lt;printer-id&gt; invoice.pdf 10</c> sends it in 10 minutes, and
/// <c>hold-until</c> sends it now, held, and releases it then.
/// </summary>
internal static class Program
{
	private const string Usage = """
		Usage:
		  print-at   <printer-id> <file.pdf> <when>   Send the PDF when it's due
		  hold-until <printer-id> <file.pdf> <when>   Send the PDF now, held, and release it when it's due

		<when> is a number of minutes from now, or a date and time such as 2026-12-12T07:30.
		""";

	/// <summary>
	/// Schedules the print given on the command line, then runs until Ctrl+C.
	/// </summary>
	/// <param name="args">The command, the printer's ID, the PDF and when.</param>
	/// <returns>0 once stopped; 1 if the arguments weren't recognised or the print couldn't be scheduled.</returns>
	private static async Task<int> Main(string[] args)
	{
		if (args.Length != 4 || args[0] is not ("print-at" or "hold-until") || !Program.TryParseDue(args[3], out DateTimeOffset due))
		{
			Console.Error.WriteLine(Program.Usage);

			return 1;
		}

		(string command, string printerId, string pdfPath) = (args[0], args[1], args[2]);

		// The arguments are this sample's own, so they aren't passed on to the host as configuration
		HostApplicationBuilder builder = Host.CreateApplicationBuilder();

		// Serilog takes the place of the host's own logging. Latiprimere and Hangfire log through
		// Microsoft.Extensions.Logging, so their messages reach it with no change.
		builder.Services.AddSerilog
		(
			logger => logger
				.MinimumLevel.Information()
				.MinimumLevel.Override("Hangfire", LogEventLevel.Warning) // Hangfire is chatty at Information
				.Enrich.FromLogContext()
				.WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
		);

		builder.Services.AddLatiprimere();
		builder.Services.AddLatiprimereCups();
		builder.Services.AddLatiprimereWindows();
		builder.Services.AddLatiprimerePdfium();

		// In-memory storage loses scheduled prints when the application stops. Use storage that lasts, such as
		// SQL Server, PostgreSQL or Redis, for prints that must happen.
		builder.Services.AddHangfire(configuration => configuration.UseInMemoryStorage());
		builder.Services.AddHangfireServer();
		builder.Services.AddSingleton<PrintScheduler>();

		using IHost host = builder.Build();
		await host.StartAsync();

		PrintScheduler scheduler = host.Services.GetRequiredService<PrintScheduler>();
		CancellationToken stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;

		try
		{
			string? scheduleId = command == "print-at"
				? scheduler.SchedulePrint(printerId, pdfPath, due)
				: await scheduler.HoldUntilAsync(printerId, pdfPath, due, stopping);

			if (scheduleId is null)
			{
				await host.StopAsync();

				return 1;
			}
		}
		catch (Exception exception) when (exception is PrintException or NotSupportedException or IOException or UnauthorizedAccessException)
		{
			Console.Error.WriteLine(exception.Message);
			await host.StopAsync();

			return 1;
		}

		Console.WriteLine("Waiting for the print to fall due. Press Ctrl+C to stop.");
		await host.WaitForShutdownAsync();

		return 0;
	}

	/// <summary>
	/// Reads when a print is due: a whole number of minutes from now, or a date and time, local unless it gives an
	/// offset.
	/// </summary>
	/// <param name="text">The argument.</param>
	/// <param name="due">When the print is due.</param>
	/// <returns><see langword="true"/> if the argument was understood.</returns>
	private static bool TryParseDue(string text, out DateTimeOffset due)
	{
		if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int minutes))
		{
			due = DateTimeOffset.Now.AddMinutes(minutes);

			return true;
		}

		return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out due);
	}
}
