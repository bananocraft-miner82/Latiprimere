namespace Latiprimere.Documents.Text;

/// <summary>
/// What a character does at a line break between characters that aren't spaces (ADR 0089, D7).
/// </summary>
internal enum BreakClass
{
	/// <summary>Breaks only as a Latin letter does: never between two such characters.</summary>
	Other,

	/// <summary>An ideograph, kana or full-width form: a line may break before or after it.</summary>
	Ideographic,

	/// <summary>Opening punctuation, such as <c>(</c>: a line never breaks after it.</summary>
	Opening,

	/// <summary>Wide opening punctuation, such as <c>「</c>: never after it, but before it, as before an ideograph.</summary>
	WideOpening,

	/// <summary>Closing punctuation, such as <c>)</c>: a line never breaks before it.</summary>
	Closing,

	/// <summary>Wide closing punctuation, such as <c>。</c>, and small kana: never before it, but after it.</summary>
	WideClosing,
}
