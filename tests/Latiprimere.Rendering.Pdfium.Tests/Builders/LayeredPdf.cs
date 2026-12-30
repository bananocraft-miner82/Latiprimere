using Latiprimere.Testing.Fixtures;

namespace Latiprimere.Rendering.Pdfium.Tests.Builders;

/// <summary>
/// Makes a PDF with layers, which can be hidden.
/// </summary>
internal static class LayeredPdf
{
	/// <summary>
	/// Makes a PDF whose page has a green layer and a red one.
	/// </summary>
	/// <param name="state">Which of them, 4 and 5, are hidden.</param>
	/// <param name="isCompressed">Whether its dictionaries are compressed.</param>
	/// <returns>The PDF.</returns>
	public static byte[] Create(string state, bool isCompressed)
	{
		string[] dictionaries =
		[
			$"<</Type/Catalog/Pages 2 0 R/OCProperties<</OCGs[4 0 R 5 0 R]/D<<{state}/Order[4 0 R 5 0 R]>>>>>>",
			"<</Type/Pages/Kids[3 0 R]/Count 1>>",
			"<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 300]/Contents 6 0 R/Resources<</Properties<</G 4 0 R/R 5 0 R>>>>>>",
			"<</Type/OCG/Name(Green)>>",
			"<</Type/OCG/Name(Red)>>"
		];

		string content = PdfFile.Stream("/OC /G BDC 0 1 0 rg 10 10 100 100 re f EMC /OC /R BDC 1 0 0 rg 200 150 50 50 re f EMC");

		return isCompressed ? PdfFile.CreateCompressed(dictionaries, [content]) : PdfFile.Create([.. dictionaries, content]);
	}
}
