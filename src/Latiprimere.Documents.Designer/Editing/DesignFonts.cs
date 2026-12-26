using System.Security.Cryptography;
using Latiprimere.Documents.Designer.Fonts;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A document's font families, as the designer keeps them (ADR 0089, D10): one family of each name, as a template
/// names a family by its name, so a family changed, by a face added or a fallback set, is changed everywhere it's
/// used, the families falling back to it included.
/// </summary>
internal static class DesignFonts
{
	/// <summary>The standard families, first in the list.</summary>
	private static readonly FontFamily[] Standard = [FontFamily.Helvetica, FontFamily.Times, FontFamily.Courier, FontFamily.Symbol, FontFamily.ZapfDingbats];

	/// <summary>
	/// Gets the families a document's styles use, and those they fall back to, the first of each name; but a standard
	/// family with fallbacks rather than as it is, as a template names that by the standard name, and a style that
	/// names none has the default, Helvetica as it is.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The families, in the order they're first used.</returns>
	public static IReadOnlyList<FontFamily> Families(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		List<FontFamily> families = new List<FontFamily>();
		HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);

		void add(FontFamily family)
		{
			if (!names.Add(family.Name))
			{
				int index = families.FindIndex(listed => listed.Name == family.Name);

				if (!DesignFonts.Standard.Contains(families[index]) || DesignFonts.Standard.Contains(family))
				{
					return;
				}

				families[index] = family;
			}
			else
			{
				families.Add(family);
			}

			foreach (FontFamily fallback in family.Fallbacks)
			{
				add(fallback);
			}
		}

		add(document.DefaultTextStyle.Family);

		foreach (DocumentElement? root in new[] { document.Header, document.Content, document.Footer })
		{
			if (root is not null)
			{
				foreach (TextStyle style in DesignFonts.Styles(root))
				{
					add(style.Family);
				}
			}
		}

