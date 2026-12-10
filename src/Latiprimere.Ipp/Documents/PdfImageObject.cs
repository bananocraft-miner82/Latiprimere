namespace Latiprimere.Ipp.Documents;

/// <summary>
/// An image written into a PDF file, which any of its pages may draw (ADR 0078, D7).
/// </summary>
/// <param name="Number">Its object's number.</param>
internal readonly record struct PdfImageObject(int Number);
