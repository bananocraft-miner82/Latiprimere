using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The properties of a text style: its font and the font it falls back to, size, weight, slant, lines and colour. Used for a text element, whose
/// style is set on every run; a default text style decoration; and the document's default.
/// </summary>
internal static class TextStyleProperties
{
	/// <summary>
	/// Gets a text style's properties.
	/// </summary>
	/// <param name="group">The heading they're shown under.</param>
	/// <param name="read">Reads the style from a document.</param>
	/// <param name="write">Makes a document with the style changed by a function.</param>
	/// <returns>The properties.</returns>
	public static IReadOnlyList<DesignProperty> For(string group, Func<DesignDocument, TextStyle> read, Func<DesignDocument, Func<TextStyle, TextStyle>, DesignDocument> write)
	{
		ArgumentNullException.ThrowIfNull(read);
		ArgumentNullException.ThrowIfNull(write);

		FontFamily family(DesignDocument document)
		{
			return read(document).Family;
		}

		DesignDocument withFamily(DesignDocument document, FontFamily chosen)
		{
			return write(document, style => style.WithFamily(chosen));
		}

		return
		[
			new FontDesignProperty(group, DesignerStrings.PropertyFont, family, withFamily, isFallback: false),
			new FontDesignProperty(group, DesignerStrings.PropertyFallbackFont, family, withFamily, isFallback: true),
			new TextDesignProperty(
				group,
				DesignerStrings.PropertySize,
				DesignerStrings.HintPoints,
				document => PropertyValues.FormatNumber(read(document).Size),
				(document, text) =>
				{
					double size = PropertyValues.ParseNumber(text);

					return write(document, style => style.WithSize(size));
				})
			{
				Input = new NumberInput { Unit = DesignerStrings.UnitPoints, Least = 0, IsLeastExcluded = true, Most = TextStyle.MaxSize, Step = 1, FineStep = 0.1 },
			},
			new BooleanDesignProperty(group, DesignerStrings.PropertyBold, document => read(document).IsBold, (document, value) => write(document, style => style with { IsBold = value })),
			new BooleanDesignProperty(group, DesignerStrings.PropertyItalic, document => read(document).IsItalic, (document, value) => write(document, style => style with { IsItalic = value })),
			new BooleanDesignProperty(group, DesignerStrings.PropertyUnderline, document => read(document).IsUnderlined, (document, value) => write(document, style => style with { IsUnderlined = value })),
			new BooleanDesignProperty(group, DesignerStrings.PropertyStrikethrough, document => read(document).IsStrikethrough, (document, value) => write(document, style => style with { IsStrikethrough = value })),
			new TextDesignProperty(
				group,
				DesignerStrings.PropertyColor,
				DesignerStrings.HintColor,
				document => PropertyValues.FormatColor(read(document).Color),
				(document, text) =>
				{
					Color color = PropertyValues.ParseColor(text);

					return write(document, style => style with { Color = color });
				})
			{
				Input = new ColorInput(),
			},
		];
	}
}
