using Latiprimere.Scanning.Dialogs.Avalonia.Pages;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <summary>
/// One stack scanned in two passes, first the fronts and then the backs, and which back belongs to which front (ADR
/// 0102).
/// </summary>
/// <param name="scannerId">The scanner's ID.</param>
/// <param name="options">How to scan each pass, so both sides are scanned alike.</param>
internal sealed class TwoPassScan(string scannerId, ScanOptions options)
{
	/// <summary>The fronts, as they came.</summary>
	private readonly List<PageItem> fronts = [];

	/// <summary>The backs, as they came.</summary>
	private readonly List<PageItem> backs = [];

	/// <summary>Gets the scanner's ID.</summary>
	public string ScannerId { get; } = scannerId;

	/// <summary>Gets how to scan each pass.</summary>
	public ScanOptions Options { get; } = options;

	/// <summary>Gets the fronts, as they came.</summary>
	public IReadOnlyList<PageItem> Fronts
	{
		get
		{
			return this.fronts;
		}
	}

	/// <summary>Gets the backs, as they came.</summary>
	public IReadOnlyList<PageItem> Backs
	{
		get
		{
			return this.backs;
		}
	}

	/// <summary>
	/// Adds a page.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="isBack">Whether it is a back.</param>
	public void Add(PageItem page, bool isBack)
	{
		(isBack ? this.backs : this.fronts).Add(page);
	}

	/// <summary>
	/// Forgets the backs, as they are scanned again.
	/// </summary>
	public void ForgetBacks()
	{
		this.backs.Clear();
	}

	/// <summary>
	/// Forgets every page, as both sides are scanned again.
	/// </summary>
	public void ForgetAll()
	{
		this.fronts.Clear();
		this.backs.Clear();
	}

	/// <summary>
	/// Says what comes after a pass.
	/// </summary>
	/// <param name="step">What it was for.</param>
	/// <param name="isBacks">Whether it was of the backs.</param>
	/// <param name="pages">How many pages it gave.</param>
	/// <param name="isComplete">Whether it ended well, rather than early.</param>
	/// <returns>What comes next.</returns>
	public TwoPassStep GetNext(TwoPassStep step, bool isBacks, int pages, bool isComplete)
	{
		// Both sides can be scanned again, and until there is a page of that, nothing has changed
		if (pages == 0 && step == TwoPassStep.BothAgain)
		{
			return step;
		}

		if (!isBacks)
		{
			return this.fronts.Count == 0 ? TwoPassStep.None : isComplete ? TwoPassStep.Backs : TwoPassStep.Fronts;
		}

		if (pages == 0)
		{
			return step;
		}

		if (this.backs.Count == this.fronts.Count)
		{
			return TwoPassStep.InOrder;
		}

		if (this.backs.Count > this.fronts.Count)
		{
			return TwoPassStep.BothAgain;
		}

		return isComplete ? TwoPassStep.BacksAgain : TwoPassStep.RestOfBacks;
	}

	/// <summary>
	/// Puts each back behind its front. There have to be as many of both.
	/// </summary>
	/// <param name="isFirstSheetFirst">Whether the first sheet's back came first, rather than the last one's.</param>
	/// <returns>The pages in order.</returns>
	public IReadOnlyList<PageItem> Pair(bool isFirstSheetFirst)
	{
		IEnumerable<PageItem> inOrder = isFirstSheetFirst ? this.backs : this.backs.AsEnumerable().Reverse();

		return [.. this.fronts.Zip(inOrder).SelectMany(sheet => new[] { sheet.First, sheet.Second })];
	}
}
