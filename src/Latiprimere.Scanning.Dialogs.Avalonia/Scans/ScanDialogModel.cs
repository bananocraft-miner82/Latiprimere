using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Scanning.Dialogs.Avalonia.Choices;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <summary>
/// The scan dialog without its window: finds the scanners, offers the chosen one's settings, scans as often as the user
/// wants, and gives the pages as the user adjusted them (ADR 0099, D3 and D5 to D7).
/// </summary>
/// <remarks>
/// Used from the UI thread; scanners are read on others. It uses no UI framework's types, so a dialog for another one can
/// share it (D1).
/// </remarks>
[SuppressMessage
(
	"Reliability",
	"CA1001:Types that own disposable fields should be disposable",
	Justification = "Stop ends it. A CancellationTokenSource without a timer needs no disposing, and work still running may yet read it."
)]
internal sealed partial class ScanDialogModel : ObservableObject
{
	/// <summary>How many bytes make a megabyte, as the user is told.</summary>
	private const long BytesPerMegabyte = 1024 * 1024;

	/// <summary>What the dialog is made from.</summary>
	private readonly ScanDialogSetup setup;

	/// <summary>Cancelled when the dialog closes.</summary>
	private readonly CancellationTokenSource closing = new CancellationTokenSource();

	/// <summary>The settings wanted, whatever the scanner.</summary>
	private ScanOptions wanted;

	/// <summary>The scanner chosen in the list.</summary>
	private ScannerEntry? selected;

	/// <summary>The scanner of <see cref="Form"/>.</summary>
	private IScanner? scanner;

	/// <summary>Cancels reading a scanner when another is chosen.</summary>
	private CancellationTokenSource? reading;

	/// <summary>Stops the scan, while there is one.</summary>
	private CancellationTokenSource? scan;

	/// <summary>How many pages this scan has given.</summary>
	private int scanned;

	/// <summary>Whether this scan was stopped as the pages take up all the room there is.</summary>
	private bool isFull;

	/// <summary>The scan, which never fails.</summary>
	private Task scanning = Task.CompletedTask;

	/// <summary>Whether the user has closed the window during a scan or while the pages were being made, so the dialog goes
	/// once that has ended.</summary>
	private bool isLeaving;

	/// <summary>Whether the app has asked for the dialog to close, whatever pages there are.</summary>
	private bool mustClose;

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanDialogModel"/> class.
	/// </summary>
	/// <param name="setup">What it is made from.</param>
	public ScanDialogModel(ScanDialogSetup setup)
	{
		ArgumentNullException.ThrowIfNull(setup);

		this.setup = setup;
		this.wanted = setup.Memory.GetStart(setup.Options);
		((INotifyCollectionChanged)this.Pages.Items).CollectionChanged += this.Pages_CollectionChanged;
		this.Pages.Rearranged += this.Pages_Rearranged;
		this.Pages.PropertyChanged += this.Pages_PropertyChanged;
	}

	/// <summary>Occurs when the dialog is done, and its window should close.</summary>
	public event EventHandler? CloseRequested;

	/// <summary>Gets the pages scanned so far.</summary>
	public PageList Pages { get; } = new PageList();

	/// <summary>Gets the scanners.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<ScannerEntry> Scanners { get; private set; } = [];

	/// <summary>
	/// Gets or sets the scanner chosen. A list may set <see langword="null"/> while its scanners are replaced, which
	/// changes nothing.
	/// </summary>
	public ScannerEntry? Selected
	{
		get
		{
			return this.selected;
		}

		set
		{
			if (value is not null && value.Info.Id != this.selected?.Info.Id && this.CanChange)
			{
				this.Select(value, null);
			}
		}
	}

	/// <summary>Gets the chosen scanner's settings, or <see langword="null"/> while there is none that can be used. The
	/// last scanner's stay until the next one is read.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(ScanCommand), nameof(ScanBacksCommand))]
	public partial ScanForm? Form { get; private set; }

	/// <summary>Gets a value indicating whether the scanners are being looked for.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(SearchCommand))]
	public partial bool IsSearching { get; private set; }

	/// <summary>Gets a value indicating whether the chosen scanner is being read.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(ScanCommand), nameof(ScanBacksCommand))]
	public partial bool IsReading { get; private set; }

