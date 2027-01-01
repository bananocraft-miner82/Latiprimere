using System.Globalization;
using Latiprimere.Ipp.Documents;
using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Raster;
using Latiprimere.Ipp.Resources;
using Latiprimere.Rendering;
using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using SharpIpp.Protocol.Models;
using IppDocumentFormat = SharpIpp.Protocol.Models.DocumentFormat;

namespace Latiprimere.Ipp;

/// <summary>
/// A printer reached over IPP, either a CUPS queue or a network printer.
/// </summary>
internal sealed class IppPrinter : IPrinter
{
	private static readonly string[] MediaDefaultAttributes = ["media-default"]; // Asked for an image's paper
	private static readonly string[] SidesDefaultAttributes = ["sides-default"]; // Asked for a job of several documents
	private static readonly string[] MultipleDocumentAttributes =
		[IppRequestedAttributes.OperationsSupported, "multiple-document-jobs-supported"]; // Asked for raw documents
	private static readonly string[] PasswordAttributes = [DocumentPasswordSupported]; // Asked for a PDF's password
	private const string DocumentPasswordSupported = "document-password-supported"; // Longest password, in octets
	private const string DocumentPassword = "document-password";  // The operation attribute carrying it (PWG 5100.13)
	private static readonly TimeSpan DefaultPaperLifetime = TimeSpan.FromMinutes(5); // How long it is kept
	private static readonly TimeSpan JobControlLifetime = TimeSpan.FromMinutes(5);   // How long that is kept
	private const int MaxIdentifyMessageBytes = 127;              // IPP's message is text(127)
	private const string FitToPage = "fit-to-page";               // CUPS's own option that shrinks a page to its paper
	private const string CupsName = "CUPS";                       // The print systems, as the test page names them
	private const string NetworkName = "Network printer over IPP";

	private readonly Lock defaultPaperLock = new Lock();          // Guards the two fields below
	private MediaSize? defaultPaper;                              // The printer's default paper, once read
	private long defaultPaperReadAt;                              // When, from the context's clock
	private readonly Lock paperMarginsLock = new Lock();          // Guards the two fields below
	private PrinterDescriptionAttributes? paperMargins;           // The printer's margins for its papers, once read
	private long paperMarginsReadAt;                              // When, from the context's clock
	private readonly Lock jobControlLock = new Lock();            // Guards the two fields below
	private PrinterDescriptionAttributes? jobControl;             // What it lists for holds and priorities, once read
	private long jobControlReadAt;                                // When, from the context's clock
	private readonly Lock sheetLock = new Lock();                 // Guards the two fields below
	private PrinterDescriptionAttributes? sheetAttributes;        // Its resolutions and pages per sheet, once read
	private long sheetAttributesReadAt;                           // When, from the context's clock
	private readonly Lock officeLock = new Lock();                // Guards the two fields below
	private IppOfficeSettings? officeSettings;                    // What it lists for a PIN, accounts and banners, once read
	private long officeSettingsReadAt;                            // When, from the context's clock

	private readonly IppPrintContext context;                     // Client and settings shared with the print system
	private readonly Uri printerUri;                              // The printer's IPP URI
	private readonly IReadOnlyCollection<string>? supportedFormats; // MIME types it accepts; null when not checked
	private ListedKeywords? colorModes;                             // print-color-mode-supported, once read
	private ListedKeywords? orientations;                           // orientation-requested-supported, once read
	private readonly bool supportsValidateJob;                    // Whether it lists Validate-Job among its operations
	private readonly IReadOnlyCollection<IppOperation>? supportedOperations; // Its operations, when read; else null
	private bool refusesVendorOptions;                            // Whether it refused the vendor option request

	/// <summary>
	/// Initialises a new instance of the <see cref="IppPrinter"/> class.
	/// </summary>
	/// <param name="context">The client and settings shared with the print system.</param>
	/// <param name="printerUri">The printer's IPP URI.</param>
	/// <param name="info">Information about the printer.</param>
	/// <param name="supportedFormats">
	/// The MIME types the printer accepts, to reject unsupported documents before sending them; or
	/// <see langword="null"/> to leave that to the print system, as CUPS converts most formats itself.
	/// </param>
	/// <param name="supportedOperations">The operations the printer lists, or <see langword="null"/> when not read;
	/// Validate-Job is sent only to a printer that lists it.</param>
	public IppPrinter
	(
		IppPrintContext                    context,
		Uri                                printerUri,
		PrinterInfo                        info,
		IReadOnlyCollection<string>?       supportedFormats = null,
		IReadOnlyCollection<IppOperation>? supportedOperations = null
	)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(printerUri);
		ArgumentNullException.ThrowIfNull(info);

