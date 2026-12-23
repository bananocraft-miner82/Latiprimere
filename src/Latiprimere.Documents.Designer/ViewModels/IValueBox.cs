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
}