	/// <summary>Gets a value indicating whether there is a scan going on, until the scanner is free again.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanChange), nameof(CancelText), nameof(ProgressText), nameof(ScanText), nameof(Prompt))]
	[NotifyPropertyChangedFor(nameof(CanScanBacks), nameof(CanLeaveBacks), nameof(CanAdjustBacks), nameof(IsBusy))]
	[NotifyCanExecuteChangedFor(nameof(ScanCommand), nameof(SearchCommand), nameof(DoneCommand), nameof(AdjustCommand))]
	[NotifyCanExecuteChangedFor(nameof(ScanBacksCommand), nameof(LeaveBacksCommand), nameof(ReverseBacksCommand), nameof(TurnBacksCommand))]
	public partial bool IsScanning { get; private set; }

	/// <summary>Gets a value indicating whether the scanner is busy, and is being asked again.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(ProgressText))]
	public partial bool IsWaiting { get; private set; }

	/// <summary>Gets a value indicating whether the scan, or making the pages, is being stopped.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(ProgressText))]
	[NotifyCanExecuteChangedFor(nameof(CancelCommand))]
	public partial bool IsCancelling { get; private set; }

	/// <summary>Gets a value indicating whether the user is being asked if the pages can go, as they would have to be
	/// scanned again.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Prompt), nameof(CanScanBacks), nameof(CanLeaveBacks), nameof(CanAdjustBacks))]
	[NotifyCanExecuteChangedFor(nameof(CancelCommand), nameof(DiscardCommand), nameof(KeepCommand), nameof(AdjustCommand))]
	[NotifyCanExecuteChangedFor(nameof(ScanBacksCommand), nameof(LeaveBacksCommand), nameof(ReverseBacksCommand), nameof(TurnBacksCommand))]
	public partial bool IsAskingToDiscard { get; private set; }

	/// <summary>Gets why scanners may be missing from the list, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial string? ListProblem { get; private set; }

	/// <summary>Gets what is wrong with the chosen scanner, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial DialogMessage? ScannerProblem { get; private set; }

	/// <summary>Gets how many pages the last scan gave, once it has ended well, or what the user has just done to several
	/// pages, such as putting the backs another way; or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial string? StatusText { get; private set; }

	/// <summary>Gets why the last scan ended early, or what else didn't go as the user wanted, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial DialogMessage? Message { get; private set; }

	/// <summary>Gets a value indicating whether another scanner or setting can be chosen. Not between two passes, so both
	/// sides are scanned alike.</summary>
	public bool CanChange
	{
		get
		{
			return this.IsFree && !this.IsBetweenPasses;
		}
	}

	/// <summary>Gets a value indicating whether something is going on that the user can only stop.</summary>
	public bool IsBusy
	{
		get
		{
			return this.IsScanning || this.IsPreparing;
		}
	}

	/// <summary>Gets a value indicating whether there are pages.</summary>
	public bool HasPages
	{
		get
		{
			return this.Pages.Items.Count > 0;
		}
	}

	/// <summary>Gets what the button that scans says.</summary>
	public string ScanText
	{
		get
		{
			return this.TwoPass switch
			{
				TwoPassStep.Fronts when !this.IsScanning => ScanDialogStrings.DialogScanRestOfFronts,
				TwoPassStep.Backs => ScanDialogStrings.DialogScanBacks,
				TwoPassStep.RestOfBacks => ScanDialogStrings.DialogScanRestOfBacks,
				TwoPassStep.BacksAgain => ScanDialogStrings.DialogScanBacksAgain,
				TwoPassStep.BothAgain => ScanDialogStrings.DialogScanBothAgain,
				_ => this.HasPages ? ScanDialogStrings.DialogScanMore : ScanDialogStrings.DialogScan
			};
		}
	}

	/// <summary>Gets what the button that cancels says: during a scan, or while the pages are made, it only stops that.</summary>
	public string CancelText
	{
		get
		{
			return this.IsBusy ? ScanDialogStrings.DialogStop : ScanDialogStrings.DialogCancel;
		}
	}

