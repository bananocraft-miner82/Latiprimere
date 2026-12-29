using Latiprimere.CloudPrinting.Server.Protocol;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.CloudPrinting.Server.Resources;
using Latiprimere.CloudPrinting.Server.Storage;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// What the application, or a client that signed in, asks of the cloud's printers: to print, and how a job is doing.
/// Offices have no way to reach these.
/// </summary>
internal sealed class ApplicationOperations : PrinterOperations
{
	private const string AnyFormat = "application/octet-stream";  // Asks the printer to find out for itself

	private const int MaxNameBytes = 255;                          // IPP's limit for a job's name
	private const int MaxSettingsBytes = 64 * 1024;                // The most a job's settings can take; most take under 1 KB

	private static readonly string[] Passwords = ["job-password", "job-password-encryption", "document-password"];
	private static readonly string[] Delays = ["job-hold-until", "job-hold-until-time", "job-delay-output-until", "job-delay-output-until-time"];

	/// <summary>
	/// Initialises a new instance of the <see cref="ApplicationOperations"/> class.
	/// </summary>
	/// <param name="queue">The printers and jobs.</param>
	internal ApplicationOperations(CloudPrintQueue queue)
		: base(queue, isForOffice: false)
	{
	}

	/// <summary>
	/// Answers with an error if the printer isn't there, or a client may not use it.
	/// </summary>
	/// <returns>The answer.</returns>
	internal static CloudAnswer PrinterNotFound()
	{
		return new CloudAnswer(IppStatusCode.ClientErrorNotFound, "There is no such printer.");
	}

	/// <inheritdoc/>
	/// <exception cref="JobRefusedException">The job can't be taken, for a reason the application can do something about.</exception>
	protected override async Task<CloudAnswer?> DispatchAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		CloudPrinter? printer = await this.Queue.FindPrinterAsync(request.OfficeId, request.PrinterName, cancellationToken).ConfigureAwait(false);

		if (printer is null)
		{
			return ApplicationOperations.PrinterNotFound();
		}

