namespace Latiprimere.Documents.Fonts;

/// <summary>
/// What a font's licence allows when it's embedded, from its OS/2 <c>fsType</c> (ADR 0089, D2).
/// </summary>
/// <param name="Usage">What the document may be used for.</param>
/// <param name="NoSubsetting">Whether it must be embedded whole (0x0100).</param>
/// <param name="BitmapOnly">Whether only its bitmaps may be embedded (0x0200), which a document can't use.</param>
internal readonly record struct FontEmbedding(FontEmbeddingUsage Usage, bool NoSubsetting, bool BitmapOnly)
{
	private const ushort RestrictedBit = 0x0002;
	private const ushort PreviewAndPrintBit = 0x0004;
	private const ushort EditableBit = 0x0008;
	private const ushort NoSubsettingBit = 0x0100;
	private const ushort BitmapOnlyBit = 0x0200;

	/// <summary>Gets a font with no restrictions, as one without an OS/2 table is taken to be.</summary>
	public static FontEmbedding Installable { get; } = new FontEmbedding(FontEmbeddingUsage.Installable, NoSubsetting: false, BitmapOnly: false);

	/// <summary>Gets a value indicating whether the font may be embedded in a document at all.</summary>
	public bool IsAllowed
	{
		get
		{
			return this.Usage != FontEmbeddingUsage.Restricted && !this.BitmapOnly;
		}
	}

	/// <summary>
	/// Reads an <c>fsType</c>.
	/// </summary>
	/// <param name="fsType">Its value.</param>
	/// <returns>What it allows.</returns>
	/// <remarks>
	/// The usage bits are meant to be exclusive; where an older font sets more than one, the least restrictive
	/// applies, as the OpenType specification says.
	/// </remarks>
	public static FontEmbedding FromFsType(ushort fsType)
	{
		FontEmbeddingUsage usage = (fsType & FontEmbedding.EditableBit) != 0 ? FontEmbeddingUsage.Editable
			: (fsType & FontEmbedding.PreviewAndPrintBit) != 0 ? FontEmbeddingUsage.PreviewAndPrint
			: (fsType & FontEmbedding.RestrictedBit) != 0 ? FontEmbeddingUsage.Restricted
			: FontEmbeddingUsage.Installable;

		return new FontEmbedding(usage, (fsType & FontEmbedding.NoSubsettingBit) != 0, (fsType & FontEmbedding.BitmapOnlyBit) != 0);
	}
}