	/// <summary>Gets what is happening during a scan, or while the pages are made.</summary>
	public string ProgressText
	{
		get
		{
			if (this.IsPreparing)
			{
				return ScanDialogStrings.FormatProgressPreparing
				(
					this.prepared.ToString(CultureInfo.CurrentCulture),
					this.Pages.Items.Count.ToString(CultureInfo.CurrentCulture)
				);
			}

			if (this.IsCancelling)
			{
				return ScanDialogStrings.ProgressStopping;
			}

			return this.IsWaiting
				? ScanDialogStrings.ProgressBusy
				: ScanDialogStrings.FormatProgressPage((this.scanned + 1).ToString(CultureInfo.CurrentCulture));
		}
	}

	/// <summary>Gets the pages for the app, once the dialog is done, or <see langword="null"/>.</summary>
	public ScannedPages? Result { get; private set; }

	/// <summary>Gets reading the chosen scanner, which never fails.</summary>
	public Task Reading { get; private set; } = Task.CompletedTask;

	/// <summary>Gets the scan, which never fails, or a completed task. It ends once the scanner is free again.</summary>
	public Task Scanning
	{
		get
		{
			return this.scanning;
		}
	}

	/// <summary>
	/// Finds the scanners, and chooses the one used last, or the only one.
	/// </summary>
	/// <returns>A task that completes when they are found, which never fails.</returns>
	public async Task StartAsync()
	{
		if (this.setup.Memory.Listing is ScannerListing last)
		{
			this.ShowListing(last);
		}

		// A search of the network takes seconds, and the scanner wanted can usually be had sooner
		Task search = this.SearchAsync();

		if (this.Selected is null && this.setup.Memory.ScannerId is string id)
		{
			await this.FindAsync(id).ConfigureAwait(true);
		}

		await search.ConfigureAwait(true);

		if (this.Selected is null && this.setup.Memory.ScannerId is not null && !this.closing.IsCancellationRequested)
		{
			this.ScannerProblem = new DialogMessage(ScanDialogStrings.ScannerGone);
		}
	}

	/// <summary>
	/// Closes the dialog as the user does with its window's own button: a scan is stopped first, a page that is being
	/// adjusted stays as it was, and if there are pages the user is asked about them.
	/// </summary>
	public void Abandon()
	{
		this.EndAdjusting();
		this.isLeaving = this.IsBusy;

		if (this.CancelCommand.CanExecute(null))
		{
			this.CancelCommand.Execute(null);
		}
	}

	/// <summary>
	/// Closes the dialog without asking about the pages, as the app wants it closed. What is going on is stopped first.
	/// </summary>
	public void AbandonForApp()
	{
		this.mustClose = true;

		if (this.IsBusy)
		{
			this.StopWork();
		}
		else
		{
			this.Close();
		}
	}

	/// <summary>
	/// Cancels what is still being read or scanned, as the window has closed.
	/// </summary>
	public void Stop()
	{
		this.mustClose = true;
		this.closing.Cancel();
		this.reading?.Cancel();
		this.scan?.Cancel();
		this.preparing?.Cancel();
	}

	/// <summary>
	/// Looks for the scanners, and reads the chosen one again if something was wrong with it.
	/// </summary>
	/// <returns>A task that completes when they are found, which never fails.</returns>
	[RelayCommand(CanExecute = nameof(CanSearch))]
	private async Task SearchAsync()
	{
		this.IsSearching = true;

		if (this.ScannerProblem is not null && this.Selected is ScannerEntry troubled)
		{
			this.Select(troubled, null);
		}

		try
		{
			ScannerListing listing = await Task.Run(() => this.setup.Catalog.GetScannerListingAsync(this.closing.Token)).ConfigureAwait(true);
			this.setup.Memory.Listing = listing;
			this.ShowListing(listing);

			if (this.Scanners.Count == 0)
			{
				this.ListProblem ??= ScanDialogStrings.ScannersNone;
			}
		}
		catch (Exception exception)
		{
			// Any catalog may be behind this, and a scanner already found can still be used
			if (!this.closing.IsCancellationRequested)
			{
				this.ListProblem = ScanDialogStrings.FormatScannersNotFound(ErrorText.Describe(exception));
			}
		}
		finally
		{
			this.IsSearching = false;
		}
	}

