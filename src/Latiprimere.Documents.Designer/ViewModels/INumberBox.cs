namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A number typed in a box, with up and down: a property's, or one side's of a margin, a padding or a border.
/// </summary>
internal interface INumberBox : IValueBox
{
	/// <summary>Gets or sets the number, as text.</summary>
	string Text { get; set; }

	/// <summary>Gets the unit shown in the box, or <see langword="null"/>.</summary>
	string? Unit { get; }

	/// <summary>Gets its name for a screen reader.</summary>
	string AccessibleName { get; }

	/// <summary>Gets how to give the number, with its limits.</summary>
	string? Help { get; }

	/// <summary>Gets what's shown while the box is empty, such as that there are several values, or
	/// <see langword="null"/>.</summary>
	string? Placeholder { get; }

	/// <summary>Gets a value indicating whether what's typed isn't allowed.</summary>
	bool HasError { get; }

	/// <summary>
	/// Steps the number up or down, and changes the document at once.
	/// </summary>
	/// <param name="up">Whether up, or down.</param>
	/// <param name="fine">Whether by the smaller step, as with Shift.</param>
	void Step(bool up, bool fine);
}
