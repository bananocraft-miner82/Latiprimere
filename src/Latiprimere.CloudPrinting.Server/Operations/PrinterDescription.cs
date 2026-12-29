using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.CloudPrinting.Server.Resources;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;
using IppPrinterState = SharpIpp.Protocol.Models.PrinterState;

namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// Describes one of the cloud's printers in IPP's attributes: what its office says of it, but for what is different
/// because jobs wait here.
/// </summary>
internal static class PrinterDescription
{
	private const string OfflineReason = "offline-report";
	private const string SettingsWin = "pdl-override-supported";

	// What the application and clients can ask here; the printer's own operations are its office's business
	private static readonly IppOperation[] ApplicationOperations =
	[
		IppOperation.PrintJob,
		IppOperation.ValidateJob,
		IppOperation.CancelJob,
		IppOperation.GetJobAttributes,
		IppOperation.GetJobs,
		IppOperation.GetPrinterAttributes
	];

	private static readonly IppOperation[] OfficeOperations =
	[
		IppOperation.GetJobAttributes,
		IppOperation.GetJobs,
		IppOperation.GetPrinterAttributes,
		IppOperation.CreatePrinterSubscriptions,
		IppOperation.RenewSubscription,
		IppOperation.CancelSubscription,
		IppOperation.GetNotifications,
		IppOperation.AcknowledgeDocument,
		IppOperation.AcknowledgeIdentifyPrinter,
		IppOperation.AcknowledgeJob,
		IppOperation.FetchDocument,
		IppOperation.FetchJob,
		IppOperation.UpdateActiveJobs,
		IppOperation.DeregisterOutputDevice,
		IppOperation.UpdateDocumentStatus,
		IppOperation.UpdateJobStatus,
		IppOperation.UpdateOutputDeviceAttributes
	];

	// Said here instead of by the office, or not possible for a job that waits here
	private static readonly HashSet<string> Replaced = new HashSet<string>(StringComparer.Ordinal)
	{
		"attributes-charset",
		"attributes-natural-language",
		"charset-configured",
		"charset-supported",
		"compression-supported",
		"compression-default",
		"document-password-supported",
		"generated-natural-language-supported",
		"ipp-features-supported",
		"ipp-versions-supported",
		"multiple-document-jobs-supported",
		"multiple-operation-time-out",
		"multiple-operation-time-out-action",
		"natural-language-configured",
		"operations-supported",
		"pages-per-minute-actual",
		"printer-current-time",
		"printer-is-accepting-jobs",
		"printer-name",
		"printer-state-change-date-time",
		"printer-state-change-time",
		"printer-up-time",
		"queued-job-count",
		"uri-authentication-supported",
		"uri-security-supported",
		"which-jobs-supported"
	};

	private static readonly string[] ReplacedPrefixes =
	[
		"identify-actions",
		"job-hold-until",
		"job-delay-output-until",
		"job-password",
		"job-priority",
		"notify-",
		"oauth-",
		"output-device-",
		"reference-uri-schemes",
		"xri-"
	];

	private static readonly string[] TemplateSuffixes = ["-default", "-supported", "-ready", "-database"];

	/// <summary>
	/// Describes a printer to the application or a client.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="isConnected">Whether its office has been heard from lately.</param>
	/// <param name="queuedJobs">How many unfinished jobs it has.</param>
	/// <param name="printerUri">Its address, as the application or client reaches it.</param>
	/// <param name="authentication">How whoever asks signed in.</param>
	/// <param name="now">The time.</param>
	/// <returns>The attributes.</returns>
	internal static IppAttributeSet DescribeToApplication(CloudPrinter printer, bool isConnected, int queuedJobs, string printerUri, string authentication, DateTimeOffset now)
	{
		IppAttributeSet set = PrinterDescription.CreateCommon($"{printer.OfficeId}/{printer.Name}", printerUri, authentication, queuedJobs, now);
		PrinterDescription.AddOperations(set, PrinterDescription.ApplicationOperations);

		// An address in the office is of no use here, and says how its network is made
		IppAttributeSet said = printer.Attributes
			.Where(name => !PrinterDescription.IsReplaced(name) && (name == "printer-uuid" || !printer.Attributes.HasTag(name, Tag.Uri)))
			.WhereText("job-creation-attributes-supported", name => !PrinterDescription.IsReplaced(name) && name != "document-password");

		foreach (string name in said.Names.Where(name => name is not ("printer-state" or "printer-state-reasons" or "printer-state-message")))
		{
			set.Copy(said, name);
		}

		// Every printer must say whether its settings win over the document's own (RFC 8011, 5.4.28)
		if (!set.Has(PrinterDescription.SettingsWin))
		{
			set.Add(Tag.Keyword, PrinterDescription.SettingsWin, "not-attempted");
		}

		if (!isConnected)
		{
			return set
				.Add(Tag.Enum, "printer-state", (int)IppPrinterState.Stopped)
				.Add(Tag.Keyword, "printer-state-reasons", PrinterDescription.OfflineReason)
				.Add(Tag.TextWithoutLanguage, "printer-state-message", ExceptionMessages.OfficeNotConnected);
		}

		if (said.Has("printer-state"))
		{
			return set.Copy(said, "printer-state").Copy(said, "printer-state-reasons").Copy(said, "printer-state-message");
		}

		return set.Add(Tag.Enum, "printer-state", (int)IppPrinterState.Idle).Add(Tag.Keyword, "printer-state-reasons", "none");
	}

