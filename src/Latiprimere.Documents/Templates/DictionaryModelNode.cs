namespace Latiprimere.Documents.Templates;

/// <summary>
/// An object made of a dictionary, its values read by name as cased.
/// </summary>
/// <param name="values">The values.</param>
internal sealed class DictionaryModelNode(IReadOnlyDictionary<string, object?> values) : ModelNode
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
		if (!values.TryGetValue(name, out object? value))
		{
			node = null;

			return false;
		}

		node = ModelNode.Wrap(value);

		return true;
	}
}
