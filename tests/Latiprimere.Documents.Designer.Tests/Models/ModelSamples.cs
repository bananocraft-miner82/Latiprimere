using System.Text;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Tests.Models;

/// <summary>
/// Model descriptions for the designer's tests, as the generator writes them.
/// </summary>
internal static class ModelSamples
{
	/// <summary>An order: its number, name and date; a customer; and lines, each of a description and a quantity.</summary>
	public const string Order = """
		{"formatVersion":1,"context":"Shop.ShopModels","models":["Order","Invoice"],"types":[
		{"name":"Order","properties":[
			{"name":"Number","kind":"value","value":"text"},
			{"name":"Name","kind":"value","value":"text"},
			{"name":"Date","kind":"value","value":"date"},
			{"name":"Logo","kind":"image"},
			{"name":"Customer","kind":"object","type":"Customer"},
			{"name":"Lines","kind":"collection","type":"Line"}]},
		{"name":"Customer","properties":[{"name":"Name","kind":"value"}]},
		{"name":"Line","properties":[{"name":"Description","kind":"value"},{"name":"Quantity","kind":"value","value":"number"}]},
		{"name":"Invoice","properties":[{"name":"Total","kind":"value","value":"number"}]}]}
		""";

	/// <summary>
	/// Reads a description from its text.
	/// </summary>
	/// <param name="json">The text.</param>
	/// <param name="modelName">The model to design for, or <see langword="null"/> for the first.</param>
	/// <returns>The model.</returns>
	public static DesignModel Read(string json, string? modelName = null)
	{
		using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

		return ModelDescriptionReader.Read(stream, "shop.lpdm", modelName);
	}

	/// <summary>
	/// Finds a property by its path, such as <c>Lines.Quantity</c>.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <param name="path">The path.</param>
	/// <returns>The property.</returns>
	public static ModelField Field(DesignModel model, string path)
	{
		DocumentModelType type = model.Root;
		List<DocumentModelProperty> steps = [];

		foreach (string name in path.Split('.'))
		{
			DocumentModelProperty property = type.Find(name) ?? throw new InvalidOperationException(name);
			steps.Add(property);
			type = property.Type ?? type;
		}

		return new ModelField(steps);
	}
}
