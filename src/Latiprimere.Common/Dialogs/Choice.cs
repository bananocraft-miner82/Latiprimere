namespace Latiprimere;

/// <summary>
/// One choice of a setting in a dialog, such as A4 for the paper.
/// </summary>
/// <param name="Label">What the user sees.</param>
/// <param name="Value">The value it stands for, or <see langword="null"/> for the one that is no value of its own, such as
/// the printer's default.</param>
internal sealed record Choice(string Label, object? Value)
{
	/// <summary>
	/// Gives the label, which a list shows, and a screen reader reads.
	/// </summary>
	/// <returns>The label.</returns>
	public override string ToString()
	{
		return this.Label;
	}
}
