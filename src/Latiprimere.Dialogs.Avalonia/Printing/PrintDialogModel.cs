using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Previewing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Sources;
using Latiprimere.Preview;

namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// The print dialog without its window: finds the printers, offers the chosen one's settings, and sends the job
/// (ADR 0096, D3, D8 and D9), or saves the document as a PDF (ADR 0098).
/// </summary>
/// <remarks>
/// Used from the UI thread; printers and documents are read on others. It uses no UI framework's types, so a dialog for
/// another one can share it (D2).
/// </remarks>
[SuppressMessage
(
	"Reliability",
	"CA1001:Types that own disposable fields should be disposable",
	Justification = "Stop ends it. A CancellationTokenSource without a timer needs no disposing, and work still running may yet read it."
)]
internal sealed partial class PrintDialogModel : ObservableObject
{
	/// <summary>What the dialog is made from.</summary>
	private readonly PrintDialogSetup setup;

	/// <summary>The values chosen for printers' own settings, by the printer's ID.</summary>
	private readonly Dictionary<string, IReadOnlyDictionary<string, string>> vendorOptions;

	/// <summary>The IDs of the printers whose own settings were chosen in their driver's window.</summary>
	private readonly HashSet<string> driverSettings = new HashSet<string>(StringComparer.Ordinal);

	/// <summary>The IDs of those whose paper was chosen there too, and shows as a size here.</summary>
	private readonly HashSet<string> driverPapers = new HashSet<string>(StringComparer.Ordinal);

	/// <summary>Cancelled when the dialog closes.</summary>
	private readonly CancellationTokenSource closing = new CancellationTokenSource();

	/// <summary>The settings wanted, whatever the printer; the printers' own aside.</summary>
	private PrintOptions wanted;

	/// <summary>The options the printer's settings last made, or <see langword="null"/> if they never had nothing wrong.</summary>
	private PrintOptions? made;

	/// <summary>The pages as typed, where they can't be read, so another printer's settings show them too; or
	/// <see langword="null"/>.</summary>
	private string? mistypedPages;

	/// <summary>The other settings whose typed values couldn't be kept, until the user is told.</summary>
	private PrintOptionKinds lost = PrintOptionKinds.None;

	/// <summary>The printer chosen.</summary>
	private PrinterEntry? selected;

	/// <summary>Cancels reading a printer when another is chosen.</summary>
	private CancellationTokenSource? reading;

	/// <summary>Cancels sending the job, while it is being sent.</summary>
	private CancellationTokenSource? sending;

	/// <summary>Cancels saving a PDF, while the user is asked where or it is being made.</summary>
	private CancellationTokenSource? saving;

	/// <summary>Whether the app has asked for the dialog to close, whatever there is to tell the user.</summary>
	private bool mustClose;

	/// <summary>What the printer of <see cref="Form"/> can do.</summary>
	private PrinterCapabilities capabilities = new PrinterCapabilities();

	/// <summary>The settings window of that printer's driver, or <see langword="null"/>.</summary>
	private IPrinterSettingsWindow? settingsWindow;

	/// <summary>Closes the driver's window, while it is open.</summary>
	private CancellationTokenSource? showing;

	/// <summary>Whether <see cref="Message"/> lists what is wrong with the settings, so it follows them.</summary>
	private bool isListingProblems;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintDialogModel"/> class.
	/// </summary>
	/// <param name="setup">What it is made from.</param>
	public PrintDialogModel(PrintDialogSetup setup)
	{
		ArgumentNullException.ThrowIfNull(setup);

		this.setup = setup;
		this.wanted = setup.Memory.GetStart(setup.Options);
		this.vendorOptions = new Dictionary<string, IReadOnlyDictionary<string, string>>(setup.Memory.VendorOptions, StringComparer.Ordinal);
	}

	/// <summary>Occurs when the dialog is done, and its window should close.</summary>
	public event EventHandler? CloseRequested;

	/// <summary>Occurs when a setting has to be put right before printing, with the first of them, so it can be shown.</summary>
	public event EventHandler<PrintOptionKinds>? ProblemFound;

	/// <summary>Gets the printers, the default first.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<PrinterEntry> Printers { get; private set; } = [];

	/// <summary>
	/// Gets or sets the printer chosen. A list may set <see langword="null"/> while its printers are replaced, which
	/// changes nothing.
	/// </summary>
	public PrinterEntry? Selected
	{
		get
		{
			return this.selected;
		}

		set
		{
			if (value is not null && value.Info.Id != this.selected?.Info.Id)
			{
				this.Select(value, null);
			}
		}
	}

	/// <summary>Gets the chosen printer's settings, or <see langword="null"/> before the first is read. The last
	/// printer's stay until the next one is read.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanChange), nameof(SettingsPdfProblem), nameof(SavePdfHelp))]
	[NotifyCanExecuteChangedFor(nameof(SubmitCommand), nameof(ShowSettingsCommand), nameof(ResetSettingsCommand), nameof(SavePdfWithSettingsCommand))]
	public partial PrintForm? Form { get; private set; }

	/// <summary>Gets what the printer of <see cref="Form"/> says about itself.</summary>
	public PrinterFacts? Facts { get; private set; }

	/// <summary>Gets the options the preview shows: the last that had nothing wrong.</summary>
	[ObservableProperty]
	public partial PrintOptions? PreviewOptions { get; private set; }

	/// <summary>Gets a value indicating whether the printers are being looked for.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(SearchCommand))]
	public partial bool IsSearching { get; private set; }

