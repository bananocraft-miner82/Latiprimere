using Latiprimere.Documents.Fonts;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// The real fonts in <c>Fonts/Files</c>, under the SIL Open Font License (ADR 0089, D13), each read once.
/// </summary>
internal static class TestFonts
{
	private static readonly Lazy<FontFace> Regular = new Lazy<FontFace>(() => TestFonts.Read("NotoSans-Regular.ttf"));
	private static readonly Lazy<FontFace> BoldFace = new Lazy<FontFace>(() => TestFonts.Read("NotoSans-Bold.ttf"));
	private static readonly Lazy<FontFace> Chinese = new Lazy<FontFace>(() => TestFonts.Read("NotoSansSC-Subset.otf"));

	/// <summary>Gets Noto Sans Regular.</summary>
	public static OpenTypeFont NotoSans
	{
		get
		{
			return TestFonts.Regular.Value.Font;
		}
	}

	/// <summary>Gets Noto Sans Bold.</summary>
	public static OpenTypeFont NotoSansBold
	{
		get
		{
			return TestFonts.BoldFace.Value.Font;
		}
	}

	/// <summary>
	/// Gets a subset of Noto Sans SC, a CID-keyed CFF font with seven font dictionaries, made by
	/// <c>tools/test-fonts</c>: Latin, kana, CJK punctuation, the ideographs from U+4E00 to U+4FFF, and those of
	/// <see cref="CjkText"/>.
	/// </summary>
	public static OpenTypeFont NotoSansSC
	{
		get
		{
			return TestFonts.Chinese.Value.Font;
		}
	}

	/// <summary>Gets Chinese and Japanese text that <see cref="NotoSansSC"/> has every character of.</summary>
	public static string CjkText { get; } = "汉字测试：你好，世界。日本語のテキスト、ひらがなとカタカナ。「こんにちは」";

	/// <summary>Gets Noto Sans Regular's face.</summary>
	public static FontFace NotoSansFace
	{
		get
		{
			return TestFonts.Regular.Value;
		}
	}

	/// <summary>Gets Noto Sans Bold's face.</summary>
	public static FontFace NotoSansBoldFace
	{
		get
		{
			return TestFonts.BoldFace.Value;
		}
	}

	/// <summary>Gets the Noto Sans SC subset's face.</summary>
	public static FontFace NotoSansSCFace
	{
		get
		{
			return TestFonts.Chinese.Value;
		}
	}

	/// <summary>Gets a family of Noto Sans's regular and bold faces, its italics made from them.</summary>
	public static FontFamily Family { get; } = FontFamily.Create("Noto Sans", TestFonts.NotoSansFace, TestFonts.NotoSansBoldFace);

	/// <summary>Gets a family of the Noto Sans SC subset, its bold and italics made from it.</summary>
	public static FontFamily ChineseFamily { get; } = FontFamily.Create("Noto Sans SC", TestFonts.NotoSansSCFace);

	/// <summary>
	/// Reads a font file's bytes.
	/// </summary>
	/// <param name="name">Its name in <c>Fonts/Files</c>.</param>
	/// <returns>Its bytes.</returns>
	public static byte[] ReadBytes(string name)
	{
		return File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fonts", "Files", name));
	}

	/// <summary>
	/// Reads a font's face.
	/// </summary>
	/// <param name="name">Its file's name in <c>Fonts/Files</c>.</param>
	/// <returns>The face.</returns>
	private static FontFace Read(string name)
	{
		return FontFace.FromFile(Path.Combine(AppContext.BaseDirectory, "Fonts", "Files", name));
	}
}
