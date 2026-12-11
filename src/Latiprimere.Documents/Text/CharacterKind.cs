namespace Latiprimere.Documents.Text;

/// <summary>
/// What a character does when lines are broken.
/// </summary>
internal enum CharacterKind
{
	/// <summary>Part of a word: a line breaks before it only when a word is wider than the line.</summary>
	Word,

	/// <summary>A space: a line may break after it, and it hangs past the line's end, unmeasured.</summary>
	Space,

	/// <summary>A hyphen or dash: a line may break after it.</summary>
	BreakAfter,

	/// <summary>A soft hyphen: unseen, unless a line breaks at it, when a hyphen is shown.</summary>
	SoftHyphen,

	/// <summary>A line break: the line ends here, and so does the paragraph's line, for justification.</summary>
	LineBreak,
}
