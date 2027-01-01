namespace Latiprimere.Ipp;

/// <summary>
/// The IPP attributes Latiprimere requests from print systems (RFC 8011 and CUPS extensions).
/// </summary>
internal static class IppRequestedAttributes
{
	/// <summary>The printer's queue name.</summary>
	internal const string PrinterName = "printer-name";

	/// <summary>The URIs the printer accepts requests on.</summary>
	internal const string PrinterUriSupported = "printer-uri-supported";

	/// <summary>The security each of <see cref="PrinterUriSupported"/> uses, in the same order: <c>none</c> or <c>tls</c>.</summary>
	internal const string UriSecuritySupported = "uri-security-supported";

	/// <summary>
	/// The authentication each of <see cref="PrinterUriSupported"/> asks for, in the same order: <c>none</c>,
	/// <c>requesting-user-name</c>, <c>basic</c>, <c>digest</c>, <c>certificate</c> or <c>negotiate</c>.
	/// </summary>
	internal const string UriAuthenticationSupported = "uri-authentication-supported";

	/// <summary>The printer's human-readable description.</summary>
	internal const string PrinterInfo = "printer-info";

	/// <summary>The printer's location.</summary>
	internal const string PrinterLocation = "printer-location";

	/// <summary>The printer's make and model.</summary>
	internal const string PrinterMakeAndModel = "printer-make-and-model";

	/// <summary>The printer's state.</summary>
	internal const string PrinterState = "printer-state";

	/// <summary>Detail about the printer's state.</summary>
	internal const string PrinterStateMessage = "printer-state-message";

	/// <summary>The document formats the printer accepts.</summary>
	internal const string DocumentFormatSupported = "document-format-supported";

	/// <summary>The operations the printer supports, such as Validate-Job.</summary>
	internal const string OperationsSupported = "operations-supported";

	/// <summary>The printer's UUID, which IPP Everywhere printers also announce over DNS-SD.</summary>
	internal const string PrinterUuid = "printer-uuid";

	/// <summary>Paper sizes supported.</summary>
	internal const string MediaSupported = "media-supported";

	/// <summary>Default paper size.</summary>
	internal const string MediaDefault = "media-default";

	/// <summary>One- and two-sided modes supported.</summary>
	internal const string SidesSupported = "sides-supported";

	/// <summary>Default one- or two-sided mode.</summary>
	internal const string SidesDefault = "sides-default";

	/// <summary>Colour modes supported.</summary>
	internal const string PrintColorModeSupported = "print-color-mode-supported";

	/// <summary>Default colour mode.</summary>
	internal const string PrintColorModeDefault = "print-color-mode-default";

	/// <summary>Whether the printer can print in colour; older than <c>print-color-mode-supported</c>.</summary>
	internal const string ColorSupported = "color-supported";

	/// <summary>The range of copies a job can ask for.</summary>
	internal const string CopiesSupported = "copies-supported";

	/// <summary>Page orientations supported.</summary>
	internal const string OrientationRequestedSupported = "orientation-requested-supported";

	/// <summary>Paper sources (trays).</summary>
	internal const string MediaSourceSupported = "media-source-supported";

	/// <summary>The job's identifier.</summary>
	internal const string JobId = "job-id";

	/// <summary>The printer's own web page, usually where it is set up (RFC 8011).</summary>
	internal const string PrinterMoreInfo = "printer-more-info";

	/// <summary>A web page for the printer's supplies (PWG 5100.13).</summary>
	internal const string PrinterSupplyInfoUri = "printer-supply-info-uri";

	/// <summary>Pictures of the printer, as PNG, smallest first (PWG 5100.13).</summary>
	internal const string PrinterIcons = "printer-icons";

	/// <summary>The names of the parts of the printer's firmware (PWG 5100.13).</summary>
	internal const string PrinterFirmwareName = "printer-firmware-name";

	/// <summary>Their versions, in the same order (PWG 5100.13).</summary>
	internal const string PrinterFirmwareStringVersion = "printer-firmware-string-version";

	/// <summary>The ways the printer can make itself known to Identify-Printer (PWG 5100.13).</summary>
	internal const string IdentifyActionsSupported = "identify-actions-supported";

