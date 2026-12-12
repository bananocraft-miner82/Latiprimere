using System.Text.Json;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// Guesses a model's shape where there's no description of it (ADR 0081, D9): from sample data, as
/// <c>DocumentModel.FromJson</c> would read it, or from the paths the template's placeholders already use.
/// </summary>
internal static class ModelInference
{
	/// <summary>The name of a guessed model that the template doesn't name.</summary>
	private const string DefaultName = "Model";

	/// <summary>How deep sample data is read, as the model's own limit on JSON is.</summary>
	private const int MaxDepth = 32;

	/// <summary>
	/// Guesses the model from the template's placeholders, repeats and conditions.
	/// </summary>
	/// <param name="design">The template.</param>
	/// <returns>The model.</returns>
	public static DesignModel FromTemplate(DesignDocument design)
	{
		ArgumentNullException.ThrowIfNull(design);

		ModelShapeBuilder root = new ModelShapeBuilder();
		ModelInference.Note(design, root, imagesOnly: false);

		return ModelInference.Make(root, design.ModelName, ModelSource.Template, null, null);
	}

	/// <summary>
	/// Guesses the model from sample data: each object's properties, a list of objects as a collection, and strings
	/// the template shows as images as images.
	/// </summary>
	/// <param name="sample">The data, a JSON object.</param>
	/// <param name="name">The file it came from, or <see langword="null"/>.</param>
	/// <param name="design">The template.</param>
	/// <returns>The model, filled with the data.</returns>
	/// <exception cref="ArgumentException">The data isn't a JSON object.</exception>
	public static DesignModel FromSample(JsonElement sample, string? name, DesignDocument design)
	{
		ArgumentNullException.ThrowIfNull(design);

		if (sample.ValueKind != JsonValueKind.Object)
		{
			throw new ArgumentException(Resources.DesignerStrings.ModelSampleNotObject, nameof(sample));
		}

		ModelShapeBuilder root = new ModelShapeBuilder();
		ModelInference.Note(sample, root, 0);
		ModelInference.Note(design, root, imagesOnly: true);

		return ModelInference.Make(root, design.ModelName, ModelSource.Sample, name, sample);
	}

	/// <summary>
	/// Makes the model from what was gathered.
	/// </summary>
	/// <param name="root">The root's shape.</param>
	/// <param name="name">Its name, or <see langword="null"/> for the default.</param>
	/// <param name="source">Where it came from.</param>
	/// <param name="sourceName">The file it came from, or <see langword="null"/>.</param>
	/// <param name="sample">The sample data, or <see langword="null"/>.</param>
	/// <returns>The model.</returns>
	private static DesignModel Make(ModelShapeBuilder root, string? name, ModelSource source, string? sourceName, JsonElement? sample)
	{
		DocumentModelType type = root.Build(string.IsNullOrEmpty(name) ? ModelInference.DefaultName : name);

		return new DesignModel(source, sourceName, [type], type, sample?.Clone(), sourceName);
	}