	/// <summary>Gets a value indicating whether the chosen printer is being read.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanChange))]
	[NotifyCanExecuteChangedFor(nameof(SubmitCommand), nameof(ShowSettingsCommand), nameof(ResetSettingsCommand), nameof(SavePdfWithSettingsCommand))]
	public partial bool IsReading { get; private set; }

	/// <summary>Gets a value indicating whether the job is being sent.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanChange), nameof(CanChoosePrinter), nameof(IsWorking), nameof(ProgressText))]
	[NotifyCanExecuteChangedFor(nameof(SubmitCommand), nameof(SearchCommand), nameof(SavePdfCommand), nameof(SavePdfWithSettingsCommand))]
	[NotifyCanExecuteChangedFor(nameof(ShowSettingsCommand), nameof(ResetSettingsCommand))]
	public partial bool IsSending { get; private set; }

	/// <summary>Gets a value indicating whether the user is being asked where to save a PDF, or it is being saved.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanChange), nameof(CanChoosePrinter))]
	[NotifyCanExecuteChangedFor(nameof(SubmitCommand), nameof(SearchCommand), nameof(SavePdfCommand), nameof(SavePdfWithSettingsCommand))]
	[NotifyCanExecuteChangedFor(nameof(ShowSettingsCommand), nameof(ResetSettingsCommand))]
	public partial bool IsSaving { get; private set; }

	/// <summary>Gets a value indicating whether the PDF is being made and written, once the user has said where.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsWorking), nameof(ProgressText))]
	public partial bool IsWritingPdf { get; private set; }

	/// <summary>Gets a value indicating whether the driver's settings window is open.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanChange), nameof(CanChoosePrinter))]
	[NotifyCanExecuteChangedFor(nameof(SubmitCommand), nameof(SearchCommand), nameof(SavePdfCommand), nameof(SavePdfWithSettingsCommand))]
	[NotifyCanExecuteChangedFor(nameof(ShowSettingsCommand), nameof(ResetSettingsCommand))]
	public partial bool IsShowingSettings { get; private set; }

	/// <summary>Gets a value indicating whether the printer's driver has a settings window the user can open.</summary>
	[ObservableProperty]
	public partial bool HasSettingsWindow { get; private set; }

	/// <summary>Gets a value indicating whether settings chosen in the driver's window are in use.</summary>
	[ObservableProperty]
	public partial bool HasDriverSettings { get; private set; }

	/// <summary>Gets a value indicating whether sending the job, saving it, or the driver's window, is being
	/// cancelled.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(ProgressText))]
	[NotifyCanExecuteChangedFor(nameof(CancelCommand))]
	public partial bool IsCancelling { get; private set; }

	/// <summary>Gets or sets a value indicating whether More settings is open.</summary>
	[ObservableProperty]
	public partial bool IsMoreOpen { get; set; }

	/// <summary>Gets why printers may be missing from the list, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial string? ListProblem { get; private set; }

	/// <summary>Gets what is wrong with the chosen printer, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial DialogMessage? PrinterProblem { get; private set; }

	/// <summary>Gets why the job wasn't sent or saved, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial DialogMessage? Message { get; private set; }

	/// <summary>Gets or sets the native handle of the dialog's window, for the driver's window to belong to, or zero.</summary>
	public nint OwnerWindow { get; set; }

	/// <summary>Gets or sets the system's save window, or <see langword="null"/> without one.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasSavePdf))]
	[NotifyCanExecuteChangedFor(nameof(SavePdfCommand), nameof(SavePdfWithSettingsCommand))]
	public partial IPdfFilePicker? FilePicker { get; set; }

	/// <summary>Gets a value indicating whether the document can be saved as a PDF, with or without a printer.</summary>
	public bool HasSavePdf
	{
		get
		{
			return this.setup is { IsPrinting: true, OffersSaveAsPdf: true, Source: PrintSource source }
				&& StandardPdf.CanMake(source.Format)
				&& this.FilePicker is { CanPick: true };
		}
	}

	/// <summary>Gets why the document can't be saved with the print settings, in words for the user, or
	/// <see langword="null"/> if it can.</summary>
	public string? SettingsPdfProblem
	{
		get
		{
			if (this.setup.Preview is not { CanMakePdf: true })
			{
				return DialogStrings.SettingsPdfUnavailable;
			}

			if (this.setup.Source is { HasPassword: true })
			{
				return DialogStrings.SettingsPdfPassword;
			}

			return this.Form is null ? DialogStrings.SettingsPdfNoPrinter : null;
		}
	}

	/// <summary>Gets what a screen reader adds to the button that saves: that its menu's entry can't be used, and why; or
	/// <see langword="null"/>.</summary>
	public string? SavePdfHelp
	{
		get
		{
			return this.SettingsPdfProblem is string problem ? DialogStrings.FormatSavePdfMenuUnavailable(problem) : null;
		}
	}

	/// <summary>Gets a value indicating whether another printer can be chosen.</summary>
	public bool CanChoosePrinter
	{
		get
		{
			return !this.IsSending && !this.IsSaving && !this.IsShowingSettings;
		}
	}

	/// <summary>Gets a value indicating whether the settings can be changed.</summary>
	public bool CanChange
	{
		get
		{
			return this.Form is not null && !this.IsReading && this.CanChoosePrinter;
		}
	}

