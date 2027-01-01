using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Scanning.Dialogs.Avalonia.Choices;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <content>
/// Both sides with a feeder that does one at a time: the fronts, then the backs once the user has put the stack back, then
/// each back behind its front (ADR 0102).
/// </content>
internal sealed partial class ScanDialogModel
{
	/// <summary>The stack scanned in two passes, until another scan is started or its pages are rearranged.</summary>
	private TwoPassScan? passes;

	/// <summary>The stack that was in order before this scan, until the scan gives a page.</summary>
	private TwoPassScan? finished;

	/// <summary>Gets how far scanning in two passes has come: what the next scan is for.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsBetweenPasses), nameof(CanChange), nameof(ScanText), nameof(Prompt))]
	[NotifyPropertyChangedFor(nameof(ScanBacksText), nameof(LeaveBacksText))]
	[NotifyPropertyChangedFor(nameof(IsScanNext), nameof(CanScanBacks), nameof(CanLeaveBacks), nameof(CanAdjustBacks))]
	[NotifyCanExecuteChangedFor(nameof(SearchCommand), nameof(DoneCommand), nameof(AdjustCommand))]
	[NotifyCanExecuteChangedFor(nameof(ScanBacksCommand), nameof(LeaveBacksCommand), nameof(ReverseBacksCommand), nameof(TurnBacksCommand))]
	public partial TwoPassStep TwoPass { get; private set; }

	/// <summary>Gets a value indicating whether a stack is being scanned in two passes, and isn't finished.</summary>
	public bool IsBetweenPasses
	{
		get
		{
			return this.TwoPass is not (TwoPassStep.None or TwoPassStep.InOrder);
		}
	}

	/// <summary>Gets a value indicating whether the backs can be scanned although the button that scans is for the fronts:
	/// those aren't finished, or one may be missing.</summary>
	public bool CanScanBacks
	{
		get
		{
			return this.TwoPass is TwoPassStep.Fronts or TwoPassStep.BothAgain && this.CanLeaveBacks && this.CanScan();
		}
	}

	/// <summary>Gets a value indicating whether there are passes to end.</summary>
	public bool CanLeaveBacks
	{
		get
		{
			return this.IsBetweenPasses && this.IsFree && !this.IsAskingToDiscard;
		}
	}

	/// <summary>Gets a value indicating whether the backs can be put another way.</summary>
	public bool CanAdjustBacks
	{
		get
		{
			return this.TwoPass == TwoPassStep.InOrder && this.IsFree && !this.IsAskingToDiscard;
		}
	}

	/// <summary>Gets a value indicating whether the user most likely scans next, rather than ends the dialog.</summary>
	public bool IsScanNext
	{
		get
		{
			return !this.HasPages || this.IsBetweenPasses;
		}
	}

	/// <summary>Gets what the button that scans the backs says.</summary>
	public string ScanBacksText
	{
		get
		{
			return this.TwoPass == TwoPassStep.BothAgain ? ScanDialogStrings.DialogScanBacksAgain : ScanDialogStrings.DialogScanBacks;
		}
	}

	/// <summary>Gets what the button that goes on without the backs says.</summary>
	public string LeaveBacksText
	{
		get
		{
			return this.TwoPass is TwoPassStep.RestOfBacks or TwoPassStep.BacksAgain or TwoPassStep.BothAgain
				? ScanDialogStrings.DialogKeepAsScanned
				: ScanDialogStrings.DialogLeaveBacks;
		}
	}

