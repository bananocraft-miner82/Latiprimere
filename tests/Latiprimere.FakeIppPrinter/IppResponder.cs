using System.Text.RegularExpressions;
using SharpIpp.Protocol;
using SharpIpp.Protocol.Models;

namespace Latiprimere.FakeIppPrinter;

/// <summary>
/// Answers IPP requests the way a printer would, keeping its jobs. Not thread-safe: the printer calls it under a lock.
/// </summary>
internal sealed partial class IppResponder
{
	/// <summary>
	/// The printer attributes that depend on how the printer runs, which replace the profile's.
	/// </summary>
	private static readonly HashSet<string> SupplyAttributeNames = ["printer-supply", "printer-supply-description"]; // Set by the behaviour, or the profile's

	private static readonly HashSet<string> RunningAttributeNames =
	[
		"printer-uri-supported",
		"uri-security-supported",
		"uri-authentication-supported",
		"printer-state",
		"printer-state-reasons",
		"printer-state-message",
		"printer-is-accepting-jobs",
		"queued-job-count",
		"printer-up-time",
		"operations-supported",
		"multiple-document-jobs-supported",
		"multiple-operation-time-out",
		"multiple-operation-time-out-action",
		"job-hold-until-supported",
		"printer-supply",
		"printer-supply-description"
	];

	/// <summary>
	/// The attributes Get-Jobs returns for each job unless others are asked for (RFC 8011 section 4.2.6.1).
	/// </summary>
	private static readonly string[] DefaultGetJobsAttributes = ["job-uri", "job-id"];

	private readonly FakePrinterProfile profile;     // The printer's description attributes
	private readonly FakePrinterBehaviour behaviour; // What the printer does
	private readonly bool usesTls;                   // Whether the printer is reached over ipps
	private readonly bool requiresPassword;          // Whether it asks for Basic authentication
	private readonly bool requiresKerberos;          // Whether it asks for Kerberos, with Negotiate
	private readonly List<FakeJob> jobs = new List<FakeJob>(); // Every job accepted, in order
	private readonly DateTimeOffset startedAt = DateTimeOffset.UtcNow; // For printer-up-time and the job times
	private int nextJobId = 1;                       // The job-id the next job gets

	/// <summary>
	/// Initialises a new instance of the <see cref="IppResponder"/> class.
	/// </summary>
	/// <param name="profile">The printer's description attributes.</param>
	/// <param name="behaviour">What the printer does.</param>
	/// <param name="usesTls">Whether the printer is reached over ipps.</param>
	/// <param name="requiresPassword">Whether it asks for Basic authentication.</param>
	/// <param name="requiresKerberos">Whether it asks for Kerberos, with Negotiate.</param>
	public IppResponder(FakePrinterProfile profile, FakePrinterBehaviour behaviour, bool usesTls, bool requiresPassword, bool requiresKerberos = false)
	{
		this.requiresKerberos = requiresKerberos;
		this.profile = profile;
		this.behaviour = behaviour;
		this.usesTls = usesTls;
		this.requiresPassword = requiresPassword;
	}

	/// <summary>
	/// Gets or sets the printer's URI, known once the server has started.
	/// </summary>
	public Uri PrinterUri { get; set; } = new Uri("ipp://127.0.0.1/ipp/print");

	/// <summary>
	/// Gets a value indicating whether the printer holds queued jobs and releases held ones: Hold-Job and Release-Job.
	/// </summary>
	private bool ReleasesJobs
	{
		get
		{
			return this.behaviour.SupportsJobControl && this.behaviour.SupportsReleasingJobs;
		}
	}