	/// <summary>
	/// Scans, and adds the pages after those there. Between two passes, it goes on with those.
	/// </summary>
	/// <returns>A task that completes when the scan has ended and the scanner is free, which never fails.</returns>
	[RelayCommand(CanExecute = nameof(CanScan))]
	private Task ScanAsync()
	{
		this.scanning = this.ScanAsync(this.TwoPass is TwoPassStep.Backs or TwoPassStep.RestOfBacks or TwoPassStep.BacksAgain);

		return this.scanning;
	}

	/// <summary>
	/// Scans.
	/// </summary>
	/// <param name="isBacks">Whether the backs of the fronts there.</param>
	/// <returns>A task that completes when the scan has ended and the scanner is free, which never fails.</returns>
	private async Task ScanAsync(bool isBacks)
	{
		if (this.Form is not ScanForm form || this.scanner is not IScanner chosen)
		{
			return;
		}

		using CancellationTokenSource current = new CancellationTokenSource();
		this.scan = current;
		this.scanned = 0;
		this.isFull = false;
		this.Message = null;
		this.StatusText = null;
		this.IsAskingToDiscard = false;
		this.IsScanning = true;
		ScanOptions options = this.StartPass(form, chosen);
		DialogMessage? problem = null;
		bool isComplete = false;

		try
		{
			problem = await this.ScanPagesAsync(chosen, options, isBacks, current.Token).ConfigureAwait(true);

			isComplete = problem is null;

			// Of the fronts too, all of them, as the user can see from it whether two sheets went through together
			if (isComplete && !isBacks)
			{
				int pages = this.passes?.Fronts.Count ?? this.scanned;
				this.StatusText = ScanDialogStrings.FormatProgressDone(pages.ToString(CultureInfo.CurrentCulture));
			}
		}
		catch (Exception) when (current.IsCancellationRequested)
		{
			// Whatever it ended with, the user asked for it
		}
		catch (Exception exception)
		{
			problem = ScanFailure.Describe(exception);

			// Between two passes, the glass is no way out, and what to do is said beside it
			if (this.HasFronts && exception is ScanException { Reason: ScanFailureReason.FeederEmpty })
			{
				problem = problem with { Detail = null };
			}
		}

		this.scan = null;
		this.Message = problem is not null && this.scanned > 0 ? ScanDialogModel.AddKept(problem) : problem;
		this.IsWaiting = false;
		this.IsCancelling = false;
		this.EndPass(isBacks, isComplete);
		this.IsScanning = false;
		this.CloseIfWanted();
	}

	/// <summary>
	/// Gives the pages to the app, once those that the user adjusted are made, and closes the dialog.
	/// </summary>
	/// <returns>A task that completes when the dialog has closed, or stays open after all, and never fails.</returns>
	[RelayCommand(CanExecute = nameof(CanFinish), AllowConcurrentExecutions = true)]
	private async Task DoneAsync()
	{
		if (await this.PrepareAsync().ConfigureAwait(true) is not IReadOnlyList<ScannedPage> pages)
		{
			this.CloseIfWanted();

			return;
		}

		this.KeepChoices();

		ScanDialogMemory memory = this.setup.Memory;
		memory.ScannerId = this.Selected?.Info.Id ?? memory.ScannerId;
		memory.Choices = this.wanted;

		this.Result = new ScannedPages(pages);
		this.Close();
	}

	/// <summary>
	/// Stops what is going on, if anything is, and keeps the pages; otherwise closes the dialog, once the user has said the pages
	/// can go.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanCancel))]
	private void Cancel()
	{
		if (this.IsBusy)
		{
			this.StopWork();
		}
		else if (this.HasPages)
		{
			this.IsAskingToDiscard = true;
		}
		else
		{
			this.Close();
		}
	}

	/// <summary>
	/// Closes the dialog without the pages, as the user has said they can go.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanAnswer))]
	private void Discard()
	{
		this.Close();
	}

	/// <summary>
	/// Goes on with the pages, as the user has said they can't go.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanAnswer))]
	private void Keep()
	{
		this.IsAskingToDiscard = false;
	}