		return request.Operation switch
		{
			IppOperation.GetPrinterAttributes => await this.GetPrinterAttributesAsync(printer, request, cancellationToken).ConfigureAwait(false),
			IppOperation.ValidateJob          => await this.ValidateJobAsync(printer, request).ConfigureAwait(false),
			IppOperation.PrintJob             => await this.PrintJobAsync(printer, request, cancellationToken).ConfigureAwait(false),
			IppOperation.GetJobs              => await this.GetJobsAsync(request, cancellationToken).ConfigureAwait(false),
			IppOperation.GetJobAttributes     => await this.GetJobAttributesAsync(request, cancellationToken).ConfigureAwait(false),
			IppOperation.CancelJob            => await this.CancelJobAsync(request, cancellationToken).ConfigureAwait(false),
			_                                 => null
		};
	}

	/// <summary>
	/// Checks what a job asks for.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="request">The request.</param>
	/// <param name="format">The document's format.</param>
	/// <returns>The refusal, or <see langword="null"/> if the job can be taken.</returns>
	/// <exception cref="JobRefusedException">It has a PIN, a document password or a delay.</exception>
	private static CloudAnswer? CheckJob(CloudPrinter printer, CloudRequest request, string? format)
	{
		if (ApplicationOperations.Passwords.FirstOrDefault(name => ApplicationOperations.IsAsked(request, name)) is { } password)
		{
			throw new JobRefusedException(ExceptionMessages.PasswordNotTaken, IppStatusCode.ClientErrorAttributesOrValuesNotSupported, attribute: password);
		}

		if (ApplicationOperations.Delays.FirstOrDefault(name => ApplicationOperations.IsAsked(request, name)) is { } delay)
		{
			throw new JobRefusedException(ExceptionMessages.HoldNotTaken, IppStatusCode.ClientErrorAttributesOrValuesNotSupported, attribute: delay);
		}

		if (ApplicationOperations.IsAsked(request, "document-uri"))
		{
			return new CloudAnswer(IppStatusCode.ClientErrorAttributesOrValuesNotSupported, "A document can't be given as a link.", unsupported: "document-uri");
		}

		if (request.OperationAttributes.GetText("compression") is not (null or "none"))
		{
			return new CloudAnswer(IppStatusCode.ClientErrorCompressionNotSupported);
		}

		// One that nobody says is left for the office to judge
		IReadOnlyList<string> formats = printer.Attributes.GetTexts("document-format-supported");

		return format is null || formats.Count == 0 || formats.Contains(format, StringComparer.OrdinalIgnoreCase)
			? null
			: new CloudAnswer(IppStatusCode.ClientErrorDocumentFormatNotSupported);
	}

	/// <summary>
	/// Finds a document's format: the one it was sent with, or what its printer takes one without to be.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="request">The request.</param>
	/// <returns>The MIME type, or <see langword="null"/> if neither says.</returns>
	private static string? FindFormat(CloudPrinter printer, CloudRequest request)
	{
		return request.OperationAttributes.GetText("document-format") ?? printer.Attributes.GetText("document-format-default");
	}

	/// <summary>
	/// Answers for a job that is taken, naming the settings that are left out.
	/// </summary>
	/// <param name="settings">A client's settings, or <see langword="null"/> for the application's.</param>
	/// <returns>The answer.</returns>
	private static CloudAnswer CreateTaken(ClientJobSettings? settings)
	{
		if (settings is null or { Ignored.Names.Count: 0 })
		{
			return new CloudAnswer();
		}

		CloudAnswer answer = new CloudAnswer(IppStatusCode.SuccessfulOkIgnoredOrSubstitutedAttributes);
		answer.UnsupportedAttributes.Add(settings.Ignored);

		return answer;
	}

	/// <summary>
	/// Checks whether a request sets something, wherever it does. <c>no-hold</c> and <c>none</c> set nothing.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="name">The attribute.</param>
	/// <returns>Whether it does.</returns>
	private static bool IsAsked(CloudRequest request, string name)
	{
		return new[] { request.OperationAttributes, request.JobAttributes, request.DocumentAttributes }
			.Any(set => set.Has(name) && set.GetText(name) is not ("no-hold" or "no-delay-output" or "none"));
	}

	/// <summary>
	/// Answers for a job that is only to be printed with settings its printer hasn't.
	/// </summary>
	/// <param name="settings">Its settings.</param>
	/// <returns>The answer.</returns>
	private static CloudAnswer CreateSettingsNeeded(ClientJobSettings settings)
	{
		CloudAnswer answer = new CloudAnswer(IppStatusCode.ClientErrorAttributesOrValuesNotSupported);
		answer.UnsupportedAttributes.Add(settings.Ignored);

		return answer;
	}

	/// <summary>
	/// Refuses a job as there are too many.
	/// </summary>
	/// <param name="message">Whose, and how many there can be.</param>
	/// <returns>The refusal.</returns>
	private static JobRefusedException CreateTooManyJobs(string message)
	{
		return new JobRefusedException(message, IppStatusCode.ServerErrorTooManyJobs, ExceptionMessages.TooManyJobsWaiting);
	}

	/// <summary>
	/// Creates a job once its document is stored.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="stored">Its stored form.</param>
	/// <param name="documentKey">Its document's key.</param>
	/// <param name="documentBytes">Its document's size.</param>
	/// <param name="format">Its document's format, if anyone says.</param>
	/// <param name="ticket">Its settings.</param>
	/// <param name="now">The time.</param>
	/// <returns>The job.</returns>
	/// <exception cref="JobRefusedException">A client sent no document.</exception>
	private static CloudJob CreateJob(CloudRequest request, StoredCloudJob stored, byte[] documentKey, long documentBytes, string? format, byte[] ticket, DateTimeOffset now)
	{
		string? name = request.OperationAttributes.GetText("job-name");

		if (request.ClientId is not null)
		{
			if (documentBytes == 0)
			{
				throw new JobRefusedException(ExceptionMessages.DocumentEmpty, IppStatusCode.ClientErrorBadRequest);
			}

			// The application shows it, so it mustn't hold line breaks or a terminal's commands
			name = IppText.Clean(name, ApplicationOperations.MaxNameBytes);
		}

		return new CloudJob
		{
			Stored        = stored,
			Name          = name,

			// A client can say any user's name, so the one it signed in with counts (RFC 8011, 5.3.6)
			UserName      = request.ClientId ?? request.OperationAttributes.GetText("requesting-user-name") ?? "anonymous",
			ClientId      = request.ClientId,
			Format        = format ?? ApplicationOperations.AnyFormat,
			DocumentBytes = documentBytes,
			DocumentKey   = documentKey,
			Ticket        = ticket,
			CreatedAt     = now
		};
	}

	/// <summary>
	/// Checks that the office can be told of all a job asks. One it can't be would stay in front of every job after it.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="format">The document's format, if it is known.</param>
	/// <returns>A task that completes once they are checked.</returns>
	/// <exception cref="JobRefusedException">A setting, or all of them together, are too long.</exception>
	private static async Task CheckSettingsAsync(CloudRequest request, string? format)
	{
		IppAttributeSet told = request.JobAttributes.Where(_ => true);

		if (format is not null)
		{
			told.Add(Tag.MimeMediaType, "document-format", format);
		}

		if (!await IppMessages.CanPassOnAsync(told, request, ApplicationOperations.MaxSettingsBytes).ConfigureAwait(false))
		{
			throw new JobRefusedException(ExceptionMessages.SettingsTooLong, IppStatusCode.ClientErrorRequestValueTooLong);
		}
	}

	/// <summary>
	/// Describes a printer to whoever asks.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="request">The request.</param>
	/// <param name="queuedJobs">How many unfinished jobs it has.</param>
	/// <returns>The attributes.</returns>
	private IppAttributeSet Describe(CloudPrinter printer, CloudRequest request, int queuedJobs)
	{
		return PrinterDescription.DescribeToApplication(printer, this.Queue.IsConnected(printer), queuedJobs, request.PrinterUri, request.Authentication, this.Queue.Now);
	}

	/// <summary>
	/// Divides a client's settings into those the printer has and those it hasn't. The application's are left as they are,
	/// as it was told of those the printer hasn't before the job came here.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="request">The request.</param>
	/// <returns>The settings, or <see langword="null"/> for the application's.</returns>
	private ClientJobSettings? DivideSettings(CloudPrinter printer, CloudRequest request)
	{
		return request.ClientId is null ? null : ClientJobSettings.Divide(request, this.Describe(printer, request, queuedJobs: 0));
	}

	/// <summary>
	/// Answers Validate-Job.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="request">The request.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> ValidateJobAsync(CloudPrinter printer, CloudRequest request)
	{
		string? format = ApplicationOperations.FindFormat(printer, request);

		if (ApplicationOperations.CheckJob(printer, request, format) is { } refusal)
		{
			return refusal;
		}

		await ApplicationOperations.CheckSettingsAsync(request, format).ConfigureAwait(false);
		ClientJobSettings? settings = this.DivideSettings(printer, request);

		return settings?.AreNeeded(request) == true ? ApplicationOperations.CreateSettingsNeeded(settings) : ApplicationOperations.CreateTaken(settings);
	}

	/// <summary>
	/// Answers Get-Printer-Attributes.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> GetPrinterAttributesAsync(CloudPrinter printer, CloudRequest request, CancellationToken cancellationToken)
	{
		int queued = await this.Queue.CountUnfinishedJobsAsync(printer.OfficeId, printer.Name, cancellationToken).ConfigureAwait(false);
		IppAttributeSet all = this.Describe(printer, request, queued);

		CloudAnswer answer = new CloudAnswer();
		answer.PrinterAttributes.Add(RequestedAttributes.Select(all, request, PrinterDescription.IsTemplate));

		return answer;
	}

	/// <summary>
	/// Answers Print-Job: stores the document, then the job, and answers once both are.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> PrintJobAsync(CloudPrinter printer, CloudRequest request, CancellationToken cancellationToken)
	{
		string? format = ApplicationOperations.FindFormat(printer, request);

		if (ApplicationOperations.CheckJob(printer, request, format) is { } refusal)
		{
			return refusal;
		}

		await ApplicationOperations.CheckSettingsAsync(request, format).ConfigureAwait(false);
		ClientJobSettings? settings = this.DivideSettings(printer, request);

		if (settings?.AreNeeded(request) == true)
		{
			return ApplicationOperations.CreateSettingsNeeded(settings);
		}

		CloudPrintServerOptions options = this.Queue.Options;

		if (request.ClientId is { } clientId
			&& await this.Queue.CountClientJobsAsync(printer.OfficeId, clientId, cancellationToken).ConfigureAwait(false) >= options.MaxJobsPerClient)
		{
			throw ApplicationOperations.CreateTooManyJobs(ExceptionMessages.FormatTooManyClientJobs(clientId, options.MaxJobsPerClient));
		}

		if (await this.Queue.CountUnfinishedJobsAsync(printer.OfficeId, printerName: null, cancellationToken).ConfigureAwait(false) >= options.MaxJobsPerOffice)
		{
			throw ApplicationOperations.CreateTooManyJobs(ExceptionMessages.FormatTooManyJobs(printer.OfficeId, options.MaxJobsPerOffice));
		}

		byte[] ticket = await IppRawProtocol.ToBytesAsync(settings?.Taken ?? request.JobAttributes).ConfigureAwait(false);
		DateTimeOffset now = this.Queue.Now;

		try
		{
			CloudJob? job = await this.Queue
				.AddJobAsync
				(
					printer.OfficeId,
					printer.Name,
					request.Document,
					(stored, key, bytes) => ApplicationOperations.CreateJob(request, stored, key, bytes, format, ticket, now),
					cancellationToken
				)
				.ConfigureAwait(false);

			// Removed while its document came in
			if (job is null)
			{
				return ApplicationOperations.PrinterNotFound();
			}

			CloudAnswer answer = ApplicationOperations.CreateTaken(settings);
			answer.JobAttributes.Add(JobDescription.Describe(job, request.PrinterUri, isForOffice: false, this.Queue.Now));

			return answer;
		}
		catch (DocumentTooLargeException)
		{
			throw new JobRefusedException
			(
				ExceptionMessages.FormatDocumentTooLarge(options.MaxDocumentBytes),
				IppStatusCode.ClientErrorRequestEntityTooLarge,
				ExceptionMessages.FormatClientDocumentTooLarge(options.MaxDocumentBytes)
			);
		}
	}

	/// <summary>
	/// Answers Cancel-Job.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	private async Task<CloudAnswer> CancelJobAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		if (await this.FindJobAsync(request, cancellationToken).ConfigureAwait(false) is null)
		{
			return PrinterOperations.JobNotFound();
		}

		return await this.ChangeJobAsync(request, job => JobRules.Cancel(job, this.Queue.Now), cancellationToken).ConfigureAwait(false) is null
			? new CloudAnswer(IppStatusCode.ClientErrorNotPossible)
			: new CloudAnswer();
	}
}
