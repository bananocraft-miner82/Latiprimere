using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <content>
/// Adjusting a page, or every page alike, and making the adjusted pages again once the user is done (ADR 0103).
/// </content>
internal sealed partial class ScanDialogModel
{
	/// <summary>Stops making the pages, while that is going on.</summary>
	private CancellationTokenSource? preparing;

	/// <summary>The number of the page that is being made.</summary>
	private int prepared;

	/// <summary>Gets the tools while a page is being adjusted, or <see langword="null"/>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsAdjusting), nameof(CanChange), nameof(Prompt))]
	[NotifyPropertyChangedFor(nameof(CanScanBacks), nameof(CanLeaveBacks), nameof(CanAdjustBacks))]
	[NotifyCanExecuteChangedFor(nameof(AdjustCommand), nameof(ApplyCommand), nameof(LeaveAsItWasCommand))]
	[NotifyCanExecuteChangedFor(nameof(ScanCommand), nameof(SearchCommand), nameof(DoneCommand), nameof(CancelCommand))]
	[NotifyCanExecuteChangedFor(nameof(ScanBacksCommand), nameof(LeaveBacksCommand), nameof(ReverseBacksCommand), nameof(TurnBacksCommand))]
	public partial PageAdjuster? Adjuster { get; private set; }

	/// <summary>Gets a value indicating whether the adjusted pages are being made for the app.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsBusy), nameof(CanChange), nameof(CancelText), nameof(ProgressText), nameof(Prompt))]
	[NotifyPropertyChangedFor(nameof(CanScanBacks), nameof(CanLeaveBacks), nameof(CanAdjustBacks))]
	[NotifyCanExecuteChangedFor(nameof(ScanCommand), nameof(SearchCommand), nameof(DoneCommand), nameof(AdjustCommand))]
	[NotifyCanExecuteChangedFor(nameof(ScanBacksCommand), nameof(LeaveBacksCommand), nameof(ReverseBacksCommand), nameof(TurnBacksCommand))]
	public partial bool IsPreparing { get; private set; }

	/// <summary>Gets a value indicating whether a page is being adjusted.</summary>
	public bool IsAdjusting
	{
		get
		{
			return this.Adjuster is not null;
		}
	}

	/// <summary>Gets why the page chosen can't be adjusted, or <see langword="null"/>.</summary>
	public string? AdjustProblem
	{
		get
		{
			return this.Pages.Selected is { CanBeAdjusted: false } ? ScanDialogStrings.PageTooLarge : null;
		}
	}

	/// <summary>Gets a value indicating whether nothing is going on: no scan, no page being adjusted, and none being
	/// made.</summary>
	private bool IsFree
	{
		get
		{
			return !this.IsScanning && !this.IsPreparing && !this.IsAdjusting;
		}
	}

	/// <summary>
	/// Starts adjusting the page chosen. Until that is applied or not, nothing else can be done.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanAdjust))]
	private void Adjust()
	{
		if (this.Pages.Selected is PageItem page)
		{
			this.StatusText = null;
			this.Pages.IsFrozen = true;
			this.Adjuster = new PageAdjuster(page, this.Pages.Items.Count > 1);
		}
	}

	/// <summary>
	/// Does to the page what the user chose, or to every page. One that is too small or too large for it stays as it was, and
	/// the user is told which.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsAdjusting))]
	private void Apply()
	{
		if (this.Adjuster is not PageAdjuster adjuster)
		{
			return;
		}

		PageItem[] pages = adjuster.IsForEveryPage ? [.. this.Pages.Items] : [adjuster.Page];
		List<string> leftAlone = [];
		List<PageItem> changed = [];

		foreach (PageItem page in pages)
		{
			PageAdjustments before = page.Adjustments;

			if (!page.TryAdjust(adjuster.GetFor(page)))
			{
				leftAlone.Add(page.Number.ToString(CultureInfo.CurrentCulture));
			}
			else if (page.Adjustments != before)
			{
				changed.Add(page);
			}
		}

		this.EndAdjusting();
		this.Message = leftAlone.Count == 0
			? null
			: new DialogMessage(ScanDialogStrings.AdjustLeftAlone, ScanDialogStrings.FormatAdjustLeftAloneDetail(string.Join(", ", leftAlone)));

		if (changed.Count > 0)
		{
			this.StatusText = adjuster.Page.IsAdjusted
				? ScanDialogStrings.FormatStatusAdjusted((pages.Length - leftAlone.Count).ToString(CultureInfo.CurrentCulture))
				: ScanDialogStrings.FormatStatusAsScanned(changed.Count(page => !page.IsAdjusted).ToString(CultureInfo.CurrentCulture));
		}
	}

