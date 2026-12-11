using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Adds layers, each a place for one element, the first at the bottom.
/// </summary>
public sealed class LayersBuilder
{
	/// <summary>The layers, once given; a layer left empty holds nothing.</summary>
	private readonly List<DocumentElement?> layers = new List<DocumentElement?>();

	/// <summary>
	/// Initialises a new instance of the <see cref="LayersBuilder"/> class.
	/// </summary>
	internal LayersBuilder()
	{
	}

	/// <summary>
	/// Adds a layer above those added before.
	/// </summary>
	/// <returns>The place for its element.</returns>
	public ElementSlot Layer()
	{
		int index = this.layers.Count;
		this.layers.Add(null);

		return new ElementSlot(element => this.layers[index] = element);
	}

	/// <summary>
	/// Makes the layers.
	/// </summary>
	/// <returns>The element.</returns>
	internal LayersElement Build()
	{
		return new LayersElement { Layers = this.layers.Select(layer => layer ?? new ColumnElement()).ToArray() };
	}
}
