using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// Gathers a model's shape from what's seen of it, such as sample data or a template's paths, then makes it a
/// <see cref="DocumentModelType"/> (ADR 0081, D9). A property seen as an object or a collection stays one; an image
/// outranks a value; a value's sort is the first one seen other than text.
/// </summary>
internal sealed class ModelShapeBuilder
{
	/// <summary>The properties, in the order first seen.</summary>
	private readonly List<string> order = new List<string>();

	/// <summary>The properties, by name.</summary>
	private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

	/// <summary>
	/// Notes an object or a collection, and gives its type's builder.
	/// </summary>
	/// <param name="name">The property's name.</param>
	/// <param name="kind"><see cref="DocumentModelPropertyKind.Object"/> or
	/// <see cref="DocumentModelPropertyKind.Collection"/>.</param>
	/// <returns>The builder of its type, or of its items' type.</returns>
	public ModelShapeBuilder Child(string name, DocumentModelPropertyKind kind)
	{
		Entry entry = this.Note(name);

		// A collection seen once stays one; an object seen where a value was is an object
		if (entry.Kind != DocumentModelPropertyKind.Collection)
		{
			entry.Kind = kind;
		}

		return entry.Child ??= new ModelShapeBuilder();
	}

	/// <summary>
	/// Notes a value or an image.
	/// </summary>
	/// <param name="name">The property's name.</param>
	/// <param name="kind"><see cref="DocumentModelPropertyKind.Value"/> or
	/// <see cref="DocumentModelPropertyKind.Image"/>.</param>
	/// <param name="sort">For a value, its sort.</param>
	public void Value(string name, DocumentModelPropertyKind kind, ModelValueSort sort)
	{
		bool seen = this.entries.ContainsKey(name);
		Entry entry = this.Note(name);

		if (entry.Child is not null)
		{
			return;
		}

		if (!seen || kind == DocumentModelPropertyKind.Image)
		{
			entry.Kind = kind;
		}

		if (entry.Sort == ModelValueSort.Text)
		{
			entry.Sort = sort;
		}
	}

	/// <summary>
	/// Makes the type.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <returns>The type.</returns>
	public DocumentModelType Build(string name)
	{
		List<DocumentModelProperty> properties = new List<DocumentModelProperty>(this.order.Count);

		foreach (string property in this.order)
		{
			Entry entry = this.entries[property];

			DocumentModelType? type = entry.Kind is DocumentModelPropertyKind.Object or DocumentModelPropertyKind.Collection
				? (entry.Child ?? new ModelShapeBuilder()).Build(entry.Kind == DocumentModelPropertyKind.Collection ? property + "Item" : property)
				: null;

			properties.Add(new DocumentModelProperty(property, entry.Kind, type, static _ => null)
			{
				ValueType = entry.Kind == DocumentModelPropertyKind.Value ? ModelValueSorts.TypeOf(entry.Sort) : null,
			});
		}

		return new DocumentModelType<object>(name, () => properties);
	}

	/// <summary>
	/// Gets a property's entry, adding it when it's new.
	/// </summary>
	/// <param name="name">The property's name.</param>
	/// <returns>Its entry.</returns>
	private Entry Note(string name)
	{
		if (!this.entries.TryGetValue(name, out Entry? entry))
		{
			entry = new Entry();
			this.entries.Add(name, entry);
			this.order.Add(name);
		}

		return entry;
	}

	/// <summary>
	/// What's known of a property.
	/// </summary>
	private sealed class Entry
	{
		/// <summary>Gets or sets what it holds.</summary>
		public DocumentModelPropertyKind Kind { get; set; }

		/// <summary>Gets or sets a value's sort.</summary>
		public ModelValueSort Sort { get; set; }

		/// <summary>Gets or sets an object's or a collection's type, or <see langword="null"/>.</summary>
		public ModelShapeBuilder? Child { get; set; }
	}
}
