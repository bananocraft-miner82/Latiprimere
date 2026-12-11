namespace Latiprimere.Documents.Templates;

/// <summary>
/// An object of a model type, read through its <see cref="DocumentModelType"/> (ADR 0079, T4).
/// </summary>
/// <param name="value">The object.</param>
/// <param name="type">Its type.</param>
internal sealed class TypedObjectNode(object value, DocumentModelType type) : ModelNode
{
	/// <inheritdoc/>
	public override bool IsTruthy
	{
		get
		{
			return true;
		}
	}

	/// <inheritdoc/>
	public override bool IsObject
	{
		get
		{
			return true;
		}
	}

	/// <inheritdoc/>
	public override bool TryGetProperty(string name, out ModelNode? node)
	{
		DocumentModelProperty? property = type.Find(name);

		if (property is null)
		{
			node = null;

			return false;
		}

		object? read = property.GetValue(value);

		node = read is null ? null : property.Kind switch
		{
			DocumentModelPropertyKind.Object     => new TypedObjectNode(read, property.Type!),
			DocumentModelPropertyKind.Collection => new CollectionModelNode(((System.Collections.IEnumerable)read).Cast<object?>().Select(item => item is null ? null : (ModelNode)new TypedObjectNode(item, property.Type!))),
			DocumentModelPropertyKind.Image      => new ImageModelNode(read),
			_                                    => new ValueModelNode(read),
		};

		return true;
	}
}
