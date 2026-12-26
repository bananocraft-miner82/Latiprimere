namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// Something typed in the properties panel: checked as it's typed, committed on Enter or when the focus leaves it, and
/// put back with Esc (ADR 0081, VD-8 step 2).
/// </summary>
internal interface IValueBox
{
	/// <summary>Gets a value indicating whether it may run over several lines, so Enter starts one.</summary>
	bool IsMultiline { get; }

	/// <summary>Gets a value indicating whether there's anything to put back: text typed and not committed.</summary>
	bool CanRevert { get; }

	/// <summary>Changes the document to what's typed, if it's allowed.</summary>
	void Commit();

	/// <summary>Puts back what the document has.</summary>
	void Revert();

	/// <summary>
	/// Empties a box that shows several values, as Delete does, so committing it takes the value away from every
	/// element. A box that's only looked at has nothing in it either, and changes nothing.
	/// </summary>
	/// <returns>Whether it was emptied; not when it shows one value, or can't be empty.</returns>
	bool Clear();
}