	/// <summary>The job's state.</summary>
	internal const string JobState = "job-state";

	/// <summary>Why the job is in its state, as keywords such as <c>job-canceled-at-device</c>.</summary>
	internal const string JobStateReasons = "job-state-reasons";

	/// <summary>Detail about the job's state.</summary>
	internal const string JobStateMessage = "job-state-message";

	/// <summary>
	/// The printer's state message when the job last changed: a CUPS extension, where CUPS says why it cancelled a job,
	/// as it gives no <see cref="JobStateMessage"/>.
	/// </summary>
	internal const string JobPrinterStateMessage = "job-printer-state-message";

	/// <summary>The URI of the printer or queue a job was submitted to.</summary>
	internal const string JobPrinterUri = "job-printer-uri";

	/// <summary>The number of impressions (page sides) printed so far.</summary>
	internal const string JobImpressionsCompleted = "job-impressions-completed";

	/// <summary>
	/// The sheets of paper a job has used so far (PWG 5100.7).
	/// </summary>
	internal const string JobMediaSheetsCompleted = "job-media-sheets-completed";

	/// <summary>
	/// The sides a job has printed so far, split into blank, colour and black, one-sided and two-sided (ADR 0084).
	/// </summary>
	internal const string JobImpressionsCompletedCol = "job-impressions-completed-col";

	/// <summary>The job's name.</summary>
	internal const string JobName = "job-name";

	/// <summary>The user who submitted the job.</summary>
	internal const string JobOriginatingUserName = "job-originating-user-name";

	/// <summary>When the job was submitted.</summary>
	internal const string DateTimeAtCreation = "date-time-at-creation";

	/// <summary>When the job finished.</summary>
	internal const string DateTimeAtCompleted = "date-time-at-completed";

	/// <summary>When the job finished, in seconds since the printer started.</summary>
	internal const string TimeAtCompleted = "time-at-completed";

	/// <summary>The job's priority, 1 to 100 (ADR 0077).</summary>
	internal const string JobPriority = "job-priority";

	/// <summary>The priority the printer gives the job, where it differs from the one asked for (PWG 5100.8).</summary>
	internal const string JobPriorityActual = "job-priority-actual";

	/// <summary>When the printer can hold a job until, such as <c>indefinite</c>, held until Release-Job.</summary>
	internal const string JobHoldUntilSupported = "job-hold-until-supported";

	/// <summary>How many priority levels the printer has; given only by printers that order jobs by priority.</summary>
	internal const string JobPrioritySupported = "job-priority-supported";

	/// <summary>The resolutions the printer prints at, for <see cref="PrintOptions.Resolution"/> (ADR 0083).</summary>
	internal const string PrinterResolutionSupported = "printer-resolution-supported";

	/// <summary>The numbers of pages the printer places on a sheet itself (ADR 0083).</summary>
	internal const string NumberUpSupported = "number-up-supported";

	/// <summary>
	/// The printer description attributes Latiprimere reads to build a <c>PrinterInfo</c>.
	/// </summary>
	internal static readonly string[] PrinterSummaryAttributes = new string[]
	{
		IppRequestedAttributes.PrinterName,
		IppRequestedAttributes.PrinterUriSupported,
		IppRequestedAttributes.PrinterInfo,
		IppRequestedAttributes.PrinterLocation,
		IppRequestedAttributes.PrinterMakeAndModel,
		IppRequestedAttributes.PrinterState,
		IppRequestedAttributes.PrinterStateMessage
	};

	/// <summary>
	/// The attributes Latiprimere reads from a network printer: the summary, plus the formats it accepts, because a
	/// printer (unlike CUPS) can't convert documents it doesn't support, and its UUID, to check that a remembered
	/// address still reaches the same printer.
	/// </summary>
	internal static readonly string[] NetworkPrinterAttributes = new string[]
	{
		IppRequestedAttributes.PrinterName,
		IppRequestedAttributes.PrinterUriSupported,
		IppRequestedAttributes.PrinterInfo,
		IppRequestedAttributes.PrinterLocation,
		IppRequestedAttributes.PrinterMakeAndModel,
		IppRequestedAttributes.PrinterState,
		IppRequestedAttributes.PrinterStateMessage,
		IppRequestedAttributes.DocumentFormatSupported,
		IppRequestedAttributes.PrinterUuid,
		IppRequestedAttributes.OperationsSupported,
		IppRequestedAttributes.UriSecuritySupported,
		IppRequestedAttributes.UriAuthenticationSupported
	};