		this.context = context;
		this.printerUri = printerUri;
		this.Info = info;
		this.supportedFormats = supportedFormats;
		this.supportsValidateJob = supportedOperations?.Contains(IppOperation.ValidateJob) == true;
		this.supportedOperations = supportedOperations;
	}

	/// <inheritdoc/>
	public PrinterInfo Info { get; }

	/// <inheritdoc/>
	/// <remarks>
	/// Every setting: <see cref="PrintOptions.Hold"/> and <see cref="PrintOptions.Priority"/> too, which the printer is
	/// asked about before a job that sets them is sent, and refused if it can't (ADR 0077). A file is refused by the
	/// printer itself, with its own reason.
	/// </remarks>
	public PrintOptionKinds AppliedOptions
	{
		get
		{
			return PrintOptionKinds.JobName
					| PrintOptionKinds.Copies
					| PrintOptionKinds.Duplex
					| PrintOptionKinds.Orientation
					| PrintOptionKinds.MediaSize
					| PrintOptionKinds.ColorMode
					| PrintOptionKinds.Scaling
					| PrintOptionKinds.InputTray
					| PrintOptionKinds.VendorOptions
					| PrintOptionKinds.OutputFile
					| PrintOptionKinds.PageRanges
					| PrintOptionKinds.Collate
					| PrintOptionKinds.Quality
					| PrintOptionKinds.Finishings
					| PrintOptionKinds.OutputBin
					| PrintOptionKinds.MediaType
					| PrintOptionKinds.Borderless
					| PrintOptionKinds.Hold
					| PrintOptionKinds.Priority
					| PrintOptionKinds.Resolution
					| PrintOptionKinds.PagesPerSheet
					| IppOfficeSettings.AppliedOptions;
		}
	}

	/// <summary>
	/// Gets the printer's IPP URI.
	/// </summary>
	internal Uri PrinterUri
	{
		get
		{
			return this.printerUri;
		}
	}

	/// <summary>
	/// Gets what goes before the IPP <c>job-id</c> in this printer's job IDs: empty, unless the printer is reached
	/// on behalf of another print system whose own job IDs are numbers too, as a Windows queue's is (ADR 0040).
	/// </summary>
	internal string JobIdPrefix { get; init; } = string.Empty;

	/// <summary>
	/// Gets the printer's <c>print-color-mode-supported</c>, when its caller has read it already, as a Windows queue's
	/// route has; <see langword="null"/> to read it when a job needs it (ADR 0067).
	/// </summary>
	internal IReadOnlyCollection<string>? ColorModesSupported
	{
		get
		{
			return this.colorModes?.Keywords;
		}

		init
		{
			this.colorModes = new ListedKeywords(value);
		}
	}

	/// <summary>
	/// Gets what the printer says it asks for at <c>printerUri</c>, read with its attributes, so a refusal for
	/// authentication can say what it wants; or <see langword="null"/> when not known.
	/// </summary>
	internal PrinterUriRequirements? UriRequirements { get; init; }

	/// <inheritdoc/>
	public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(options);

		return this.SubmitCheckedAsync(content, options, null, cancellationToken);
	}

	/// <summary>
	/// Checks a job's options against what the printer takes, then submits it.
	/// </summary>
	/// <param name="content">The document; for documents sent one by one, all of them one after another, whose
	/// format the job has.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="separateDocuments">Documents of raw data to send one by one, by Create-Job and Send-Document, in
	/// place of the content's one Print-Job; or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to cancel the submission.</param>
	/// <returns>The job.</returns>
	private async Task<IPrintJob> SubmitCheckedAsync
	(
		PrintContent                 content,
		PrintOptions                 options,
		IReadOnlyList<PrintContent>? separateDocuments,
		CancellationToken            cancellationToken
	)
	{
		// A booklet is two-sided on the short edge, its copies whole booklets; what would undo it is refused before
		// anything is asked (ADR 0084)
		BookletRules.Check(options, content.Format);
		options = BookletRules.WithBookletSides(options);

		// A borderless job is checked once, here, and goes with its paper, as media-col needs a size (ADR 0061)
		if (options.Borderless)
		{
			options = await this.PrepareBorderlessAsync(options, cancellationToken).ConfigureAwait(false);
		}

		// A held job a printer ignored the hold of would print at once, so it is checked first, whether the hold is
		// asked for by Hold or by the ipp:job-hold-until vendor option (ADR 0077)
		if (options.Hold || options.Priority is not null || IppPrinter.FindVendorHold(options, this.context.VendorOptionPrefixes) is not null)
		{
			await this.CheckHoldAndPriorityAsync(options, cancellationToken).ConfigureAwait(false);
		}

		// So is a PIN, an account or banner pages the printer would ignore: the job would print at once, for anyone to
		// collect, or be charged to no one (ADR 0084)
		if (IppOfficeSettings.AnySet(options))
		{
			IppOfficeSettings office = await this.ReadOfficeSettingsAsync(cancellationToken).ConfigureAwait(false);

			if (office.FindRefusal(options, IppPrinter.WithoutCredentials(this.printerUri)) is { } refusal)
			{
				throw refusal;
			}
		}

		return await this.SubmitCoreAsync(content, options, cancellationToken, separateDocuments).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Documents other than raw data are combined into one PDF, with blank pages so each starts on a new sheet, then
	/// sent as one PDF is: CUPS copies and staples each document of a job on its own, and most printers take one document
	/// a job (ADR 0087). Images and text are laid out here, on the printer's paper, first. Raw data goes by Create-Job and
	/// a Send-Document for each where the printer says it takes several documents in a job and one copy is asked for,
	/// and otherwise in one upload, so that copies are whole sets.
	/// </remarks>
	public async Task<IPrintJob> SubmitAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		MultipleDocumentJob.Check(documents, options);

		if (documents.Count == 1)
		{
			return await this.SubmitAsync(documents[0], options, cancellationToken).ConfigureAwait(false);
		}

		if (MultipleDocumentJob.IsRawData(documents))
		{
			return await this.SubmitRawDocumentsAsync(documents, options, cancellationToken).ConfigureAwait(false);
		}

		IPdfCombiner combiner = MultipleDocumentJob.FindCombiner(this.context.Combiner, this.Info.Id);
		bool isTwoSided = await this.IsTwoSidedAsync(options, cancellationToken).ConfigureAwait(false);

		using MemoryStream combined = await MultipleDocumentJob
			.CombineAsync(documents, combiner, MultipleDocumentJob.ToPageMultiple(options, isTwoSided), (document, token) => this.LayOutAsPdfAsync(document, options, token), cancellationToken)
			.ConfigureAwait(false);

		IppLog.PrintingDocumentsCombined(this.context.Logger, this.printerUri, documents.Count);

		return await this.SubmitAsync(PrintContent.FromPdf(combined), options, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Submits several documents of raw data as one job: by Create-Job and a Send-Document for each where the printer
	/// says it takes several documents in a job and one copy is asked for; otherwise one after another in one upload,
	/// as CUPS gives a raw queue's backend a job's documents, so that copies are whole sets (ADR 0087).
	/// </summary>
	/// <param name="documents">The documents, every one raw data.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="cancellationToken">A token to cancel the submission.</param>
	/// <returns>The job.</returns>
	private async Task<IPrintJob> SubmitRawDocumentsAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		// Copies are whole sets (ADR 0087), which only one document gives everywhere: sent separately, CUPS prints each
		// document's copies together (A A B B), whatever multiple-document-handling or collate the job asks for
		bool sendSeparately = options.Copies == 1 && await this.TakesSeveralDocumentsAsync(cancellationToken).ConfigureAwait(false);
		ConcatenatedStream joined = new ConcatenatedStream(documents.Select(document => document.Content).ToList());

		await using (joined.ConfigureAwait(false))
		{
			return await this
				.SubmitCheckedAsync(PrintContent.FromRaw(joined), options, sendSeparately ? documents : null, cancellationToken)
				.ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Tells whether the printer takes several documents in a job: it lists Create-Job and Send-Document, and says
	/// <c>multiple-document-jobs-supported</c> is true.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>True if it does; false where it doesn't, or where it doesn't say.</returns>
	private async Task<bool> TakesSeveralDocumentsAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<IppAttribute>? attributes = await IppPrinterQueries
			.GetAttributeListAsync(this.context, this.printerUri, IppPrinter.MultipleDocumentAttributes, cancellationToken)
			.ConfigureAwait(false);

		if (attributes is null)
		{
			return false;
		}

		Dictionary<string, List<IppAttribute>> byName = IppVendorOptionMapper.GroupTopLevel(attributes);
		List<IppAttribute> operations = byName.GetValueOrDefault(IppRequestedAttributes.OperationsSupported) ?? [];

		return byName.GetValueOrDefault("multiple-document-jobs-supported")?.Any(attribute => attribute.Value is true) == true
			   && operations.Any(attribute => attribute.Value is int operation && operation == (int)IppOperation.CreateJob)
			   && operations.Any(attribute => attribute.Value is int operation && operation == (int)IppOperation.SendDocument);
	}

	/// <summary>
	/// Tells whether a job prints on both sides of the paper: as its options ask, or, where they leave it to the printer,
	/// as the printer's <c>sides-default</c> says.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>True if two-sided.</returns>
	private async Task<bool> IsTwoSidedAsync(PrintOptions options, CancellationToken cancellationToken)
	{
		if (options.Duplex != DuplexMode.PrinterDefault)
		{
			return options.Duplex is DuplexMode.LongEdge or DuplexMode.ShortEdge;
		}

		IReadOnlyList<IppAttribute>? attributes = await IppPrinterQueries
			.GetAttributeListAsync(this.context, this.printerUri, IppPrinter.SidesDefaultAttributes, cancellationToken)
			.ConfigureAwait(false);

		return attributes?.Any(attribute => attribute.Name == "sides-default" && attribute.Value is string sides && sides.StartsWith("two-sided", StringComparison.Ordinal)) == true;
	}

	/// <summary>
	/// Lays an image or text out as a PDF on the paper it would be printed on alone, for a job of several documents. It
	/// is laid out by its own shape, not the job's orientation, which the printer applies to every page of the combined
	/// PDF alike (ADR 0087).
	/// </summary>
	/// <param name="document">The image or text.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The PDF.</returns>
	private async Task<MemoryStream> LayOutAsPdfAsync(PrintContent document, PrintOptions options, CancellationToken cancellationToken)
	{
		MediaSize paper = await this.ChooseConvertedPaperAsync(document.Format, options, cancellationToken).ConfigureAwait(false);
		PageMargins? margins = await this.ReadLayoutMarginsAsync(paper, cancellationToken).ConfigureAwait(false);
		(MemoryStream pdf, _) = DocumentConverter.ToPdf(document, paper, options with { Orientation = PageOrientation.PrinterDefault }, margins);

		return pdf;
	}

	/// <summary>
	/// Reads what the printer lists for a PIN, accounts, banner pages, what the pages hold and a label printer's
	/// settings, as <see cref="ReadOfficeSettingsAsync"/> does, for capabilities, which give another answer where the
	/// printer can't be asked now.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>What it lists, or <see langword="null"/> where it couldn't be asked or its answer couldn't be read.</returns>
	internal async Task<IppOfficeSettings?> TryReadOfficeSettingsAsync(CancellationToken cancellationToken)
	{
		try
		{
			return await this.ReadOfficeSettingsAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (PrintException)
		{
			return null;
		}
	}

	/// <summary>
	/// Reads what the printer lists for a PIN, accounts, banner pages, what the pages hold and a label printer's
	/// settings, kept a few minutes so a batch of jobs asks once (ADR 0084). A Windows queue's capabilities give them
	/// for its IPP printer from this answer, the one its jobs are checked against.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>What it lists.</returns>
	/// <exception cref="PrintException">The printer couldn't be asked, or its answer couldn't be read.</exception>
	internal async Task<IppOfficeSettings> ReadOfficeSettingsAsync(CancellationToken cancellationToken)
	{
		lock (this.officeLock)
		{
			if (this.officeSettings is not null
				&& this.context.TimeProvider.GetElapsedTime(this.officeSettingsReadAt) < IppPrinter.JobControlLifetime)
			{
				return this.officeSettings;
			}
		}

		IReadOnlyList<IppAttribute>? answered;

		try
		{
			answered = await IppPrinterQueries
				.GetAttributeListAsync(this.context, this.printerUri, IppOfficeSettings.Attributes, cancellationToken)
				.ConfigureAwait(false);
		}
		catch (Exception exception) when (IppResponseErrors.IsUnreadableData(exception))
		{
			// An answer that can't be read is the printer's failure, as for its other answers
			throw IppResponseErrors.CreateUnreadable(this.printerUri, exception);
		}

		IReadOnlyList<IppAttribute> attributes = answered
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri));

		IppOfficeSettings read = IppOfficeSettings.FromAttributeList(attributes, this.context.IsCups);

		lock (this.officeLock)
		{
			this.officeSettings = read;
			this.officeSettingsReadAt = this.context.TimeProvider.GetTimestamp();
		}

		return read;
	}

	/// <summary>
	/// Refuses a held job, or one with a priority, before anything is sent, when the printer can't do as asked: a
	/// printer that ignored <c>job-hold-until</c> would print the job at once, and one that held it without Release-Job
	/// would keep it for good (ADR 0077).
	/// </summary>
	/// <param name="options">The job's options, with <see cref="PrintOptions.Hold"/>,
	/// <see cref="PrintOptions.Priority"/> or the <c>ipp:job-hold-until</c> vendor option set.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <exception cref="NotSupportedException">The printer can't hold the job as asked, or has no priorities. For the
	/// vendor option, a <see cref="VendorHoldNotSupportedException"/>.</exception>
	/// <exception cref="PrintException">The printer couldn't be asked.</exception>
	private async Task CheckHoldAndPriorityAsync(PrintOptions options, CancellationToken cancellationToken)
	{
		// Kept a few minutes, so a batch of held jobs asks once, yet a printer that changes is seen soon
		PrinterDescriptionAttributes? attributes = this.FindRecentJobControl();

		if (attributes is null)
		{
			attributes = await IppPrinterQueries
				.GetAttributesAsync(this.context, this.printerUri, IppRequestedAttributes.JobControlAttributes, cancellationToken)
				.ConfigureAwait(false)
				?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri));

			this.RememberJobControl(attributes);
		}

		NotSupportedException? refusal = IppPrinter.FindHoldOrPriorityRefusal(options, this.context.VendorOptionPrefixes, attributes, IppPrinter.WithoutCredentials(this.printerUri));

		if (refusal is not null)
		{
			throw refusal;
		}
	}

	/// <summary>
	/// Keeps what the printer lists for holding and ordering jobs, read with other attributes, so a job held or given
	/// a priority in the next few minutes doesn't ask again (ADR 0077).
	/// </summary>
	/// <param name="attributes">Attributes with <see cref="IppRequestedAttributes.JobControlAttributes"/>.</param>
	internal void RememberJobControl(PrinterDescriptionAttributes attributes)
	{
		lock (this.jobControlLock)
		{
			this.jobControl = attributes;
			this.jobControlReadAt = this.context.TimeProvider.GetTimestamp();
		}
	}

	/// <summary>
	/// Finds what the printer listed for holding and ordering jobs, if it was read in the last few minutes.
	/// </summary>
	/// <returns>The attributes, or <see langword="null"/> if they must be read again.</returns>
	private PrinterDescriptionAttributes? FindRecentJobControl()
	{
		lock (this.jobControlLock)
		{
			return this.jobControl is not null
				   && this.context.TimeProvider.GetElapsedTime(this.jobControlReadAt) < IppPrinter.JobControlLifetime
				? this.jobControl
				: null;
		}
	}

	/// <summary>
	/// Tells why a printer can't hold a job until it's released, or order it by priority, as its options ask.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="vendorPrefixes">The vendor option prefixes the print system reads.</param>
	/// <param name="attributes">The printer's <see cref="IppRequestedAttributes.JobControlAttributes"/>.</param>
	/// <param name="printerAddress">The printer's address, without credentials, for the message.</param>
	/// <returns>The exception to refuse the job with, or <see langword="null"/> if the printer can: for the vendor
	/// option, a <see cref="VendorHoldNotSupportedException"/>, which a Windows queue's IPP route doesn't leave to the
	/// queue.</returns>
	internal static NotSupportedException? FindHoldOrPriorityRefusal
	(
		PrintOptions          options,
		IReadOnlyList<string> vendorPrefixes,
		PrinterDescriptionAttributes attributes,
		string                printerAddress
	)
	{
		IReadOnlyCollection<IppOperation> operations = IppValueReader.ReadReference(attributes.OperationsSupported) ?? [];

		if (options.Hold && !IppCapabilitiesMapper.CanHoldJobs(attributes, operations, needsHoldJob: false))
		{
			return new NotSupportedException(ExceptionMessages.FormatHoldNotSupported(printerAddress));
		}

		// The same harm by the vendor option: a value the printer doesn't list is ignored and the job printed at once,
		// and a job held indefinitely by a printer without Release-Job never prints. A time of day releases itself
		if (IppPrinter.FindVendorHold(options, vendorPrefixes) is var (key, value))
		{
			JobHoldUntil[] holds = IppValueReader.ReadReference(attributes.JobHoldUntilSupported) ?? [];

			if (!holds.Any(hold => string.Equals(hold.Value, value, StringComparison.Ordinal)))
			{
				return new VendorHoldNotSupportedException(ExceptionMessages.FormatVendorHoldNotListed(printerAddress, value, key));
			}

			if (value == JobHoldUntil.Indefinite.Value && !operations.Contains(IppOperation.ReleaseJob))
			{
				return new VendorHoldNotSupportedException(ExceptionMessages.FormatVendorHoldNotReleasable(printerAddress, key));
			}
		}

		if (options.Priority is not null && !IppCapabilitiesMapper.HasJobPriorities(attributes))
		{
			return new NotSupportedException(ExceptionMessages.FormatPriorityNotSupported(printerAddress));
		}

		return null;
	}

	/// <summary>
	/// Finds a hold asked for by the <c>ipp:job-hold-until</c> vendor option, or CUPS's <c>cups:job-hold-until</c>.
	/// <c>no-hold</c> asks for none, and a key set alongside <see cref="PrintOptions.Hold"/> is left for the vendor
	/// mapping to refuse as set twice.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="vendorPrefixes">The vendor option prefixes the print system reads.</param>
	/// <returns>The option's key and the value it asks for, or <see langword="null"/> if it asks for no hold.</returns>
	private static (string Key, string Value)? FindVendorHold(PrintOptions options, IReadOnlyList<string> vendorPrefixes)
	{
		if (options.Hold || options.VendorOptions.Count == 0)
		{
			return null;
		}

		(string Key, string Value)? option = IppVendorAttributeMapper.FindOption(options.VendorOptions, vendorPrefixes, "job-hold-until");

		return option is { Value: not "no-hold" } ? option : null;
	}

	/// <summary>
	/// Submits a document whose options have been checked.
	/// </summary>
	/// <param name="content">The document.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="cancellationToken">A token to cancel the submission.</param>
	/// <param name="separateDocuments">Documents of raw data to send one by one, by Create-Job and Send-Document, in
	/// place of the content's one Print-Job; or <see langword="null"/>.</param>
	/// <returns>The job.</returns>
	private async Task<IPrintJob> SubmitCoreAsync
	(
		PrintContent                 content,
		PrintOptions                 options,
		CancellationToken            cancellationToken,
		IReadOnlyList<PrintContent>? separateDocuments = null
	)
	{

		// IPP has no way to print to a client-side file, and silently printing on paper instead would be worse
		if (options.OutputFile is not null)
		{
			throw new NotSupportedException(ExceptionMessages.OutputFileNotSupported);
		}

		// Raw data's pages can't be seen, and a printer's own page-ranges for it would apply to who knows what
		if (content.Format == Latiprimere.DocumentFormat.Raw && options.PageRanges.Count > 0)
		{
			throw new NotSupportedException(ExceptionMessages.PageRangesNotForRawData);
		}

		// Nor can its pages be placed on sheets (ADR 0083)
		if (content.Format == Latiprimere.DocumentFormat.Raw && options.PagesPerSheet > 1)
		{
			throw new NotSupportedException(ExceptionMessages.PagesPerSheetNotForRawData);
		}

		// What the printer lists for resolutions, pages per sheet and booklets, when the job sets one (ADR 0083,
		// ADR 0084)
		PrinterDescriptionAttributes? sheet = options.Resolution is not null || options.PagesPerSheet > 1 || options.Booklet
			? await this.ReadSheetAttributesAsync(cancellationToken).ConfigureAwait(false)
			: null;

		// Whether the printer lays the pages out as asked itself: places as many on a sheet, and makes a booklet
		string? imposition = options.Booklet ? IppPrinter.ChooseBookletImposition(sheet) : null;

		// A booklet laid out here is printed two-sided on the short edge: a printer that prints one side would put
		// each side on a sheet of its own, which can't be folded, so it is refused before anything is rendered. One
		// that makes booklets itself is trusted with its sides
		if (options.Booklet && imposition is null && this.CanPlacePages() && !IppPrinter.PrintsShortEdge(sheet))
		{
			throw new NotSupportedException(ExceptionMessages.FormatBookletNeedsTwoSided(IppPrinter.WithoutCredentials(this.printerUri)));
		}

		bool printerPlacesPages = (options.PagesPerSheet == 1 || IppPrinter.PlacesPages(sheet, options.PagesPerSheet))
								  && (!options.Booklet || imposition is not null);

		// An image or text the printer can't take itself goes as a PDF on its paper, then as any PDF does (ADR 0047,
		// ADR 0048); so does a JPEG it would take but can't turn as asked, as the PDF's page turns itself (ADR 0067),
		// and one whose pages the printer wouldn't place on sheets as asked, so they can be placed here (ADR 0083)
		if (!this.TakesAsItIs(content.Format)
			|| (!printerPlacesPages && DocumentConverter.CanConvert(content.Format))
			|| await this.CantTurnAsync(content.Format, options.Orientation, cancellationToken).ConfigureAwait(false))
		{
			MediaSize paper = await this.ChooseConvertedPaperAsync(content.Format, options, cancellationToken).ConfigureAwait(false);
			PageMargins? margins = await this.ReadLayoutMarginsAsync(paper, cancellationToken).ConfigureAwait(false);
			(MemoryStream pdf, bool landscape) = DocumentConverter.ToPdf(content, paper, options, margins);

			using (pdf)
			{
				IppLog.PrintingConvertedAsPdf(this.context.Logger, this.printerUri, content.Format, landscape);

				// The page is laid out already: the printer, or the raster renderer, turns it to fit the paper. Sheets
				// Latiprimere places take the laid-out page's orientation, as on Windows (ADR 0083)
				PageOrientation laidOut = options.PagesPerSheet > 1 && !printerPlacesPages
					? PageTurns.ToOrientation(landscape, PageTurns.IsReverse(options.Orientation))
					: PageOrientation.PrinterDefault;

				PrintOptions pdfOptions = options with { Orientation = laidOut, Scaling = ScalingMode.PrinterDefault };

				return await this.SubmitCoreAsync(PrintContent.FromPdf(pdf), pdfOptions, cancellationToken).ConfigureAwait(false);
			}
		}

		// CUPS reads text as UTF-8 without a byte order mark, whatever it came in, so it is re-encoded as it uploads
		if (content.Format == Latiprimere.DocumentFormat.Text && content.Content is not Utf8TextStream)
		{
			using Utf8TextStream utf8 = new Utf8TextStream(content.Content, content.TextEncoding ?? System.Text.Encoding.UTF8);

			return await this.SubmitCoreAsync(PrintContent.FromText(utf8, Utf8TextStream.Encoding), options, cancellationToken).ConfigureAwait(false);
		}

		// This Mac's own CUPS turns a page at its full size and cuts off its ends, so it is turned and shrunk here, where
		// PDFium is there to do it, and goes as a page that is laid out already (ADR 0067)
		using MemoryStream? original = this.TurnsPagesItself(content, options)
			? await IppPrinter.CopyAsync(content.Content, cancellationToken).ConfigureAwait(false)
			: null;

		if (original is not null)
		{
			using MemoryStream? turned = await this.TurnPagesAsync(original, options, cancellationToken).ConfigureAwait(false);

			if (turned is not null)
			{
				PrintOptions turnedOptions = options with { Orientation = PageOrientation.PrinterDefault };

				return await this.SubmitCoreAsync(PrintContent.FromPdf(turned), turnedOptions, cancellationToken).ConfigureAwait(false);
			}

			// Its stream has been read, and may only be read once
			original.Position = 0;
			content = PrintContent.FromPdf(original);
		}

		// A PDF to a printer that can't take PDF goes as raster, when it takes a raster format (ADR 0035)
		RasterJobPlan? rasterPlan = await this.PlanRasterAsync(content.Format, options, cancellationToken).ConfigureAwait(false);

		// Pages the printer wouldn't place on sheets as asked are placed here, as raster, where they can be; a
		// resolution it doesn't list is refused, unless the job is rendered here, where the raster format's own list
		// decides (ADR 0083)
		if (rasterPlan is null && !printerPlacesPages)
		{
			rasterPlan = await this.PlanSheetsRasterAsync(content.Format, options, sheet, cancellationToken).ConfigureAwait(false);
		}

		if (rasterPlan is null && options.Resolution is PrintResolution resolution)
		{
			this.CheckResolution(resolution, sheet);
		}

		// A password-protected PDF the printer would take as it is goes with its password, if the printer takes one,
		// and otherwise as raster, rendered here with the password (ADR 0054). The password goes only over a protected
		// connection, unless the application allows otherwise, as credentials do (ADR 0037)
		IppAttribute? password = null;

		if (content.Password is not null && content.Format == Latiprimere.DocumentFormat.Pdf && rasterPlan is null)
		{
			IppAttribute? offered = await this.CreatePasswordAttributeAsync(content.Password, cancellationToken).ConfigureAwait(false);
			bool isWithheld = offered is not null && !this.CanSendSecret(this.context.AllowsDocumentPasswordOverPlainIpp);
			password = isWithheld ? null : offered;

			if (password is null)
			{
				rasterPlan = await this.PlanPasswordRasterAsync(options, isWithheld, cancellationToken).ConfigureAwait(false);
			}
		}

		// Vendor options are checked against the typed request before the job is sent; some colour modes go as the
		// printer lists them (ADR 0067)
		IReadOnlyCollection<string>? colorModes = await this.ReadColorModesAsync(options.ColorMode, cancellationToken).ConfigureAwait(false);
		// A printer that makes booklets is asked to, for a document it lays out itself (ADR 0084)
		string? bookletImposition = options.Booklet && rasterPlan is null
			? IppPrinter.ChooseBookletImposition(await this.ReadSheetAttributesAsync(cancellationToken).ConfigureAwait(false))
			: null;

		PrintJobRequest request = this.CreatePrintJobRequest(content, options, rasterPlan, colorModes, bookletImposition);

		IppVendorAttributes vendorAttributes = IppVendorAttributeMapper.ToAttributes
		(
			options.VendorOptions,
			this.context.VendorOptionPrefixes,
			request,
			// A booklet's layout is Booklet's, whether the printer makes it or Latiprimere does (ADR 0084)
			options.Booklet ? [.. IppOfficeSettings.SentNames(options), "imposition-template"] : IppOfficeSettings.SentNames(options)
		);

		if (this.ShrinksWithFitToPage(content, options))
		{
			vendorAttributes = vendorAttributes with { Job = [.. vendorAttributes.Job, new IppAttribute(Tag.Boolean, IppPrinter.FitToPage, true)] };
		}

		// A job password, the PIN that releases a job at the printer, goes as a PDF's password does: only over a
		// protected connection, unless the application allows plain IPP. Checked before Validate-Job, which carries it
		// too, whether it is PrintOptions.ReleasePin or the vendor option
		if (!this.CanSendSecret(this.context.AllowsJobPasswordOverPlainIpp))
		{
			string? pinSetting = IppOfficeSettings.FindPinSetting(options, this.context.VendorOptionPrefixes);

			if (pinSetting is not null)
			{
				throw new PrintException(ExceptionMessages.FormatJobPasswordNotSentInClear(IppPrinter.WithoutCredentials(this.printerUri), pinSetting));
			}
		}

		// The PIN, accounts, banner pages and what the pages hold go beside the vendor options, which SharpIppNext's
		// typed request can't carry as IPP wants them: the PIN as an operation attribute, and CUPS's two banner
		// names (ADR 0084). SubmitAsync has checked that the printer takes them
		if (IppOfficeSettings.AnySet(options))
		{
			IppOfficeSettings office = await this.ReadOfficeSettingsAsync(cancellationToken).ConfigureAwait(false);
			IppVendorAttributes officeAttributes = office.ToAttributes(options);

			vendorAttributes = new IppVendorAttributes
			{
				Operation       = [.. vendorAttributes.Operation, .. officeAttributes.Operation],
				Job             = [.. vendorAttributes.Job, .. officeAttributes.Job],
				MediaColMembers = [.. vendorAttributes.MediaColMembers, .. officeAttributes.MediaColMembers]
			};
		}

		// Opened before anything is sent, so a PDF that can't be read fails first; rendered as it is uploaded
		using IRasterDocument? rasterDocument = rasterPlan is null
			? null
			: this.context.PdfRasterizer!.Open(content.Content, new PdfOpenOptions { Password = content.Password });

		// The password goes with the document only, not with Validate-Job, which has none
		IppVendorAttributes printAttributes = vendorAttributes;

		if (password is not null)
		{
			printAttributes = vendorAttributes with { Operation = [.. vendorAttributes.Operation, password.Value] };
		}

		IppJobDocument document = rasterDocument is null
			? new StreamJobDocument(content.Content)
			: new RasterJobDocument(rasterDocument, rasterPlan!);

		// The job ID is needed to follow or cancel the job, so a response without one is an error
		int jobNumber;

		try
		{
			// Ask the printer to check the job's attributes first, so a refusal comes before the upload, not after it
			await this.ValidateAsync(request, vendorAttributes, cancellationToken).ConfigureAwait(false);

			// Send the document with its job attributes, or create the job and send its documents one by one
			jobNumber = separateDocuments is null
				? (await this.SendPrintJobAsync(request, document, printAttributes, cancellationToken).ConfigureAwait(false)).JobAttributes?.JobId ?? 0
				: await this.SendDocumentsAsync(request, separateDocuments, printAttributes, cancellationToken).ConfigureAwait(false);
		}
		catch (PrintAuthenticationException exception) when (this.CreateAuthenticationHint(exception) is { } hint)
		{
			throw new PrintAuthenticationException(exception.Message + " " + hint, exception)
			{
				NativeErrorCode = exception.NativeErrorCode
			};
		}

		if (jobNumber <= 0)
		{
			string message = ExceptionMessages.FormatIppResponseMissingJob(this.printerUri);

			throw new PrintException(message);
		}

		// Only once the printer has the job, so a job that goes elsewhere instead, as a Windows queue's to its driver,
		// isn't said to have gone this way
		IppTelemetry.RecordFormatSent(this.GetMimeTypeSent(content, rasterPlan));

		return new IppPrintJob(this.context, this.printerUri, this.Info.Id, jobNumber, this.JobIdPrefix, this.supportedOperations);
	}

	/// <inheritdoc/>
	public async Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(jobId);

		// An ID this printer couldn't have given is one it doesn't know
		if (!this.TryParseJobId(jobId, out int jobNumber))
		{
			return null;
		}

		GetJobAttributesRequest request = new GetJobAttributesRequest
		{
			OperationAttributes = new GetJobAttributesOperationAttributes
			{
				PrinterUri          = new IppValue<Uri>(this.printerUri),
				JobId               = new IppValue<int>(jobNumber),
				RequestingUserName  = new StringWithLanguage(this.context.RequestingUserName),
				RequestedAttributes = new IppValue<string[]>(IppRequestedAttributes.JobLookupAttributes)
			}
		};

		GetJobAttributesResponse response;

		try
		{
			response = await this.context.Client.GetJobAttributesAsync(request, cancellationToken).ConfigureAwait(false);
		}
		catch (PrintException exception) when (exception.NativeErrorCode == (int)IppStatusCode.ClientErrorNotFound)
		{
			// Forgotten, or never there
			return null;
		}

		if (!this.IsOwnJob(response.JobAttributes))
		{
			return null;
		}

		return new IppPrintJob(this.context, this.printerUri, this.Info.Id, jobNumber, this.JobIdPrefix, this.supportedOperations);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Asked with Get-Jobs: once for unfinished jobs, and, if asked for, once more for finished ones, as
	/// <c>which-jobs</c> takes one value. Finished jobs are read up to <see cref="PrintJobQuery.MaximumLimit"/> and put
	/// newest first here, as printers don't agree on their order, before the list is cut to the limit; a job that
	/// finished between the two requests is listed once, as unfinished. A printer that won't list finished jobs, or
	/// won't take <c>my-jobs</c>, is answered without them: no finished jobs, or every user's jobs, up to
	/// <see cref="PrintJobQuery.MaximumLimit"/>, filtered here by user name (ADR 0070).
	/// </remarks>
	public async Task<IReadOnlyList<PrintJobInfo>> GetJobsAsync(PrintJobQuery? query = null, CancellationToken cancellationToken = default)
	{
		query ??= PrintJobQuery.Default;

		(JobDescriptionAttributes[] unfinished, bool isMyJobsRefused) = await this
			.ReadJobsAsync(WhichJobs.NotCompleted, query.OnlyOwnJobs, query.Limit, isMyJobsRefused: false, cancellationToken)
			.ConfigureAwait(false);

		// Some printers ignore limit
		List<JobDescriptionAttributes> listed = unfinished.Take(query.Limit).ToList();
		int remaining = query.Limit - listed.Count;

		if (query.IncludeFinished && remaining > 0)
		{
			JobDescriptionAttributes[] finished;

			try
			{
				// my-jobs isn't sent again to a printer that refused it
				(finished, _) = await this
					.ReadJobsAsync(WhichJobs.Completed, query.OnlyOwnJobs, PrintJobQuery.MaximumLimit, isMyJobsRefused, cancellationToken)
					.ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is NotSupportedException || (exception is PrintException refusal && IppPrinter.IsRefusedListing(refusal)))
			{
				// A printer that keeps no history may refuse to be asked for it
				finished = [];
			}

			// Sorted before cutting, so a printer that ignores limit and lists oldest first loses its oldest jobs, not
			// its newest; a job that finished between the two requests was listed as unfinished
			HashSet<int> unfinishedIds = listed.Select(job => IppValueReader.ReadValue(job.JobId) ?? 0).ToHashSet();

			listed.AddRange
			(
				IppJobListingMapper.NewestFirst(finished)
					.Where(job => !unfinishedIds.Contains(IppValueReader.ReadValue(job.JobId) ?? 0))
					.Take(remaining)
			);
		}

		DateTimeOffset timestamp = this.context.TimeProvider.GetUtcNow();

		try
		{
			return listed
				.Select(job => IppJobListingMapper.ToPrintJobInfo(job, this.Info.Id, this.JobIdPrefix, timestamp))
				.OfType<PrintJobInfo>()
				.ToList();
		}
		catch (Exception exception) when (IppResponseErrors.IsUnreadableData(exception))
		{
			throw IppResponseErrors.CreateUnreadable(this.printerUri, exception);
		}
	}

	/// <summary>
	/// Asks the printer for one kind of its jobs with Get-Jobs.
	/// </summary>
	/// <param name="which">Unfinished or finished jobs.</param>
	/// <param name="onlyOwnJobs">Whether to ask only for the requesting user's jobs.</param>
	/// <param name="limit">The most jobs to ask for.</param>
	/// <param name="isMyJobsRefused">Whether the printer has already refused <c>my-jobs</c>, so it isn't sent
	/// again.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The jobs' attributes, as the printer gave them, which may be more than <paramref name="limit"/>; and
	/// whether the printer has refused <c>my-jobs</c>.</returns>
	/// <exception cref="NotSupportedException">The printer doesn't take Get-Jobs.</exception>
	/// <exception cref="PrintException">The printer couldn't be asked, or refused.</exception>
	private async Task<(JobDescriptionAttributes[] Jobs, bool IsMyJobsRefused)> ReadJobsAsync
	(
		WhichJobs         which,
		bool              onlyOwnJobs,
		int               limit,
		bool              isMyJobsRefused,
		CancellationToken cancellationToken
	)
	{
		if (onlyOwnJobs && !isMyJobsRefused)
		{
			try
			{
				JobDescriptionAttributes[] ownJobs = await this.SendGetJobsAsync(which, onlyOwnJobs: true, limit, cancellationToken).ConfigureAwait(false);

				// Filtered here too: a printer may take my-jobs and ignore it, answering with every user's jobs. A job
				// it gives without an owner is kept, as the printer filtered it and only it can tell
				return (this.KeepOwnJobs(ownJobs, keepUnnamed: true), false);
			}
			catch (PrintException exception)
				when (exception.NativeErrorCode == (int)IppStatusCode.ClientErrorAttributesOrValuesNotSupported)
			{
				// A printer that doesn't take my-jobs: every user's jobs, filtered below
				isMyJobsRefused = true;
			}
			catch (PrintException exception)
				when (exception.NativeErrorCode == (int)IppStatusCode.ServerErrorOperationNotSupported)
			{
				throw new NotSupportedException(ExceptionMessages.FormatJobListingNotSupportedByPrinter(this.printerUri), exception);
			}
		}

		JobDescriptionAttributes[] jobs;

		try
		{
			// Every user's jobs are asked for in full when they are filtered here, so fewer of the user's are missed
			int sentLimit = onlyOwnJobs ? PrintJobQuery.MaximumLimit : limit;

			jobs = await this.SendGetJobsAsync(which, onlyOwnJobs: false, sentLimit, cancellationToken).ConfigureAwait(false);
		}
		catch (PrintException exception)
			when (exception.NativeErrorCode == (int)IppStatusCode.ServerErrorOperationNotSupported)
		{
			throw new NotSupportedException(ExceptionMessages.FormatJobListingNotSupportedByPrinter(this.printerUri), exception);
		}

		if (onlyOwnJobs)
		{
			// Filtered by the name Latiprimere gives
			jobs = this.KeepOwnJobs(jobs, keepUnnamed: false);
		}

		return (jobs, isMyJobsRefused);
	}

	/// <summary>
	/// Keeps the jobs whose <c>job-originating-user-name</c> is the requesting user name, ignoring case; with Kerberos,
	/// also that name with a realm after it.
	/// </summary>
	/// <param name="jobs">The jobs, as the printer gave them.</param>
	/// <param name="keepUnnamed">Whether to keep a job the printer gives without an owner: for an answer to
	/// <c>my-jobs</c>, which the printer filtered, rather than every user's jobs.</param>
	/// <returns>The user's jobs.</returns>
	private JobDescriptionAttributes[] KeepOwnJobs(JobDescriptionAttributes[] jobs, bool keepUnnamed)
	{
		return jobs
			.Where(job => IppValueReader.ReadString(job.JobOriginatingUserName) is not { Length: > 0 } owner
				? keepUnnamed
				: this.IsOwner(owner))
			.ToArray();
	}

	/// <summary>
	/// Checks whether a job's owner is the requesting user: the same name, ignoring case, or, when requests to the
	/// printer carry a Kerberos token, the same name with a realm after it, as CUPS records <c>name@REALM</c>
	/// (ADR 0086). With the realm known, from the credentials' domain, only that realm counts.
	/// </summary>
	/// <param name="owner">The job's <c>job-originating-user-name</c>.</param>
	/// <returns><see langword="true"/> for the user's own job.</returns>
	private bool IsOwner(string owner)
	{
		string userName = this.context.RequestingUserName;

		if (string.Equals(owner, userName, StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}

		if (this.context.Security?.FindKerberos(this.printerUri) is not { } kerberos
			|| owner.Length <= userName.Length + 1
			|| owner[userName.Length] != '@'
			|| !owner.StartsWith(userName, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		// The process's own ticket is for the system's default realm, which .NET can't read, so then any realm
		// counts. The server's own my-jobs, asked for first, keeps to the user's principal itself
		return kerberos.Realm is null || string.Equals(owner[(userName.Length + 1)..], kerberos.Realm, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Sends one Get-Jobs request.
	/// </summary>
	/// <param name="which">Unfinished or finished jobs.</param>
	/// <param name="onlyOwnJobs">Whether to send <c>my-jobs</c>.</param>
	/// <param name="limit">The <c>limit</c> to send.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The jobs' attributes, as the printer gave them.</returns>
	private async Task<JobDescriptionAttributes[]> SendGetJobsAsync(WhichJobs which, bool onlyOwnJobs, int limit, CancellationToken cancellationToken)
	{
		GetJobsRequest request = new GetJobsRequest
		{
			OperationAttributes = new GetJobsOperationAttributes
			{
				PrinterUri          = new IppValue<Uri>(this.printerUri),
				RequestingUserName  = new StringWithLanguage(this.context.RequestingUserName),
				WhichJobs           = new IppValue<WhichJobs>(which),
				MyJobs              = onlyOwnJobs ? new IppValue<bool>(true) : null,
				Limit               = new IppValue<int>(limit),
				RequestedAttributes = new IppValue<string[]>(IppRequestedAttributes.JobListingAttributes)
			}
		};

		GetJobsResponse response = await this.context.Client.GetJobsAsync(request, cancellationToken).ConfigureAwait(false);

		return response.JobsAttributes ?? [];
	}

	/// <summary>
	/// Tells whether a printer refused to list one kind of job, rather than failing.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns><see langword="true"/> if the printer refused the request's values or the operation.</returns>
	private static bool IsRefusedListing(PrintException exception)
	{
		return exception.NativeErrorCode is (int)IppStatusCode.ClientErrorAttributesOrValuesNotSupported
										 or (int)IppStatusCode.ServerErrorOperationNotSupported
										 or (int)IppStatusCode.ClientErrorBadRequest;
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Read with Get-Printer-Attributes, with the printer's supplies in the same request (ADR 0066). Following the
	/// printer with <see cref="IPrinter.WatchStatusAsync"/> polls it: CUPS doesn't wait for events when asked for
	/// notifications, and the network printers tested offer none (ADR 0049).
	/// </remarks>
	public async Task<PrinterStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<IppAttribute> attributes = await IppPrinterQueries
			.GetAttributeListAsync(this.context, this.printerUri, IppPrinterStatusMapper.Attributes, cancellationToken)
			.ConfigureAwait(false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri));

		return IppPrinterStatusMapper.ToPrinterStatus(attributes, this.Info.Id, this.context.TimeProvider.GetUtcNow());
	}

	/// <inheritdoc/>
	public async Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		PrinterDescriptionAttributes? attributes = await IppPrinterQueries
															.GetAttributesAsync
															(
																this.context,
																this.printerUri,
																IppRequestedAttributes.CapabilityAttributes,
																cancellationToken
															)
															.ConfigureAwait(false);

		if (attributes is null)
		{
			string message = ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri);

			throw new PrintException(message);
		}

		PrinterCapabilities capabilities;

		try
		{
			capabilities = IppCapabilitiesMapper.ToCapabilities(attributes);
		}
		catch (Exception exception) when (IppResponseErrors.IsUnreadableData(exception))
		{
			throw IppResponseErrors.CreateUnreadable(this.printerUri, exception);
		}

		// The same answer says whether it holds and orders jobs, so a job held or given a priority next asks no more
		this.RememberJobControl(attributes);

		// Afterwards, not at the same time: some printers take one connection at a time (ADR 0032). The margins are
		// asked for apart, as media-col-database can be too large for the request above (ADR 0061)
		IReadOnlyList<IppAttribute> jobTemplate = await this.ReadJobTemplateAsync(cancellationToken).ConfigureAwait(false);
		IReadOnlyList<VendorOption> vendorOptions = IppVendorOptionMapper.ToVendorOptions(jobTemplate);
		IReadOnlyList<PrintableArea> printableAreas = await this.ReadPrintableAreasAsync(capabilities.MediaSizes, cancellationToken).ConfigureAwait(false);

		// From the answer a job is checked against, so the two agree; a printer that can't be asked now gives its
		// attributes', and the label settings the vendor options' answer holds. A CUPS queue reached as a plain IPP
		// printer is known by the printer-type it lists, so its banners are listed as they are sent
		IppOfficeSettings office = await this.TryReadOfficeSettingsAsync(cancellationToken).ConfigureAwait(false)
								   ?? IppOfficeSettings.FromAttributes(attributes, this.context.IsCups || IppOfficeSettings.ListsCupsPrinterType(jobTemplate)) with
								   {
									   Label = IppLabelSettings.FromAttributes(IppVendorOptionMapper.GroupTopLevel(jobTemplate))
								   };

		return IppOfficeSettings.CopyTo(capabilities, office) with
		{
			DocumentFormats          = this.ListDocumentFormats(),
			VendorOptions            = vendorOptions,
			PrintableAreas           = printableAreas,
			MaxPagesPerSheet         = this.CanPlacePages() ? PrintOptions.MaximumPagesPerSheet : null,
			SupportsMultipleDocuments = this.context.Combiner is not null,
			SupportsBooklet          = IppPrinter.ChooseBookletImposition(attributes) is not null
									   || (this.CanPlacePages() && capabilities.DuplexModes.Contains(DuplexMode.ShortEdge))
		};
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Answered from the printer's margins and <c>media-supported</c>, read in one request and kept a few minutes,
	/// rather than from all its capabilities. A size it doesn't list, such as a custom one, gives
	/// <see langword="null"/>, as with <see cref="PrinterCapabilities.FindPrintableArea"/> (ADR 0061).
	/// </remarks>
	public async Task<PrintableArea?> GetPrintableAreaAsync(MediaSize size, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(size);

		PrinterDescriptionAttributes attributes = await this.ReadPaperMarginsAsync(fresh: false, cancellationToken).ConfigureAwait(false);
		List<MediaSize> listed;

		try
		{
			listed = IppCapabilitiesMapper.ToMediaSizes(attributes);
		}
		catch (Exception exception) when (IppResponseErrors.IsUnreadableData(exception))
		{
			throw IppResponseErrors.CreateUnreadable(this.printerUri, exception);
		}

		MediaSize? match = listed.FirstOrDefault(paper => string.Equals(paper.Name, size.Name, StringComparison.Ordinal));

		return match is null ? null : this.ToPrintableAreas(attributes, [match]).FirstOrDefault();
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Read with one Get-Printer-Attributes request, in its raw form (ADR 0059).
	/// </remarks>
	public async Task<PrinterDetails> GetDetailsAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<IppAttribute> attributes = await IppPrinterQueries
			.GetAttributeListAsync(this.context, this.printerUri, IppRequestedAttributes.DetailAttributes, cancellationToken)
			.ConfigureAwait(false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri));

		return IppPrinterDetailsMapper.ToDetails(attributes, this.Info.Id);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Sent as IPP's Identify-Printer, without <c>identify-actions</c>, so the printer does what it does by default. It
	/// isn't asked first whether it takes the operation: its answer says (ADR 0059).
	/// </remarks>
	public async Task IdentifyAsync(string? message = null, CancellationToken cancellationToken = default)
	{
		// IPP's message is text(127), so a longer one is refused here rather than cut short by the printer
		int length = message is null ? 0 : System.Text.Encoding.UTF8.GetByteCount(message);

		if (length > IppPrinter.MaxIdentifyMessageBytes)
		{
			string tooLong = ExceptionMessages.FormatIdentifyMessageTooLong(IppPrinter.MaxIdentifyMessageBytes, length);

			throw new ArgumentException(tooLong, nameof(message));
		}

		// Typed as nullable, or null would become an empty message through SharpIppNext's conversion from string
		StringWithLanguage? text = length == 0 ? (StringWithLanguage?)null : new StringWithLanguage(message!); // Not null when it has bytes

		IdentifyPrinterRequest request = new IdentifyPrinterRequest
		{
			OperationAttributes = new IdentifyPrinterOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(this.printerUri),
				RequestingUserName = new StringWithLanguage(this.context.RequestingUserName),
				Message            = text
			}
		};

		try
		{
			await this.context.Client.IdentifyPrinterAsync(request, cancellationToken).ConfigureAwait(false);
		}
		catch (PrintException exception)
			when (exception.NativeErrorCode == (int)IppStatusCode.ServerErrorOperationNotSupported)
		{
			throw new NotSupportedException(ExceptionMessages.FormatIdentifyNotSupportedByPrinter(this.printerUri), exception);
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The page is laid out on the job's paper, else the printer's <c>media-default</c>, as images and text are, and
	/// sent as any PDF is: as it is, or as raster (ADR 0059).
	/// </remarks>
	public async Task<IPrintJob> PrintTestPageAsync(PrintOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(options);

		MediaSize paper = await this.ChooseConvertedPaperAsync(Latiprimere.DocumentFormat.Pdf, options, cancellationToken).ConfigureAwait(false);
		PrinterCapabilities capabilities = await this.GetCapabilitiesAsync(cancellationToken).ConfigureAwait(false);

		TestPageFacts facts = new TestPageFacts
		{
			Printer      = this.Info,
			PrintSystem  = this.context.DocumentFormats.ConvertsDocuments ? IppPrinter.CupsName : IppPrinter.NetworkName,
			Address      = IppPrinter.WithoutCredentials(this.printerUri),
			Capabilities = capabilities,
			Paper        = paper,
			PaperArea    = capabilities.FindPrintableArea(paper),
			PrintedAt    = this.context.TimeProvider.GetUtcNow()
		};

		using MemoryStream pdf = TestPageWriter.Write(facts);

		PrintOptions pageOptions = options with { JobName = options.JobName ?? TestPageWriter.JobName };

		return await this.SubmitAsync(PrintContent.FromPdf(pdf), pageOptions, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Writes a URI without any user name or password it carries, to show it.
	/// </summary>
	/// <param name="uri">The URI.</param>
	/// <returns>Its scheme, host, port and path.</returns>
	internal static string WithoutCredentials(Uri uri)
	{
		return uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
	}

	/// <summary>
	/// Lists the document formats the printer can be sent, itself or converted. Every format is listed for CUPS, which
	/// converts documents and lays out text itself, and for a printer that doesn't say what it takes.
	/// </summary>
	/// <returns>The formats.</returns>
	internal List<Latiprimere.DocumentFormat> ListDocumentFormats()
	{
		if (this.supportedFormats is null || this.context.DocumentFormats.ConvertsDocuments)
		{
			return [Latiprimere.DocumentFormat.Pdf, Latiprimere.DocumentFormat.Raw, Latiprimere.DocumentFormat.Jpeg, Latiprimere.DocumentFormat.Png, Latiprimere.DocumentFormat.Text];
		}

		bool takesPdf = this.TakesPdfOrRaster();
		bool takesRaw = this.supportedFormats.Contains(this.context.DocumentFormats.Raw, StringComparer.OrdinalIgnoreCase);
		bool takesJpeg = this.supportedFormats.Contains(IppDocumentFormats.Jpeg, StringComparer.OrdinalIgnoreCase);
		List<Latiprimere.DocumentFormat> formats = [];

		if (takesPdf)
		{
			formats.Add(Latiprimere.DocumentFormat.Pdf);
		}

		if (takesRaw)
		{
			formats.Add(Latiprimere.DocumentFormat.Raw);
		}

		if (takesPdf || takesJpeg)
		{
			formats.Add(Latiprimere.DocumentFormat.Jpeg);
		}

		if (takesPdf)
		{
			formats.Add(Latiprimere.DocumentFormat.Png);
			formats.Add(Latiprimere.DocumentFormat.Text);
		}

		return formats;
	}

	/// <summary>
	/// Reads every job attribute the printer accepts, with its supported values, for the vendor options and the label
	/// settings. They are an extra: a printer that refuses the request, or answers it with something unreadable, lists
	/// none, and that is logged.
	/// A printer that refuses it, with an IPP client error or an unreadable answer, isn't asked again, so it costs
	/// one round trip and one log entry, not one per read. A failure to connect may pass, so it is tried again.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The attributes as they were encoded; empty if they couldn't be read.</returns>
	/// <exception cref="OperationCanceledException">The request was cancelled.</exception>
	private async Task<IReadOnlyList<IppAttribute>> ReadJobTemplateAsync(CancellationToken cancellationToken)
	{
		if (this.refusesVendorOptions)
		{
			return Array.Empty<IppAttribute>();
		}

		try
		{
			IReadOnlyList<IppAttribute>? attributeList = await IppPrinterQueries
				.GetAttributeListAsync(this.context, this.printerUri, IppRequestedAttributes.VendorOptionAttributes, cancellationToken)
				.ConfigureAwait(false);

			return attributeList ?? Array.Empty<IppAttribute>();
		}
		catch (Exception exception) when (exception is PrintException || IppResponseErrors.IsUnreadableData(exception))
		{
			this.refusesVendorOptions = IppPrinter.IsRefusal(exception);
			IppLog.VendorOptionsUnreadable(this.context.Logger, this.printerUri, exception);

			return Array.Empty<IppAttribute>();
		}
	}

	/// <summary>
	/// Says what the printer asks for, from its <c>uri-authentication-supported</c>, to add to a refusal for
	/// authentication: an encrypted address to print to instead, Kerberos to turn on, or authentication Latiprimere
	/// can't give.
	/// </summary>
	/// <param name="refusal">The refusal, whose message may already say what the hint would.</param>
	/// <returns>The hint, or <see langword="null"/> when the printer's attributes add nothing.</returns>
	private string? CreateAuthenticationHint(PrintAuthenticationException refusal)
	{
		PrinterUriRequirements? requirements = this.UriRequirements;

		if (requirements is null)
		{
			return null;
		}

		// Kerberos, where the print system can send it (ADR 0086)
		if (requirements.AsksForKerberos && this.context.Security is { KerberosOptionName: { } optionName } security)
		{
			if (security.FindKerberos(this.printerUri) is null)
			{
				// Unless the refusal already says so, from the server's own challenge
				// Kerberos may be on, and send this printer nothing: at an IP address or a .local name, or kept to others
				return IppPrinter.IsKerberosChallenge(refusal)
					? null
					: security.HasKerberos && security.PrinterKerberosOptionName is { } printerOption
						? ExceptionMessages.FormatIppAuthenticationKerberosNotForPrinter(printerOption)
						: ExceptionMessages.FormatIppAuthenticationKerberosNotOn(optionName);
			}

			return requirements.SecureAlternative is null || security.FindKerberosToSend(this.printerUri) is not null
				? null
				: ExceptionMessages.FormatIppAuthenticationSecureAddressForKerberos(requirements.SecureAlternative);
		}

		// An access token, where the print system can send it (ADR 0094)
		if (requirements.AsksForAccessToken && this.context.Security is { AccessTokenOptionName: { } tokenOption } tokenSecurity)
		{
			if (tokenSecurity.FindAccessTokens(this.printerUri) is null)
			{
				// Unless the refusal already says so, from the printer's own challenge
				return Connections.IppConnectionHandler.IsAccessTokenChallenge(refusal)
					? null
					: ExceptionMessages.FormatIppAuthenticationAccessTokenNotOn(tokenOption);
			}

			return requirements.SecureAlternative is null
				? null
				: ExceptionMessages.FormatIppAuthenticationSecureAddressForKerberos(requirements.SecureAlternative);
		}

		if (requirements.AsksForUnsupportedAuthentication)
		{
			return ExceptionMessages.FormatIppAuthenticationMethodNotSupported(requirements.Authentication);
		}

		return requirements.SecureAlternative is null
			? null
			: ExceptionMessages.FormatIppAuthenticationSecureAddress(requirements.SecureAlternative);
	}

	/// <summary>
	/// Checks whether a refusal came from a server that asked only for Kerberos, and wasn't sent a token.
	/// </summary>
	/// <param name="refusal">The refusal.</param>
	/// <returns><see langword="true"/> when its message already names the option to set.</returns>
	private static bool IsKerberosChallenge(Exception refusal)
	{
		for (Exception? current = refusal; current is not null; current = current.InnerException)
		{
			if (current is Connections.KerberosChallengeException)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Checks whether a failure is the printer's answer, which asking again would only repeat: an IPP client error,
	/// such as client-error-attributes-or-values-not-supported, or an answer that can't be read.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns><see langword="true"/> for a refusal; <see langword="false"/> for one that may pass, such as a
	/// failure to connect.</returns>
	private static bool IsRefusal(Exception exception)
	{
		return IppResponseErrors.IsUnreadableData(exception)
			   || exception is PrintException { NativeErrorCode: >= (int)IppStatusCode.ClientErrorBadRequest and < (int)IppStatusCode.ServerErrorInternalError };
	}

	/// <summary>
	/// Checks whether a document goes to the printer in its own format: anything but an image or text does, and so
	/// does everything to CUPS, which converts images and lays out text itself. A printer reached directly takes a
	/// JPEG as it is when it lists <c>image/jpeg</c>, or lists no formats at all, as IPP Everywhere and AirPrint
	/// printers must take JPEG; a PNG or text is laid out as a PDF for it.
	/// </summary>
	/// <param name="format">The document's format.</param>
	/// <returns>Whether it goes as it is.</returns>
	private bool TakesAsItIs(Latiprimere.DocumentFormat format)
	{
		if (!DocumentConverter.CanConvert(format) || this.context.DocumentFormats.ConvertsDocuments)
		{
			return true;
		}

		return format == Latiprimere.DocumentFormat.Jpeg
			&& (this.supportedFormats is null || this.supportedFormats.Contains(IppDocumentFormats.Jpeg, StringComparer.OrdinalIgnoreCase));
	}

	/// <summary>
	/// Checks whether the printer can be sent a PDF: it takes PDF, or a raster format the options allow and there is
	/// a rasteriser to render it.
	/// </summary>
	/// <returns>Whether it can, when its formats are known.</returns>
	private bool TakesPdfOrRaster()
	{
		if (this.supportedFormats is null)
		{
			return true;
		}

		string pdf = this.context.DocumentFormats.GetMimeType(Latiprimere.DocumentFormat.Pdf);

		return this.supportedFormats.Contains(pdf, StringComparer.OrdinalIgnoreCase)
			|| (this.context.PdfRasterizer is not null && RasterJobPlanner.ChooseFormat(this.supportedFormats, this.context.RasterFormats) is not null);
	}

	/// <summary>
	/// Chooses the paper an image or text converted to PDF goes on: the job's, or the printer's default, after
	/// checking the PDF can be sent at all. The default is read once every few minutes at most.
	/// </summary>
	/// <param name="format">The document's format, for the message if it can't.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="cancellationToken">A token to cancel reading the printer's default.</param>
	/// <returns>The paper.</returns>
	/// <exception cref="NotSupportedException">The printer takes neither PDF nor a raster format Latiprimere can
	/// render it in, or its default paper has no known size.</exception>
	/// <exception cref="PrintException">The printer's default paper couldn't be read.</exception>
	private async Task<MediaSize> ChooseConvertedPaperAsync(Latiprimere.DocumentFormat format, PrintOptions options, CancellationToken cancellationToken)
	{
		if (!this.TakesPdfOrRaster())
		{
			string message = ExceptionMessages.FormatConvertedDocumentNotSupportedByPrinter
			(
				this.context.DocumentFormats.GetMimeType(format),
				string.Join(", ", this.supportedFormats ?? [])
			);

			throw new NotSupportedException(message);
		}

		if (options.MediaSize is not null)
		{
			return options.MediaSize;
		}

		(MediaSize? paper, string? name) = await this.ReadDefaultPaperAsync(cancellationToken).ConfigureAwait(false);

		return paper ?? throw new NotSupportedException(ExceptionMessages.FormatRasterMediaUnknown(name ?? string.Empty));
	}

	/// <summary>
	/// Reads the printer's default paper, from <c>media-default</c>.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The paper, or <see langword="null"/> when its name doesn't give its size; and the name, or
	/// <see langword="null"/> when the printer reports none.</returns>
	/// <exception cref="PrintException">The printer couldn't be asked.</exception>
	private async Task<(MediaSize? Paper, string? Name)> ReadDefaultPaperAsync(CancellationToken cancellationToken)
	{
		// Kept a few minutes, so a run of jobs asks once, yet paper changed at the printer is seen soon
		lock (this.defaultPaperLock)
		{
			if (this.defaultPaper is not null
				&& this.context.TimeProvider.GetElapsedTime(this.defaultPaperReadAt) < IppPrinter.DefaultPaperLifetime)
			{
				return (this.defaultPaper, this.defaultPaper.Name);
			}
		}

		IReadOnlyList<IppAttribute> attributes = await IppPrinterQueries
			.GetAttributeListAsync(this.context, this.printerUri, IppPrinter.MediaDefaultAttributes, cancellationToken)
			.ConfigureAwait(false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri));

		string? name = attributes
			.Where(attribute => attribute.Name == "media-default")
			.Select(attribute => attribute.Value as string)
			.FirstOrDefault();

		MediaSize? paper = name is null ? null : PwgMediaNames.ToMediaSize(name);

		if (paper is not null)
		{
			lock (this.defaultPaperLock)
			{
				this.defaultPaper = paper;
				this.defaultPaperReadAt = this.context.TimeProvider.GetTimestamp();
			}
		}

		return (paper, name);
	}

	/// <summary>
	/// Reads where the printer can print on one paper size (ADR 0061).
	/// </summary>
	/// <param name="paper">The paper size, listed or custom.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The size's printable area, or <see langword="null"/> if the printer doesn't give one.</returns>
	/// <exception cref="PrintException">The printer couldn't be asked, or its answer couldn't be read.</exception>
	private async Task<PrintableArea?> ReadPrintableAreaAsync(MediaSize paper, CancellationToken cancellationToken)
	{
		PrinterDescriptionAttributes attributes = await this.ReadPaperMarginsAsync(fresh: false, cancellationToken).ConfigureAwait(false);

		return this.ToPrintableAreas(attributes, [paper]).FirstOrDefault();
	}

	/// <summary>
	/// Reads the margins a document laid out here keeps clear, as far as the printer gives them (ADR 0061).
	/// </summary>
	/// <param name="paper">The paper the document goes on.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The margins, or <see langword="null"/> if the printer gives none or they couldn't be read, which is
	/// logged: the layout keeps its own then, as before.</returns>
	private async Task<PageMargins?> ReadLayoutMarginsAsync(MediaSize paper, CancellationToken cancellationToken)
	{
		try
		{
			PrintableArea? area = await this.ReadPrintableAreaAsync(paper, cancellationToken).ConfigureAwait(false);

			return area?.Margins;
		}
		catch (PrintException exception)
		{
			IppLog.LayoutMarginsUnavailable(this.context.Logger, this.printerUri, exception);

			return null;
		}
	}

	/// <summary>
	/// Reads the printable areas of the printer's sizes for its capabilities. They are an extra, as vendor options
	/// are: margins that couldn't be read leave none, which is logged.
	/// </summary>
	/// <param name="sizes">The sizes the printer lists.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The areas; empty if they couldn't be read.</returns>
	/// <exception cref="OperationCanceledException">The request was cancelled.</exception>
	private async Task<IReadOnlyList<PrintableArea>> ReadPrintableAreasAsync(IReadOnlyList<MediaSize> sizes, CancellationToken cancellationToken)
	{
		try
		{
			PrinterDescriptionAttributes margins = await this.ReadPaperMarginsAsync(fresh: true, cancellationToken).ConfigureAwait(false);

			return this.ToPrintableAreas(margins, sizes);
		}
		catch (Exception exception) when (exception is PrintException || IppResponseErrors.IsUnreadableData(exception))
		{
			IppLog.PaperMarginsUnavailable(this.context.Logger, this.printerUri, exception);

			return Array.Empty<PrintableArea>();
		}
	}

	/// <summary>
	/// Makes the printable areas of some sizes from the printer's margin attributes, leaving out any whose margins
	/// leave no room on the paper, which is logged.
	/// </summary>
	/// <param name="attributes">The attributes, from <see cref="ReadPaperMarginsAsync"/>.</param>
	/// <param name="sizes">The sizes.</param>
	/// <returns>The areas.</returns>
	/// <exception cref="PrintException">The attributes couldn't be read.</exception>
	private List<PrintableArea> ToPrintableAreas(PrinterDescriptionAttributes attributes, IReadOnlyList<MediaSize> sizes)
	{
		List<PrintableArea> areas;

		try
		{
			// Shared out among every size the printer lists, however many are asked about (the attributes carry
			// media-supported), so one size's area is the same as among all of them
			areas = IppPrintableAreaMapper.ToPrintableAreas(attributes, sizes, IppCapabilitiesMapper.ToMediaSizes(attributes));
		}
		catch (Exception exception) when (IppResponseErrors.IsUnreadableData(exception))
		{
			throw IppResponseErrors.CreateUnreadable(this.printerUri, exception);
		}

		// Margins wider than the paper would lay text out a character a page: the size is taken not to say
		foreach (PrintableArea implausible in areas.Where(area => !PrinterMarginsLayout.LeavesRoom(area.Margins, area.Size)))
		{
			IppLog.ImplausibleMargins(this.context.Logger, this.printerUri, implausible.Size.Name);
		}

		return areas.Where(area => PrinterMarginsLayout.LeavesRoom(area.Margins, area.Size)).ToList();
	}

	/// <summary>
	/// Reads the printer's margins for its paper sizes: <c>media-col-database</c> in a request of its own, allowed a
	/// larger answer, and the general <c>media-*-margin-supported</c> alone if even that can't be read or is refused
	/// (ADR 0061). A printer that refuses both is taken to give no margins, for a few minutes, as for one that
	/// answered.
	/// </summary>
	/// <param name="fresh">Whether to ask the printer even if the margins were read a few minutes ago.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The attributes; none when the printer refused.</returns>
	/// <exception cref="PrintException">The printer couldn't be asked, or is no longer there.</exception>
	private async Task<PrinterDescriptionAttributes> ReadPaperMarginsAsync(bool fresh, CancellationToken cancellationToken)
	{
		// Kept as the default paper is: a printer's database can run to hundreds of entries
		lock (this.paperMarginsLock)
		{
			if (!fresh
				&& this.paperMargins is not null
				&& this.context.TimeProvider.GetElapsedTime(this.paperMarginsReadAt) < IppPrinter.DefaultPaperLifetime)
			{
				return this.paperMargins;
			}
		}

		PrinterDescriptionAttributes? attributes;

		try
		{
			attributes = await IppPrinterQueries
				.GetAttributesAsync(this.context, this.printerUri, IppRequestedAttributes.PrintableAreaAttributes, cancellationToken, largeAnswer: true)
				.ConfigureAwait(false);
		}
		catch (PrintException exception) when (IppPrinter.IsUnreadableAnswer(exception) || IppPrinter.IsMarginsRefusal(exception))
		{
			// Too large even so, not IPP as it should be, or refused: the general margins are better than none
			IppLog.PaperMarginsDatabaseUnreadable(this.context.Logger, this.printerUri, exception);

			try
			{
				attributes = await IppPrinterQueries
					.GetAttributesAsync(this.context, this.printerUri, IppRequestedAttributes.MarginsSupportedAttributes, cancellationToken)
					.ConfigureAwait(false);
			}
			catch (PrintException refusal) when (IppPrinter.IsUnreadableAnswer(refusal) || IppPrinter.IsMarginsRefusal(refusal))
			{
				// Asking again would only repeat it, so it is kept as an answer with no margins
				IppLog.PaperMarginsRefused(this.context.Logger, this.printerUri, refusal);

				attributes = new PrinterDescriptionAttributes();
			}
		}

		attributes = attributes ?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri));

		lock (this.paperMarginsLock)
		{
			this.paperMargins = attributes;
			this.paperMarginsReadAt = this.context.TimeProvider.GetTimestamp();
		}

		return attributes;
	}

	/// <summary>
	/// Decides whether a failed request failed because its answer couldn't be read, as when it is larger than
	/// SharpIppNext allows, rather than because the printer couldn't be reached or refused it.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>Whether the answer was unreadable.</returns>
	private static bool IsUnreadableAnswer(PrintException exception)
	{
		return exception.InnerException is SharpIpp.Exceptions.IppResponseException { InnerException: not null and not HttpRequestException };
	}

	/// <summary>
	/// Decides whether a failed request for the printer's margins was refused with an IPP client error, as a
	/// printer that doesn't take one of the attributes may answer. A refusal for authentication isn't one: the
	/// printer would refuse the job too, and should say why.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns>Whether it was refused.</returns>
	private static bool IsMarginsRefusal(PrintException exception)
	{
		return exception is not PrintAuthenticationException
			&& exception.NativeErrorCode is >= (int)IppStatusCode.ClientErrorBadRequest and < (int)IppStatusCode.ServerErrorInternalError;
	}

	/// <summary>
	/// Checks a borderless job against its paper's printable area, and gives the job its paper, as
	/// <c>media-col</c>'s margins mean nothing without a size (ADR 0061).
	/// </summary>
	/// <param name="options">The job's options, with <see cref="PrintOptions.Borderless"/> set.</param>
	/// <param name="cancellationToken">A token to cancel reading the printer's paper.</param>
	/// <returns>The options, with the printer's default paper when they choose none and it is known.</returns>
	/// <exception cref="NotSupportedException">The printer says it can't print the paper to the edge.</exception>
	/// <exception cref="PrintException">The printer couldn't be asked.</exception>
	/// <remarks>
	/// A printer that doesn't say is sent the job, and decides, through Validate-Job where it takes it. A default
	/// paper whose name doesn't give its size goes with the margins alone, so the printer uses its own.
	/// </remarks>
	private async Task<PrintOptions> PrepareBorderlessAsync(PrintOptions options, CancellationToken cancellationToken)
	{
		MediaSize? paper = options.MediaSize ?? (await this.ReadDefaultPaperAsync(cancellationToken).ConfigureAwait(false)).Paper;

		if (paper is null)
		{
			return options;
		}

		PrintableArea? area = await this.ReadPrintableAreaAsync(paper, cancellationToken).ConfigureAwait(false);

		if (area is not null && !area.CanPrintBorderless)
		{
			string message = ExceptionMessages.FormatBorderlessNotSupportedByPrinter
			(
				IppPrinter.WithoutCredentials(this.printerUri),
				paper.DisplayName,
				paper.Name
			);

			throw new NotSupportedException(message);
		}

		return options with { MediaSize = paper };
	}

	/// <summary>
	/// Checks the printer accepts the document's format, when the supported formats are known, and plans a raster
	/// job for a PDF it can't take but can take as raster (ADR 0035).
	/// </summary>
	/// <param name="format">The document format.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="cancellationToken">A token to cancel reading the printer's raster attributes.</param>
	/// <returns>The raster job's plan, or <see langword="null"/> to send the document as it is.</returns>
	/// <exception cref="NotSupportedException">The printer doesn't accept the format, nor PDF as raster in a format
	/// the options allow; or it would, but there is no PDF rasteriser.</exception>
	/// <exception cref="PrintException">The printer's raster attributes couldn't be read.</exception>
	private async Task<RasterJobPlan?> PlanRasterAsync(Latiprimere.DocumentFormat format, PrintOptions options, CancellationToken cancellationToken)
	{
		string mimeType = this.context.DocumentFormats.GetMimeType(format);

		if (this.supportedFormats is null || this.supportedFormats.Contains(mimeType, StringComparer.OrdinalIgnoreCase))
		{
			return null;
		}

		string accepted = string.Join(", ", this.supportedFormats);
		RasterFormat? rasterFormat = format == Latiprimere.DocumentFormat.Pdf
			? RasterJobPlanner.ChooseFormat(this.supportedFormats, this.context.RasterFormats)
			: null;

		if (rasterFormat is null)
		{
			// A raster format the printer takes, which the application left out, deserves saying so
			string[] excluded = format == Latiprimere.DocumentFormat.Pdf
				? RasterJobPlanner.DefaultFormatOrder
					.Select(RasterJobPlanner.GetMimeType)
					.Where(rasterMimeType => this.supportedFormats.Contains(rasterMimeType, StringComparer.OrdinalIgnoreCase))
					.ToArray()
				: [];

			throw new NotSupportedException
			(
				excluded.Length > 0
					? ExceptionMessages.FormatPdfRasterFormatsExcluded(string.Join(", ", excluded))
					: ExceptionMessages.FormatDocumentFormatNotSupportedByPrinter(mimeType, accepted)
			);
		}

		if (this.context.PdfRasterizer is null)
		{
			throw new NotSupportedException(ExceptionMessages.FormatPdfNeedsRasterizerForPrinter(accepted));
		}

		return await this.PlanRasterAsync(rasterFormat.Value, options, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Checks whether a password, a PDF's or a job's, may go to the printer: over a protected connection, or over any
	/// once the application allows it.
	/// </summary>
	/// <param name="allowsPlainIpp">Whether the application allows this password over plain IPP.</param>
	/// <returns>Whether it may.</returns>
	private bool CanSendSecret(bool allowsPlainIpp)
	{
		return this.printerUri.Scheme == "ipps"
			|| this.context.ProtectsEveryRequest
			|| allowsPlainIpp;
	}

	/// <summary>
	/// Reads what the printer lists for resolutions and pages per sheet, kept a few minutes, so a batch of jobs asks
	/// once, yet a printer that changes is seen soon (ADR 0083).
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The attributes.</returns>
	/// <exception cref="PrintException">The printer couldn't be asked.</exception>
	private async Task<PrinterDescriptionAttributes> ReadSheetAttributesAsync(CancellationToken cancellationToken)
	{
		lock (this.sheetLock)
		{
			if (this.sheetAttributes is not null
				&& this.context.TimeProvider.GetElapsedTime(this.sheetAttributesReadAt) < IppPrinter.JobControlLifetime)
			{
				return this.sheetAttributes;
			}
		}

		PrinterDescriptionAttributes attributes = await IppPrinterQueries
			.GetAttributesAsync(this.context, this.printerUri, IppRequestedAttributes.SheetAttributes, cancellationToken)
			.ConfigureAwait(false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri));

		lock (this.sheetLock)
		{
			this.sheetAttributes = attributes;
			this.sheetAttributesReadAt = this.context.TimeProvider.GetTimestamp();
		}

		return attributes;
	}

	/// <summary>
	/// Tells whether the printer places a number of pages on each sheet itself: it lists the count in
	/// <c>number-up-supported</c> (ADR 0083).
	/// </summary>
	/// <param name="attributes">Its <see cref="IppRequestedAttributes.SheetAttributes"/>, or <see langword="null"/>
	/// when not read.</param>
	/// <param name="pagesPerSheet">The count.</param>
	/// <returns>Whether it does.</returns>
	internal static bool PlacesPages(PrinterDescriptionAttributes? attributes, int pagesPerSheet)
	{
		return attributes is not null && IppCapabilitiesMapper.ToPagesPerSheet(attributes).Contains(pagesPerSheet);
	}

	/// <summary>
	/// Chooses the <c>imposition-template</c> that asks the printer to make a booklet: <c>booklet</c>, or the older
	/// <c>signature</c>, whichever it lists, <c>booklet</c> first (ADR 0084).
	/// </summary>
	/// <param name="attributes">Its <see cref="IppRequestedAttributes.SheetAttributes"/> or capabilities, or
	/// <see langword="null"/> when not read.</param>
	/// <returns>The keyword, or <see langword="null"/> when it doesn't make booklets.</returns>
	internal static string? ChooseBookletImposition(PrinterDescriptionAttributes? attributes)
	{
		ImpositionTemplate[] listed = attributes is null ? [] : IppValueReader.ReadReference(attributes.ImpositionTemplateSupported) ?? [];
		string[] keywords = [.. listed.Select(template => template.Value)];

		return new[] { ImpositionTemplate.Booklet.Value, ImpositionTemplate.Signature.Value }
			.FirstOrDefault(keyword => keywords.Contains(keyword, StringComparer.Ordinal));
	}

	/// <summary>
	/// Tells whether a printer lists two-sided printing on the short edge, as a booklet Latiprimere lays out is printed.
	/// </summary>
	/// <param name="attributes">The printer's <see cref="IppRequestedAttributes.SheetAttributes"/>, or
	/// <see langword="null"/> if they weren't read.</param>
	/// <returns>Whether it lists <c>two-sided-short-edge</c> in <c>sides-supported</c>.</returns>
	internal static bool PrintsShortEdge(PrinterDescriptionAttributes? attributes)
	{
		Sides[] sides = attributes is null ? [] : IppValueReader.ReadReference(attributes.SidesSupported) ?? [];

		return sides.Any(side => side.Value == Sides.TwoSidedShortEdge.Value);
	}

	/// <summary>
	/// Tells whether Latiprimere can place a PDF's pages on sheets for this printer: it renders PDFs as raster, which
	/// needs a PDF rasteriser and a raster format the printer takes (ADR 0083).
	/// </summary>
	/// <returns>Whether it can.</returns>
	internal bool CanPlacePages()
	{
		return this.supportedFormats is not null
			&& this.context.PdfRasterizer is not null
			&& RasterJobPlanner.ChooseFormat(this.supportedFormats, this.context.RasterFormats) is not null;
	}

	/// <summary>
	/// Plans a PDF as raster so its pages are placed on sheets here, for a printer that doesn't place that many itself
	/// (ADR 0083).
	/// </summary>
	/// <param name="format">The document's format.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="attributes">The printer's <see cref="IppRequestedAttributes.SheetAttributes"/>.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The plan.</returns>
	/// <exception cref="NotSupportedException">The document isn't a PDF, or Latiprimere can't render it for this
	/// printer.</exception>
	private async Task<RasterJobPlan> PlanSheetsRasterAsync
	(
		Latiprimere.DocumentFormat    format,
		PrintOptions                  options,
		PrinterDescriptionAttributes? attributes,
		CancellationToken             cancellationToken
	)
	{
		if ((format != Latiprimere.DocumentFormat.Pdf || !this.CanPlacePages()) && options.Booklet)
		{
			throw new NotSupportedException(ExceptionMessages.FormatBookletNotSupported(IppPrinter.WithoutCredentials(this.printerUri)));
		}

		if (format != Latiprimere.DocumentFormat.Pdf || !this.CanPlacePages())
		{
			List<int> listed = attributes is null ? [] : IppCapabilitiesMapper.ToPagesPerSheet(attributes);
			string counts = listed.Count > 0 ? string.Join(", ", listed) : "none listed";

			throw new NotSupportedException
			(
				ExceptionMessages.FormatPagesPerSheetNotSupported(IppPrinter.WithoutCredentials(this.printerUri), options.PagesPerSheet, counts)
			);
		}

		RasterFormat rasterFormat = RasterJobPlanner.ChooseFormat(this.supportedFormats!, this.context.RasterFormats)!.Value;

		return await this.PlanRasterAsync(rasterFormat, options, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Refuses a resolution the printer doesn't list, for a job it renders itself; a printer that lists none is sent
	/// it, and decides (ADR 0083).
	/// </summary>
	/// <param name="resolution">The resolution asked for.</param>
	/// <param name="attributes">The printer's <see cref="IppRequestedAttributes.SheetAttributes"/>.</param>
	/// <exception cref="NotSupportedException">The printer lists resolutions, and not this one.</exception>
	private void CheckResolution(PrintResolution resolution, PrinterDescriptionAttributes? attributes)
	{
		List<PrintResolution> listed = attributes is null ? [] : IppCapabilitiesMapper.ToResolutions(attributes);

		if (listed.Count > 0 && !listed.Contains(resolution))
		{
			throw new NotSupportedException
			(
				ExceptionMessages.FormatResolutionNotSupported(IppPrinter.WithoutCredentials(this.printerUri), resolution, string.Join(", ", listed))
			);
		}
	}

	/// <summary>
	/// Plans a password-protected PDF as raster, for a printer that would take the PDF but not its password, or that
	/// takes its password but is reached over a connection the password mustn't cross.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="isWithheld">Whether the printer takes the password, but the connection isn't protected.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The plan.</returns>
	/// <exception cref="NotSupportedException">The printer takes no raster format Latiprimere writes, its formats
	/// aren't known, as for a CUPS queue, or no PDF rasteriser is registered.</exception>
	private async Task<RasterJobPlan> PlanPasswordRasterAsync(PrintOptions options, bool isWithheld, CancellationToken cancellationToken)
	{
		RasterFormat? rasterFormat = this.supportedFormats is null
			? null
			: RasterJobPlanner.ChooseFormat(this.supportedFormats, this.context.RasterFormats);

		if (rasterFormat is null || this.context.PdfRasterizer is null)
		{
			throw new NotSupportedException
			(
				isWithheld
					? ExceptionMessages.FormatPdfPasswordNotSentInClear(this.printerUri)
					: ExceptionMessages.FormatPdfPasswordNotSupported(this.printerUri)
			);
		}

		if (isWithheld)
		{
			IppLog.PasswordWithheldOverPlainIpp(this.context.Logger, this.printerUri);
		}

		return await this.PlanRasterAsync(rasterFormat.Value, options, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Reads what the printer needs to plan a raster job, and plans it.
	/// </summary>
	/// <param name="rasterFormat">The raster format chosen.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The plan.</returns>
	/// <exception cref="PrintException">The printer is no longer there.</exception>
	private async Task<RasterJobPlan> PlanRasterAsync(RasterFormat rasterFormat, PrintOptions options, CancellationToken cancellationToken)
	{
		IReadOnlyList<IppAttribute> attributes = await IppPrinterQueries
			.GetAttributeListAsync(this.context, this.printerUri, RasterJobPlanner.Attributes, cancellationToken)
			.ConfigureAwait(false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri));

		RasterJobPlan plan = RasterJobPlanner.Plan(rasterFormat, attributes, options, this.context.MaxRenderDpi);

		// The colour modes come in the same answer, so a colour mode that needs them asks no more (ADR 0067)
		this.colorModes ??= new ListedKeywords(IppPrinter.ReadValues(attributes, IppRequestedAttributes.PrintColorModeSupported));
		IppLog.PrintingAsRaster(this.context.Logger, this.printerUri, plan.MimeType, plan.Settings.ColorSpace, new RasterResolution(plan.Settings.Dpi, plan.Settings.DpiDown), plan.Gzip);

		return plan;
	}

	/// <summary>
	/// Reads the colour modes the printer lists, for a colour mode sent as the printer lists them: monochrome, which
	/// goes as <c>bi-level</c> to a printer with only that, bi-level, and auto (ADR 0067). They are read once for
	/// this object, or with a raster job's attributes, as a printer's list doesn't change.
	/// </summary>
	/// <param name="colorMode">The job's colour mode.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The <c>print-color-mode-supported</c> keywords, or <see langword="null"/> when the mode doesn't
	/// depend on them, the printer doesn't list them, or it couldn't be asked, when each mode's own keyword is sent
	/// and the printer decides, through Validate-Job where it takes it.</returns>
	private async Task<IReadOnlyCollection<string>?> ReadColorModesAsync(ColorMode colorMode, CancellationToken cancellationToken)
	{
		if (colorMode is not (ColorMode.Monochrome or ColorMode.BiLevel or ColorMode.Auto))
		{
			return null;
		}

		this.colorModes ??= await this.ReadKeywordsAsync(IppRequestedAttributes.PrintColorModeSupported, cancellationToken).ConfigureAwait(false);

		return this.colorModes.Keywords;
	}

	/// <summary>
	/// Checks whether a JPEG the printer takes as it is would go in a reverse orientation it doesn't list, so it is
	/// laid out as a PDF instead, whose page turns itself (ADR 0067). Its list is read once for this object. A printer
	/// that can't be sent a PDF is sent the JPEG as it is, and decides.
	/// </summary>
	/// <param name="format">The document's format.</param>
	/// <param name="orientation">The job's orientation.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>Whether it can't be turned as asked.</returns>
	private async Task<bool> CantTurnAsync(Latiprimere.DocumentFormat format, PageOrientation orientation, CancellationToken cancellationToken)
	{
		if (format != Latiprimere.DocumentFormat.Jpeg || !PageTurns.IsReverse(orientation) || !this.TakesPdfOrRaster())
		{
			return false;
		}

		this.orientations ??= await this.ReadKeywordsAsync(IppRequestedAttributes.OrientationRequestedSupported, cancellationToken).ConfigureAwait(false);

		string keyword = ((int)IppJobTemplateMapper.ToOrientation(orientation)!.Value).ToString(CultureInfo.InvariantCulture);

		return this.orientations.Keywords?.Contains(keyword, StringComparer.Ordinal) != true;
	}

	/// <summary>
	/// Reads one attribute the printer lists, as its values' text: keywords as they are, enums as their numbers.
	/// </summary>
	/// <param name="name">The attribute.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The values; none known when the printer doesn't list it or couldn't be asked, which is logged, as the
	/// job can go on without it.</returns>
	private async Task<ListedKeywords> ReadKeywordsAsync(string name, CancellationToken cancellationToken)
	{
		try
		{
			IReadOnlyList<IppAttribute>? attributes = await IppPrinterQueries
				.GetAttributeListAsync(this.context, this.printerUri, [name], cancellationToken)
				.ConfigureAwait(false);

			return new ListedKeywords(attributes is null ? null : IppPrinter.ReadValues(attributes, name));
		}
		catch (PrintException exception)
		{
			IppLog.AttributeUnavailable(this.context.Logger, this.printerUri, name, exception);

			return new ListedKeywords(null);
		}
	}

	/// <summary>
	/// Reads an attribute's values as text from an attribute list: keywords as they are, enums as their numbers.
	/// </summary>
	/// <param name="attributes">The list.</param>
	/// <param name="name">The attribute.</param>
	/// <returns>The values, or <see langword="null"/> when the list doesn't have the attribute.</returns>
	private static string[]? ReadValues(IReadOnlyList<IppAttribute> attributes, string name)
	{
		List<IppAttribute>? values = IppVendorOptionMapper.GroupTopLevel(attributes).GetValueOrDefault(name);

		if (values is null || values.Count == 0)
		{
			return null;
		}

		return values
			.Select
			(
				attribute => attribute.Value switch
				{
					string text => text,
					StringWithLanguage text => text.Value,
					int number => number.ToString(CultureInfo.InvariantCulture),
					_ => null,
				}
			)
			.OfType<string>()
			.ToArray();
	}

	/// <summary>
	/// What a printer lists for one attribute, once read: kept even when it lists nothing, so it is asked once.
	/// </summary>
	/// <param name="Keywords">The values, or <see langword="null"/> when not listed or not known.</param>
	private sealed record ListedKeywords(IReadOnlyCollection<string>? Keywords);

	/// <summary>
	/// Makes the <c>document-password</c> operation attribute for a PDF's password, if the printer takes one that
	/// long (PWG 5100.13: <c>document-password-supported</c> is the longest it takes, in octets, and 0 for none).
	/// </summary>
	/// <param name="password">The password.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The attribute, or <see langword="null"/> if the printer can't be sent the password.</returns>
	/// <exception cref="PrintException">The printer is no longer there.</exception>
	private async Task<IppAttribute?> CreatePasswordAttributeAsync(string password, CancellationToken cancellationToken)
	{
		IReadOnlyList<IppAttribute> attributes = await IppPrinterQueries
			.GetAttributeListAsync(this.context, this.printerUri, IppPrinter.PasswordAttributes, cancellationToken)
			.ConfigureAwait(false)
			?? throw new PrintException(ExceptionMessages.FormatPrinterNoLongerAvailable(this.printerUri));

		int longest = attributes
			.Where(attribute => attribute.Name == IppPrinter.DocumentPasswordSupported)
			.Select(attribute => attribute.Value is int octets ? octets : 0)
			.FirstOrDefault();

		// As bytes: SharpIppNext writes a string value as ASCII, which would turn other characters into question marks
		byte[] octets = System.Text.Encoding.UTF8.GetBytes(password);

		return longest > 0 && octets.Length <= longest
			? new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, IppPrinter.DocumentPassword, octets)
			: null;
	}

	/// <summary>
	/// Sends the Print-Job request, sending it again while the printer is busy with another job, for up to
	/// <see cref="IppPrintContext.BusyRetryDuration"/>.
	/// </summary>
	/// <param name="request">The request, without its document.</param>
	/// <param name="document">The document, sent from its start on each attempt.</param>
	/// <param name="vendorAttributes">Attributes from the vendor options.</param>
	/// <param name="cancellationToken">A token to cancel the request or the wait between attempts.</param>
	/// <returns>The printer's response.</returns>
	/// <exception cref="PrintException">The printer rejected the job, or was still busy when the time ran out.</exception>
	private Task<PrintJobResponse> SendPrintJobAsync
	(
		PrintJobRequest     request,
		IppJobDocument      document,
		IppVendorAttributes vendorAttributes,
		CancellationToken   cancellationToken
	)
	{
		return this.SendWhileBusyAsync
		(
			token => document.SendAsync(this.context.Client, request, vendorAttributes, token),
			document.CanResend,
			cancellationToken
		);
	}

	/// <summary>
	/// Sends a request, and sends it again while the printer says it is busy, for as long as the context allows.
	/// </summary>
	/// <typeparam name="TResponse">The response's type.</typeparam>
	/// <param name="send">Sends the request, from its document's start.</param>
	/// <param name="canResend">Whether it can be sent again: false for a document that can be read once.</param>
	/// <param name="cancellationToken">A token to cancel the request and the waits.</param>
	/// <returns>The printer's response.</returns>
	/// <exception cref="PrintException">The printer refused the request, or stayed busy.</exception>
	private async Task<TResponse> SendWhileBusyAsync<TResponse>
	(
		Func<CancellationToken, Task<TResponse>> send,
		bool                                     canResend,
		CancellationToken                        cancellationToken
	)
	{
		long startTimestamp = this.context.TimeProvider.GetTimestamp();
		TimeSpan delay = this.context.BusyRetryFirstDelay;

		while (true)
		{
			try
			{
				return await send(cancellationToken).ConfigureAwait(false);
			}
			catch (PrintException exception) when (canResend && this.CanRetryBusy(exception, startTimestamp, delay))
			{
				// The printer is working on another job; wait, then send the request again
				IppTelemetry.RecordBusyRetry(delay);
				await Task.Delay(delay, this.context.TimeProvider, cancellationToken).ConfigureAwait(false);
				delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, this.context.BusyRetryMaxDelay.Ticks));
			}
		}
	}

	/// <summary>
	/// Creates a job with Create-Job, then sends it each document with Send-Document, the last saying so; and cancels
	/// the job if any of them fails, so half a set doesn't print, nor a job wait for the rest (ADR 0087).
	/// </summary>
	/// <param name="request">The Print-Job request the job's attributes are taken from.</param>
	/// <param name="documents">The documents, in order.</param>
	/// <param name="vendorAttributes">Attributes from the vendor options and the office settings, sent with
	/// Create-Job.</param>
	/// <param name="cancellationToken">A token to cancel the submission.</param>
	/// <returns>The job's number, or 0 where Create-Job gave none.</returns>
	/// <exception cref="PrintException">The printer refused the job or a document, or couldn't be reached. A document
	/// refused because the job had ended, as when the printer gave up waiting for it, is said to be.</exception>
	private async Task<int> SendDocumentsAsync
	(
		PrintJobRequest             request,
		IReadOnlyList<PrintContent> documents,
		IppVendorAttributes         vendorAttributes,
		CancellationToken           cancellationToken
	)
	{
		CreateJobRequest createRequest = new CreateJobRequest
		{
			OperationAttributes = new CreateJobOperationAttributes
			{
				PrinterUri         = request.OperationAttributes?.PrinterUri,
				RequestingUserName = request.OperationAttributes?.RequestingUserName,
				JobName            = request.OperationAttributes?.JobName
			},
			JobTemplateAttributes = request.JobTemplateAttributes
		};

		// It carries no document, so a busy printer is asked again at no cost
		CreateJobResponse created = await this
			.SendWhileBusyAsync(token => this.context.Client.CreateJobAsync(createRequest, vendorAttributes, token), canResend: true, cancellationToken)
			.ConfigureAwait(false);

		int jobNumber = created.JobAttributes?.JobId ?? 0;

		if (jobNumber <= 0)
		{
			return 0;
		}

		try
		{
			for (int index = 0; index < documents.Count; index++)
			{
				try
				{
					await this
						.SendDocumentAsync(request, jobNumber, documents[index].Content, index == documents.Count - 1, cancellationToken)
						.ConfigureAwait(false);
				}
				catch (PrintException exception) when (exception.NativeErrorCode == (int)IppStatusCode.ClientErrorNotPossible)
				{
					// The job ended while it waited for this document: most likely the printer gave up waiting, which the
					// printer's status alone doesn't say
					string message = ExceptionMessages.FormatSendDocumentJobEnded(IppPrinter.WithoutCredentials(this.printerUri), index + 1, documents.Count);

					throw new PrintException(message, exception) { NativeErrorCode = exception.NativeErrorCode };
				}
				catch (PrintException exception) when (index > 0 && exception is PrinterUnreachableException or PrintAuthenticationException { IsCredentialUnavailable: true })
				{
					// The printer took the documents before this one, so part of the job may be on it: not a failure
					// that left nothing sent, which a caller such as the outbox could safely send again (ADR 0088)
					string message = ExceptionMessages.FormatSendDocumentUnreachable(IppPrinter.WithoutCredentials(this.printerUri), index + 1, documents.Count);

					throw new PrintException(message, exception) { NativeErrorCode = exception.NativeErrorCode };
				}
			}
		}
		catch
		{
			// Whatever stopped it, cancelled or failed, the job holds part of the set
			await this.CancelPartSentJobAsync(jobNumber).ConfigureAwait(false);

			throw;
		}

		IppLog.PrintingDocumentsSentSeparately(this.context.Logger, this.printerUri, documents.Count);

		return jobNumber;
	}

	/// <summary>
	/// Sends one of a created job's documents with Send-Document, and sends it again from its start while the printer is
	/// busy, where it can be read again.
	/// </summary>
	/// <param name="request">The Print-Job request the printer, user and format are taken from.</param>
	/// <param name="jobNumber">The job.</param>
	/// <param name="content">The document, sent from where it stands.</param>
	/// <param name="isLast">Whether it is the job's last document.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>A task that completes once the printer has the document.</returns>
	/// <exception cref="PrintException">The printer refused the document, or couldn't be reached.</exception>
	private async Task SendDocumentAsync(PrintJobRequest request, int jobNumber, Stream content, bool isLast, CancellationToken cancellationToken)
	{
		long? start = content.CanSeek ? content.Position : null;
		bool isSent = false;

		await this.SendWhileBusyAsync
		(
			token =>
			{
				if (isSent)
				{
					content.Position = start!.Value;
				}

				isSent = true;

				SendDocumentRequest sendRequest = new SendDocumentRequest
				{
					Document            = content,
					OperationAttributes = new SendDocumentOperationAttributes
					{
						PrinterUri         = request.OperationAttributes?.PrinterUri,
						JobId              = new IppValue<int>(jobNumber),
						RequestingUserName = request.OperationAttributes?.RequestingUserName,
						DocumentFormat     = request.OperationAttributes?.DocumentFormat,
						LastDocument       = isLast
					}
				};

				return this.context.Client.SendDocumentAsync(sendRequest, token);
			},
			start is not null,
			cancellationToken
		).ConfigureAwait(false);
	}

	/// <summary>
	/// Cancels a job whose documents weren't all sent. A failure is logged, not thrown, so the caller hears why the job
	/// failed, not why it couldn't be cancelled.
	/// </summary>
	/// <param name="jobNumber">The job.</param>
	/// <returns>A task that completes once the printer has answered.</returns>
	private async Task CancelPartSentJobAsync(int jobNumber)
	{
		CancelJobRequest cancelRequest = new CancelJobRequest
		{
			OperationAttributes = new CancelJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(this.printerUri),
				JobId              = new IppValue<int>(jobNumber),
				RequestingUserName = new StringWithLanguage(this.context.RequestingUserName)
			}
		};

		try
		{
			// Not with the caller's token, which may be what stopped the job
			await this.context.Client.CancelJobAsync(cancelRequest, CancellationToken.None).ConfigureAwait(false);
		}
		catch (PrintException exception)
		{
			IppLog.PartSentJobNotCancelled(this.context.Logger, exception, this.printerUri, jobNumber);
		}
	}

	/// <summary>
	/// Sends Validate-Job with the job's attributes, when the context asks for it and the printer lists the operation
	/// (ADR 0033). Attributes the printer accepts the job without are logged.
	/// </summary>
	/// <param name="request">The Print-Job request, whose attributes are checked.</param>
	/// <param name="vendorAttributes">The job's vendor attributes, checked too.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>A task that completes when the attributes are accepted, or when the printer couldn't check them
	/// now, as when it is busy: then Print-Job goes ahead and meets the same check.</returns>
	/// <exception cref="PrintException">The printer refused the attributes (an IPP client error), or couldn't be
	/// reached; nothing has been uploaded.</exception>
	private async Task ValidateAsync(PrintJobRequest request, IppVendorAttributes vendorAttributes, CancellationToken cancellationToken)
	{
		if (!this.context.ValidateJobs || !this.supportsValidateJob)
		{
			return;
		}

		ValidateJobRequest validateRequest = new ValidateJobRequest
		{
			OperationAttributes = new ValidateJobOperationAttributes
			{
				PrinterUri         = request.OperationAttributes?.PrinterUri,
				RequestingUserName = request.OperationAttributes?.RequestingUserName,
				DocumentFormat     = request.OperationAttributes?.DocumentFormat,
				JobName            = request.OperationAttributes?.JobName
			},
			JobTemplateAttributes = request.JobTemplateAttributes
		};

		try
		{
			IReadOnlyList<string> ignored = await this.context.Client.ValidateJobAsync(validateRequest, vendorAttributes, cancellationToken).ConfigureAwait(false);

			// Not a refusal: the HP ENVY 5540 and Canon TS7500i name copies so too, and print them (ADR 0033)
			if (ignored.Count > 0)
			{
				IppLog.SettingsIgnored(this.context.Logger, this.printerUri, string.Join(", ", ignored));
			}
		}
		catch (PrintException exception) when (exception.NativeErrorCode >= (int)IppStatusCode.ServerErrorInternalError)
		{
			// A server error, such as busy, isn't a judgement of the job: Print-Job retries a busy printer, and would
			// meet any refusal itself
			IppLog.ValidationSkipped(this.context.Logger, this.printerUri, exception);
		}
	}

	/// <summary>
	/// Decides whether a failed Print-Job is worth sending again.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <param name="startTimestamp">When the first attempt started, from the context's clock.</param>
	/// <param name="delay">The wait before the next attempt.</param>
	/// <returns>Whether the printer was busy and the next attempt still starts within the retry duration.</returns>
	private bool CanRetryBusy(PrintException exception, long startTimestamp, TimeSpan delay)
	{
		if (exception.NativeErrorCode != (int)IppStatusCode.ServerErrorBusy)
		{
			return false;
		}

		TimeSpan elapsed = this.context.TimeProvider.GetElapsedTime(startTimestamp);

		return elapsed + delay <= this.context.BusyRetryDuration;
	}

	/// <summary>
	/// Gets the MIME type a document is sent as: the raster format it is rendered to, or its own.
	/// </summary>
	/// <param name="content">The document to print.</param>
	/// <param name="rasterPlan">The plan for a PDF sent as raster, or <see langword="null"/>.</param>
	/// <returns>The MIME type.</returns>
	private string GetMimeTypeSent(PrintContent content, RasterJobPlan? rasterPlan)
	{
		return rasterPlan?.MimeType ?? this.context.DocumentFormats.GetMimeType(content.Format);
	}

	/// <summary>
	/// Builds the Print-Job request for a document, without the document, which is added as it is sent.
	/// </summary>
	/// <param name="content">The document to print.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="rasterPlan">The plan for a PDF sent as raster, or <see langword="null"/>.</param>
	/// <param name="colorModes">The printer's <c>print-color-mode-supported</c>, or <see langword="null"/> when not
	/// read or not listed.</param>
	/// <param name="bookletImposition">The <c>imposition-template</c> that asks the printer for a booklet, as it
	/// spells it, or <see langword="null"/> for none.</param>
	/// <returns>The request.</returns>
	private PrintJobRequest CreatePrintJobRequest
	(
		PrintContent                 content,
		PrintOptions                 options,
		RasterJobPlan?               rasterPlan,
		IReadOnlyCollection<string>? colorModes,
		string?                      bookletImposition
	)
	{
		string mimeType = this.GetMimeTypeSent(content, rasterPlan);
		options = IppPrinter.WithCollatedCopies(options, this.context.VendorOptionPrefixes);
		JobTemplateAttributes jobAttributes = IppJobTemplateMapper.ToJobTemplateAttributes(options, colorModes);

		if (bookletImposition is not null)
		{
			jobAttributes.ImpositionTemplate = new IppValue<ImpositionTemplate>(new ImpositionTemplate(bookletImposition));
		}

		if (rasterPlan is not null)
		{
			// The pages are turned, chosen and placed on sheets as they are rendered, at the resolution in the pages'
			// headers, so the printer mustn't turn, choose or place them again (ADR 0083)
			jobAttributes.OrientationRequested = null;
			jobAttributes.PageRanges = null;
			jobAttributes.NumberUp = null;
			jobAttributes.PrinterResolution = null;
			jobAttributes.ImpositionTemplate = null;
		}

		// An image sent as it is is sized by the printer. A PDF it is asked to turn is shrunk to fit, as the raster
		// path does; a caller's own scaling option wins. macOS's CUPS ignores it, so its pages are turned here instead
		PrintScaling? scaling = ImageDocumentConverter.IsImage(content.Format)
			? IppJobTemplateMapper.ToPrintScaling(options.Scaling)
			: IppPrinter.ChooseTurnedPdfScaling(content.Format, jobAttributes, options, this.context.VendorOptionPrefixes);

		if (scaling is not null && !this.ShrinksWithFitToPage(content, options))
		{
			jobAttributes.PrintScaling = new IppValue<PrintScaling>(scaling.Value);
		}

		return new PrintJobRequest
		{
			OperationAttributes = new PrintJobOperationAttributes
			{
				PrinterUri         = new IppValue<Uri>(this.printerUri),
				RequestingUserName = new StringWithLanguage(this.context.RequestingUserName),
				DocumentFormat     = new IppValue<IppDocumentFormat>(new IppDocumentFormat(mimeType)),
				// The explicit cast matters: a bare null would convert through StringWithLanguage's implicit
				// string conversion and send an empty job-name instead of omitting the attribute
				JobName            = options.JobName is null
					? (StringWithLanguage?)null
					: new StringWithLanguage(options.JobName),
				Compression        = rasterPlan?.Gzip == true ? new IppValue<Compression>(Compression.Gzip) : null
			},
			JobTemplateAttributes = jobAttributes
		};
	}

	/// <summary>
	/// Asks for collated copies where the job doesn't say, as Windows makes them. Left to the printer they may come out
	/// page by page: the HP ENVY 5540 names that as its default, and macOS's CUPS makes them so for it (ADR 0056).
	/// </summary>
	/// <param name="options">The print options.</param>
	/// <param name="prefixes">The vendor option prefixes this print system reads.</param>
	/// <returns>The options, collated if there is more than one copy and neither <see cref="PrintOptions.Collate"/> nor
	/// a vendor option says how.</returns>
	private static PrintOptions WithCollatedCopies(PrintOptions options, IReadOnlyList<string> prefixes)
	{
		bool isUndecided = options.Collate is null
			&& options.Copies > PrintOptions.MinimumCopies
			&& !IppVendorAttributeMapper.SetsCollation(options.VendorOptions, prefixes);

		return isUndecided ? options with { Collate = true } : options;
	}

	/// <summary>
	/// Works out whether a job's pages are left to macOS's own CUPS to size, one to a sheet: a PDF, with no vendor option
	/// that sizes, turns or places them. It shrinks pages placed several to a sheet, images and text itself.
	/// </summary>
	/// <param name="content">The document.</param>
	/// <param name="options">The print options.</param>
	/// <returns>Whether they are.</returns>
	private bool LeavesPagesToMacOS(PrintContent content, PrintOptions options)
	{
		return this.context.UsesMacOSFilters
			&& content.Format == Latiprimere.DocumentFormat.Pdf
			&& options.PagesPerSheet == 1
			&& !options.Booklet
			&& !IppVendorAttributeMapper.SetsScaling(options.VendorOptions, this.context.VendorOptionPrefixes)
			&& !IppVendorAttributeMapper.SetsLayout(options.VendorOptions, this.context.VendorOptionPrefixes);
	}

	/// <summary>
	/// Works out whether macOS's CUPS is asked to shrink pages larger than their paper, with its own <c>fit-to-page</c>.
	/// It leaves a page that fits as it is, but doesn't turn one, so not with an orientation that needs it to.
	/// </summary>
	/// <param name="content">The document.</param>
	/// <param name="options">The print options.</param>
	/// <returns>Whether it is.</returns>
	private bool ShrinksWithFitToPage(PrintContent content, PrintOptions options)
	{
		return this.LeavesPagesToMacOS(content, options) && !IppPrinter.IsTurned(options.Orientation);
	}

	/// <summary>
	/// Works out whether a job's pages are to be turned here, for macOS's CUPS. A PDF with a password isn't: the new one
	/// would have none.
	/// </summary>
	/// <param name="content">The document.</param>
	/// <param name="options">The print options.</param>
	/// <returns>Whether they are.</returns>
	private bool TurnsPagesItself(PrintContent content, PrintOptions options)
	{
		return this.LeavesPagesToMacOS(content, options)
			&& IppPrinter.IsTurned(options.Orientation)
			&& content.Password is null
			&& this.context.Combiner is IPdfComposer and IPdfRasterizer;
	}

	/// <summary>
	/// Works out whether an orientation turns an ordinary, portrait page.
	/// </summary>
	/// <param name="orientation">The orientation.</param>
	/// <returns>Whether it does.</returns>
	private static bool IsTurned(PageOrientation orientation)
	{
		return orientation is not (PageOrientation.PrinterDefault or PageOrientation.Portrait);
	}

	/// <summary>
	/// Turns a PDF's pages on the job's paper, shrunk to fit, off the caller's thread.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <param name="options">The print options, with the orientation.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>The new PDF; or <see langword="null"/> when it can't be made, which is logged, so the job still goes,
	/// turned by CUPS: the printer doesn't give its paper's size, or the document is protected or can't be read.</returns>
	/// <exception cref="OperationCanceledException">The token was cancelled.</exception>
	private async Task<MemoryStream?> TurnPagesAsync(MemoryStream pdf, PrintOptions options, CancellationToken cancellationToken)
	{
		IPdfCombiner? combiner = this.context.Combiner;

		if (combiner is not IPdfComposer composer || combiner is not IPdfRasterizer rasterizer)
		{
			return null;
		}

		try
		{
			MediaSize? paper = options.MediaSize ?? (await this.ReadDefaultPaperAsync(cancellationToken).ConfigureAwait(false)).Paper;

			if (paper is null)
			{
				return null;
			}

			MemoryStream? turned = await Task
				.Run(() => TurnedSheets.Make(rasterizer, composer, pdf, paper, options.Orientation, cancellationToken), cancellationToken)
				.ConfigureAwait(false);

			if (turned is not null)
			{
				IppLog.PrintingTurnedPdf(this.context.Logger, this.printerUri, options.Orientation);
			}

			return turned;
		}
		catch (PrintException exception)
		{
			IppLog.PdfNotTurned(this.context.Logger, exception, this.printerUri);

			return null;
		}
	}

	/// <summary>
	/// Reads a stream into memory, from its position to its end.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>What was in it, from its start.</returns>
	private static async Task<MemoryStream> CopyAsync(Stream stream, CancellationToken cancellationToken)
	{
		MemoryStream copy = new MemoryStream();

		try
		{
			await stream.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
			copy.Position = 0;

			return copy;
		}
		catch
		{
			await copy.DisposeAsync().ConfigureAwait(false);

			throw;
		}
	}

	/// <summary>
	/// Chooses the <c>print-scaling</c> for a PDF the printer is asked to turn.
	/// </summary>
	/// <param name="format">The document's format.</param>
	/// <param name="jobAttributes">The job's attributes, without <c>orientation-requested</c> when the pages are
	/// turned as they are rendered.</param>
	/// <param name="options">The print options, whose vendor options may size the pages themselves.</param>
	/// <param name="prefixes">The vendor option prefixes this print system reads.</param>
	/// <returns><c>auto-fit</c>, which shrinks a page only when it doesn't fit, or <see langword="null"/> to leave
	/// the scaling to the printer.</returns>
	private static PrintScaling? ChooseTurnedPdfScaling
	(
		Latiprimere.DocumentFormat format,
		JobTemplateAttributes      jobAttributes,
		PrintOptions               options,
		IReadOnlyList<string>      prefixes
	)
	{
		bool turnsPdf = format == Latiprimere.DocumentFormat.Pdf && jobAttributes.OrientationRequested is not null;

		return turnsPdf && !IppVendorAttributeMapper.SetsScaling(options.VendorOptions, prefixes)
			? PrintScaling.AutoFit
			: (PrintScaling?)null;
	}

	/// <summary>
	/// Reads the IPP <c>job-id</c> from one of this printer's job IDs.
	/// </summary>
	/// <param name="jobId">The job ID.</param>
	/// <param name="jobNumber">The <c>job-id</c>, if it is one.</param>
	/// <returns>Whether it is an ID this printer could have given: its prefix, then a positive whole number.</returns>
	private bool TryParseJobId(string jobId, out int jobNumber)
	{
		jobNumber = 0;

		if (!jobId.StartsWith(this.JobIdPrefix, StringComparison.Ordinal))
		{
			return false;
		}

		return int.TryParse(jobId.AsSpan(this.JobIdPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out jobNumber)
			&& jobNumber > 0;
	}

	/// <summary>
	/// Checks that a job found by its ID is on this printer. CUPS numbers jobs across all its queues, so another
	/// queue's job answers too; a network printer has only its own.
	/// </summary>
	/// <param name="attributes">The job's attributes, as the printer answered.</param>
	/// <returns>
	/// <see langword="false"/> only for a CUPS queue's job that names another queue; <see langword="true"/> otherwise,
	/// including when the job doesn't say, as network printers don't always name themselves by the URI they were
	/// reached at.
	/// </returns>
	private bool IsOwnJob(JobDescriptionAttributes? attributes)
	{
		string queuePath = this.printerUri.AbsolutePath.TrimEnd('/');
		bool isCupsQueue = queuePath.StartsWith("/printers/", StringComparison.OrdinalIgnoreCase)
			|| queuePath.StartsWith("/classes/", StringComparison.OrdinalIgnoreCase);

		Uri? reportedUri = IppValueReader.ReadReference(attributes?.JobPrinterUri);

		if (!isCupsQueue || reportedUri is not { IsAbsoluteUri: true })
		{
			return true;
		}

		// The host and port vary with how CUPS was reached; the queue's path doesn't
		return string.Equals(reportedUri.AbsolutePath.TrimEnd('/'), queuePath, StringComparison.OrdinalIgnoreCase);
	}
}