	/// <summary>
	/// Describes a printer to its office, which may not have shared it yet.
	/// </summary>
	/// <param name="name">The printer's name.</param>
	/// <param name="printer">The printer, or <see langword="null"/> if it isn't stored.</param>
	/// <param name="queuedJobs">How many unfinished jobs it has.</param>
	/// <param name="printerUri">Its address, as the office reaches it.</param>
	/// <param name="now">The time.</param>
	/// <returns>The attributes.</returns>
	internal static IppAttributeSet DescribeToOffice(string name, CloudPrinter? printer, int queuedJobs, string printerUri, DateTimeOffset now)
	{
		IppAttributeSet set = PrinterDescription.CreateCommon(name, printerUri, "none", queuedJobs, now)
			.Add(Tag.Keyword, "ipp-features-supported", "infrastructure-printer")
			.Add(Tag.Keyword, "which-jobs-supported", "completed")
			.Add(Tag.Keyword, "which-jobs-supported", "not-completed")
			.Add(Tag.Keyword, "which-jobs-supported", "all")
			.Add(Tag.Keyword, "which-jobs-supported", "fetchable")
			.Add(Tag.Keyword, "notify-pull-method-supported", "ippget")
			.Add(Tag.Keyword, "notify-events-supported", "job-fetchable")
			.Add(Tag.Keyword, "notify-events-supported", "job-state-changed")
			.Add(Tag.Keyword, "notify-events-default", "job-fetchable")
			.Add(Tag.Integer, "notify-lease-duration-default", 0)
			.Add(Tag.Integer, "notify-lease-duration-supported", 0);

		PrinterDescription.AddOperations(set, PrinterDescription.OfficeOperations);

		if (printer is { IsShared: true })
		{
			foreach (string said in printer.Attributes.Names.Where(said => !set.Has(said) && !PrinterDescription.IsReplaced(said)))
			{
				set.Copy(printer.Attributes, said);
			}

			set.Add(Tag.Uri, "output-device-uuid-supported", printer.DeviceId);
		}

		return set.Has("printer-state")
			? set
			: set.Add(Tag.Enum, "printer-state", (int)IppPrinterState.Idle).Add(Tag.Keyword, "printer-state-reasons", "none");
	}

	/// <summary>
	/// Checks whether an attribute belongs to IPP's group <c>job-template</c>: what a job can be set to.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>Whether it does.</returns>
	internal static bool IsTemplate(string name)
	{
		return PrinterDescription.TemplateSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.Ordinal))
			&& !name.StartsWith("printer-", StringComparison.Ordinal)
			&& !name.StartsWith("document-format", StringComparison.Ordinal)
			&& !PrinterDescription.IsReplaced(name);
	}

	/// <summary>
	/// Creates what is said of every printer.
	/// </summary>
	/// <param name="name">The printer's name.</param>
	/// <param name="printerUri">Its address.</param>
	/// <param name="authentication">How whoever asks signed in.</param>
	/// <param name="queuedJobs">How many unfinished jobs it has.</param>
	/// <param name="now">The time.</param>
	/// <returns>The attributes.</returns>
	private static IppAttributeSet CreateCommon(string name, string printerUri, string authentication, int queuedJobs, DateTimeOffset now)
	{
		return new IppAttributeSet()
			.Add(Tag.Uri, "printer-uri-supported", printerUri)
			.Add(Tag.Keyword, "uri-security-supported", printerUri.StartsWith("ipps:", StringComparison.Ordinal) ? "tls" : "none")
			.Add(Tag.Keyword, "uri-authentication-supported", authentication)
			.Add(Tag.NameWithoutLanguage, "printer-name", name)
			.Add("printer-is-accepting-jobs", true)
			.Add(Tag.Integer, "queued-job-count", queuedJobs)
			.Add(Tag.Integer, "printer-up-time", IppTime.ToSeconds(now))
			.Add("printer-current-time", now)
			.Add(Tag.Charset, "charset-configured", "utf-8")
			.Add(Tag.Charset, "charset-supported", "utf-8")
			.Add(Tag.NaturalLanguage, "natural-language-configured", "en")
			.Add(Tag.NaturalLanguage, "generated-natural-language-supported", "en")
			.Add(Tag.Keyword, "compression-supported", "none")
			.Add("multiple-document-jobs-supported", false)
			.Add(Tag.Keyword, "ipp-versions-supported", "1.1")
			.Add(Tag.Keyword, "ipp-versions-supported", "2.0");
	}

	/// <summary>
	/// Adds the operations that are possible.
	/// </summary>
	/// <param name="set">Where to add them.</param>
	/// <param name="operations">The operations.</param>
	private static void AddOperations(IppAttributeSet set, IEnumerable<IppOperation> operations)
	{
		foreach (IppOperation operation in operations)
		{
			set.Add(Tag.Enum, "operations-supported", (int)operation);
		}
	}

	/// <summary>
	/// Checks whether what an office says of an attribute isn't passed on.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <returns>Whether it isn't.</returns>
	private static bool IsReplaced(string name)
	{
		return PrinterDescription.Replaced.Contains(name)
			|| PrinterDescription.ReplacedPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
	}
}
