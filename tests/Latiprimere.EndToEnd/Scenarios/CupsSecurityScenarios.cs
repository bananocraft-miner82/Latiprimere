using System.Net;
using Latiprimere.EndToEnd.Support;
using Latiprimere.Ipp;
using Latiprimere.Testing.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// The test container's CUPS queues that need authentication.
/// </summary>
public static class CupsSecurityScenarios
{
	/// <summary>The container's queue that takes only Kerberos (ADR 0086).</summary>
	private const string KerberosQueueId = "cups:Kerberos";

	/// <summary>The principal of the container's cupsd.</summary>
	private const string ServicePrincipalName = "HTTP/cups.latiprimere.test";

	/// <summary>
	/// The CUPS queue that takes only Kerberos prints with a ticket, and says what to set without one (ADR 0086).
	/// </summary>
	public static readonly Scenario KerberosQueue = new Scenario
	{
		Id = "cups.security.kerberos-queue",
		Area = ScenarioArea.Security,
		Title = "Raw data sent with a Kerberos ticket to the container's Kerberos queue completes and arrives byte for byte, and without CupsOptions.Kerberos the queue is refused with a PrintAuthenticationException naming it",
		Needs = TargetNeeds.CupsServer | TargetNeeds.CupsOutput | TargetNeeds.CupsContainer | TargetNeeds.KerberosRealm,
		RunAsync = CupsSecurityScenarios.KerberosQueueAsync
	};

	/// <summary>
	/// Runs <see cref="KerberosQueue"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task KerberosQueueAsync(ScenarioContext context)
	{
		string outputDirectory = context.Targets.CupsOutputDirectory!;                                     // Needed, so set
		NetworkCredential credentials = new NetworkCredential("latiprimere", "test-password", context.Targets.KerberosRealm);

		// Without Kerberos, the queue's <Location> refuses even the lookup
		await using (CatalogFixture withoutKerberos = CupsSecurityScenarios.CreateCatalog(context, kerberos: null, credentials: null))
		{
			PrintException? refusal = null;

			try
			{
				await withoutKerberos.Catalog.GetPrinterAsync(CupsSecurityScenarios.KerberosQueueId, context.CancellationToken);
			}
			catch (PrintException caught)
			{
				refusal = caught;
			}

			context.Require("without Kerberos, looking the queue up throws", refusal is not null);
			context.Note($"{refusal!.GetType().Name}: {refusal.Message}");
			context.Check("it is a PrintAuthenticationException", refusal is PrintAuthenticationException, refusal.GetType().Name);
			context.Check("it names CupsOptions.Kerberos", refusal.Message.Contains("CupsOptions.Kerberos", StringComparison.Ordinal), refusal.Message);
		}

		// With it, the configured password gets the ticket, and is never sent
		await using CatalogFixture fixture = CupsSecurityScenarios.CreateCatalog
		(
			context,
			new KerberosOptions { ServicePrincipalName = CupsSecurityScenarios.ServicePrincipalName },
			credentials
		);

		IPrinter printer = await fixture.Catalog.GetPrinterAsync(CupsSecurityScenarios.KerberosQueueId, context.CancellationToken);
		byte[] expected = RawData.Create(CupsSecurityScenarios.KerberosQueue.Id);
		using MemoryStream data = new MemoryStream(expected);

		IPrintJob job = await printer.SubmitAsync(PrintContent.FromRaw(data), PrintOptions.Default, context.CancellationToken);
		context.Note($"Submitted job {job.Id}.");
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

		byte[]? received = await OutputFileWaiter.WaitForContentAsync(Path.Combine(outputDirectory, $"Kerberos-{job.Id}.prn"), expected, context.CancellationToken);

		context.Check
		(
			"the queue received the same bytes",
			received is not null && received.AsSpan().SequenceEqual(expected),
			received is null ? "nothing arrived" : $"{received.Length} bytes received, {expected.Length} sent"
		);

		// CUPS records the owner as the whole principal, which still counts as the user's own (ADR 0086, KB-3)
		IReadOnlyList<PrintJobInfo> ownJobs = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true, OnlyOwnJobs = true }, context.CancellationToken);
		context.Check("the job is among the user's own", ownJobs.Any(own => own.JobId == job.Id), $"{ownJobs.Count} of the user's own jobs listed");
	}

	/// <summary>
	/// Builds a catalog with only the test container's CUPS, trusting its self-signed certificate.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <param name="kerberos">Kerberos, or <see langword="null"/> for none.</param>
	/// <param name="credentials">The user name and password, for the ticket, or <see langword="null"/>.</param>
	/// <returns>The catalog fixture. The caller disposes it.</returns>
	private static CatalogFixture CreateCatalog(ScenarioContext context, KerberosOptions? kerberos, NetworkCredential? credentials)
	{
		string server = context.Targets.CupsServer!; // Needed, so set

		return new CatalogFixture
		(
			services => services.AddLatiprimereCups
			(
				options =>
				{
					options.Server                              = server;
					options.Kerberos                            = kerberos;
					options.Credentials                         = credentials;
					options.ServerCertificateValidationCallback = (_, certificate, _, _) => certificate is not null;
				}
			)
		);
	}
}
