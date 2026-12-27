namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// How a placeholder's value is written, chosen from formats that suit it, each shown by an example, or typed.
/// </summary>
/// <param name="target">The text the placeholder is in, which says what its path is relative to.</param>
/// <param name="path">The placeholder's path.</param>
internal sealed class FormatInput(OutlineTarget target, string path) : PropertyInput
{
	/// <summary>Gets the text the placeholder is in.</summary>
	public OutlineTarget Target { get; } = target;

	/// <summary>Gets the placeholder's path.</summary>
	public string Path { get; } = path;

	/// <inheritdoc/>
	public override string? Check(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if (text.Length == 0)
		{
			return null;
		}

		try
		{
			Placeholder.For(this.Path, text);

			return null;
		}
		catch (ArgumentException exception)
		{
			return exception.Message;
		}
	}
}
