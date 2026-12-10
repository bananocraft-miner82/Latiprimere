namespace Latiprimere.Documents.Templates;

/// <summary>
/// A model's type, as a template reads it: its name and its properties (ADR 0079, T4).
/// </summary>
/// <remarks>
/// The source generator for <see cref="DocumentModelContext"/> makes these, as <see cref="DocumentModelType{T}"/>;
/// they can also be made by hand. Properties are read the first time they're needed, so types can refer to each other,
/// or to themselves.
/// </remarks>
public abstract class DocumentModelType
{
	/// <summary>The properties, read once, and by name.</summary>
	private readonly Lazy<(IReadOnlyList<DocumentModelProperty> List, Dictionary<string, DocumentModelProperty> ByName)> properties;

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentModelType"/> class.
	/// </summary>
	/// <param name="type">The .NET type.</param>
	/// <param name="name">The name a template's manifest gives.</param>
	/// <param name="properties">Gives the properties.</param>
	private protected DocumentModelType(Type type, string name, Func<IReadOnlyList<DocumentModelProperty>> properties)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		ArgumentNullException.ThrowIfNull(properties);

		this.Type = type;
		this.Name = name;
		this.properties = new Lazy<(IReadOnlyList<DocumentModelProperty>, Dictionary<string, DocumentModelProperty>)>(() =>
		{
			IReadOnlyList<DocumentModelProperty> list = properties() ?? [];
			Dictionary<string, DocumentModelProperty> byName = new Dictionary<string, DocumentModelProperty>(StringComparer.Ordinal);

			foreach (DocumentModelProperty property in list)
			{
				byName.TryAdd(property.Name, property);
			}

			return (list, byName);
		});
	}

	/// <summary>
	/// Gets the .NET type.
	/// </summary>
	public Type Type { get; }

	/// <summary>
	/// Gets the name a template's manifest gives for its model: by default the type's full name.
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// Gets the properties.
	/// </summary>
	public IReadOnlyList<DocumentModelProperty> Properties
	{
		get
		{
			return this.properties.Value.List;
		}
	}

	/// <summary>
	/// Finds a property by its name, as cased.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The property, or <see langword="null"/> if the type has none of that name.</returns>
	public DocumentModelProperty? Find(string name)
	{
		return this.properties.Value.ByName.GetValueOrDefault(name);
	}
}
