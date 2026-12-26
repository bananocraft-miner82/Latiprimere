using Latiprimere.Documents.Designer.Fonts;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A family the font list offers: one the document has or a standard one, or one found on the computer, read when
/// it's chosen.
/// </summary>
/// <param name="Name">The family's name.</param>
/// <param name="Family">The family, or <see langword="null"/> for one on the computer not yet read.</param>
/// <param name="Found">The family on the computer, or <see langword="null"/>.</param>
internal sealed record FontOption(string Name, FontFamily? Family, FoundFamily? Found)
{
	/// <summary>Gets why the family can't be chosen, its licence not allowing it to be embedded, or
	/// <see langword="null"/> if it can.</summary>
	public string? Refusal
	{
		get
		{
			return this.Found?.Refusal;
		}
	}

	/// <summary>
	/// Gives the family, reading one on the computer.
	/// </summary>
	/// <returns>The family.</returns>
	/// <exception cref="ArgumentException">A face can't be read, or its licence doesn't allow it to be
	/// embedded.</exception>
	/// <exception cref="IOException">A file can't be read.</exception>
	/// <exception cref="UnauthorizedAccessException">A file isn't this person's to read.</exception>
	public FontFamily Load()
	{
		return this.Family ?? this.Found!.Load();
	}
}
