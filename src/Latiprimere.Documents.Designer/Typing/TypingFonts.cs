using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer.Typing;

/// <summary>
/// The faces the text box on the pages shows a document's fonts in: an embedded font itself, and for a standard one the
/// computer's nearest.
/// </summary>
internal static class TypingFonts
{
	/// <summary>The faces made for embedded fonts, for as long as the fonts are used.</summary>
	private static readonly ConditionalWeakTable<FontFace, Avalonia.Media.FontFamily> Embedded = new ConditionalWeakTable<FontFace, Avalonia.Media.FontFamily>();

	/// <summary>How many have been made, to give each a name of its own.</summary>
	private static int made;

	/// <summary>
	/// Gets the typeface to show a style in.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <returns>The typeface.</returns>
	public static Typeface For(TextStyle style)
	{
		ArgumentNullException.ThrowIfNull(style);

		Documents.FontFamily family = style.Family;
		FontStyle slope = style.IsItalic ? FontStyle.Italic : FontStyle.Normal;
		FontWeight weight = style.IsBold ? FontWeight.Bold : FontWeight.Normal;

		if (!family.IsEmbedded)
		{
			return new Typeface(FontChoice.For(family.Name).Face, slope, weight);
		}

		// As the printout does, a style the family has no face for is shown in its regular one, never made up
		FontFace? face = (style.IsBold, style.IsItalic) switch
		{
			(true, true)   => family.BoldItalic,
			(true, false)  => family.Bold,
			(false, true)  => family.Italic,
			(false, false) => family.Regular
		} ?? family.Regular;

		return face is null ? new Typeface(FontChoice.For(family.Name).Face, slope, weight) : new Typeface(TypingFonts.Embedded.GetValue(face, TypingFonts.Make));
	}

	/// <summary>
	/// Makes an embedded font's face known to Avalonia.
	/// </summary>
	/// <param name="face">The font.</param>
	/// <returns>The family it's the only face of.</returns>
	private static Avalonia.Media.FontFamily Make(FontFace face)
	{
		Uri key = new Uri("fonts:latiprimere-typing-" + Interlocked.Increment(ref TypingFonts.made).ToString(CultureInfo.InvariantCulture));
		TypingFontCollection fonts = new TypingFontCollection(key);

		using MemoryStream data = new MemoryStream(face.Data);

		if (!fonts.TryAddGlyphTypeface(data, out GlyphTypeface? added))
		{
			return FontChoice.For(face.Name).Face;
		}

		FontManager.Current.AddFontCollection(fonts);

		return new Avalonia.Media.FontFamily(key + "#" + added.FamilyName);
	}
}