	/// <summary>Gets what the user is to do next with a stack in two passes, or how it came out, or <see langword="null"/>.
	/// Why a scan ended early is in <see cref="Message"/>. It makes room for the question whether the pages can go.</summary>
	public DialogMessage? Prompt
	{
		get
		{
			if (this.passes is not TwoPassScan stack || !this.IsFree || this.IsAskingToDiscard)
			{
				return null;
			}

			string fronts = stack.Fronts.Count.ToString(CultureInfo.CurrentCulture);
			string backs = stack.Backs.Count.ToString(CultureInfo.CurrentCulture);

			return this.TwoPass switch
			{
				TwoPassStep.Fronts => new DialogMessage(ScanDialogStrings.PromptFronts, ScanDialogStrings.PromptFrontsDetail),
				TwoPassStep.Backs => new DialogMessage(ScanDialogStrings.PromptBacks, ScanDialogStrings.PromptBacksDetail),
				TwoPassStep.RestOfBacks => new DialogMessage(ScanDialogStrings.PromptRestOfBacks, ScanDialogStrings.PromptRestOfBacksDetail),
				TwoPassStep.BacksAgain => new DialogMessage(ScanDialogStrings.FormatPromptDiffer(fronts, backs), ScanDialogStrings.PromptDifferDetail),
				TwoPassStep.BothAgain => new DialogMessage(ScanDialogStrings.FormatPromptDiffer(fronts, backs), ScanDialogStrings.PromptFrontMissingDetail),
				TwoPassStep.InOrder => new DialogMessage(ScanDialogStrings.PromptInOrder, ScanDialogStrings.FormatPromptInOrderDetail(fronts)),
				_ => null
			};
		}
	}

	/// <summary>Gets a value indicating whether there are fronts whose backs are still to come.</summary>
	private bool HasFronts
	{
		get
		{
			return this.passes is { Fronts.Count: > 0 };
		}
	}

	/// <summary>
	/// Scans the backs, though the scan of the fronts ended early, as those left may have been taken out; or again, though
	/// there are fewer fronts, as it may have been the backs that went wrong.
	/// </summary>
	/// <returns>A task that completes when the scan has ended and the scanner is free, which never fails.</returns>
	[RelayCommand(CanExecute = nameof(CanScanBacks))]
	private Task ScanBacksAsync()
	{
		this.scanning = this.ScanAsync(isBacks: true);

		return this.scanning;
	}

	/// <summary>
	/// Ends the two passes with the pages as they are: the fronts, and any backs after them.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanLeaveBacks))]
	private void LeaveBacks()
	{
		this.Message = null;
		this.StatusText = null;
		this.EndPasses();
	}

	/// <summary>
	/// Puts the backs behind the fronts the other way round, and remembers that for this scanner.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanAdjustBacks))]
	private void ReverseBacks()
	{
		if (this.passes is TwoPassScan stack)
		{
			BacksPlacement placement = this.GetPlacement(stack);
			BacksPlacement reversed = placement with { IsFirstSheetFirst = !placement.IsFirstSheetFirst };
			this.setup.Memory.Backs[stack.ScannerId] = reversed;
			this.Pages.Arrange(stack.Pair(reversed.IsFirstSheetFirst), null);

			// Another text each time, or a screen reader wouldn't say it
			this.StatusText = reversed.IsFirstSheetFirst ? ScanDialogStrings.StatusBacksAsScanned : ScanDialogStrings.StatusBacksReversed;
		}
	}

	/// <summary>
	/// Turns every back upside down, and remembers that for this scanner.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanAdjustBacks))]
	private void TurnBacks()
	{
		if (this.passes is TwoPassScan stack)
		{
			BacksPlacement placement = this.GetPlacement(stack);
			BacksPlacement turned = placement with { IsUpsideDown = !placement.IsUpsideDown };
			this.setup.Memory.Backs[stack.ScannerId] = turned;

			foreach (PageItem back in stack.Backs)
			{
				back.TurnHalf();
			}

			this.StatusText = turned.IsUpsideDown ? ScanDialogStrings.StatusBacksTurned : ScanDialogStrings.StatusBacksUnturned;
		}
	}

	/// <summary>
	/// Follows what the user does with the pages: once one is moved or deleted, the backs can't be put another way.
	/// </summary>
	/// <param name="sender">The pages.</param>
	/// <param name="e">Nothing.</param>
	private void Pages_Rearranged(object? sender, EventArgs e)
	{
		this.finished = null;
		this.EndPasses();
	}

	/// <summary>
	/// Starts a scan, which is the first of two passes if the settings take them, or the next one of those there.
	/// </summary>
	/// <param name="form">The settings.</param>
	/// <param name="chosen">The scanner.</param>
	/// <returns>How to scan.</returns>
	private ScanOptions StartPass(ScanForm form, IScanner chosen)
	{
		if (!this.IsBetweenPasses)
		{
			// The scan may give nothing, and then the user can still put its backs another way
			this.finished = this.passes;
			this.EndPasses();

			if (form.NeedsTwoPasses)
			{
				this.passes = new TwoPassScan(chosen.Info.Id, form.Build());
				this.TwoPass = TwoPassStep.Fronts;
				this.Pages.IsLocked = true;
			}
		}

		return this.passes?.Options ?? form.Build();
	}