	/// <summary>Gets a value indicating whether the job is being sent or written, which may take a while.</summary>
	public bool IsWorking
	{
		get
		{
			return this.IsSending || this.IsWritingPdf;
		}
	}

	/// <summary>Gets what is happening while <see cref="IsWorking"/>.</summary>
	public string ProgressText
	{
		get
		{
			if (this.IsCancelling)
			{
				return DialogStrings.Cancelling;
			}

			return this.IsWritingPdf ? DialogStrings.Saving : DialogStrings.Sending;
		}
	}

	/// <summary>Gets what was chosen, once the dialog is done, or <see langword="null"/>.</summary>
	public PrintChoice? Choice { get; private set; }

	/// <summary>Gets the job sent, or the finished one of a PDF saved, once the dialog is done; or
	/// <see langword="null"/>.</summary>
	public IPrintJob? Job { get; private set; }

	/// <summary>Gets reading the chosen printer, which never fails.</summary>
	public Task Reading { get; private set; } = Task.CompletedTask;

	/// <summary>Gets reading where the printer can print on the chosen paper, which never fails.</summary>
	public Task ReadingArea { get; private set; } = Task.CompletedTask;

	/// <summary>Gets sending the job, which never fails, or a completed task.</summary>
	public Task Sending
	{
		get
		{
			return this.SubmitCommand.ExecutionTask ?? Task.CompletedTask;
		}
	}

	/// <summary>Gets saving a PDF, which never fails, or a completed task.</summary>
	public Task Saving
	{
		get
		{
			return Task.WhenAll(this.SavePdfCommand.ExecutionTask ?? Task.CompletedTask, this.SavePdfWithSettingsCommand.ExecutionTask ?? Task.CompletedTask);
		}
	}

	/// <summary>Gets the paper for a PDF of a document without its own: the one shown, or before a printer is read the one
	/// wanted; else the one usual where the user is.</summary>
	private MediaSize PdfPaper
	{
		get
		{
			return (this.Form is PrintForm form ? form.EffectivePaper : this.wanted.MediaSize) ?? UsualPaper.GetForThisComputer();
		}
	}

	/// <summary>
	/// Finds the printers, and chooses the one used last, or the default.
	/// </summary>
	/// <returns>A task that completes when they are found, which never fails.</returns>
	public async Task StartAsync()
	{
		if (this.setup.Memory.Listing is PrinterListing last)
		{
			this.ShowListing(last);
		}

		// A search of the network takes seconds, and the printer wanted can usually be had sooner
		Task search = this.SearchAsync();

		if (this.Selected is null)
		{
			await this.FindFirstAsync().ConfigureAwait(true);
		}

		await search.ConfigureAwait(true);

		if (this.Selected is null && !this.closing.IsCancellationRequested && this.setup.Memory.PrinterId is not null)
		{
			// The one wanted is gone, so the default takes its place, and the user is told
			this.ChooseDefault();
			await this.Reading.ConfigureAwait(true);
			this.PrinterProblem ??= new DialogMessage(this.Selected is null ? DialogStrings.PrinterGone : DialogStrings.PrinterGoneDefault);
		}
	}

	/// <summary>
	/// Closes the dialog as the user's Cancel does, once.
	/// </summary>
	public void Abandon()
	{
		if (this.CancelCommand.CanExecute(null))
		{
			this.CancelCommand.Execute(null);
		}
	}

	/// <summary>
	/// Closes the dialog as <see cref="Abandon"/> does, but whatever there is to tell the user, as the app asks for it.
	/// </summary>
	public void AbandonForApp()
	{
		this.mustClose = true;
		this.Abandon();
	}

	/// <summary>
	/// Cancels what is still being read or sent, as the window has closed.
	/// </summary>
	public void Stop()
	{
		this.closing.Cancel();
		this.reading?.Cancel();
		this.showing?.Cancel();
		this.sending?.Cancel();
		this.saving?.Cancel();
	}

	/// <summary>
	/// Looks for the printers, and reads the chosen one again if something was wrong with it.
	/// </summary>
	/// <returns>A task that completes when they are found, which never fails.</returns>
	[RelayCommand(CanExecute = nameof(CanSearch))]
	private async Task SearchAsync()
	{
		this.IsSearching = true;

		if (this.PrinterProblem is not null && this.Selected is PrinterEntry troubled)
		{
			this.Select(troubled, null);
		}

		try
		{
			PrinterListing listing = await Task.Run(() => this.setup.Catalog.GetPrinterListingAsync(this.closing.Token)).ConfigureAwait(true);
			this.setup.Memory.Listing = listing;
			this.ShowListing(listing);

			if (this.Printers.Count == 0)
			{
				this.ListProblem ??= DialogStrings.PrintersNone;
			}
		}
		catch (Exception exception)
		{
			// Any catalog may be behind this, and a printer already found can still be used
			if (!this.closing.IsCancellationRequested)
			{
				this.ListProblem = DialogStrings.FormatPrintersNotFound(ErrorText.Describe(exception));
			}
		}
		finally
		{
			this.IsSearching = false;
		}
	}