		return families;
	}

	/// <summary>
	/// Gives the families the font list offers: the standard five, or the document's family of that name; the
	/// document's other families; and the computer's that the document hasn't one of the name of.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="found">The computer's families found so far.</param>
	/// <returns>The families.</returns>
	public static IReadOnlyList<FontOption> Options(DesignDocument document, IReadOnlyList<FoundFamily> found)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(found);

		IReadOnlyList<FontFamily> used = DesignFonts.Families(document);

		List<FontOption> options = DesignFonts.Standard
			.Select(standard => new FontOption(standard.Name, used.FirstOrDefault(family => family.Name == standard.Name) ?? standard, null))
			.ToList();

		HashSet<string> names = new HashSet<string>(options.Select(option => option.Name), StringComparer.OrdinalIgnoreCase);

		foreach (FontFamily family in used.Where(family => names.Add(family.Name)))
		{
			options.Add(new FontOption(family.Name, family, null));
		}

		foreach (FoundFamily family in found.Where(family => names.Add(family.Name)))
		{
			options.Add(new FontOption(family.Name, null, family));
		}

		return options;
	}

	/// <summary>
	/// Gets whether a family is a standard one as it is, with no fallbacks.
	/// </summary>
	/// <param name="family">The family.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsPlain(FontFamily family)
	{
		return DesignFonts.Standard.Contains(family);
	}

	/// <summary>
	/// Finds whether a family falls back, through its fallbacks or theirs in turn, to a family of a name.
	/// </summary>
	/// <param name="family">The family.</param>
	/// <param name="name">The name.</param>
	/// <returns>Whether one of its fallbacks, at any depth, has the name.</returns>
	public static bool FallsBackTo(FontFamily family, string name)
	{
		ArgumentNullException.ThrowIfNull(family);

		Stack<FontFamily> waiting = new Stack<FontFamily>(family.Fallbacks);
		HashSet<FontFamily> seen = new HashSet<FontFamily>(ReferenceEqualityComparer.Instance);

		while (waiting.TryPop(out FontFamily? fallback))
		{
			if (fallback.Name == name)
			{
				return true;
			}

			if (seen.Add(fallback))
			{
				foreach (FontFamily next in fallback.Fallbacks)
				{
					waiting.Push(next);
				}
			}
		}

		return false;
	}

	/// <summary>
	/// Makes a copy of a document with a family changed everywhere: in every style that has it, and in every family
	/// that falls back to it.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="family">The family as it was.</param>
	/// <param name="replacement">The family as it's to be.</param>
	/// <returns>The new document, the same one if nothing used the family.</returns>
	public static DesignDocument Replace(DesignDocument document, FontFamily family, FontFamily replacement)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(family);
		ArgumentNullException.ThrowIfNull(replacement);

		TextStyle change(TextStyle style)
		{
			FontFamily mapped = DesignFonts.Replace(style.Family, family, replacement);

			return ReferenceEquals(mapped, style.Family) ? style : style.WithFamily(mapped);
		}

		return document with
		{
			DefaultTextStyle = change(document.DefaultTextStyle),
			Header = document.Header is null ? null : DesignFonts.Map(document.Header, change),
			Content = DesignFonts.Map(document.Content, change),
			Footer = document.Footer is null ? null : DesignFonts.Map(document.Footer, change)
		};
	}

	/// <summary>
	/// Reads the faces of a font's file into a family to use: the family the document has of the file's name, with
	/// the file's faces put in for their styles, or a new one. A collection's first face says which family it is;
	/// its faces in others are left out.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="bytes">The file.</param>
	/// <param name="name">The file's name, for messages.</param>
	/// <returns>The family, and the document's family it takes the place of, or <see langword="null"/>.</returns>
	/// <exception cref="ArgumentException">The file isn't a font a document can use, its licence doesn't allow it to
	/// be embedded, or its family has a standard family's name.</exception>
	public static (FontFamily Family, FontFamily? Replaced) FromFile(DesignDocument document, byte[] bytes, string name)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(bytes);

		// The file is hashed once for all its faces, and a collection read only as far as a template may use faces
		byte[] hash = SHA256.HashData(bytes);
		FontFace first = FontFace.Create(bytes, 0, name, hash);
		string familyName = first.Font.Names.Family ?? first.Font.Name;
		List<FontFace> faces = [first];

		for (int index = 1; index < Math.Min(first.Font.FaceCount, DocumentTemplateLimits.Default.MaxFontFaces); index++)
		{
			FontFace face = FontFace.Create(bytes, index, name, hash);

			if ((face.Font.Names.Family ?? face.Font.Name) == familyName)
			{
				faces.Add(face);
			}
		}

		FontFamily? replaced = DesignFonts.Families(document).FirstOrDefault(family => family.IsEmbedded && family.Name == familyName);
		FontFace?[] slots = [replaced?.Regular, replaced?.Bold, replaced?.Italic, replaced?.BoldItalic];

		// Each face in its style's place, the weight nearest the style's where a file has several
		foreach (FontFace face in faces.OrderByDescending(face => Math.Abs(face.Font.Weight - (face.Font.IsBold ? 700 : 400))))
		{
			slots[(face.Font.IsBold ? 1 : 0) + (face.Font.IsItalic ? 2 : 0)] = face;
		}

		// A family needs a regular face; without one yet, the file's face stands for it until one is added
		FontFamily family = FontFamily.Create(familyName, slots[0] ?? faces[0], slots[1], slots[2], slots[3]);

		return (replaced is null ? family : family.WithFallbacks([.. replaced.Fallbacks]), replaced);
	}

	/// <summary>
	/// Gives a family with another changed, in it or in what it falls back to.
	/// </summary>
	private static FontFamily Replace(FontFamily family, FontFamily old, FontFamily replacement)
	{
		if (family.Equals(old))
		{
			return replacement;
		}

		FontFamily[] fallbacks = family.Fallbacks.Select(fallback => DesignFonts.Replace(fallback, old, replacement)).ToArray();

		return fallbacks.Where((fallback, index) => !ReferenceEquals(fallback, family.Fallbacks[index])).Any() ? family.WithFallbacks(fallbacks) : family;
	}

	/// <summary>
	/// Gives an element with its styles, and those of everything in it, changed, sharing what didn't change.
	/// </summary>
	private static DocumentElement Map(DocumentElement element, Func<TextStyle, TextStyle> change)
	{
		TextStyle? changeOrNull(TextStyle? style)
		{
			return style is null ? null : change(style);
		}

		DocumentElement mapped = element switch
		{
			TextElement text when text.Runs.Any(run => run.Style is TextStyle style && !ReferenceEquals(change(style), style))
				=> text with { Runs = text.Runs.Select(run => run with { Style = changeOrNull(run.Style) }).ToList() },
			DefaultTextStyleElement decoration when !ReferenceEquals(change(decoration.Style), decoration.Style)
				=> decoration with { Style = change(decoration.Style) },
			TableElement table when table.HeaderStyle is TextStyle style && !ReferenceEquals(change(style), style)
				=> table with { HeaderStyle = change(style) },
			_ => element
		};

		IReadOnlyList<DocumentElement> children = ElementTree.Children(mapped);

		for (int index = 0; index < children.Count; index++)
		{
			DocumentElement child = DesignFonts.Map(children[index], change);

			if (!ReferenceEquals(child, children[index]))
			{
				mapped = ElementTree.WithChild(mapped, index, child);
			}
		}

		return mapped;
	}

	/// <summary>
	/// Gives the styles of an element and everything in it.
	/// </summary>
	private static IEnumerable<TextStyle> Styles(DocumentElement element)
	{
		IEnumerable<TextStyle> own = element switch
		{
			TextElement text => text.Runs.Select(run => run.Style).OfType<TextStyle>(),
			DefaultTextStyleElement decoration => [decoration.Style],
			TableElement { HeaderStyle: TextStyle style } => [style],
			_ => []
		};

		return own.Concat(ElementTree.Children(element).SelectMany(DesignFonts.Styles));
	}
}