	/// <summary>
	/// Gets how much room comes free when the backs, or both sides, are scanned again.
	/// </summary>
	/// <param name="isBacks">Whether backs are being scanned.</param>
	/// <returns>The bytes the first new one replaces.</returns>
	private long GetReplacedBytes(bool isBacks)
	{
		return this.ListReplaced(isBacks).Sum(page => (long)page.Jpeg.Length);
	}

	/// <summary>
	/// Lists the pages that the next one takes the place of.
	/// </summary>
	/// <param name="isBack">Whether that is a back.</param>
	/// <returns>The backs, or both sides, if they are scanned again and it is the first; otherwise none.</returns>
	private IReadOnlyList<PageItem> ListReplaced(bool isBack)
	{
		if (this.passes is not TwoPassScan stack || this.scanned > 0 || this.TwoPass is not (TwoPassStep.BacksAgain or TwoPassStep.BothAgain))
		{
			return [];
		}

		return isBack ? stack.Backs : [.. stack.Fronts, .. stack.Backs];
	}

	/// <summary>
	/// Notes a page of a pass, before it is added to the others.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="isBack">Whether it is a back.</param>
	private void AddToPass(PageItem page, bool isBack)
	{
		this.finished = null;

		if (this.passes is not TwoPassScan stack)
		{
			return;
		}

		// Only now, as the scan might have given none
		if (this.ListReplaced(isBack) is { Count: > 0 } replaced)
		{
			this.Pages.Remove(replaced);

			if (isBack)
			{
				stack.ForgetBacks();
			}
			else
			{
				stack.ForgetAll();
			}
		}

		// Before the user can turn it too
		if (isBack && this.GetPlacement(stack).IsUpsideDown)
		{
			page.TurnHalf();
		}

		stack.Add(page, isBack);
	}

	/// <summary>
	/// Goes on after a pass: puts the pages in order if both sides are there, and otherwise waits for the next one.
	/// </summary>
	/// <param name="isBacks">Whether it was of the backs.</param>
	/// <param name="isComplete">Whether it ended well, rather than early.</param>
	private void EndPass(bool isBacks, bool isComplete)
	{
		// Nothing was scanned, so the stack before it is still as it was
		if (this.finished is TwoPassScan earlier)
		{
			this.finished = null;
			this.passes = earlier;
			this.Pages.IsLocked = false;
			this.TwoPass = TwoPassStep.InOrder;

			return;
		}

		// There is no room for the rest either, and only without a pass to finish can the user be done with these
		if (this.isFull)
		{
			this.EndPasses();

			return;
		}

		if (this.passes is not TwoPassScan stack)
		{
			return;
		}

		TwoPassStep next = stack.GetNext(this.TwoPass, isBacks, this.scanned, isComplete);

		if (next == TwoPassStep.None)
		{
			this.EndPasses();

			return;
		}

		if (next == TwoPassStep.InOrder)
		{
			this.Pages.Arrange(stack.Pair(this.GetPlacement(stack).IsFirstSheetFirst), stack.Fronts[0]);
			this.Pages.IsLocked = false;
		}

		this.TwoPass = next;
	}

	/// <summary>
	/// Lets go of the stack, and leaves its pages as they are.
	/// </summary>
	private void EndPasses()
	{
		this.passes = null;
		this.TwoPass = TwoPassStep.None;
		this.Pages.IsLocked = false;
	}

	/// <summary>
	/// Gets how the backs come out of a stack's scanner.
	/// </summary>
	/// <param name="stack">The stack.</param>
	/// <returns>What the user said last, or last sheet first and upright.</returns>
	private BacksPlacement GetPlacement(TwoPassScan stack)
	{
		return this.setup.Memory.Backs.GetValueOrDefault(stack.ScannerId) ?? new BacksPlacement();
	}
}