	/// <summary>
	/// Notes an object's properties.
	/// </summary>
	/// <param name="json">The object.</param>
	/// <param name="shape">Its type's shape.</param>
	/// <param name="depth">How deep it is.</param>
	private static void Note(JsonElement json, ModelShapeBuilder shape, int depth)
	{
		if (depth > ModelInference.MaxDepth)
		{
			return;
		}

		foreach (JsonProperty property in json.EnumerateObject())
		{
			// A name no path can have isn't offered
			if (PlaceholderPath.Parse(property.Name) is not { FromRoot: false, IsIndex: false, Names.Length: 1 })
			{
				continue;
			}

			JsonElement value = property.Value;

			switch (value.ValueKind)
			{
				case JsonValueKind.Object:
					ModelInference.Note(value, shape.Child(property.Name, DocumentModelPropertyKind.Object), depth + 1);
					break;

				case JsonValueKind.Array when value.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.Object):
					ModelShapeBuilder items = shape.Child(property.Name, DocumentModelPropertyKind.Collection);

					foreach (JsonElement item in value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object))
					{
						ModelInference.Note(item, items, depth + 1);
					}

					break;

				default:
					shape.Value(property.Name, DocumentModelPropertyKind.Value, ModelInference.SortOf(value));
					break;
			}
		}
	}

	/// <summary>
	/// Gets what sort of value a JSON value is.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>Its sort.</returns>
	private static ModelValueSort SortOf(JsonElement value)
	{
		return value.ValueKind switch
		{
			JsonValueKind.Number                                                    => ModelValueSort.Number,
			JsonValueKind.True or JsonValueKind.False                               => ModelValueSort.Boolean,
			JsonValueKind.String when value.TryGetDateTimeOffset(out DateTimeOffset _) => ModelValueSort.Date,
			_                                                                       => ModelValueSort.Text,
		};
	}

	/// <summary>
	/// Notes the paths a template uses.
	/// </summary>
	/// <param name="design">The template.</param>
	/// <param name="root">The root's shape.</param>
	/// <param name="imagesOnly">Whether to note only what's shown as an image, as sample data gives the rest.</param>
	private static void Note(DesignDocument design, ModelShapeBuilder root, bool imagesOnly)
	{
		foreach (DocumentElement? part in new[] { design.Header, design.Content, design.Footer })
		{
			if (part is not null)
			{
				ModelInference.Note(part, root, root, imagesOnly);
			}
		}
	}

	/// <summary>
	/// Notes the paths an element and what it holds use.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="root">The root's shape.</param>
	/// <param name="scope">The shape relative paths start from: the root's, or a repeated collection's items'.</param>
	/// <param name="imagesOnly">Whether to note only images.</param>
	private static void Note(DocumentElement element, ModelShapeBuilder root, ModelShapeBuilder scope, bool imagesOnly)
	{
		scope = ModelInference.Enter(element.Repeat, element.When, element.Unless, root, scope, imagesOnly);

		switch (element)
		{
			case TextElement text when !imagesOnly:
				foreach (PlaceholderRun run in text.Runs.OfType<PlaceholderRun>())
				{
					ModelInference.Use(run.Placeholder.Path, DocumentModelPropertyKind.Value, root, scope);
				}

				break;

			case BarcodeElement { DataPlaceholder: Placeholder data } when !imagesOnly:
				ModelInference.Use(data.Path, DocumentModelPropertyKind.Value, root, scope);
				break;

			case ImageElement { ImagePlaceholder: Placeholder image }:
				ModelInference.Use(image.Path, DocumentModelPropertyKind.Image, root, scope);
				break;

			case TableElement table:
				foreach (TableSection section in new[] { TableSection.Header, TableSection.Body, TableSection.Footer })
				{
					foreach (TableRow row in ElementTree.Rows(table, section))
					{
						ModelShapeBuilder rowScope = ModelInference.Enter(row.Repeat, row.When, row.Unless, root, scope, imagesOnly);

						foreach (TableCell cell in row.Cells)
						{
							ModelInference.Note(cell.Content, root, rowScope, imagesOnly);
						}
					}
				}

				return;
		}

		foreach (DocumentElement child in ElementTree.Children(element))
		{
			ModelInference.Note(child, root, scope, imagesOnly);
		}
	}

	/// <summary>
	/// Notes a repeat and conditions, and gives the scope inside them.
	/// </summary>
	/// <param name="repeat">The repeat's path, or <see langword="null"/>.</param>
	/// <param name="when">The condition to show it, or <see langword="null"/>.</param>
	/// <param name="unless">The condition to hide it, or <see langword="null"/>.</param>
	/// <param name="root">The root's shape.</param>
	/// <param name="scope">The scope outside.</param>
	/// <param name="imagesOnly">Whether only images are noted; a repeat still changes the scope.</param>
	/// <returns>The scope inside.</returns>
	private static ModelShapeBuilder Enter(string? repeat, string? when, string? unless, ModelShapeBuilder root, ModelShapeBuilder scope, bool imagesOnly)
	{
		if (!imagesOnly)
		{
			foreach (string? condition in new[] { when, unless })
			{
				if (condition is not null)
				{
					ModelInference.Use(condition, DocumentModelPropertyKind.Value, root, scope);
				}
			}
		}

		return repeat is null ? scope : ModelInference.Use(repeat, DocumentModelPropertyKind.Collection, root, scope) ?? scope;
	}

	/// <summary>
	/// Notes a path's use.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <param name="kind">What it's used as.</param>
	/// <param name="root">The root's shape.</param>
	/// <param name="scope">The shape a relative path starts from.</param>
	/// <returns>For a collection, its items' shape; otherwise <see langword="null"/>.</returns>
	private static ModelShapeBuilder? Use(string path, DocumentModelPropertyKind kind, ModelShapeBuilder root, ModelShapeBuilder scope)
	{
		if (PlaceholderPath.Parse(path) is not { IsIndex: false } read)
		{
			return null;
		}

		ModelShapeBuilder shape = read.FromRoot ? root : scope;

		for (int step = 0; step < read.Names.Length - 1; step++)
		{
			shape = shape.Child(read.Names[step], DocumentModelPropertyKind.Object);
		}

		string last = read.Names[^1];

		if (kind == DocumentModelPropertyKind.Collection)
		{
			return shape.Child(last, DocumentModelPropertyKind.Collection);
		}

		shape.Value(last, kind, ModelValueSort.Text);

		return null;
	}
}