	/// <summary>Whether the printer makes booklets: <c>booklet</c> or <c>signature</c> among its values (ADR 0084).</summary>
	internal const string ImpositionTemplateSupported = "imposition-template-supported";

	/// <summary>
	/// The attributes read for <see cref="IPrinter.GetCapabilitiesAsync"/>.
	/// </summary>
	internal static readonly string[] CapabilityAttributes = new string[]
	{
		IppRequestedAttributes.MediaSupported,
		IppRequestedAttributes.MediaDefault,
		IppRequestedAttributes.SidesSupported,
		IppRequestedAttributes.SidesDefault,
		IppRequestedAttributes.PrintColorModeSupported,
		IppRequestedAttributes.PrintColorModeDefault,
		IppRequestedAttributes.ColorSupported,
		IppRequestedAttributes.CopiesSupported,
		IppRequestedAttributes.OrientationRequestedSupported,
		IppRequestedAttributes.MediaSourceSupported,
		"media-type-supported",
		"output-bin-supported",
		"print-quality-supported",
		"print-quality-default",
		"finishings-supported",
		"page-ranges-supported",
		IppRequestedAttributes.PrinterResolutionSupported,
		"printer-resolution-default",
		IppRequestedAttributes.NumberUpSupported,
		IppRequestedAttributes.OperationsSupported,
		IppRequestedAttributes.JobHoldUntilSupported,
		IppRequestedAttributes.JobPrioritySupported,

		// A PIN, accounting, banner pages, what the pages hold and booklets, read from this answer too (ADR 0084)
		Mapping.IppOfficeSettings.JobPasswordSupported,
		Mapping.IppOfficeSettings.JobAccountIdSupported,
		Mapping.IppOfficeSettings.JobAccountingUserIdSupported,
		Mapping.IppOfficeSettings.JobSheetsSupported,
		Mapping.IppOfficeSettings.PrintContentOptimizeSupported,
		IppRequestedAttributes.ImpositionTemplateSupported
	};

	/// <summary>
	/// The attributes read before a job that sets a resolution, or more than one page per sheet, is sent, to refuse a
	/// resolution the printer doesn't list and to know whether it places the pages itself (ADR 0083).
	/// </summary>
	internal static readonly string[] SheetAttributes = new string[]
	{
		IppRequestedAttributes.PrinterResolutionSupported,
		IppRequestedAttributes.NumberUpSupported,
		IppRequestedAttributes.ImpositionTemplateSupported,
		IppRequestedAttributes.SidesSupported
	};

	/// <summary>
	/// The attributes read before a job that is held or given a priority is sent, to refuse it if the printer can't
	/// do as asked (ADR 0077).
	/// </summary>
	internal static readonly string[] JobControlAttributes = new string[]
	{
		IppRequestedAttributes.OperationsSupported,
		IppRequestedAttributes.JobHoldUntilSupported,
		IppRequestedAttributes.JobPrioritySupported,
		Mapping.IppOfficeSettings.JobPasswordSupported,
		Mapping.IppOfficeSettings.JobAccountIdSupported,
		Mapping.IppOfficeSettings.JobAccountingUserIdSupported,
		Mapping.IppOfficeSettings.JobSheetsSupported,
		Mapping.IppOfficeSettings.PrintContentOptimizeSupported,
		IppRequestedAttributes.ImpositionTemplateSupported
	};

	/// <summary>
	/// The attributes read for <see cref="PrinterCapabilities.PrintableAreas"/>, as a borderless job is checked and
	/// as a document laid out here is placed: in a request of their own, allowed a larger answer, as
	/// <c>media-col-database</c> can run past SharpIppNext's limit on attributes (ADR 0061). With
	/// <c>media-supported</c>, so <see cref="IPrinter.GetPrintableAreaAsync"/> answers from this request alone.
	/// </summary>
	internal static readonly string[] PrintableAreaAttributes = new string[]
	{
		"media-col-database",
		"media-top-margin-supported",
		"media-bottom-margin-supported",
		"media-left-margin-supported",
		"media-right-margin-supported",
		"media-supported"
	};

