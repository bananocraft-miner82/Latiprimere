namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What sort of value a <see cref="TextDesignProperty"/> takes, which its editor is made for (ADR 0081, VD-8 step 2):
/// a number, edges, a colour, a model's path or a format. The property still reads and writes text; this says what
/// text is allowed, so it's checked as it's typed, before the property is changed.
/// </summary>
internal abstract class PropertyInput
{
	/// <summary>Gets a value indicating whether the value may be left out, by clearing it.</summary>
	public bool IsOptional { get; init; }

	/// <summary>Gets the least and the most it may be, in words, or <see langword="null"/> if it has none.</summary>
	public virtual string? Limits
	{
		get
		{
			return null;
		}
	}

	/// <summary>
	/// Checks what's been typed.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>Why it isn't allowed, or <see langword="null"/> if it is.</returns>
	public abstract string? Check(string text);
}