	/// <summary>
	/// Answers a request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="document">The document sent with it.</param>
	/// <param name="now">The time now.</param>
	/// <returns>The response.</returns>
	public IppResponseMessage Answer(IIppRequestMessage request, byte[] document, DateTimeOffset now)
	{
		IppResponseMessage response = new IppResponseMessage
		{
			Version = request.Version,
			RequestId = request.RequestId,
			StatusCode = IppStatusCode.SuccessfulOk
		};

		this.Advance(now);

		response.StatusCode = IppResponder.CheckRequest(request) ?? request.IppOperation switch
		{
			IppOperation.GetPrinterAttributes => this.AnswerGetPrinterAttributes(request, response, now),
			IppOperation.PrintJob => this.AnswerPrintJob(request, response, now),
			IppOperation.CreateJob when this.behaviour.SupportsMultipleDocuments => this.AnswerPrintJob(request, response, now, awaitsDocuments: true),
			IppOperation.SendDocument when this.behaviour.SupportsMultipleDocuments => this.AnswerSendDocument(request, response, now),
			IppOperation.CloseJob when this.behaviour.SupportsMultipleDocuments => this.AnswerCloseJob(request, response, now),
			IppOperation.ValidateJob => this.Validate(request, response),
			IppOperation.GetJobAttributes => this.AnswerGetJobAttributes(request, response, now),
			IppOperation.GetJobs => this.AnswerGetJobs(request, response, now),
			IppOperation.CancelJob => this.AnswerCancelJob(request, now),
			IppOperation.HoldJob when this.ReleasesJobs => this.AnswerHoldJob(request),
			IppOperation.ReleaseJob when this.ReleasesJobs => this.AnswerReleaseJob(request, now),
#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
			IppOperation.RestartJob when this.behaviour.SupportsJobControl => this.AnswerRestartJob(request, now),
#pragma warning restore CS0618
			IppOperation.SetJobAttributes when this.behaviour.SupportsJobControl => this.AnswerSetJobAttributes(request),
			_ => IppStatusCode.ServerErrorOperationNotSupported
		};

		List<IppAttribute> operationAttributes =
		[
			new IppAttribute(Tag.Charset, "attributes-charset", "utf-8"),
			new IppAttribute(Tag.NaturalLanguage, "attributes-natural-language", "en")
		];

		if (response.StatusCode != IppStatusCode.SuccessfulOk)
		{
			operationAttributes.Add(new IppAttribute(Tag.TextWithoutLanguage, "status-message", response.StatusCode.ToString()));
		}

		response.OperationAttributes.Insert(0, operationAttributes);

		return response;
	}

	/// <summary>
	/// Checks what every request needs (RFC 8011 sections 4.1.1 to 4.1.8): a version this printer speaks, a request
	/// ID, <c>attributes-charset</c> and <c>attributes-natural-language</c> first, and <c>printer-uri</c>.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>The error status, or <see langword="null"/> if the request is well formed.</returns>
	private static IppStatusCode? CheckRequest(IIppRequestMessage request)
	{
		if (request.Version.Major is not (1 or 2))
		{
			return IppStatusCode.ServerErrorVersionNotSupported;
		}

		List<IppAttribute> operation = request.OperationAttributes;
		bool startsWithCharsetAndLanguage = operation.Count >= 2
			&& operation[0].Name == "attributes-charset"
			&& operation[1].Name == "attributes-natural-language";

		if (request.RequestId <= 0 || !startsWithCharsetAndLanguage || !operation.Any(attribute => attribute.Name == "printer-uri"))
		{
			return IppStatusCode.ClientErrorBadRequest;
		}

		return null;
	}

