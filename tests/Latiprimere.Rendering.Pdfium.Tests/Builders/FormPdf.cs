using Latiprimere.Testing.Fixtures;

namespace Latiprimere.Rendering.Pdfium.Tests.Builders;

/// <summary>
/// Makes a PDF of one page of 400 by 300 points with a filled-in form, a highlight, and a green square at its bottom left.
/// Its fields are blue, 50 points square, but for a text.
/// </summary>
internal static class FormPdf
{
	/// <summary>The middle of a field that prints, from the top left.</summary>
	public static readonly (int X, int Y) Field = (125, 175);

	/// <summary>The middle of a ticked box.</summary>
	public static readonly (int X, int Y) TickedBox = (325, 175);

	/// <summary>The middle of a yellow highlight that doesn't say how it looks.</summary>
	public static readonly (int X, int Y) Highlight = (225, 175);

	/// <summary>The middle of a hidden field.</summary>
	public static readonly (int X, int Y) HiddenField = (225, 75);

	/// <summary>The middle of a field that isn't for printing.</summary>
	public static readonly (int X, int Y) ScreenOnlyField = (285, 75);

	/// <summary>The middle of a field on a layer of its own.</summary>
	public static readonly (int X, int Y) LayeredField = (345, 75);

	/// <summary>
	/// Makes it.
	/// </summary>
	/// <param name="hasLayer">Whether one of its fields is on a layer.</param>
	/// <param name="isHidden">Whether that layer is hidden.</param>
	/// <returns>The PDF.</returns>
	public static byte[] Create(bool hasLayer = false, bool isHidden = true)
	{
		string layers = hasLayer ? $"/OCProperties<</OCGs[14 0 R]/D<</OFF[{(isHidden ? "14 0 R" : "")}]>>>>" : "";
		string last = hasLayer ? " 12 0 R" : "";

		return PdfFile.Create
		(
			$"<</Type/Catalog/Pages 2 0 R/AcroForm<</NeedAppearances true/DR<</Font<</Helv 13 0 R>>>>/DA(/Helv 20 Tf 0 g)/Fields[5 0 R 7 0 R 8 0 R 10 0 R 11 0 R{last}]>>{layers}>>",
			"<</Type/Pages/Kids[3 0 R]/Count 1>>",
			$"<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 300]/Contents 4 0 R/Annots[5 0 R 6 0 R 7 0 R 8 0 R 10 0 R 11 0 R{last}]>>",
			PdfFile.Stream("0 1 0 rg 10 10 20 20 re f"),
			FormPdf.CreateField("A", "100 100 150 150", 4),
			"<</Type/Annot/Subtype/Highlight/C[1 1 0]/QuadPoints[200 150 250 150 200 100 250 100]/Rect[200 100 250 150]/F 4>>",
			"<</Type/Annot/Subtype/Widget/FT/Tx/T(B)/V(HHHHHH)/DA(/Helv 40 Tf 0 g)/Rect[10 200 190 250]/F 4>>",
			"<</Type/Annot/Subtype/Widget/FT/Btn/T(C)/V/Yes/AS/Yes/Rect[300 100 350 150]/F 4/AP<</N<</Yes 9 0 R>>>>>>",
			PdfFile.Stream("0 0 1 rg 0 0 50 50 re f", "/Type/XObject/Subtype/Form/BBox[0 0 50 50]"),
			FormPdf.CreateField("D", "200 200 250 250", 6),
			FormPdf.CreateField("E", "260 200 310 250", 0),
			FormPdf.CreateField("F", "320 200 370 250", 4, "/OC 14 0 R"),
			"<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>",
			"<</Type/OCG/Name(Layer)>>"
		);
	}

	/// <summary>
	/// Counts the dark pixels where the text field is, whose look is left to the viewer.
	/// </summary>
	/// <param name="read">Gives a pixel's colour, a pixel to a point, from the top left.</param>
	/// <returns>How many there are: none without the text.</returns>
	public static int CountText(Func<int, int, (int Red, int Green, int Blue)> read)
	{
		return Enumerable.Range(10, 180).Sum(x => Enumerable.Range(50, 50).Count(y => read(x, y).Red < 100));
	}

	/// <summary>
	/// Makes a blue field.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <param name="place">Its corners.</param>
	/// <param name="flags">2 if it is hidden, and 4 if it is for printing.</param>
	/// <param name="entries">What its dictionary has besides.</param>
	/// <returns>The field.</returns>
	private static string CreateField(string name, string place, int flags, string entries = "")
	{
		return $"<</Type/Annot/Subtype/Widget/FT/Btn/Ff 65536/T({name})/Rect[{place}]/F {flags}/AP<</N 9 0 R>>{entries}>>";
	}
}
