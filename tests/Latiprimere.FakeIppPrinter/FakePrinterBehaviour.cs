namespace Latiprimere.FakeIppPrinter;

/// <summary>
/// What the fake printer does while it runs. Every property can be changed at any time, and applies from the next
/// request on.
/// </summary>
public sealed class FakePrinterBehaviour
{
	/// <summary>
	/// Gets or sets how many of the next Print-Job requests are turned away with <c>server-error-busy</c>. Each one
	/// turned away counts down by one.
	/// </summary>
	public int BusyPrintJobs { get; set; }

	/// <summary>
	/// Gets or sets the OAuth access token every request must carry, or <see langword="null"/>, the default, to ask for
	/// none. Changing it makes the old one count as expired. While it is set, the printer says <c>oauth</c> in
	/// <c>uri-authentication-supported</c>, and it takes the place of any password or Kerberos (ADR 0094).
	/// </summary>
	public string? AcceptedAccessToken { get; set; }

	/// <summary>
	/// Gets or sets how long the printer waits before answering each request.
	/// </summary>
	public TimeSpan ResponseDelay { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether the printer closes the connection, without answering, after receiving
	/// a Print-Job request.
	/// </summary>
	public bool DropConnectionOnPrintJob { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether the printer stops reading a Print-Job request once it has read the IPP
	/// header, keeping the connection open without answering, as a printer that jams or hangs partway through a job
	/// does. The client's writes stop finishing once the network's buffers are full. Such requests aren't recorded;
	/// <see cref="FakePrinter.StalledPrintJobs"/> counts them.
	/// </summary>
	public bool StallPrintJobUpload { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether the printer is stopped. Jobs it accepts wait until it starts again.
	/// </summary>
	public bool IsStopped { get; set; }

	/// <summary>
	/// Gets or sets the <c>printer-state-reasons</c> keyword while the printer is stopped, such as
	/// <c>media-empty-error</c>.
	/// </summary>
	public string StoppedReason { get; set; } = "paused";

	/// <summary>
	/// Gets or sets the <c>printer-state-message</c>, or <see langword="null"/> for none.
	/// </summary>
	public string? StateMessage { get; set; }

	/// <summary>
	/// Gets or sets the supplies reported in <c>printer-supply</c>, in place of any the profile has; none to report
	/// the profile's (ADR 0066). Replace the list to change a level.
	/// </summary>
	public IReadOnlyList<FakePrinterSupply> Supplies { get; set; } = [];

	/// <summary>
	/// Gets or sets how long each job stays processing before it ends. Jobs print one at a time, so the others wait:
	/// the one with the highest priority starts next, the earliest of those first.
	/// </summary>
	public TimeSpan ProcessingTime { get; set; }

	/// <summary>
	/// Gets or sets how jobs end.
	/// </summary>
	public FakeJobOutcome JobOutcome { get; set; } = FakeJobOutcome.Completed;

	/// <summary>
	/// Gets or sets the <c>job-state-message</c> a job has once it ends, such as <c>Paper jam</c>.
	/// </summary>
	public string? JobOutcomeMessage { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether Print-Job and Validate-Job are checked against the profile's
	/// <c>*-supported</c> attributes, as a printer would, and refused with
	/// <c>client-error-attributes-or-values-not-supported</c> or <c>client-error-document-format-not-supported</c>.
	/// </summary>
	public bool ValidateJobs { get; set; } = true;

	/// <summary>
	/// Gets or sets a value indicating whether the printer holds, releases and restarts jobs and changes their
	/// priority (ADR 0077): it lists Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes, and
	/// <c>job-hold-until-supported</c> with <c>indefinite</c>. Turned off, it lists none of them and refuses them with
	/// <c>server-error-operation-not-supported</c>, and, as a printer that doesn't know <c>job-hold-until</c> does, it
	/// ignores that attribute: a job sent with it prints at once, answered with
	/// <c>successful-ok-ignored-or-substituted-attributes</c>. Its <c>job-priority-supported</c> is the profile's.
	/// </summary>
	public bool SupportsJobControl { get; set; } = true;

	/// <summary>
	/// Gets or sets a value indicating whether the printer, while <see cref="SupportsJobControl"/> is on, can hold a
	/// job already queued and release a held one. Turned off, it still lists <c>job-hold-until-supported</c> and holds
	/// a job sent with <c>job-hold-until=indefinite</c>, but lists neither Hold-Job nor Release-Job and refuses both,
	/// so such a job stays held until it's cancelled (ADR 0077).
	/// </summary>
	public bool SupportsReleasingJobs { get; set; } = true;

	/// <summary>
	/// Gets or sets a value indicating whether the printer takes several documents in a job (ADR 0087): it lists
	/// Create-Job, Send-Document and Close-Job, says <c>multiple-document-jobs-supported</c> is true, and prints a
	/// created job once its last document has come or Close-Job says there are no more. A job left waiting longer than
	/// <see cref="MultipleOperationTimeOut"/> is aborted. Off, as most network printers are, it says false and refuses
	/// all three with <c>server-error-operation-not-supported</c>.
	/// </summary>
	public bool SupportsMultipleDocuments { get; set; }

	/// <summary>
	/// Gets or sets how long a job made by Create-Job may wait for its next document, as <c>multiple-operation-time-out</c>
	/// lists it, before the printer gives up on it and aborts it (<c>multiple-operation-time-out-action</c>
	/// <c>abort-job</c>). A minute by default, as ippeveprinter's.
	/// </summary>
	public TimeSpan MultipleOperationTimeOut { get; set; } = TimeSpan.FromMinutes(1);
}
