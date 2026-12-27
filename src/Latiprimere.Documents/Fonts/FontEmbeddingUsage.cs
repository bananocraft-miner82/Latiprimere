namespace Latiprimere.Documents.Fonts;

/// <summary>
/// What a font's licence allows a document it's embedded in to be used for, from its OS/2 <c>fsType</c>'s usage
/// permissions (ADR 0089, D2).
/// </summary>
internal enum FontEmbeddingUsage
{
	/// <summary>Installable: embedded, and the document's reader may install the font (no bits set).</summary>
	Installable,

	/// <summary>Restricted licence embedding (0x0002): the font may not be embedded.</summary>
	Restricted,

	/// <summary>Preview and print embedding (0x0004): embedded, the document viewed and printed only.</summary>
	PreviewAndPrint,

	/// <summary>Editable embedding (0x0008): embedded, the document viewed, printed and edited.</summary>
	Editable,
}
