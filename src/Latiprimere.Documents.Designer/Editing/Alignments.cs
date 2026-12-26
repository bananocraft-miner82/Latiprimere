using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// An element's alignment in the space it's in, read and set through the align and size elements around it, which are
/// added, changed and taken away so they needn't be managed by hand (ADR 0081, D7 as amended on 2026-12-20).
/// </summary>
internal static class Alignments
{
	/// <summary>
	/// Gets where an element is placed across its space.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>The align element's around it; or, with none, at the left when a width is set and filling the space
	/// when not.</returns>
	public static ElementAlignment Across(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		return (Alignments.AlignOf(document, path) is ElementPath align ? ((AlignElement)document.Get(align)).Horizontal : null) switch
		{
			HorizontalAlignment.Left   => ElementAlignment.Left,
			HorizontalAlignment.Center => ElementAlignment.Centre,
			HorizontalAlignment.Right  => ElementAlignment.Right,
			_ => EditCommands.SizedBy(document, path) is ElementPath sized && ((SizeElement)document.Get(sized)).Width is not null
				? ElementAlignment.Left
				: ElementAlignment.Fill,
		};
	}

	/// <summary>
	/// Gets where an element is placed down its space, as in a row's item or a table's cell taller than it.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>The align element's around it, or the top.</returns>
	public static VerticalAlignment Down(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		return Alignments.AlignOf(document, path) is ElementPath align ? ((AlignElement)document.Get(align)).Vertical ?? VerticalAlignment.Top : VerticalAlignment.Top;
	}

	/// <summary>
	/// Places an element across its space. Left, centre and right keep its width, in the align element in its run's
	/// slot, outside its size; fill takes its width away, and the alignment across, so it stretches with its space.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <param name="alignment">Where.</param>
	/// <returns>The document, with the element still chosen.</returns>
	public static EditResult SetAcross(DesignDocument document, ElementPath path, ElementAlignment alignment)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		DocumentElement chosen = document.Get(path);

		if (alignment == ElementAlignment.Fill)
		{
			document = EditCommands.Unsize(document, path, width: true, height: false).Document;
			ElementPath element = document.Find(chosen) ?? path;
			document = Alignments.WithAlign(document, element, align => align with { Horizontal = null });

			return Alignments.Chosen(document, chosen, path);
		}

		HorizontalAlignment horizontal = alignment switch
		{
			ElementAlignment.Centre => HorizontalAlignment.Center,
			ElementAlignment.Right  => HorizontalAlignment.Right,
			_                       => HorizontalAlignment.Left,
		};

		return Alignments.Chosen(Alignments.WithAlign(document, path, align => align with { Horizontal = horizontal }), chosen, path);
	}

	/// <summary>
	/// Places an element down its space; the top takes the alignment down away.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <param name="alignment">Where.</param>
	/// <returns>The document, with the element still chosen.</returns>
	public static EditResult SetDown(DesignDocument document, ElementPath path, VerticalAlignment alignment)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		DocumentElement chosen = document.Get(path);
		VerticalAlignment? vertical = alignment == VerticalAlignment.Top ? null : alignment;

		return Alignments.Chosen(Alignments.WithAlign(document, path, align => align with { Vertical = vertical }), chosen, path);
	}

	/// <summary>
	/// Gets whether an element can be aligned: anything but a part's top, a page break, or an align element, which has
	/// its own properties.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>Whether it can.</returns>
	public static bool CanAlign(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		return !path.IsRoot && document.Get(path) is not (PageBreakElement or AlignElement);
	}

	/// <summary>
	/// Finds the align element in the unbroken run of decorations around an element.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <returns>Its path, or <see langword="null"/>.</returns>
	private static ElementPath? AlignOf(DesignDocument document, ElementPath path)
	{
		return Decorations.Read(document, path)[DecorationSlot.Align];
	}

	/// <summary>
	/// Changes the align element in an element's run, making one in its slot when there's none, and taking it away
	/// when it's left aligning nothing.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <param name="change">How the align element changes.</param>
	/// <returns>The document.</returns>
	private static DesignDocument WithAlign(DesignDocument document, ElementPath path, Func<AlignElement, AlignElement> change)
	{
		return Decorations.Set(document, path, DecorationSlot.Align, decoration =>
		{
			AlignElement align = change(decoration as AlignElement ?? new AlignElement { Content = Decorations.Nothing });

			return align is { Horizontal: null, Vertical: null } ? null : align;
		}).Document;
	}

	/// <summary>
	/// Chooses an element again after its alignment changed what's around it, and so its path.
	/// </summary>
	/// <param name="document">The changed document.</param>
	/// <param name="chosen">The element, as it was.</param>
	/// <param name="path">Its path before.</param>
	/// <returns>The document, with the element chosen where it is now.</returns>
	private static EditResult Chosen(DesignDocument document, DocumentElement chosen, ElementPath path)
	{
		return new EditResult(document, OutlineTarget.Element(document.Find(chosen) ?? path));
	}
}
