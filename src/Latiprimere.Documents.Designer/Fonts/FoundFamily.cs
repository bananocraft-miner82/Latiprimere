namespace Latiprimere.Documents.Designer.Fonts;

/// <summary>
/// A family of fonts found on the computer: the faces whose names say they're in it, of which a document's family
/// takes four, its regular, bold, italic and bold italic.
/// </summary>
/// <param name="Name">The family's name.</param>
/// <param name="Faces">Its faces.</param>
internal sealed record FoundFamily(string Name, IReadOnlyList<FoundFace> Faces)
{
	/// <summary>
	/// Gets why the family can't be embedded: none of its faces' licences allows it. A bold or italic face whose
	/// licence doesn't is made from the regular one instead.
	/// </summary>
	public string? Refusal
	{
		get
		{
			return this.Find(isBold: false, isItalic: false, allowed: true) is null ? this.Find(isBold: false, isItalic: false, allowed: false)?.Refusal : null;
		}
	}

	/// <summary>
	/// Reads the family's faces into a document's family, which embeds them.
	/// </summary>
	/// <returns>The family.</returns>
	/// <exception cref="ArgumentException">A face can't be read, or its licence doesn't allow it to be
	/// embedded.</exception>
	/// <exception cref="IOException">A file can't be read.</exception>
	/// <exception cref="UnauthorizedAccessException">A file isn't this person's to read.</exception>
	public FontFamily Load()
	{
		FoundFace regular = this.Find(isBold: false, isItalic: false, allowed: true) ?? this.Find(isBold: false, isItalic: false, allowed: false)!;

		return FontFamily.Create(
			this.Name,
			FontFace.FromFile(regular.Path, regular.Index),
			FoundFamily.Load(this.Find(isBold: true, isItalic: false, allowed: true, exact: true)),
			FoundFamily.Load(this.Find(isBold: false, isItalic: true, allowed: true, exact: true)),
			FoundFamily.Load(this.Find(isBold: true, isItalic: true, allowed: true, exact: true)));
	}

	/// <summary>
	/// Reads a face, if there is one.
	/// </summary>
	private static FontFace? Load(FoundFace? face)
	{
		return face is null ? null : FontFace.FromFile(face.Path, face.Index);
	}

	/// <summary>
	/// Finds the face for a style: of that boldness and slant, the weight nearest the style's. Without one exactly,
	/// the regular face is the nearest there is.
	/// </summary>
	private FoundFace? Find(bool isBold, bool isItalic, bool allowed, bool exact = false)
	{
		int weight = isBold ? 700 : 400;

		return this.Faces
			.Where(face => !allowed || face.Refusal is null)
			.Where(face => !exact || (face.IsBold == isBold && face.IsItalic == isItalic))
			.OrderBy(face => face.IsBold == isBold && face.IsItalic == isItalic ? 0 : 1 + (face.IsItalic ? 2 : 0) + (face.IsBold ? 1 : 0))
			.ThenBy(face => Math.Abs(face.Weight - weight))
			.ThenBy(face => face.Path, StringComparer.Ordinal)
			.ThenBy(face => face.Index)
			.FirstOrDefault();
	}
}
