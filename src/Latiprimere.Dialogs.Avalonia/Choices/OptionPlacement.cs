namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// What becomes of a setting on one printer (ADR 0096, D5).
/// </summary>
internal enum OptionPlacement
{
	/// <summary>It isn't shown, and stays at the printer's default: the printer hasn't got it, or doesn't say.</summary>
	LeftOut = 0,

	/// <summary>It isn't shown, and keeps the value the app gave it.</summary>
	Fixed = 1,

	/// <summary>The user can choose it.</summary>
	Offered = 2
}
