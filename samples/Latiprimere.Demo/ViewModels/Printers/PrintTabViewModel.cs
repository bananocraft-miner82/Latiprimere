using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Dialogs.Avalonia;
using Latiprimere.Outbox;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// The Print tab (ADR 0068, "DA-3 in detail"): the document, the options built from the printer's capabilities, a
/// preview, and printing it with <see cref="IPrinter.SubmitAsync(PrintContent, PrintOptions, CancellationToken)"/>, or a test page with
/// <see cref="IPrinter.PrintTestPageAsync"/>, following the last job until it ends. Documents added to the job print
/// together, as one job, with <see cref="IPrinter.SubmitAsync(IReadOnlyList{PrintContent}, PrintOptions, CancellationToken)"/>
/// (ADR 0087). It also prints with Latiprimere's print dialog, as an app can that has no such form (ADR 0096).
/// </summary>
internal sealed partial class PrintTabViewModel : PrinterTabViewModel
{
	/// <summary>How long the preview waits after a change before it is drawn again, so typing doesn't redraw it each key.</summary>
	public static readonly TimeSpan PreviewDelay = TimeSpan.FromMilliseconds(300);

	private readonly IPrinter printer;               // The printer
	private readonly PrinterViewServices services;   // Dialogs, the session's jobs and the rasteriser
	private PrinterCapabilities? capabilities;       // What the printer can do, once read
	private CancellationTokenSource? previewCancellation; // Cancelled when another preview is asked for
	private CancellationTokenSource? areaCancellation;    // Cancelled when another paper is chosen
	private MediaSize? areaAskedFor;                       // The paper whose printable area was last asked for
	private bool previewIsStale;                           // Whether the preview shows a document since changed

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintTabViewModel"/> class.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="services">What the tab uses besides the printer.</param>
	public PrintTabViewModel(IPrinter printer, PrinterViewServices services)
		: base(DemoStrings.PrintTabTitle)
	{
		ArgumentNullException.ThrowIfNull(printer);
		ArgumentNullException.ThrowIfNull(services);

		this.printer = printer;
		this.services = services;
		this.Content = new ContentViewModel(services.FileDialogs, () => services.PrintServices.Rasterizer);
		this.Preview = new PreviewViewModel(() => services.PrintServices.Rasterizer);
		this.Content.Changed += this.OnFormChanged;
		this.JobDocuments.CollectionChanged += this.OnJobDocumentsChanged;
	}

	/// <summary>Gets the Content column.</summary>
	public ContentViewModel Content { get; }

	/// <summary>Gets the Preview.</summary>
	public PreviewViewModel Preview { get; }

	/// <summary>Gets the documents added to the job, printed together in place of the Content column's.</summary>
	public ObservableCollection<JobDocumentViewModel> JobDocuments { get; } = [];

	/// <summary>Gets a value indicating whether documents have been added to the job.</summary>
	public bool HasJobDocuments
	{
		get
		{
			return this.JobDocuments.Count > 0;
		}
	}

	/// <summary>Gets or sets why documents can't be added to the job, where the printer says it can't take several, or
	/// null.</summary>
	[ObservableProperty]
	public partial string? JobDocumentsHint { get; set; }

	/// <summary>Gets the work of giving the preview what to show last started, which the tests wait for.</summary>
	public Task PreviewTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets the work of reading the chosen paper's printable area last started, which the tests wait for.</summary>
	public Task AreaTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets or sets the Options column, once the printer's capabilities are read.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(PrintCommand), nameof(PrintWithDialogCommand), nameof(PrintTestPageCommand), nameof(AddToJobCommand))]
	public partial OptionsViewModel? Options { get; set; }

	/// <summary>Gets or sets a value indicating whether the capabilities are being read.</summary>
	[ObservableProperty]
	public partial bool IsLoading { get; set; }

	/// <summary>Gets or sets a value indicating whether a job is being submitted.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(PrintCommand), nameof(PrintWithDialogCommand), nameof(PrintTestPageCommand), nameof(AddToJobCommand))]
	public partial bool IsPrinting { get; set; }

	/// <summary>Gets or sets a warning about the document's format for this printer, or null.</summary>
	[ObservableProperty]
	public partial string? FormatWarning { get; set; }

	/// <summary>Gets or sets what went wrong printing, or null.</summary>
	[ObservableProperty]
	public partial ErrorInfo? PrintError { get; set; }

	/// <summary>Gets or sets the job printed last, or null.</summary>
	[ObservableProperty]
	public partial LastJobViewModel? LastJob { get; set; }

