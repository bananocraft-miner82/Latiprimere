namespace Latiprimere.Documents.Templates;

/// <summary>
/// A collection, read as a repeated element goes through it.
/// </summary>
/// <param name="items">The items.</param>
internal sealed class CollectionModelNode(IEnumerable<ModelNode?> items) : ModelNode
{
	/// <inheritdoc/>
	public override bool IsTruthy
	{
		get
		{
			return items.Any();
		}
	}

	/// <inheritdoc/>
	public override IEnumerable<ModelNode?>? Items
	{
		get
		{
			return items;
		}
	}
}