	/// <summary>
	/// The attributes read for the printer's general margins, when its <c>media-col-database</c> can't be read
	/// (ADR 0061).
	/// </summary>
	internal static readonly string[] MarginsSupportedAttributes = new string[]
	{
		"media-top-margin-supported",
		"media-bottom-margin-supported",
		"media-left-margin-supported",
		"media-right-margin-supported",
		"media-supported"
	};

	/// <summary>
	/// The attributes read for <see cref="IPrinter.GetDetailsAsync"/>, in their raw form, as SharpIppNext models only
	/// <c>printer-more-info</c> of them (ADR 0059).
	/// </summary>
	internal static readonly string[] DetailAttributes = new string[]
	{
		IppRequestedAttributes.PrinterMoreInfo,
		IppRequestedAttributes.PrinterSupplyInfoUri,
		IppRequestedAttributes.PrinterIcons,
		IppRequestedAttributes.PrinterFirmwareName,
		IppRequestedAttributes.PrinterFirmwareStringVersion,
		IppRequestedAttributes.IdentifyActionsSupported
	};

	/// <summary>
	/// The attributes read for <see cref="PrinterCapabilities.VendorOptions"/>: every job template attribute, through
	/// the group keyword, and the list of attributes a job may set (ADR 0032). The label settings SharpIppNext doesn't
	/// model are named too, read from the same answer, as a printer may leave one out of the group (ADR 0084).
	/// </summary>
	internal static readonly string[] VendorOptionAttributes = new string[]
	{
		"job-template",
		"job-creation-attributes-supported",
		Mapping.IppOfficeSettings.PrinterType, // Read raw here, as typed attributes can't carry it (S-03 of the ADR 0084 audit)
		Mapping.IppLabelSettings.PrintDarknessSupported,
		Mapping.IppLabelSettings.PrintSpeedSupported,
		Mapping.IppLabelSettings.MediaTrackingSupported
	};

	/// <summary>
	/// The job attributes Latiprimere reads to build a <c>PrintJobStatus</c>.
	/// </summary>
	internal static readonly string[] JobStatusAttributes = new string[]
	{
		IppRequestedAttributes.JobId,
		IppRequestedAttributes.JobState,
		IppRequestedAttributes.JobStateReasons,
		IppRequestedAttributes.JobStateMessage,
		IppRequestedAttributes.JobPrinterStateMessage,
		IppRequestedAttributes.JobImpressionsCompleted,
		IppRequestedAttributes.JobMediaSheetsCompleted,
		IppRequestedAttributes.JobImpressionsCompletedCol,
		IppRequestedAttributes.TimeAtCompleted
	};

	/// <summary>
	/// The job attributes Latiprimere reads to list a printer's jobs: a status's, and the job's name, user and times
	/// (ADR 0070).
	/// </summary>
	internal static readonly string[] JobListingAttributes = new string[]
	{
		IppRequestedAttributes.JobId,
		IppRequestedAttributes.JobState,
		IppRequestedAttributes.JobStateReasons,
		IppRequestedAttributes.JobStateMessage,
		IppRequestedAttributes.JobPrinterStateMessage,
		IppRequestedAttributes.JobImpressionsCompleted,
		IppRequestedAttributes.JobMediaSheetsCompleted,
		IppRequestedAttributes.JobImpressionsCompletedCol,
		IppRequestedAttributes.JobName,
		IppRequestedAttributes.JobOriginatingUserName,
		IppRequestedAttributes.DateTimeAtCreation,
		IppRequestedAttributes.DateTimeAtCompleted,
		IppRequestedAttributes.TimeAtCompleted,
		IppRequestedAttributes.JobPriority,
		IppRequestedAttributes.JobPriorityActual
	};

	/// <summary>
	/// The job attributes Latiprimere reads to find a job by its ID: whether it exists, and which printer it is on.
	/// </summary>
	internal static readonly string[] JobLookupAttributes = new string[]
	{
		IppRequestedAttributes.JobId,
		IppRequestedAttributes.JobState,
		IppRequestedAttributes.JobPrinterUri
	};
}