	/// <summary>Gets whether jobs can be queued in the outbox, for a printer that is off (ADR 0088).</summary>
	public bool HasOutbox
	{
		get
		{
			return this.services.Outbox != null;
		}
	}

	/// <summary>Gets or sets whether Print queues the job in the outbox, rather than sending it now.</summary>
	[ObservableProperty]
	public partial bool UseOutbox { get; set; }

	/// <summary>Gets or sets what became of the last document that wasn't sent to a printer: queued in the outbox, or
	/// saved as a PDF; or null.</summary>
	[ObservableProperty]
	public partial string? Outcome { get; set; }

	/// <inheritdoc/>
	protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// A template the Designer page handed over, or a PDF from the Scan page, previewed and printed here as a file
		if (this.services.Handoff?.Take() is string designed)
		{
			this.Content.SetFile(designed);
		}

		// The capabilities once, which the options are built from; then the last job and the preview again
		if (this.capabilities == null)
		{
			this.IsLoading = true;

			try
			{
				this.capabilities = await this.printer.GetCapabilitiesAsync(cancellationToken);
			}
			finally
			{
				this.IsLoading = false;
			}

			this.JobDocumentsHint = this.capabilities.SupportsMultipleDocuments == false ? DemoStrings.JobDocumentsNotSupported : null;
			this.Options = new OptionsViewModel(this.capabilities, this.printer.AppliedOptions, this.services.FileDialogs);
			this.Options.Changed += this.OnFormChanged;
			this.ShowArea();
		}

