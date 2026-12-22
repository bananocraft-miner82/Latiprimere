namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A property of an element, or of the document, as the properties panel shows and edits it (ADR 0081, D7). Each
/// knows the element it belongs to, and changes it by making a new document.
/// </summary>
internal abstract class DesignProperty
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DesignProperty"/> class.
	/// </summary>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="name">Its name, as shown.</param>
	/// <param name="hint">How to give its value, such as its unit, or <see langword="null"/>.</param>
	private protected DesignProperty(string group, string name, string? hint)
	{
		ArgumentException.ThrowIfNullOrEmpty(group);
		ArgumentException.ThrowIfNullOrEmpty(name);

		this.Group = group;
		this.Name = name;
		this.Hint = hint;
	}

	/// <summary>Gets the heading it's shown under.</summary>
	public string Group { get; }

	/// <summary>Gets its name, as shown.</summary>
	public string Name { get; }

	/// <summary>Gets how to give its value, such as its unit, or <see langword="null"/>.</summary>
	public string? Hint { get; }

	/// <summary>Gets how its value is edited.</summary>
	public abstract DesignPropertyKind Kind { get; }

	/// <summary>Gets a value indicating whether it is shown but can't be changed here.</summary>
	public abstract bool IsReadOnly { get; }

	/// <summary>
	/// Gets a value indicating whether changing it changes what's around the element, as its alignment does, so the
	/// element is found again afterwards and the panel shown afresh.
	/// </summary>
	public bool Restructures { get; init; }

	/// <summary>Gets a value indicating whether a change that leaves too little room on the pages is refused.</summary>
	public bool NeedsRoom { get; init; }

	/// <summary>
	/// Gets a value indicating whether focus goes on it first when a new element is placed, as on an image's
	/// <b>Choose image…</b>.
	/// </summary>
	public bool IsMain { get; init; }
}
