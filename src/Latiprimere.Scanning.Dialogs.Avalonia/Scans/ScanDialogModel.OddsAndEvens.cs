using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <content>
/// Turning the odd or the even pages, such as all the fronts or all the backs of a stack (ADR 0104).
/// </content>
internal sealed partial class ScanDialogModel
{
	/// <summary>Gets a value indicating whether there is more than one page, so there are odd and even ones.</summary>
	public bool HasSeveralPages
	{
		get
		{
			return this.Pages.Items.Count > 1;
		}
	}

	/// <summary>Gets a value indicating whether the odd or the even pages can be turned.</summary>
	public bool CanTurnSome
	{
		get
		{
			return this.Pages.CanTurnSome;
		}
	}

	/// <summary>
	/// Forgets what was last done to several pages, as the user is about to choose again. A screen reader says it only when it
	/// changes, and the same choice made twice gives the same text.
	/// </summary>
	public void ForgetStatus()
	{
		this.StatusText = null;
	}

	/// <summary>
	/// Turns the odd pages a quarter to the left.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanTurnSome))]
	private void TurnOddsLeft()
	{
		this.TurnSome(isOdd: true, isClockwise: false);
	}

	/// <summary>
	/// Turns the even pages a quarter to the left.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanTurnSome))]
	private void TurnEvensLeft()
	{
		this.TurnSome(isOdd: false, isClockwise: false);
	}

	/// <summary>
	/// Turns the odd pages a quarter to the right.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanTurnSome))]
	private void TurnOddsRight()
	{
		this.TurnSome(isOdd: true, isClockwise: true);
	}

	/// <summary>
	/// Turns the even pages a quarter to the right.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanTurnSome))]
	private void TurnEvensRight()
	{
		this.TurnSome(isOdd: false, isClockwise: true);
	}

	/// <summary>
	/// Turns the odd or the even pages, and says how many, as the page chosen may not be one of them.
	/// </summary>
	/// <param name="isOdd">Whether the odd ones.</param>
	/// <param name="isClockwise">Whether to the right.</param>
	private void TurnSome(bool isOdd, bool isClockwise)
	{
		string turned = this.Pages.TurnSome(isOdd, isClockwise).ToString(CultureInfo.CurrentCulture);
		this.StatusText = isClockwise ? ScanDialogStrings.FormatStatusTurnedRight(turned) : ScanDialogStrings.FormatStatusTurnedLeft(turned);
	}

	/// <summary>
	/// Says that the odd and the even pages may now be turned, or no longer.
	/// </summary>
	private void NotifyCanTurnSomeChanged()
	{
		this.OnPropertyChanged(nameof(this.CanTurnSome));
		this.TurnOddsLeftCommand.NotifyCanExecuteChanged();
		this.TurnEvensLeftCommand.NotifyCanExecuteChanged();
		this.TurnOddsRightCommand.NotifyCanExecuteChanged();
		this.TurnEvensRightCommand.NotifyCanExecuteChanged();
	}
}