	/// <summary>
	/// Answers Get-Printer-Attributes with the profile and the printer's state, keeping to the attributes asked for.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="response">The response to fill.</param>
	/// <param name="now">The time now.</param>
	/// <returns>The status.</returns>
	private IppStatusCode AnswerGetPrinterAttributes(IIppRequestMessage request, IppResponseMessage response, DateTimeOffset now)
	{
		List<IppAttribute> attributes = this.profile.CopyAttributes(IppResponder.RunningAttributeNames);
		int activeJobs = this.jobs.Count(job => !job.IsTerminal);
		bool isProcessing = this.jobs.Any(job => job.State == IppValues.JobProcessing);
		int state = this.behaviour.IsStopped ? IppValues.PrinterStopped : isProcessing ? IppValues.PrinterProcessing : IppValues.PrinterIdle;
		string reason = this.behaviour.IsStopped ? this.behaviour.StoppedReason : "none";

		attributes.Add(new IppAttribute(Tag.Uri, "printer-uri-supported", this.PrinterUri.AbsoluteUri));
		attributes.Add(new IppAttribute(Tag.Keyword, "uri-security-supported", this.usesTls ? "tls" : "none"));
		attributes.Add(new IppAttribute(Tag.Keyword, "uri-authentication-supported", this.behaviour.AcceptedAccessToken is not null ? "oauth" : this.requiresKerberos ? "negotiate" : this.requiresPassword ? "basic" : "none"));
		attributes.Add(new IppAttribute(Tag.Enum, "printer-state", state));
		attributes.Add(new IppAttribute(Tag.Keyword, "printer-state-reasons", reason));
		attributes.Add(new IppAttribute(Tag.Boolean, "printer-is-accepting-jobs", true));
		attributes.Add(new IppAttribute(Tag.Integer, "queued-job-count", activeJobs));
		attributes.Add(new IppAttribute(Tag.Integer, "printer-up-time", this.GetUpTime(now)));
		attributes.AddRange(IppValues.SupportedOperations.Select(operation => new IppAttribute(Tag.Enum, "operations-supported", operation)));
		attributes.Add(new IppAttribute(Tag.Boolean, "multiple-document-jobs-supported", this.behaviour.SupportsMultipleDocuments));

		if (this.behaviour.SupportsMultipleDocuments)
		{
			attributes.Add(new IppAttribute(Tag.Enum, "operations-supported", (int)IppOperation.CreateJob));
			attributes.Add(new IppAttribute(Tag.Enum, "operations-supported", (int)IppOperation.SendDocument));
			attributes.Add(new IppAttribute(Tag.Enum, "operations-supported", (int)IppOperation.CloseJob));
			attributes.Add(new IppAttribute(Tag.Integer, "multiple-operation-time-out", (int)Math.Ceiling(this.behaviour.MultipleOperationTimeOut.TotalSeconds)));
			attributes.Add(new IppAttribute(Tag.Keyword, "multiple-operation-time-out-action", "abort-job"));
		}

		if (this.behaviour.SupportsJobControl)
		{
			int[] holdAndRelease = [IppValues.HoldJob, IppValues.ReleaseJob];
			IEnumerable<int> operations = this.ReleasesJobs ? IppValues.JobControlOperations : IppValues.JobControlOperations.Except(holdAndRelease);
			attributes.AddRange(operations.Select(operation => new IppAttribute(Tag.Enum, "operations-supported", operation)));
			attributes.Add(new IppAttribute(Tag.Keyword, "job-hold-until-supported", "no-hold"));
			attributes.Add(new IppAttribute(Tag.Keyword, "job-hold-until-supported", "indefinite"));
		}

		if (this.behaviour.StateMessage is not null)
		{
			attributes.Add(new IppAttribute(Tag.TextWithoutLanguage, "printer-state-message", this.behaviour.StateMessage));
		}

		IppResponder.AddSupplies(attributes, this.behaviour.Supplies, this.profile);

		IReadOnlyList<string>? requested = IppResponder.GetRequestedAttributes(request);
		response.PrinterAttributes.Add(IppAttributeLists.ForWriting(IppResponder.Select(attributes, requested, "printer-description")));

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Adds the supplies the behaviour sets, or else the profile's own.
	/// </summary>
	/// <param name="attributes">The printer's attributes, being answered.</param>
	/// <param name="supplies">The supplies set.</param>
	/// <param name="profile">The profile, whose supplies are used when none are set.</param>
	private static void AddSupplies(List<IppAttribute> attributes, IReadOnlyList<FakePrinterSupply> supplies, FakePrinterProfile profile)
	{
		if (supplies.Count == 0)
		{
			attributes.AddRange(profile.CopyNamedAttributes(IppResponder.SupplyAttributeNames));

			return;
		}

		for (int index = 0; index < supplies.Count; index++)
		{
			attributes.Add(new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, "printer-supply", supplies[index].ToAttributeValue(index + 1)));
		}

		for (int index = 0; index < supplies.Count; index++)
		{
			attributes.Add(new IppAttribute(Tag.TextWithoutLanguage, "printer-supply-description", supplies[index].Description));
		}
	}