	/// <summary>
	/// Ends adjusting, and leaves the page as it was.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsAdjusting))]
	private void LeaveAsItWas()
	{
		this.EndAdjusting();
	}

	/// <summary>
	/// Follows which page is chosen, as not every one can be adjusted.
	/// </summary>
	/// <param name="sender">The pages.</param>
	/// <param name="e">What changed.</param>
	private void Pages_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(PageList.Selected))
		{
			this.OnPropertyChanged(nameof(this.AdjustProblem));
			this.AdjustCommand.NotifyCanExecuteChanged();
		}
		else if (e.PropertyName is nameof(PageList.IsLocked) or nameof(PageList.IsFrozen))
		{
			this.NotifyCanTurnSomeChanged();
		}
	}

	/// <summary>
	/// Says whether the page chosen can be adjusted. Not between two passes, as the dialog then waits for the backs.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanAdjust()
	{
		return this.Pages.Selected is { CanBeAdjusted: true } && this.IsFree && !this.IsBetweenPasses && !this.IsAskingToDiscard;
	}

	/// <summary>
	/// Puts the tools away, if they are there.
	/// </summary>
	private void EndAdjusting()
	{
		if (this.IsAdjusting)
		{
			this.Pages.IsFrozen = false;
			this.Adjuster = null;
		}
	}

	/// <summary>
	/// Makes the pages for the app: those that the user adjusted again, one at a time because of the memory, and the others as
	/// they were scanned. The dialog keeps its own until all are there, so the user can go back.
	/// </summary>
	/// <returns>The pages, or <see langword="null"/> if the user stopped it, or it failed and the user is told why.</returns>
	private async Task<IReadOnlyList<ScannedPage>?> PrepareAsync()
	{
		PageItem[] pages = [.. this.Pages.Items];
		long bytes = pages.Where(page => !page.IsAdjusted).Sum(page => (long)page.Jpeg.Length);

		if (!pages.Any(page => page.IsAdjusted))
		{
			return [.. pages.Select(page => page.ToScannedPage())];
		}

		using CancellationTokenSource current = new CancellationTokenSource();
		List<ScannedPage> made = new List<ScannedPage>(pages.Length);
		PageItem? failed = null;
		DialogMessage? problem = null;
		this.preparing = current;
		this.prepared = pages.First(page => page.IsAdjusted).Number;
		this.Message = null;
		this.StatusText = null;
		this.Pages.IsFrozen = true;
		this.IsPreparing = true;

		foreach (PageItem page in pages)
		{
			if (!page.IsAdjusted)
			{
				made.Add(page.ToScannedPage());

				continue;
			}

			this.prepared = page.Number;
			this.OnPropertyChanged(nameof(this.ProgressText));

			try
			{
				byte[] jpeg = await this.setup.Maker.MakeAsync(page.Jpeg, page.Resolution, page.Adjustments, current.Token).ConfigureAwait(true);
				bytes += jpeg.Length;
				made.Add(page.ToScannedPage(jpeg));
			}
			catch (Exception)
			{
				// Any maker may be behind this. If the user stopped it, it doesn't matter what it ended with
				failed = page;

				problem = new DialogMessage
				(
					ScanDialogStrings.FormatFailureAdjusted(page.Number.ToString(CultureInfo.CurrentCulture)),
					ScanDialogStrings.FailureAdjustedDetail
				);
			}

			if (problem is null && bytes > this.setup.MaxTotalBytes)
			{
				string megabytes = (this.setup.MaxTotalBytes / ScanDialogModel.BytesPerMegabyte).ToString(CultureInfo.CurrentCulture);
				problem = new DialogMessage(ScanDialogStrings.FormatFailureAdjustedLimit(megabytes), ScanDialogStrings.FailureAdjustedLimitDetail);
			}

			if (problem is not null || current.IsCancellationRequested)
			{
				break;
			}
		}

		bool isStopped = current.IsCancellationRequested;
		this.preparing = null;
		this.Pages.IsFrozen = false;

		if (!isStopped && problem is not null)
		{
			this.Pages.Selected = failed;
			this.Message = problem;
		}

		this.IsCancelling = false;
		this.IsPreparing = false;

		return isStopped || problem is not null ? null : made;
	}
}
