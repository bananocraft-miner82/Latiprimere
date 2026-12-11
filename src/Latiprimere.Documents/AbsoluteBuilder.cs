using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Places elements in an area at positions from its top left.
/// </summary>
public sealed class AbsoluteBuilder
{
	/// <summary>The items, their elements once given; an item left empty holds nothing.</summary>
	private readonly List<(Length X, Length Y, Length? Width, Length? Height, DocumentElement? Content)> items = new List<(Length X, Length Y, Length? Width, Length? Height, DocumentElement? Content)>();

	/// <summary>
	/// Initialises a new instance of the <see cref="AbsoluteBuilder"/> class.
	/// </summary>
	internal AbsoluteBuilder()
	{
	}

	/// <summary>
	/// Places an element with its top left at a point, as wide as the rest of the area and as tall as it is.
	/// </summary>
	/// <param name="x">Its left, from the area's left.</param>
	/// <param name="y">Its top, from the area's top.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot At(Length x, Length y)
	{
		return this.AddItem(x, y, null, null);
	}

	/// <summary>
	/// Places an element in a box. Text taller than the box is cut at its last whole line.
	/// </summary>
	/// <param name="x">Its left, from the area's left.</param>
	/// <param name="y">Its top, from the area's top.</param>
	/// <param name="width">Its width.</param>
	/// <param name="height">Its height.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot At(Length x, Length y, Length width, Length height)
	{
		return this.AddItem(x, y, width, height);
	}

	/// <summary>
	/// Makes the area.
	/// </summary>
	/// <param name="width">Its width, or <see langword="null"/> for the width there is.</param>
	/// <param name="height">Its height, or <see langword="null"/> for as tall as its items reach.</param>
	/// <returns>The area.</returns>
	internal AbsoluteElement Build(Length? width, Length? height)
	{
		return new AbsoluteElement
		{
			Items = this.items.Select(item => new AbsoluteItem { X = item.X, Y = item.Y, Width = item.Width, Height = item.Height, Content = item.Content ?? new ColumnElement() }).ToArray(),
			Width = width,
			Height = height,
		};
	}

	/// <summary>
	/// Adds an item.
	/// </summary>
	private ElementSlot AddItem(Length x, Length y, Length? width, Length? height)
	{
		int index = this.items.Count;
		this.items.Add((x, y, width, height, null));

		return new ElementSlot(element => this.items[index] = (x, y, width, height, element));
	}
}