	/// <summary>
	/// Follows the pages, as what the buttons do depends on whether there are any.
	/// </summary>
	/// <param name="sender">The pages.</param>
	/// <param name="e">What changed.</param>
	private void Pages_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		this.OnPropertyChanged(nameof(this.HasPages));
		this.OnPropertyChanged(nameof(this.HasSeveralPages));
		this.OnPropertyChanged(nameof(this.ScanText));
		this.OnPropertyChanged(nameof(this.IsScanNext));
		this.DoneCommand.NotifyCanExecuteChanged();
		this.NotifyCanTurnSomeChanged();
	}

	/// <summary>
	/// Says whether the scanners can be looked for. Not during a scan, which some scanners give up when asked something
	/// else.
	/// </summary>
	/// <returns>Whether they can.</returns>
	private bool CanSearch()
	{
		return !this.IsSearching && this.CanChange;
	}

	/// <summary>
	/// Says whether there is a scanner to scan with.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool CanScan()
	{
		return this.Form is not null && !this.IsReading && this.IsFree;
	}

	/// <summary>
	/// Says whether there are pages for the app, all of them, with the backs or without.
	/// </summary>
	/// <returns>Whether there are.</returns>
	private bool CanFinish()
	{
		return this.HasPages && this.IsFree && !this.IsBetweenPasses;
	}

	/// <summary>
	/// Says whether there is still something to cancel. While a page is adjusted, that has a button of its own.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool CanCancel()
	{
		return !this.IsCancelling && !this.IsAskingToDiscard && !this.IsAdjusting;
	}

	/// <summary>
	/// Says whether the user is being asked something.
	/// </summary>
	/// <returns>Whether they are.</returns>
	private bool CanAnswer()
	{
		return this.IsAskingToDiscard;
	}

	/// <summary>
	/// Stops the scan, or making the pages.
	/// </summary>
	private void StopWork()
	{
		this.IsCancelling = true;
		this.scan?.Cancel();
		this.preparing?.Cancel();
	}

	/// <summary>
	/// Closes the dialog after a scan or after making the pages, if that was asked for during it.
	/// </summary>
	private void CloseIfWanted()
	{
		if (this.mustClose)
		{
			this.Close();
		}
		else if (this.isLeaving)
		{
			this.isLeaving = false;
			this.Cancel();
		}
	}

	/// <summary>
	/// Closes the dialog, and lets go of the pages: those for the app are its own by now.
	/// </summary>
	private void Close()
	{
		this.IsAskingToDiscard = false;
		this.EndAdjusting();
		this.EndPasses();
		this.Pages.Clear();
		this.CloseRequested?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Gets the scanner wanted, without waiting for the search.
	/// </summary>
	/// <param name="id">Its ID.</param>
	/// <returns>A task that completes when it is found, or isn't.</returns>
	private async Task FindAsync(string id)
	{
		CancellationToken token = this.closing.Token;

		try
		{
			IScanner found = await Task.Run(() => this.setup.Catalog.GetScannerAsync(id, token)).ConfigureAwait(true);

			if (this.Selected is not null || token.IsCancellationRequested)
			{
				return;
			}

			ScannerEntry? listed = this.Scanners.FirstOrDefault(each => each.Info.Id == found.Info.Id);
			ScannerEntry entry = listed ?? new ScannerEntry(found.Info, false);

			if (listed is null)
			{
				this.Scanners = [entry, .. this.Scanners];
			}

			// The search may have ended first, with none
			if (this.ListProblem == ScanDialogStrings.ScannersNone)
			{
				this.ListProblem = null;
			}

			this.Select(entry, found);
		}
		catch (Exception)
		{
			// The search may find it yet; if not, the user is told then
		}
	}

	/// <summary>
	/// Shows the scanners found, and chooses one if none is.
	/// </summary>
	/// <param name="listing">The scanners, and the scan systems that failed.</param>
	private void ShowListing(ScannerListing listing)
	{
		IReadOnlyList<ScannerEntry> entries = ScannerEntry.MakeList(listing.Scanners);

		if (this.Selected is ScannerEntry chosen)
		{
			// It keeps its place, even when this search missed it
			ScannerEntry? again = entries.FirstOrDefault(entry => entry.Info.Id == chosen.Info.Id);
			this.Scanners = again is null ? [chosen, .. entries] : entries;
			this.SetSelected(again ?? chosen);
		}
		else
		{
			this.Scanners = entries;
		}

		this.ListProblem = listing.SkippedScanSystems.Count == 0
			? null
			: string.Join
			(
				Environment.NewLine,
				listing.SkippedScanSystems.Select
				(
					skipped => ScanDialogStrings.FormatScannersSkipped(skipped.ScanSystemName, skipped.Exception.Message)
				)
			);

		if (this.Selected is not null)
		{
			return;
		}

		// Of several, the user has to choose: any one might be in another building
		ScannerEntry? first = this.setup.Memory.ScannerId is string id
			? entries.FirstOrDefault(entry => entry.Info.Id == id)
			: entries is [ScannerEntry only] ? only : null;

		if (first is not null)
		{
			this.Select(first, null);
		}
	}

	/// <summary>
	/// Chooses a scanner, and reads what it can do.
	/// </summary>
	/// <param name="entry">The scanner in the list.</param>
	/// <param name="known">The scanner, or <see langword="null"/> to look it up.</param>
	private void Select(ScannerEntry entry, IScanner? known)
	{
		this.SetSelected(entry);
		this.reading?.Cancel();
		this.Reading = this.ReadAsync(entry, known);
	}

	/// <summary>
	/// Sets the scanner chosen, and says so even when it is the same: a list forgets it when its scanners are replaced.
	/// </summary>
	/// <param name="entry">The scanner.</param>
	private void SetSelected(ScannerEntry entry)
	{
		this.selected = entry;
		this.OnPropertyChanged(nameof(this.Selected));
	}

	/// <summary>
	/// Keeps what is chosen, for another scanner or the next time.
	/// </summary>
	private void KeepChoices()
	{
		this.wanted = this.Form?.Wanted ?? this.wanted;
	}

	/// <summary>
	/// Reads what a scanner can do, and offers its settings.
	/// </summary>
	/// <param name="entry">The scanner in the list.</param>
	/// <param name="known">The scanner, or <see langword="null"/> to look it up.</param>
	/// <returns>A task that completes when it is read, has failed, or another scanner is chosen.</returns>
	private async Task ReadAsync(ScannerEntry entry, IScanner? known)
	{
		using CancellationTokenSource current = CancellationTokenSource.CreateLinkedTokenSource(this.closing.Token);
		CancellationToken token = current.Token;
		this.reading = current;
		this.IsReading = true;
		this.ScannerProblem = null;
		this.Message = null;
		this.StatusText = null;

		try
		{
			(IScanner found, ScannerCapabilities capabilities) = await Task.Run(async () =>
			{
				IScanner looked = known ?? await this.setup.Catalog.GetScannerAsync(entry.Info.Id, token).ConfigureAwait(false);

				return (looked, await looked.GetCapabilitiesAsync(token).ConfigureAwait(false));
			}).WaitAsync(token).ConfigureAwait(true);

			token.ThrowIfCancellationRequested();

			// Only now, as the settings of the scanner before could still be changed
			this.KeepChoices();
			ScanForm form = new ScanForm(capabilities, this.wanted);
			this.scanner = form.CanScan ? found : null;
			this.Form = form.CanScan ? form : null;
			this.ScannerProblem = form.CanScan ? null : new DialogMessage(ScanDialogStrings.ScannerNoJpeg);
		}
		catch (Exception) when (token.IsCancellationRequested)
		{
			// Another scanner is chosen, or the dialog closed
		}
		catch (Exception exception)
		{
			this.KeepChoices();
			this.scanner = null;
			this.Form = null;
			this.ScannerProblem = ScanFailure.Describe(exception);
		}
		finally
		{
			if (ReferenceEquals(this.reading, current))
			{
				this.reading = null;
				this.IsReading = false;
			}
		}
	}

	/// <summary>
	/// Scans, and adds each page as it comes.
	/// </summary>
	/// <param name="chosen">The scanner.</param>
	/// <param name="options">How to scan.</param>
	/// <param name="isBacks">Whether the pages are the backs of those there.</param>
	/// <param name="cancellationToken">Stops it.</param>
	/// <returns>Why it ended early, or <see langword="null"/>. It completes once the scanner is free.</returns>
	private async Task<DialogMessage?> ScanPagesAsync(IScanner chosen, ScanOptions options, bool isBacks, CancellationToken cancellationToken)
	{
		IScanJob job = await this.StartScanAsync(chosen, options, cancellationToken).ConfigureAwait(true);

		try
		{
			IAsyncEnumerator<ScannedDocument> documents = job.GetDocumentsAsync(cancellationToken).GetAsyncEnumerator(cancellationToken);

			await using (documents.ConfigureAwait(true))
			{
				while (await Task.Run(async () => await documents.MoveNextAsync().ConfigureAwait(false), CancellationToken.None).ConfigureAwait(true))
				{
					ScannedDocument document = documents.Current;
					long room = this.setup.MaxTotalBytes - this.Pages.TotalBytes + this.GetReplacedBytes(isBacks);
					PageItem? page = await Task.Run
					(
						() => PageReader.ReadAsync(document, job.Options.Resolution, room, cancellationToken),
						CancellationToken.None
					).ConfigureAwait(true);

					if (page is null)
					{
						this.isFull = true;

						return ScanDialogModel.DescribeLimit(this.setup.MaxTotalBytes, this.passes is { Backs.Count: > 0 });
					}

					this.AddToPass(page, isBacks);

					// The first page of a scan is shown, and the user goes on from there
					this.Pages.Add(page, this.scanned == 0);
					this.scanned++;
					this.OnPropertyChanged(nameof(this.ProgressText));
				}
			}

			return this.scanned == 0 ? new DialogMessage(ScanDialogStrings.FailureNoPages) : null;
		}
		finally
		{
			await ScanDialogModel.EndAsync(job).ConfigureAwait(true);
		}
	}

	/// <summary>
	/// Starts a scan, and asks again for a while if the scanner is busy, as some are just after another scan.
	/// </summary>
	/// <param name="chosen">The scanner.</param>
	/// <param name="options">How to scan.</param>
	/// <param name="cancellationToken">Stops asking.</param>
	/// <returns>The scan.</returns>
	private async Task<IScanJob> StartScanAsync(IScanner chosen, ScanOptions options, CancellationToken cancellationToken)
	{
		for (int retries = 0; ; retries++)
		{
			try
			{
				IScanJob job = await Task.Run(() => chosen.StartScanAsync(options, cancellationToken), CancellationToken.None).ConfigureAwait(true);
				this.IsWaiting = false;

				return job;
			}
			catch (ScanException exception) when (exception.Reason == ScanFailureReason.ScannerBusy && retries < this.setup.BusyRetries)
			{
				this.IsWaiting = true;
			}

			await Task.Delay(this.setup.BusyInterval, cancellationToken).ConfigureAwait(true);
		}
	}

	/// <summary>
	/// Ends a scan, which stops the scanner if it is still going on.
	/// </summary>
	/// <param name="job">The scan.</param>
	/// <returns>A task that completes when the scanner is free, which never fails.</returns>
	private static async Task EndAsync(IScanJob job)
	{
		try
		{
			await Task.Run(async () => await job.DisposeAsync().ConfigureAwait(false)).ConfigureAwait(false);
		}
		catch (Exception)
		{
			// The pages are here, and why the scan failed, if it did, says more than this would
		}
	}

	/// <summary>
	/// Says that the pages take up all the room there is.
	/// </summary>
	/// <param name="limit">The most they may take, in bytes.</param>
	/// <param name="hasBacks">Whether there are backs among them, which are then not in order.</param>
	/// <returns>The message.</returns>
	private static DialogMessage DescribeLimit(long limit, bool hasBacks)
	{
		string megabytes = (limit / ScanDialogModel.BytesPerMegabyte).ToString(CultureInfo.CurrentCulture);

		string[] details = hasBacks ? [ScanDialogStrings.FailureLimitDetail, ScanDialogStrings.FailureLimitBacks] : [ScanDialogStrings.FailureLimitDetail];

		return new DialogMessage(ScanDialogStrings.FormatFailureLimit(megabytes), string.Join(Environment.NewLine, details));
	}

	/// <summary>
	/// Adds that the pages already scanned are kept.
	/// </summary>
	/// <param name="problem">Why the scan ended early.</param>
	/// <returns>The message.</returns>
	private static DialogMessage AddKept(DialogMessage problem)
	{
		string[] details = problem.Detail is null ? [ScanDialogStrings.PagesKept] : [problem.Detail, ScanDialogStrings.PagesKept];

		return problem with { Detail = string.Join(Environment.NewLine, details) };
	}
}
