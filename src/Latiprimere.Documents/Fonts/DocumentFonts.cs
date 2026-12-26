namespace Latiprimere.Documents.Fonts;

/// <summary>
/// Finds the fonts a style's text is set in: its family's face for bold and italic (ADR 0078, D3), then its
/// fallbacks' (ADR 0089, D8).
/// </summary>
internal static class DocumentFonts
{
	/// <summary>
	/// Finds a style's font.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <returns>The font.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
	internal static IDocumentFont Resolve(TextStyle style)
	{
		ArgumentNullException.ThrowIfNull(style);

		return style.Family.GetFont(style.IsBold, style.IsItalic);
	}

	/// <summary>
	/// Finds the fonts a style's characters are looked for in: its family's, then each fallback's, for the same bold
	/// and italic, each font once.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <returns>The fonts, its family's first.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
	internal static List<IDocumentFont> ResolveAll(TextStyle style)
	{
		ArgumentNullException.ThrowIfNull(style);

		List<IDocumentFont> fonts = [DocumentFonts.Resolve(style)];

		foreach (FontFamily fallback in style.Family.Fallbacks)
		{
			IDocumentFont font = fallback.GetFont(style.IsBold, style.IsItalic);

			if (!fonts.Contains(font))
			{
				fonts.Add(font);
			}
		}

		return fonts;
	}
}