	/// <summary>
	/// Prints, or takes the choice, unless a setting has to be put right first.
	/// </summary>
	/// <returns>A task that completes when the job is sent, or has failed.</returns>
	[RelayCommand(CanExecute = nameof(CanSubmit))]
	private async Task SubmitAsync()
	{
		if (this.Form is not PrintForm form || this.Facts is not PrinterFacts facts)
		{
			return;
		}

		PrintFormResult result = form.Build();

		if (result.Options is not PrintOptions built)
		{
			this.ShowProblems(result.Problems);

			return;
		}

		PrintOptions options = this.NameDefaultPaper(built, facts.Printer);

		this.Message = null;

		if (this.setup is { IsPrinting: true, Source: PrintSource source })
		{
			await this.SendAsync(facts.Printer, source, options, form.EffectivePaper).ConfigureAwait(true);
		}
		else
		{
			this.Choice = new PrintChoice(facts.Printer, options, this.setup.Source) { Paper = form.EffectivePaper };
			this.Finish(facts.Printer.Info.Id);
		}
	}

	/// <summary>
	/// Saves the document as a standard PDF, where the user says. The dialog stays open if they cancel that, or it fails.
	/// </summary>
	/// <returns>A task that completes when it is saved, cancelled or has failed, which never fails.</returns>
	[RelayCommand(CanExecute = nameof(CanSavePdf))]
	private async Task SavePdfAsync()
	{
		this.Message = null;
		this.isListingProblems = false;

		// No other setting counts, so nothing else has to be put right
		if (this.setup.Source is { NeedsPaper: true } && this.Form?.Main.Paper.FindProblem() is string problem)
		{
			this.Message = new DialogMessage(problem);
			this.ProblemFound?.Invoke(this, PrintOptionKinds.MediaSize);

			return;
		}

		await this.SaveAsync(this.PdfPaper, null).ConfigureAwait(true);
	}

	/// <summary>
	/// Saves the document as the preview shows it, unless a setting that shows on its pages has to be put right first.
	/// </summary>
	/// <returns>A task that completes when it is saved, cancelled or has failed, which never fails.</returns>
	[RelayCommand(CanExecute = nameof(CanSavePdfWithSettings))]
	private async Task SavePdfWithSettingsAsync()
	{
		if (this.Form is not PrintForm form || this.Facts is not PrinterFacts facts || this.setup.Preview is not PrintPreview preview)
		{
			return;
		}

		this.Message = null;
		this.isListingProblems = false;
		IReadOnlyList<OptionProblem> problems = form.Build().Problems;

		// How many copies, say, doesn't show on a page
		OptionProblem[] applied = [.. problems.Where(problem => (OptionGroups.OnPages & problem.Kind) != 0)];

		if (applied.Length > 0)
		{
			this.ShowProblems(applied);

			return;
		}

		if (form.ReadUsable() is not PrintOptions usable)
		{
			this.ShowProblems(problems);

			return;
		}

		if (form.EffectivePaper is not MediaSize paper)
		{
			this.Message = new DialogMessage(DialogStrings.SettingsPdfNoPaper);
			this.ProblemFound?.Invoke(this, PrintOptionKinds.MediaSize);

			return;
		}

		PrintOptions options = this.NameDefaultPaper(usable, facts.Printer);
		PrinterCapabilities known = this.capabilities;

		await this.SaveAsync
		(
			paper,
			async cancellationToken => new PdfPrintSettings(preview, options, await facts.AddAreaAsync(known, paper, cancellationToken).ConfigureAwait(true))
		).ConfigureAwait(true);
	}