	/// <summary>
	/// Answers Print-Job: busy while the behaviour says so, refused when the job asks for something the profile
	/// doesn't support, and otherwise accepted.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="response">The response to fill.</param>
	/// <param name="now">The time now.</param>
	/// <param name="awaitsDocuments">Whether it is Create-Job, whose job waits for its documents.</param>
	/// <returns>The status.</returns>
	private IppStatusCode AnswerPrintJob(IIppRequestMessage request, IppResponseMessage response, DateTimeOffset now, bool awaitsDocuments = false)
	{
		if (this.behaviour.BusyPrintJobs > 0)
		{
			this.behaviour.BusyPrintJobs--;

			return IppStatusCode.ServerErrorBusy;
		}

		IppStatusCode status = this.Validate(request, response);

		if (status != IppStatusCode.SuccessfulOk)
		{
			return status;
		}

		string? jobName = IppResponder.FindValue(request.OperationAttributes, "job-name");
		string userName = IppResponder.FindValue(request.OperationAttributes, "requesting-user-name") ?? "anonymous";
		string? holdUntil = IppResponder.FindValue(request.JobAttributes, "job-hold-until");

		// A printer ignores a job-hold-until value it doesn't list, here anything but no-hold and indefinite, and
		// all of them when it lists none, and prints the job at once, saying so (RFC 8011 section 4.1.7): the harm
		// ADR 0077's D2 refuses a held job to stop
		bool isHoldListed = this.behaviour.SupportsJobControl && holdUntil is "no-hold" or "indefinite";
		bool isHoldIgnored = holdUntil is not null && !isHoldListed;

		FakeJob job = new FakeJob(this.nextJobId++, jobName, userName, now)
		{
			IsHeld              = isHoldListed && holdUntil == "indefinite",
			IsAwaitingDocuments = awaitsDocuments,
			DocumentCount       = awaitsDocuments ? 0 : 1
		};

		if (IppResponder.FindValue(request.JobAttributes, "job-priority") is string priorityText && int.TryParse(priorityText, out int priority))
		{
			job.Priority = priority;
		}

		this.jobs.Add(job);
		this.Advance(now);

		// Print-Job answers with the job's ID, URI and state only (RFC 8011 section 4.2.1.2)
		string[] answered = ["job-uri", "job-id", "job-state", "job-state-reasons", "job-state-message"];
		response.JobAttributes.Add(IppResponder.Select(this.DescribeJob(job, now), answered, defaultGroup: null));

		if (isHoldIgnored)
		{
			response.UnsupportedAttributes.Add(IppAttributeLists.ForWriting(request.JobAttributes.Where(attribute => attribute.Name == "job-hold-until").ToList()));

			return IppStatusCode.SuccessfulOkIgnoredOrSubstitutedAttributes;
		}

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Answers Send-Document: adds a document to a job made by Create-Job, which prints once its last has come.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="response">The response to fill.</param>
	/// <param name="now">The time now.</param>
	/// <returns>The status: not found for a job it doesn't know, and not possible for one not waiting for documents.</returns>
	private IppStatusCode AnswerSendDocument(IIppRequestMessage request, IppResponseMessage response, DateTimeOffset now)
	{
		FakeJob? job = this.FindJob(request);

		if (job is null)
		{
			return IppStatusCode.ClientErrorNotFound;
		}

		if (job.IsTerminal || !job.IsAwaitingDocuments)
		{
			return IppStatusCode.ClientErrorNotPossible;
		}

		job.DocumentCount++;
		job.LastDocumentAt = now;
		job.IsAwaitingDocuments = IppResponder.FindValue(request.OperationAttributes, "last-document") != "true";
		this.Advance(now);

		// Answered as Print-Job is (RFC 8011 section 4.3.1.2)
		string[] answered = ["job-uri", "job-id", "job-state", "job-state-reasons", "job-state-message"];
		response.JobAttributes.Add(IppResponder.Select(this.DescribeJob(job, now), answered, defaultGroup: null));

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Answers Close-Job: a job made by Create-Job has had all its documents, and prints (PWG 5100.5 section 5.1). A job
	/// that has had them already is left as it is.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="response">The response to fill.</param>
	/// <param name="now">The time now.</param>
	/// <returns>The status: not found for a job it doesn't know, and not possible for one that has ended.</returns>
	private IppStatusCode AnswerCloseJob(IIppRequestMessage request, IppResponseMessage response, DateTimeOffset now)
	{
		FakeJob? job = this.FindJob(request);

		if (job is null)
		{
			return IppStatusCode.ClientErrorNotFound;
		}

		if (job.IsTerminal)
		{
			return IppStatusCode.ClientErrorNotPossible;
		}

		job.IsAwaitingDocuments = false;
		this.Advance(now);

		string[] answered = ["job-uri", "job-id", "job-state", "job-state-reasons", "job-state-message"];
		response.JobAttributes.Add(IppResponder.Select(this.DescribeJob(job, now), answered, defaultGroup: null));

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Answers Get-Job-Attributes, keeping to the attributes asked for.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="response">The response to fill.</param>
	/// <param name="now">The time now.</param>
	/// <returns>The status.</returns>
	private IppStatusCode AnswerGetJobAttributes(IIppRequestMessage request, IppResponseMessage response, DateTimeOffset now)
	{
		FakeJob? job = this.FindJob(request);

		if (job is null)
		{
			return IppStatusCode.ClientErrorNotFound;
		}

		IReadOnlyList<string>? requested = IppResponder.GetRequestedAttributes(request);
		response.JobAttributes.Add(IppResponder.Select(this.DescribeJob(job, now), requested, "job-description"));

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Answers Get-Jobs: the jobs <c>which-jobs</c> asks for (not completed unless it says <c>completed</c> or
	/// <c>all</c>), with <c>job-uri</c> and <c>job-id</c> unless other attributes are asked for.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="response">The response to fill.</param>
	/// <param name="now">The time now.</param>
	/// <returns>The status.</returns>
	private IppStatusCode AnswerGetJobs(IIppRequestMessage request, IppResponseMessage response, DateTimeOffset now)
	{
		string whichJobs = IppResponder.FindValue(request.OperationAttributes, "which-jobs") ?? "not-completed";
		IReadOnlyList<string> requested = IppResponder.GetRequestedAttributes(request) ?? [.. IppResponder.DefaultGetJobsAttributes];

		foreach (FakeJob job in this.jobs)
		{
			bool isWanted = whichJobs switch
			{
				"completed" => job.IsTerminal,
				"all" => true,
				_ => !job.IsTerminal
			};

			if (isWanted)
			{
				response.JobAttributes.Add(IppResponder.Select(this.DescribeJob(job, now), requested, "job-description"));
			}
		}

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Answers Cancel-Job: a job that hasn't ended is cancelled; one that has can't be.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="now">The time now.</param>
	/// <returns>The status.</returns>
	private IppStatusCode AnswerCancelJob(IIppRequestMessage request, DateTimeOffset now)
	{
		FakeJob? job = this.FindJob(request);

		if (job is null)
		{
			return IppStatusCode.ClientErrorNotFound;
		}

		if (job.IsTerminal)
		{
			return IppStatusCode.ClientErrorNotPossible;
		}

		job.State = IppValues.JobCanceled;
		job.StateReason = "job-canceled-by-user";
		job.StateMessage = null;
		job.CompletedAt = now;

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Answers Hold-Job: a job waiting to print is held; one printing or ended can't be (RFC 8011 section 4.3.5).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>The status.</returns>
	private IppStatusCode AnswerHoldJob(IIppRequestMessage request)
	{
		FakeJob? job = this.FindJob(request);

		if (job is null)
		{
			return IppStatusCode.ClientErrorNotFound;
		}

		if (job.State is not (IppValues.JobPending or IppValues.JobPendingHeld))
		{
			return IppStatusCode.ClientErrorNotPossible;
		}

		IppResponder.Hold(job);

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Answers Release-Job: a held job goes back to waiting; one that isn't held can't be released (RFC 8011 section
	/// 4.3.6).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="now">The time now.</param>
	/// <returns>The status.</returns>
	private IppStatusCode AnswerReleaseJob(IIppRequestMessage request, DateTimeOffset now)
	{
		FakeJob? job = this.FindJob(request);

		if (job is null)
		{
			return IppStatusCode.ClientErrorNotFound;
		}

		if (!job.IsHeld)
		{
			return IppStatusCode.ClientErrorNotPossible;
		}

		job.IsHeld = false;
		job.State = IppValues.JobPending;
		job.StateReason = "none";
		this.Advance(now);

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Answers Restart-Job: an ended job prints again from the start; one that hasn't ended can't be restarted
	/// (RFC 8011 section 4.3.7).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="now">The time now.</param>
	/// <returns>The status.</returns>
	private IppStatusCode AnswerRestartJob(IIppRequestMessage request, DateTimeOffset now)
	{
		FakeJob? job = this.FindJob(request);

		if (job is null)
		{
			return IppStatusCode.ClientErrorNotFound;
		}

		if (!job.IsTerminal)
		{
			return IppStatusCode.ClientErrorNotPossible;
		}

		job.State = IppValues.JobPending;
		job.StateReason = "none";
		job.StateMessage = null;
		job.ProcessingStartedAt = null;
		job.CompletedAt = null;
		this.Advance(now);

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Answers Set-Job-Attributes for <c>job-priority</c>, the one attribute it lets be set, while the job waits
	/// (RFC 3380).
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>The status.</returns>
	private IppStatusCode AnswerSetJobAttributes(IIppRequestMessage request)
	{
		FakeJob? job = this.FindJob(request);

		if (job is null)
		{
			return IppStatusCode.ClientErrorNotFound;
		}

		if (request.JobAttributes.Any(attribute => attribute.Name != "job-priority"))
		{
			return IppStatusCode.ClientErrorAttributesNotSettable;
		}

		if (job.State is not (IppValues.JobPending or IppValues.JobPendingHeld))
		{
			return IppStatusCode.ClientErrorNotPossible;
		}

		if (IppResponder.FindValue(request.JobAttributes, "job-priority") is string text && int.TryParse(text, out int priority))
		{
			job.Priority = priority;
		}

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Holds a job that hasn't started.
	/// </summary>
	/// <param name="job">The job.</param>
	private static void Hold(FakeJob job)
	{
		job.IsHeld = true;
		job.State = IppValues.JobPendingHeld;
		job.StateReason = "job-hold-until-specified";
	}

	/// <summary>
	/// Checks a job's document format and job template attributes against the profile, as Print-Job and
	/// Validate-Job do.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="response">The response, which gets the attributes refused.</param>
	/// <returns>The status.</returns>
	private IppStatusCode Validate(IIppRequestMessage request, IppResponseMessage response)
	{
		if (!this.behaviour.ValidateJobs)
		{
			return IppStatusCode.SuccessfulOk;
		}

		string? format = IppResponder.FindValue(request.OperationAttributes, "document-format");
		IReadOnlyList<string> supportedFormats = this.profile.GetValues("document-format-supported");

		if (format is not null && supportedFormats.Count > 0 && !supportedFormats.Contains(format, StringComparer.OrdinalIgnoreCase))
		{
			response.UnsupportedAttributes.Add(request.OperationAttributes.Where(attribute => attribute.Name == "document-format").ToList());

			return IppStatusCode.ClientErrorDocumentFormatNotSupported;
		}

		List<IppAttribute> unsupported = new List<IppAttribute>();

		foreach (List<IppAttribute> entry in IppAttributeLists.Group(request.JobAttributes))
		{
			if (!this.IsSupported(IppAttributeLists.Describe(entry)))
			{
				unsupported.AddRange(entry);
			}
		}

		if (unsupported.Count > 0)
		{
			response.UnsupportedAttributes.Add(IppAttributeLists.ForWriting(unsupported));

			return IppStatusCode.ClientErrorAttributesOrValuesNotSupported;
		}

		return IppStatusCode.SuccessfulOk;
	}

	/// <summary>
	/// Checks one job template attribute against the profile: copies against <c>copies-supported</c>, the tray in
	/// <c>media-col</c> against <c>media-source-supported</c>, and keywords and enums against the matching
	/// <c>*-supported</c> attribute. Anything else is accepted.
	/// </summary>
	/// <param name="requested">The attribute.</param>
	/// <returns><see langword="true"/> if the printer supports it.</returns>
	private bool IsSupported(IppAttributeRecord requested)
	{
		if (requested.Name == "copies")
		{
			IReadOnlyList<string> copiesSupported = this.profile.GetValues("copies-supported");
			string[] range = copiesSupported.Count > 0 ? copiesSupported[0].Split('-') : [];

			return range.Length != 2
				|| !int.TryParse(requested.Value, out int copies)
				|| (copies >= int.Parse(range[0], System.Globalization.CultureInfo.InvariantCulture)
					&& copies <= int.Parse(range[1], System.Globalization.CultureInfo.InvariantCulture));
		}

		if (requested.Name == "media-col")
		{
			Match source = IppResponder.MediaSourcePattern().Match(requested.Value);
			IReadOnlyList<string> sources = this.profile.GetValues("media-source-supported");

			return !source.Success || sources.Count == 0 || sources.Contains(source.Groups[1].Value);
		}

		if (requested.Tag is not (Tag.Keyword or Tag.Enum))
		{
			return true;
		}

		IReadOnlyList<string> supported = this.profile.GetValues(requested.Name + "-supported");

		return supported.Count == 0 || requested.Values.All(supported.Contains);
	}

	/// <summary>
	/// Moves the jobs on, one at a time as a printer prints them: a job left waiting for its next document past the time
	/// out is aborted, held jobs wait to be released, and every job waits while the printer is stopped. Otherwise the job printing goes on for the behaviour's processing time, then ends
	/// as the behaviour says, and the waiting job with the highest priority starts next, the earliest of those first.
	/// </summary>
	/// <param name="now">The time now.</param>
	private void Advance(DateTimeOffset now)
	{
		// A job left waiting for its next document past the time out is given up on, as abort-job says
		foreach (FakeJob job in this.jobs.Where(job => !job.IsTerminal && job.IsAwaitingDocuments))
		{
			if (now - (job.LastDocumentAt ?? job.CreatedAt) > this.behaviour.MultipleOperationTimeOut)
			{
				job.IsAwaitingDocuments = false;
				job.State = IppValues.JobAborted;
				job.StateReason = "aborted-by-system";
				job.StateMessage = "Timed out waiting for the next document.";
				job.CompletedAt = now;
			}
		}

		foreach (FakeJob job in this.jobs.Where(job => !job.IsTerminal && job.IsHeld))
		{
			IppResponder.Hold(job);
		}

		FakeJob? printing = null;

		while (!this.behaviour.IsStopped && (this.FindPrinting() ?? this.FindNext()) is { } job)
		{
			job.ProcessingStartedAt ??= now;

			if (now - job.ProcessingStartedAt.Value < this.behaviour.ProcessingTime)
			{
				job.State = IppValues.JobProcessing;
				job.StateReason = "job-printing";
				printing = job;

				break;
			}

			bool isAborted = this.behaviour.JobOutcome == FakeJobOutcome.Aborted;
			job.State = isAborted ? IppValues.JobAborted : IppValues.JobCompleted;
			job.StateReason = isAborted ? "aborted-by-system" : "job-completed-successfully";
			job.StateMessage = this.behaviour.JobOutcomeMessage;
			job.CompletedAt = now;
		}

		// The rest wait: for the printer to start again, or for their turn
		foreach (FakeJob job in this.jobs.Where(job => !job.IsTerminal && !job.IsHeld && job != printing))
		{
			if (this.behaviour.IsStopped)
			{
				job.State = job.ProcessingStartedAt is null ? IppValues.JobPending : IppValues.JobProcessingStopped;
				job.StateReason = "printer-stopped";
			}
			else
			{
				job.State = IppValues.JobPending;
				job.StateReason = job.IsAwaitingDocuments ? "job-incoming" : "none";
			}
		}
	}

	/// <summary>
	/// Finds the job being printed: one started, not ended and not held.
	/// </summary>
	/// <returns>The job, or <see langword="null"/> if none is.</returns>
	private FakeJob? FindPrinting()
	{
		return this.jobs.FirstOrDefault(job => !job.IsTerminal && !job.IsHeld && job.ProcessingStartedAt is not null);
	}

	/// <summary>
	/// Finds the job to print next: of those waiting, with all their documents, and not held, the one with the highest priority, the earliest
	/// of those (RFC 8011 section 5.2.1).
	/// </summary>
	/// <returns>The job, or <see langword="null"/> if none waits.</returns>
	private FakeJob? FindNext()
	{
		return this.jobs
				   .Where(job => !job.IsTerminal && !job.IsHeld && !job.IsAwaitingDocuments && job.ProcessingStartedAt is null)
				   .OrderByDescending(job => job.Priority)
				   .ThenBy(job => job.Id)
				   .FirstOrDefault();
	}

	/// <summary>
	/// Describes a job: every attribute RFC 8011 requires of a printer, plus <c>job-name</c> and
	/// <c>job-state-message</c> when it has them.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="now">The time now.</param>
	/// <returns>Its attributes.</returns>
	private List<IppAttribute> DescribeJob(FakeJob job, DateTimeOffset now)
	{
		List<IppAttribute> attributes =
		[
			new IppAttribute(Tag.Integer, "job-id", job.Id),
			new IppAttribute(Tag.Uri, "job-uri", $"{this.PrinterUri.AbsoluteUri}/{job.Id}"),
			new IppAttribute(Tag.Uri, "job-printer-uri", this.PrinterUri.AbsoluteUri),
			new IppAttribute(Tag.Enum, "job-state", job.State),
			new IppAttribute(Tag.Keyword, "job-state-reasons", job.StateReason),
			new IppAttribute(Tag.NameWithoutLanguage, "job-originating-user-name", job.UserName),
			new IppAttribute(Tag.Integer, "job-printer-up-time", this.GetUpTime(now)),
			new IppAttribute(Tag.Integer, "job-priority", job.Priority),
			new IppAttribute(Tag.Integer, "time-at-creation", this.GetUpTime(job.CreatedAt)),
			this.CreateTime("time-at-processing", job.ProcessingStartedAt),
			this.CreateTime("time-at-completed", job.CompletedAt)
		];

		if (job.StateMessage is not null)
		{
			attributes.Add(new IppAttribute(Tag.TextWithoutLanguage, "job-state-message", job.StateMessage));
		}

		if (job.Name is not null)
		{
			attributes.Add(new IppAttribute(Tag.NameWithoutLanguage, "job-name", job.Name));
		}

		return attributes;
	}

	/// <summary>
	/// Gets the printer's up time at a moment, in seconds since it started, as IPP's job times count.
	/// </summary>
	/// <param name="moment">The moment.</param>
	/// <returns>The seconds, at least 1.</returns>
	private int GetUpTime(DateTimeOffset moment)
	{
		return Math.Max(1, (int)(moment - this.startedAt).TotalSeconds + 1);
	}

	/// <summary>
	/// Creates a job time attribute, which has no value until the moment it records has happened.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <param name="moment">The moment, or <see langword="null"/> if it hasn't happened.</param>
	/// <returns>The attribute.</returns>
	private IppAttribute CreateTime(string name, DateTimeOffset? moment)
	{
		return moment is null
			? new IppAttribute(Tag.NoValue, name, NoValue.Instance)
			: new IppAttribute(Tag.Integer, name, this.GetUpTime(moment.Value));
	}

	/// <summary>
	/// Gets the names in a request's <c>requested-attributes</c>.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>The names, or <see langword="null"/> if the request didn't ask for any.</returns>
	private static List<string>? GetRequestedAttributes(IIppRequestMessage request)
	{
		List<string> names = request.OperationAttributes
			.Where(attribute => attribute.Name == "requested-attributes")
			.Select(attribute => IppAttributeLists.FormatValue(attribute.Value))
			.ToList();

		return names.Count > 0 ? names : null;
	}

	/// <summary>
	/// Keeps the attributes asked for: all of them when nothing was asked for, or <c>all</c> or the given group was;
	/// the <c>job-template</c> group's <c>-default</c>, <c>-supported</c> and <c>-ready</c> attributes when that was;
	/// and otherwise those named.
	/// </summary>
	/// <param name="attributes">The attributes, flat.</param>
	/// <param name="requested">The names asked for, or <see langword="null"/>.</param>
	/// <param name="defaultGroup">The group that means every attribute here, such as <c>printer-description</c>, or
	/// <see langword="null"/>.</param>
	/// <returns>The attributes kept, flat.</returns>
	private static List<IppAttribute> Select(List<IppAttribute> attributes, IReadOnlyList<string>? requested, string? defaultGroup)
	{
		if (requested is null || requested.Contains("all") || (defaultGroup is not null && requested.Contains(defaultGroup)))
		{
			return attributes;
		}

		bool wantsJobTemplate = requested.Contains("job-template");

		return IppAttributeLists.Group(attributes)
			.Where
			(
				entry => requested.Contains(entry[0].Name)
					|| (wantsJobTemplate && (entry[0].Name.EndsWith("-default", StringComparison.Ordinal)
						|| entry[0].Name.EndsWith("-supported", StringComparison.Ordinal)
						|| entry[0].Name.EndsWith("-ready", StringComparison.Ordinal)))
			)
			.SelectMany(entry => entry)
			.ToList();
	}

	/// <summary>
	/// Finds the job a request names, by <c>job-id</c> or by the number at the end of <c>job-uri</c>.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>The job, or <see langword="null"/> if there is none.</returns>
	private FakeJob? FindJob(IIppRequestMessage request)
	{
		string? jobUri = IppResponder.FindValue(request.OperationAttributes, "job-uri");
		string? idText = IppResponder.FindValue(request.OperationAttributes, "job-id")
			?? jobUri?[(jobUri.LastIndexOf('/') + 1)..];

		return int.TryParse(idText, out int id) ? this.jobs.FirstOrDefault(job => job.Id == id) : null;
	}

	/// <summary>
	/// Finds an attribute's first value as text.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <param name="name">The attribute's name.</param>
	/// <returns>The value, or <see langword="null"/> if absent.</returns>
	private static string? FindValue(IEnumerable<IppAttribute> attributes, string name)
	{
		foreach (IppAttribute attribute in attributes)
		{
			if (attribute.Name == name)
			{
				return IppAttributeLists.FormatValue(attribute.Value);
			}
		}

		return null;
	}

	/// <summary>
	/// Finds the tray in a <c>media-col</c> value as <see cref="IppAttributeLists"/> formats it.
	/// </summary>
	/// <returns>The pattern.</returns>
	[GeneratedRegex(@"media-source=([^ }]+)")]
	private static partial Regex MediaSourcePattern();
}
