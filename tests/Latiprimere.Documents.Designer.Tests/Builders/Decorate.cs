using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Tests.Builders;

/// <summary>
/// Puts decorations round elements, as a template made in code or by hand has them, now the designer has no Wrap of its
/// own (ADR 0081, D7 as amended on 2026-12-20, decorations as properties).
/// </summary>
internal static class Decorate
{
	/// <summary>
	/// Puts a decoration round an element.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <param name="wrap">Makes the decoration round what it's given.</param>
	/// <returns>The document with the decoration in the element's place.</returns>
	public static DesignDocument In(DesignDocument document, ElementPath path, Func<DocumentElement, DecorationElement> wrap)
	{
		return document.With(path, wrap(document.Get(path)));
	}

	/// <summary>Makes padding 2 mm on every side.</summary>
	/// <param name="content">What it's round.</param>
	/// <returns>The padding.</returns>
	public static PaddingElement Padding(DocumentElement content)
	{
		return new PaddingElement { Padding = Edges.All(Length.FromMillimeters(2)), Content = content };
	}

	/// <summary>Makes a border a point thick.</summary>
	/// <param name="content">What it's round.</param>
	/// <returns>The border.</returns>
	public static BorderElement Border(DocumentElement content)
	{
		return new BorderElement { Thickness = Edges.All(Length.FromPoints(1)), Content = content };
	}
}
