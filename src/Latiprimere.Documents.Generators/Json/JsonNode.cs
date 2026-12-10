using System.Collections.Generic;

namespace Latiprimere.Documents.Generators.Json;

/// <summary>
/// A JSON value, as far as checking a template needs: objects, arrays and strings, other values only as being there.
/// </summary>
internal sealed class JsonNode
{
	/// <summary>
	/// Initialises a new instance of the <see cref="JsonNode"/> class.
	/// </summary>
	/// <param name="kind">What it is.</param>
	/// <param name="text">A string's text, or another value's as written.</param>
	public JsonNode(JsonNodeKind kind, string? text = null)
	{
		this.Kind = kind;
		this.Text = text;
	}

	/// <summary>
	/// Gets what it is.
	/// </summary>
	public JsonNodeKind Kind { get; }

	/// <summary>
	/// Gets a string's text, or another value's as written, or <see langword="null"/>.
	/// </summary>
	public string? Text { get; }

	/// <summary>
	/// Gets an array's items.
	/// </summary>
	public List<JsonNode> Items { get; } = new List<JsonNode>();

	/// <summary>
	/// Gets an object's properties, in order.
	/// </summary>
	public List<KeyValuePair<string, JsonNode>> Members { get; } = new List<KeyValuePair<string, JsonNode>>();

	/// <summary>
	/// Gets an object's property, the first of the name.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <returns>Its value, or <see langword="null"/> if there is none.</returns>
	public JsonNode? this[string name]
	{
		get
		{
			foreach (KeyValuePair<string, JsonNode> member in this.Members)
			{
				if (member.Key == name)
				{
					return member.Value;
				}
			}

			return null;
		}
	}

	/// <summary>
	/// Gets a property's text, if it is a string.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <returns>The text, or <see langword="null"/>.</returns>
	public string? StringOf(string name)
	{
		return this[name] is { Kind: JsonNodeKind.String } value ? value.Text : null;
	}

	/// <summary>
	/// Gets a property's items, if it is an array.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <returns>The items, none if it isn't an array.</returns>
	public IReadOnlyList<JsonNode> ItemsOf(string name)
	{
		return this[name] is { Kind: JsonNodeKind.Array } value ? value.Items : System.Array.Empty<JsonNode>();
	}
}