		this.LastJob?.Activate();
		this.OnFormChanged(this, EventArgs.Empty);
	}

	/// <inheritdoc/>
	protected override void OnDeactivated()
	{
		this.LastJob?.Deactivate();
		PrintTabViewModel.Cancel(ref this.previewCancellation);
		PrintTabViewModel.Cancel(ref this.areaCancellation);
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.Content.Changed -= this.OnFormChanged;
			this.JobDocuments.CollectionChanged -= this.OnJobDocumentsChanged;

			if (this.Options != null)
			{
				this.Options.Changed -= this.OnFormChanged;
			}

			PrintTabViewModel.Cancel(ref this.previewCancellation);
			PrintTabViewModel.Cancel(ref this.areaCancellation);
			this.LastJob?.Dispose();
		}

		base.Dispose(disposing);
	}

	/// <summary>
	/// Prints the document with the options chosen.
	/// </summary>
	/// <returns>A task that completes once the job is submitted, or has failed.</returns>
	[RelayCommand(CanExecute = nameof(CanPrint))]
	private Task PrintAsync()
	{
		if (this.UseOutbox && this.services.Outbox is IDemoOutbox outbox)
		{
			return this.HasJobDocuments
				? this.QueueAsync(outbox, this.JobDocumentsName(), [.. this.JobDocuments.Select(document => (Func<OpenedContent>)document.Open)])
				: this.QueueAsync(outbox, this.Content.ContentName, [this.Content.Open]);
		}

		if (this.HasJobDocuments)
		{
			return this.PrintJobDocumentsAsync();
		}

		return this.SubmitAsync(
			this.Content.ContentName,
			async options =>
			{
				// Opened now, read by the print system, and disposed once the job is submitted, as PrintContent asks
				using OpenedContent opened = this.Content.Open();

				return await this.printer.SubmitAsync(opened.Content, options, CancellationToken.None);
			});
	}

	/// <summary>
	/// Prints the documents added to the job, as one job: a list of one as that document alone.
	/// </summary>
	/// <returns>A task that completes once the job is submitted, or has failed.</returns>
	private Task PrintJobDocumentsAsync()
	{
		JobDocumentViewModel[] documents = [.. this.JobDocuments];
		string name = this.JobDocumentsName();

		return this.SubmitAsync(
			name,
			async options =>
			{
				// Opened now, read by the print system, and disposed once the job is submitted, as PrintContent asks
				List<OpenedContent> opened = [];

				try
				{
					foreach (JobDocumentViewModel document in documents)
					{
						opened.Add(document.Open());
					}

					return opened.Count == 1
						? await this.printer.SubmitAsync(opened[0].Content, options, CancellationToken.None)
						: await this.printer.SubmitAsync([.. opened.Select(content => content.Content)], options, CancellationToken.None);
				}
				finally
				{
					foreach (OpenedContent content in opened)
					{
						content.Dispose();
					}
				}
			});
	}

	/// <summary>
	/// Adds the Content column's document, as it is now, to the job.
	/// </summary>
	/// <summary>
	/// Names a job of the documents added to it: the document's name, for one.
	/// </summary>
	/// <returns>The name.</returns>
	private string JobDocumentsName()
	{
		return this.JobDocuments.Count == 1 ? this.JobDocuments[0].Name : DemoStrings.FormatJobDocumentsName(this.JobDocuments.Count);
	}

	/// <summary>
	/// Builds the options and queues a job in the outbox, which sends it when the printer can be reached.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	/// <param name="contentName">What is printed.</param>
	/// <param name="openers">Open each document, which the outbox copies to its folder before it returns.</param>
	/// <returns>A task that completes once the job is queued, or has failed.</returns>
	private async Task QueueAsync(IDemoOutbox outbox, string contentName, IReadOnlyList<Func<OpenedContent>> openers)
	{
		this.PrintError = null;
		this.Outcome = null;

		OptionsBuildResult built = this.Options!.Build(contentName);

		if (built.Options is not PrintOptions options)
		{
			this.PrintError = new ErrorInfo(DemoStrings.OptionsInvalidTitle, built.Error ?? string.Empty);

			return;
		}

		this.IsPrinting = true;
		List<OpenedContent> opened = [];

		try
		{
			try
			{
				foreach (Func<OpenedContent> open in openers)
				{
					opened.Add(open());
				}
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// The file was moved, deleted or locked since it was chosen
				this.PrintError = new ErrorInfo(DemoStrings.FileUnreadableTitle, exception.Message);

				return;
			}

			OutboxJob job = await outbox.EnqueueAsync(this.printer.Info.Id, [.. opened.Select(content => content.Content)], options, CancellationToken.None);
			this.Outcome = DemoStrings.FormatOutboxQueued(job.Id);
		}
		catch (Exception exception) when (exception is NotSupportedException or ArgumentException)
		{
			// A secret the outbox won't keep on disk, such as a PDF's password, or an option it can't save
			this.PrintError = ErrorPresenter.Describe(exception, this.printer.Info.PrintSystemName);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The folder can't be written, or another copy of the demo has it
			this.PrintError = new ErrorInfo(DemoStrings.OutboxUnavailableTitle, exception.Message);
		}
		finally
		{
			foreach (OpenedContent content in opened)
			{
				content.Dispose();
			}

			this.IsPrinting = false;
		}
	}

	[RelayCommand(CanExecute = nameof(CanAddToJob))]
	private void AddToJob()
	{
		this.JobDocuments.Add(this.Content.CaptureForJob());
	}

	/// <summary>
	/// Takes a document out of the job.
	/// </summary>
	/// <param name="document">The document.</param>
	[RelayCommand]
	private void RemoveFromJob(JobDocumentViewModel? document)
	{
		if (document != null)
		{
			this.JobDocuments.Remove(document);
		}
	}

	/// <summary>
	/// Takes every document out of the job, so the Content column's prints again.
	/// </summary>
	[RelayCommand]
	private void ClearJob()
	{
		this.JobDocuments.Clear();
	}

	/// <summary>Says whether the Content column's document can be added to the job.</summary>
	/// <returns>Whether it can: not where the printer says it takes one document a job.</returns>
	private bool CanAddToJob()
	{
		return this.CanPrintTestPage() && this.Content.IsReady && this.capabilities?.SupportsMultipleDocuments != false;
	}

	/// <summary>
	/// Follows a document added to the job or taken out: whether printing can start, and what it prints.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">What changed.</param>
	private void OnJobDocumentsChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		this.OnPropertyChanged(nameof(this.HasJobDocuments));
		this.PrintCommand.NotifyCanExecuteChanged();
		this.PrintWithDialogCommand.NotifyCanExecuteChanged();
	}

	/// <summary>
	/// Prints Latiprimere's test page with the options chosen, so it goes on the paper chosen.
	/// </summary>
	/// <returns>A task that completes once the job is submitted, or has failed.</returns>
	[RelayCommand(CanExecute = nameof(CanPrintTestPage))]
	private Task PrintTestPageAsync()
	{
		return this.SubmitAsync(
			DemoStrings.TestPageName,
			options => this.printer.PrintTestPageAsync(options, CancellationToken.None));
	}

	/// <summary>
	/// Prints the Content column's document with Latiprimere's print dialog, starting from this printer, on whichever
	/// the user chooses there.
	/// </summary>
	/// <returns>A task that completes once the dialog has closed.</returns>
	[RelayCommand(CanExecute = nameof(CanPrintWithDialog))]
	private async Task PrintWithDialogAsync()
	{
		this.PrintError = null;
		this.Outcome = null;

		// The dialog says itself what goes wrong, and stays open
		JobDocumentViewModel document = this.Content.CaptureForJob();
		IPrintJob? job = await this.services.PrintDialogs!.PrintAsync(document.ToSource(), this.printer.Info.Id, document.Name); // The command is off without it

		// Saving gives a job too, already finished and of no printer there is to follow it on
		if (job?.GetFeature<SavedPdf>() is SavedPdf saved)
		{
			this.Outcome = DemoStrings.FormatDialogSavedPdf(saved.LocalPath ?? saved.FileName);
		}
		else if (job != null)
		{
			this.Follow(job, await this.FindPrinterAsync(job.PrinterId), document.Name);
		}
	}

	/// <summary>Says whether the print dialog can be opened: it prints one document, not those added to the job.</summary>
	/// <returns>Whether it can.</returns>
	private bool CanPrintWithDialog()
	{
		return this.services.PrintDialogs != null && this.CanPrintTestPage() && this.Content.IsReady && !this.HasJobDocuments;
	}

	/// <summary>
	/// Finds the printer the user chose in the dialog, for its name.
	/// </summary>
	/// <param name="printerId">Its ID.</param>
	/// <returns>The printer, named by its ID if it can't be found now.</returns>
	private async Task<PrinterInfo> FindPrinterAsync(string printerId)
	{
		if (printerId == this.printer.Info.Id)
		{
			return this.printer.Info;
		}

		try
		{
			return (await this.services.PrintServices.Catalog.GetPrinterAsync(printerId)).Info;
		}
		catch (PrintException)
		{
			return new PrinterInfo { Id = printerId, Name = printerId };
		}
	}

	/// <summary>Says whether the document, or the documents added to the job, can be printed.</summary>
	/// <returns>Whether it can.</returns>
	private bool CanPrint()
	{
		return this.CanPrintTestPage() && (this.HasJobDocuments || this.Content.IsReady);
	}

	/// <summary>Says whether a test page can be printed.</summary>
	/// <returns>Whether it can.</returns>
	private bool CanPrintTestPage()
	{
		return this.Options != null && !this.IsPrinting;
	}

	/// <summary>
	/// Builds the options, submits a job, records it for the Jobs page, and follows it.
	/// </summary>
	/// <param name="contentName">What is printed.</param>
	/// <param name="submit">Submits the job with the options. Submitting isn't cancelled by leaving the tab: a job
	/// half sent would help no one.</param>
	/// <returns>A task that completes once the job is submitted, or has failed.</returns>
	private async Task SubmitAsync(string contentName, Func<PrintOptions, Task<IPrintJob>> submit)
	{
		this.PrintError = null;
		this.Outcome = null;

		OptionsBuildResult built = this.Options!.Build(contentName);

		if (built.Options is not PrintOptions options)
		{
			this.PrintError = new ErrorInfo(DemoStrings.OptionsInvalidTitle, built.Error ?? string.Empty);

			return;
		}

		this.IsPrinting = true;

		try
		{
			IPrintJob job = await submit(options);

			this.Follow(job, this.printer.Info, contentName);
		}
		catch (PrinterUnreachableException exception) when (this.HasOutbox)
		{
			// Nothing reached the printer, so the job can wait in the outbox until it is back
			this.PrintError = new ErrorInfo(DemoStrings.ErrorUnreachableTitle, DemoStrings.FormatErrorUnreachableOutboxHint(exception.Message));
		}
		catch (Exception exception) when (exception is PrintException or NotSupportedException or ArgumentException)
		{
			this.PrintError = ErrorPresenter.Describe(exception, this.printer.Info.PrintSystemName);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The file was moved, deleted or locked since it was chosen
			this.PrintError = new ErrorInfo(DemoStrings.FileUnreadableTitle, exception.Message);
		}
		finally
		{
			this.IsPrinting = false;
		}
	}

	/// <summary>
	/// Records a job for the Jobs page, and follows it here until it ends.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="printedOn">The printer it went to.</param>
	/// <param name="contentName">What is printed.</param>
	private void Follow(IPrintJob job, PrinterInfo printedOn, string contentName)
	{
		this.services.Jobs.Add(new SessionJob(job, printedOn.Name, printedOn.PrintSystemName, contentName, DateTimeOffset.Now));
		this.LastJob?.Dispose();
		this.LastJob = new LastJobViewModel(job, contentName);

		if (this.IsActive)
		{
			this.LastJob.Activate();
		}
	}

	/// <summary>
	/// Follows a change in the document or the options: the warning about the format, the paper's printable area,
	/// whether printing can start, and, after a moment, the preview.
	/// </summary>
	/// <param name="sender">The column that changed.</param>
	/// <param name="e">Nothing.</param>
	private void OnFormChanged(object? sender, EventArgs e)
	{
		this.PrintCommand.NotifyCanExecuteChanged();
		this.PrintWithDialogCommand.NotifyCanExecuteChanged();
		this.AddToJobCommand.NotifyCanExecuteChanged();

		// Another option keeps the page shown; another document, or coming back to the tab, starts at the first
		this.previewIsStale |= sender != this.Options;

		if (this.Options == null)
		{
			return;
		}

		this.Options.IsRaw = this.Content.Format == DocumentFormat.Raw;
		this.Options.IsImage = this.Content.IsImage;
		this.FormatWarning = this.Content.FormatWarning(this.capabilities!.DocumentFormats);

		if (sender == this.Options)
		{
			this.ShowArea();
		}

		if (this.IsActive)
		{
			PrintTabViewModel.Cancel(ref this.previewCancellation);
			this.previewCancellation = CancellationTokenSource.CreateLinkedTokenSource(this.ActiveToken);
			this.PreviewTask = this.ShowPreviewAsync(this.previewCancellation.Token);
		}
	}

	/// <summary>
	/// Reads where the printer can print on the paper the job goes on: from the capabilities, else, as for a Windows
	/// queue, asked for with <see cref="IPrinter.GetPrintableAreaAsync"/>. Borderless is offered only where it says
	/// the paper can be printed to the edge.
	/// </summary>
	private void ShowArea()
	{
		MediaSize? size = this.Options!.EffectivePaperSize;
		PrintableArea? listed = size == null ? null : this.capabilities!.FindPrintableArea(size);

		if (listed != null || size == null)
		{
			this.areaAskedFor = null;
			this.Options.Area = listed;

			return;
		}

		// Asked once for each paper chosen, not again for every change to the form
		if (size == this.areaAskedFor)
		{
			return;
		}

		this.areaAskedFor = size;
		this.Options.Area = null;
		PrintTabViewModel.Cancel(ref this.areaCancellation);
		this.areaCancellation = CancellationTokenSource.CreateLinkedTokenSource(this.ActiveToken);
		this.AreaTask = this.AskAreaAsync(size, this.areaCancellation.Token);
	}

	/// <summary>
	/// Asks the printer for one paper's printable area.
	/// </summary>
	/// <param name="size">The paper.</param>
	/// <param name="cancellationToken">Cancelled when another paper is chosen, or the tab closes.</param>
	/// <returns>A task that completes once it has answered.</returns>
	private async Task AskAreaAsync(MediaSize size, CancellationToken cancellationToken)
	{
		try
		{
			// Null when the printer doesn't say, so borderless isn't offered
			this.Options!.Area = await this.printer.GetPrintableAreaAsync(size, cancellationToken);
		}
		catch (PrintException)
		{
			this.Options!.Area = null;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// Another paper was chosen, or the tab closed: ask again next time
			this.areaAskedFor = null;
		}
	}

	/// <summary>
	/// Gives the preview the job and, when it has changed, the document, after a moment in case more is typed.
	/// </summary>
	/// <param name="cancellationToken">Cancelled by the next change, or when the tab closes.</param>
	/// <returns>A task that completes once the preview has them; it draws them after.</returns>
	private async Task ShowPreviewAsync(CancellationToken cancellationToken)
	{
		try
		{
			if (this.previewIsStale)
			{
				await Task.Delay(PrintTabViewModel.PreviewDelay, cancellationToken);
			}

			if (this.Content.RawPaper is MediaSize paper)
			{
				// Sent in the printer's own language, which none of the options change
				this.Preview.UseJob(null, new PrintOptions { MediaSize = paper });
			}
			else
			{
				// While something typed is wrong, the options stay as they were
				this.Preview.UseJob(this.printer, this.Options!.Build(this.Content.ContentName).Options ?? this.Preview.Options);
			}

			if (this.previewIsStale)
			{
				await this.Preview.OpenAsync(this.Content.CaptureForPreview(), cancellationToken);
				this.previewIsStale = false;
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// A newer change, or the tab closed
		}
	}

	/// <summary>
	/// Cancels and lets go of a cancellation source, if there is one.
	/// </summary>
	/// <param name="cancellation">The source, set to null.</param>
	private static void Cancel(ref CancellationTokenSource? cancellation)
	{
		CancellationTokenSource? source = cancellation;

		cancellation = null;

		if (source != null)
		{
			source.Cancel();
			source.Dispose();
		}
	}
}