	/// <summary>
	/// Saves the document as a PDF, where the user says.
	/// </summary>
	/// <param name="paper">The paper, for a document without its own.</param>
	/// <param name="readSettings">Gives the print settings to make it with, or <see langword="null"/> for a standard
	/// PDF.</param>
	/// <returns>A task that completes when it is saved, cancelled or has failed, which never fails.</returns>
	private async Task SaveAsync(MediaSize paper, Func<CancellationToken, Task<PdfPrintSettings>>? readSettings)
	{
		if (this.setup.Source is not PrintSource source || this.FilePicker is not IPdfFilePicker picker)
		{
			return;
		}

		using CancellationTokenSource save = new CancellationTokenSource();
		this.saving = save;
		this.IsSaving = true;
		bool isFileIncomplete = false;

		try
		{
			isFileIncomplete = await this.AskAndSaveAsync(new PdfSaver(source, this.setup.Options.JobName), picker, paper, readSettings, save.Token).ConfigureAwait(true);
		}
		catch (Exception) when (save.IsCancellationRequested)
		{
			// Whatever it ended with, the user asked for it
		}
		catch (Exception exception)
		{
			// The system's save window is behind this
			this.Message = new DialogMessage(DialogStrings.FailureSaving, ErrorText.Describe(exception));
		}
		finally
		{
			this.saving = null;
			this.IsWritingPdf = false;
			this.IsSaving = false;
			this.IsCancelling = false;
		}

		// The user has to know that a file is spoilt, and can close the dialog after that
		if (save.IsCancellationRequested && this.Job is null && (!isFileIncomplete || this.mustClose))
		{
			this.CloseRequested?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>
	/// Shows the settings window of the printer's driver, and takes what the user chose there (ADR 0096, D7).
	/// </summary>
	/// <returns>A task that completes when the window is closed, which never fails.</returns>
	[RelayCommand(CanExecute = nameof(CanShowSettings))]
	private async Task ShowSettingsAsync()
	{
		if (this.Form is not PrintForm form
			|| this.Facts is not PrinterFacts facts
			|| this.settingsWindow is not IPrinterSettingsWindow window)
		{
			return;
		}

		PrintFormResult result = form.Build();

		if (result.Options is not PrintOptions built)
		{
			this.ShowProblems(result.Problems);

			return;
		}

		PrintOptions options = this.NameDefaultPaper(built, facts.Printer);

		using CancellationTokenSource show = new CancellationTokenSource();
		this.showing = show;
		this.IsShowingSettings = true;
		this.Message = null;

		try
		{
			nint owner = this.OwnerWindow;
			PrintOptions? chosen = await Task.Run(() => window.ShowSettingsAsync(options, owner, show.Token)).ConfigureAwait(true);

			if (chosen is not null && !show.IsCancellationRequested)
			{
				this.TakeDriverSettings(facts, options, chosen);
			}
		}
		catch (Exception) when (show.IsCancellationRequested)
		{
			// The dialog is closing
		}
		catch (Exception exception)
		{
			// The driver's own code is behind this
			this.Message = new DialogMessage(DialogStrings.FailureSettings, ErrorText.Describe(exception));
		}
		finally
		{
			this.showing = null;
			this.IsShowingSettings = false;
		}

		if (this.IsCancelling)
		{
			this.IsCancelling = false;
			this.CloseRequested?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>
	/// Goes back to the app's own values for what only the driver knows. The settings the dialog shows stay.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanShowSettings))]
	private void ResetSettings()
	{
		if (this.Facts is PrinterFacts facts)
		{
			string id = facts.Printer.Info.Id;
			this.KeepChoices();
			this.vendorOptions[id] = this.setup.Options.VendorOptions;
			this.driverSettings.Remove(id);
			this.driverPapers.Remove(id);
			this.Message = null;
			this.ShowForm(facts, this.capabilities);
			this.TellWhatIsLost();
		}
	}

	/// <summary>
	/// Closes the dialog; or, while the job is being sent or saved, or the driver's window is open, cancels that first.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanCancel))]
	private void Cancel()
	{
		if ((this.sending ?? this.saving) is CancellationTokenSource work)
		{
			this.IsCancelling = true;
			work.Cancel();
		}
		else if (this.showing is CancellationTokenSource show)
		{
			this.IsCancelling = true;
			show.Cancel();
		}
		else
		{
			this.CloseRequested?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>
	/// Says whether the printers can be looked for.
	/// </summary>
	/// <returns>Whether they can.</returns>
	private bool CanSearch()
	{
		return !this.IsSearching && this.CanChoosePrinter;
	}

	/// <summary>
	/// Says whether there is a printer to print on.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool CanSubmit()
	{
		return this.CanChange;
	}

	/// <summary>
	/// Says whether the document can be saved now, whatever the printer is doing.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanSavePdf()
	{
		return this.HasSavePdf && this.CanChoosePrinter;
	}

	/// <summary>
	/// Says whether the document can be saved with the print settings now.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanSavePdfWithSettings()
	{
		return this.CanSavePdf() && this.CanChange && this.SettingsPdfProblem is null;
	}

	/// <summary>
	/// Says whether the driver's settings can be changed.
	/// </summary>
	/// <returns>Whether they can.</returns>
	private bool CanShowSettings()
	{
		return this.CanChange && this.settingsWindow is not null;
	}

	/// <summary>
	/// Says whether there is still something to cancel.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool CanCancel()
	{
		return !this.IsCancelling;
	}

	/// <summary>
	/// Gets the printer wanted, or the default, without waiting for the search.
	/// </summary>
	/// <returns>A task that completes when it is found, or isn't.</returns>
	private async Task FindFirstAsync()
	{
		CancellationToken token = this.closing.Token;
		string? id = this.setup.Memory.PrinterId;

		try
		{
			IPrinter? printer = id is null
				? await Task.Run(() => this.setup.Catalog.GetDefaultPrinterAsync(token)).ConfigureAwait(true)
				: await Task.Run<IPrinter?>(async () => await this.setup.Catalog.GetPrinterAsync(id, token).ConfigureAwait(false)).ConfigureAwait(true);

			if (printer is null || this.Selected is not null || token.IsCancellationRequested)
			{
				return;
			}

			PrinterEntry entry = this.Printers.FirstOrDefault(each => each.Info.Id == printer.Info.Id)
								 ?? new PrinterEntry(printer.Info, printer.Info.IsDefault, false);

			if (!this.Printers.Contains(entry))
			{
				this.Printers = [entry, .. this.Printers];
			}

			// The search may have ended first, with none
			if (this.ListProblem == DialogStrings.PrintersNone)
			{
				this.ListProblem = null;
			}

			this.Select(entry, printer);
		}
		catch (Exception)
		{
			// The search may find it yet; if not, the user is told then
		}
	}

	/// <summary>
	/// Shows the printers found, and chooses one if none is.
	/// </summary>
	/// <param name="listing">The printers, and the print systems that failed.</param>
	private void ShowListing(PrinterListing listing)
	{
		IReadOnlyList<PrinterEntry> entries = PrinterEntry.MakeList(listing.Printers);

		if (this.Selected is PrinterEntry chosen)
		{
			// It keeps its place, even when this search missed it
			PrinterEntry? again = entries.FirstOrDefault(entry => entry.Info.Id == chosen.Info.Id);
			this.Printers = again is null ? [chosen, .. entries] : entries;
			this.SetSelected(again ?? chosen);
		}
		else
		{
			this.Printers = entries;
		}

		this.ListProblem = listing.SkippedPrintSystems.Count == 0
			? null
			: string.Join
			(
				Environment.NewLine,
				listing.SkippedPrintSystems.Select(skipped => DialogStrings.FormatPrintersSkipped(skipped.PrintSystemName, skipped.Exception.Message))
			);

		if (this.Selected is not null)
		{
			return;
		}

		if (this.setup.Memory.PrinterId is not string id)
		{
			this.ChooseDefault();
		}
		else if (entries.FirstOrDefault(entry => entry.Info.Id == id) is PrinterEntry listed)
		{
			this.Select(listed, null);
		}
	}

	/// <summary>
	/// Chooses the default printer. Without one, the user has to choose: any other might be in another building.
	/// </summary>
	private void ChooseDefault()
	{
		if (this.Printers is [{ Info.IsDefault: true } first, ..])
		{
			this.Select(first, null);
		}
	}

	/// <summary>
	/// Chooses a printer, and reads what it can do.
	/// </summary>
	/// <param name="entry">The printer in the list.</param>
	/// <param name="printer">The printer, or <see langword="null"/> to look it up.</param>
	private void Select(PrinterEntry entry, IPrinter? printer)
	{
		this.KeepChoices();
		this.SetSelected(entry);
		this.reading?.Cancel();
		this.Reading = this.ReadAsync(entry, printer);
	}

	/// <summary>
	/// Sets the printer chosen, and says so even when it is the same: a list forgets it when its printers are replaced.
	/// </summary>
	/// <param name="entry">The printer.</param>
	private void SetSelected(PrinterEntry entry)
	{
		this.selected = entry;
		this.OnPropertyChanged(nameof(this.Selected));
	}

	/// <summary>
	/// Reads what a printer can do, and offers its settings.
	/// </summary>
	/// <param name="entry">The printer in the list.</param>
	/// <param name="known">The printer, or <see langword="null"/> to look it up.</param>
	/// <returns>A task that completes when it is read, has failed, or another printer is chosen.</returns>
	private async Task ReadAsync(PrinterEntry entry, IPrinter? known)
	{
		CancellationTokenSource current = CancellationTokenSource.CreateLinkedTokenSource(this.closing.Token);
		CancellationToken token = current.Token;
		this.reading = current;
		this.IsReading = true;
		this.PrinterProblem = null;
		this.Message = null;

		try
		{
			IPrinter printer = known
							   ?? await Task.Run(() => this.setup.Catalog.GetPrinterAsync(entry.Info.Id, token)).WaitAsync(token).ConfigureAwait(true);
			PrinterFacts facts = new PrinterFacts(printer);
			PrinterCapabilities capabilities;
			DialogMessage? problem = null;

			try
			{
				capabilities = await facts.GetCapabilitiesAsync(token).ConfigureAwait(true);
			}
			catch (Exception exception) when (!token.IsCancellationRequested)
			{
				// It may be off, and its queue still take the job; and if not, printing says why
				capabilities = new PrinterCapabilities();
				problem = DialogMessage.Describe(exception);
				problem = problem with { Detail = DialogStrings.FormatPrinterUnread(problem.Detail) };
			}

			token.ThrowIfCancellationRequested();
			this.PrinterProblem = problem;
			this.ShowForm(facts, capabilities);
			this.TellWhatIsLost();
		}
		catch (Exception) when (token.IsCancellationRequested)
		{
			// Another printer is chosen, or the dialog closed
		}
		catch (Exception exception)
		{
			this.Facts = null;
			this.Form = null;
			this.PrinterProblem = DialogMessage.Describe(exception);
		}
		finally
		{
			if (ReferenceEquals(this.reading, current))
			{
				this.reading = null;
				this.IsReading = false;
			}

			current.Dispose();
		}
	}

	/// <summary>
	/// Offers a printer's settings, starting from those wanted.
	/// </summary>
	/// <param name="facts">The printer.</param>
	/// <param name="capabilities">What it can do.</param>
	private void ShowForm(PrinterFacts facts, PrinterCapabilities capabilities)
	{
		string id = facts.Printer.Info.Id;
		this.capabilities = capabilities;

		// Raw data doesn't go through the driver, so its settings would do nothing
		this.settingsWindow = this.setup.OffersPrinterSettings && this.setup.Source?.Format != DocumentFormat.Raw
			? facts.Printer.GetFeature<IPrinterSettingsWindow>()
			: null;

		this.HasSettingsWindow = this.settingsWindow is not null;
		this.HasDriverSettings = this.driverSettings.Contains(id);

		PrintForm form = new PrintForm(new PrintFormSetup
		{
			PrinterId = id,
			Capabilities = capabilities,
			Applied = facts.Printer.AppliedOptions,
			Offered = this.setup.Offered,
			Start = this.wanted with { VendorOptions = this.vendorOptions.GetValueOrDefault(id) ?? this.setup.Options.VendorOptions },
			MistypedPages = this.mistypedPages,
			Format = this.setup.Source?.Format
		});

		if (this.Form is PrintForm last)
		{
			last.Changed -= this.Form_Changed;
		}

		form.Changed += this.Form_Changed;

		// What is set there shouldn't print unseen
		this.IsMoreOpen |= form.MoreSections.Any(section => section.IsSet);
		this.Facts = facts;
		this.made = form.Build().Options ?? form.ReadUsable();
		this.PreviewOptions = this.made ?? this.PreviewOptions;
		this.Form = form;
		this.ReadingArea = this.ReadAreaAsync(form, facts);
	}

	/// <summary>
	/// Follows the settings: the preview, where the printer can print on another paper, and what was wrong.
	/// </summary>
	/// <param name="sender">The form.</param>
	/// <param name="e">Nothing.</param>
	private void Form_Changed(object? sender, EventArgs e)
	{
		if (this.Form is not PrintForm form || this.Facts is not PrinterFacts facts)
		{
			return;
		}

		PrintFormResult result = form.Build();
		this.made = result.Options ?? this.made;
		this.PreviewOptions = this.made ?? this.PreviewOptions;

		// Why the job wasn't sent may no longer be so
		this.Message = this.isListingProblems && result.Problems.Count > 0 ? PrintDialogModel.ListProblems(result.Problems) : null;
		this.isListingProblems = this.Message is not null;

		if (form.Area is null)
		{
			this.ReadingArea = this.ReadAreaAsync(form, facts);
		}
	}

	/// <summary>
	/// Asks the printer where it can print on the chosen paper, as a Windows queue says only then.
	/// </summary>
	/// <param name="form">The settings.</param>
	/// <param name="facts">The printer.</param>
	/// <returns>A task that completes when it has answered.</returns>
	private async Task ReadAreaAsync(PrintForm form, PrinterFacts facts)
	{
		if (form.Area is not null || form.EffectivePaper is not MediaSize paper)
		{
			return;
		}

		try
		{
			PrintableArea? area = await facts.GetAreaAsync(paper, this.closing.Token).ConfigureAwait(true);

			if (area is not null && form.EffectivePaper == paper)
			{
				form.Area = area;
			}
		}
		catch (Exception)
		{
			// Without it, borderless isn't offered, and the preview shows no margins
		}
	}

	/// <summary>
	/// Takes what the user chose in the driver's window, and shows it where the dialog has the setting too.
	/// </summary>
	/// <param name="facts">The printer.</param>
	/// <param name="before">The options the window started from.</param>
	/// <param name="chosen">The options it gave.</param>
	private void TakeDriverSettings(PrinterFacts facts, PrintOptions before, PrintOptions chosen)
	{
		PrintOptionKinds changed = PrintOptionComparer.FindDifferences(before, chosen);

		if (changed == PrintOptionKinds.None)
		{
			return;
		}

		// What the app insists on is set and not offered, and stays so
		PrintOptionKinds insisted = PrintOptionComparer.FindDifferences(this.setup.Options, PrintOptions.Default) & ~this.setup.Offered;
		PrintOptionKinds kept = changed & insisted & ~PrintOptionKinds.VendorOptions;
		string id = facts.Printer.Info.Id;

		this.KeepChoices();
		this.wanted = PrintOptionCopier.Take(this.wanted, chosen, changed & ~kept & ~PrintOptionKinds.VendorOptions);

		if (changed.HasFlag(PrintOptionKinds.VendorOptions))
		{
			this.vendorOptions[id] = chosen.VendorOptions;
			this.driverSettings.Add(id);

			if (chosen.MediaSize is null)
			{
				this.driverPapers.Remove(id);
			}
			else
			{
				this.driverPapers.Add(id);
			}
		}

		this.ShowForm(facts, this.capabilities);

		// A PIN, say, can't go with the driver's settings, and it is better to say so now than when printing
		if (this.Form?.Build().Problems is { Count: > 0 } problems)
		{
			this.Message = PrintDialogModel.ListProblems(problems);
			this.isListingProblems = true;
		}
		else if (kept != PrintOptionKinds.None)
		{
			this.Message = new DialogMessage(DialogStrings.FormatSettingsKept(OptionNames.GetTitles(kept)));
		}
	}

	/// <summary>
	/// Keeps what is chosen, for another printer or the next time.
	/// </summary>
	private void KeepChoices()
	{
		if (this.Form is PrintForm form && this.Facts is PrinterFacts facts && (form.ReadUsable() ?? this.made) is PrintOptions chosen)
		{
			this.wanted = form.AddTo(this.wanted, chosen);
			this.vendorOptions[facts.Printer.Info.Id] = chosen.VendorOptions;
			this.lost |= form.Mistyped & ~PrintOptionKinds.PageRanges;

			// Without them every page would print, so they are shown again as they were typed
			if (form.Main.Pages.IsOffered)
			{
				this.mistypedPages = form.Mistyped.HasFlag(PrintOptionKinds.PageRanges) ? form.Main.Pages.Text : null;
			}
		}
	}

	/// <summary>
	/// Tells the user which typed values another printer's settings, or these made again, no longer show.
	/// </summary>
	private void TellWhatIsLost()
	{
		if (this.lost != PrintOptionKinds.None)
		{
			this.Message = new DialogMessage(DialogStrings.FormatNoticeMistyped(OptionNames.GetTitles(this.lost)));
			this.lost = PrintOptionKinds.None;
		}
	}

	/// <summary>
	/// Gives a job the printer's default paper by name, where the user went back to it after choosing another in the
	/// driver's window: the driver's settings may still have that one.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="printer">The printer.</param>
	/// <returns>The options to use.</returns>
	private PrintOptions NameDefaultPaper(PrintOptions options, IPrinter printer)
	{
		return options.MediaSize is null && this.driverPapers.Contains(printer.Info.Id)
			? options with { MediaSize = this.capabilities.DefaultMediaSize }
			: options;
	}

	/// <summary>
	/// Says what has to be put right.
	/// </summary>
	/// <param name="problems">What is wrong.</param>
	private void ShowProblems(IReadOnlyList<OptionProblem> problems)
	{
		PrintOptionKinds first = problems[0].Kind;
		this.Message = PrintDialogModel.ListProblems(problems);
		this.isListingProblems = true;
		this.IsMoreOpen |= (OptionGroups.Main & first) == 0;
		this.ProblemFound?.Invoke(this, first);
	}

	/// <summary>
	/// Lists what is wrong with the settings.
	/// </summary>
	/// <param name="problems">What is wrong.</param>
	/// <returns>The message.</returns>
	private static DialogMessage ListProblems(IReadOnlyList<OptionProblem> problems)
	{
		return new DialogMessage(string.Join(Environment.NewLine, problems.Select(problem => problem.Message)));
	}

	/// <summary>
	/// Sends the job. The dialog stays open if that fails, so the user can change something and try again.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="source">The document.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="paper">The paper it goes on, or <see langword="null"/> when that isn't known.</param>
	/// <returns>A task that completes when it is sent, cancelled or has failed.</returns>
	private async Task SendAsync(IPrinter printer, PrintSource source, PrintOptions options, MediaSize? paper)
	{
		using CancellationTokenSource send = new CancellationTokenSource();
		this.sending = send;
		this.IsSending = true;
		bool isOpened = false;

		try
		{
			IPrintJob job = await Task.Run(async () =>
			{
				OpenedDocument document = await source.OpenAsync(options, paper, send.Token).ConfigureAwait(false);

				await using (document.ConfigureAwait(false))
				{
					Volatile.Write(ref isOpened, true);

					return await printer.SubmitAsync(document.Content, options, send.Token).ConfigureAwait(false);
				}
			}).ConfigureAwait(true);

			// Cancelled too late to stop it being sent. If it can't be cancelled either, it prints, and the app has to know
			if (send.IsCancellationRequested && await PrintDialogModel.TryCancelAsync(job).ConfigureAwait(true))
			{
				this.CloseRequested?.Invoke(this, EventArgs.Empty);
			}
			else
			{
				this.Job = job;
				this.Finish(printer.Info.Id);
			}
		}
		catch (Exception) when (send.IsCancellationRequested)
		{
			// Whatever it ended with, the user asked for it
			this.CloseRequested?.Invoke(this, EventArgs.Empty);
		}
		catch (Exception exception)
		{
			// The document is the app's to make, and may fail with anything
			this.Message = Volatile.Read(ref isOpened)
				? DialogMessage.Describe(exception)
				: new DialogMessage(DialogStrings.FailureDocument, ErrorText.Describe(exception));
		}
		finally
		{
			this.sending = null;
			this.IsSending = false;
			this.IsCancelling = false;
		}
	}

	/// <summary>
	/// Asks where to save the PDF, and saves it.
	/// </summary>
	/// <param name="saver">Makes and writes it.</param>
	/// <param name="picker">The system's save window.</param>
	/// <param name="paper">The paper for a document without its own.</param>
	/// <param name="readSettings">Gives the print settings to make it with, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">Stops waiting for the user, or making the PDF.</param>
	/// <returns>Whether it failed and left the file incomplete.</returns>
	private async Task<bool> AskAndSaveAsync
	(
		PdfSaver                                          saver,
		IPdfFilePicker                                    picker,
		MediaSize                                         paper,
		Func<CancellationToken, Task<PdfPrintSettings>>? readSettings,
		CancellationToken                                 cancellationToken
	)
	{
		// The save window can't be closed from here, but it goes when the dialog's window does
		IPdfFile? file = await picker.PickAsync(saver.SuggestedName).WaitAsync(cancellationToken).ConfigureAwait(true);

		if (file is null)
		{
			return false;
		}

		this.IsWritingPdf = true;
		PdfPrintSettings? settings = readSettings is null ? null : await readSettings(cancellationToken).ConfigureAwait(true);
		PdfSaveResult result = await Task.Run(() => saver.SaveAsync(file, paper, settings, cancellationToken), CancellationToken.None).ConfigureAwait(true);
		this.Message = result.Problem;

		// Cancelled too late, the file is there, and the app has to know
		if (result.Job is IPrintJob job)
		{
			this.Job = job;
			this.Finish(this.Selected?.Info.Id);
		}

		return result.IsFileIncomplete;
	}

	/// <summary>
	/// Cancels a job already sent.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <returns>Whether the print system took the cancellation.</returns>
	private static async Task<bool> TryCancelAsync(IPrintJob job)
	{
		try
		{
			return await Task.Run(() => job.CancelAsync(CancellationToken.None)).ConfigureAwait(false);
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>
	/// Remembers what was used, and closes the dialog.
	/// </summary>
	/// <param name="printerId">The ID of the printer used, or chosen when a PDF was saved; or <see langword="null"/> to
	/// keep the one remembered.</param>
	private void Finish(string? printerId)
	{
		this.KeepChoices();

		DialogMemory memory = this.setup.Memory;
		memory.PrinterId = printerId ?? memory.PrinterId;

		// The PIN is for one job, so it isn't kept in memory after it
		memory.Choices = PrintOptionCopier.Take(this.wanted, PrintOptions.Default, PrintOptionKinds.ReleasePin);

		foreach ((string id, IReadOnlyDictionary<string, string> values) in this.vendorOptions)
		{
			// A PIN typed in the driver's window can't be told from its other settings, so they are for one job too
			if (this.driverSettings.Contains(id))
			{
				memory.VendorOptions.Remove(id);
			}
			else
			{
				memory.VendorOptions[id] = values;
			}
		}

		this.CloseRequested?.Invoke(this, EventArgs.Empty);
	}
}
