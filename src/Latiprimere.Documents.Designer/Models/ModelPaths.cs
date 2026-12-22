using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// The model's properties a path can be chosen from, and what a path reaches (ADR 0081, VD-8 step 2).
/// </summary>
internal static class ModelPaths
{
	/// <summary>How deep properties are listed, as a model may refer to itself.</summary>
	private const int MaxDepth = 8;

	/// <summary>
	/// Lists the properties that fit where a path is used, as the template reads them there: a repeat's collections, a
	/// condition's or a barcode's values, and an image's pictures.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="model">The model.</param>
	/// <param name="input">Where the path is used, and for what.</param>
	/// <returns>The properties, those of the repeat's items first; empty where a repeat around it isn't in the
	/// model.</returns>
	public static IReadOnlyList<PathOption> For(DesignDocument document, DesignModel model, PathInput input)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(model);
		ArgumentNullException.ThrowIfNull(input);

		if (!ModelPaths.TryScope(document, model, input.Target, input.Use, out List<DocumentModelProperty>? scope))
		{
			return [];
		}

		List<(bool FromRoot, PathOption Option)> options = new List<(bool, PathOption)>();

		foreach (ModelField field in model.Root.Properties.SelectMany(property => ModelPaths.SelfAndBelow(new ModelField([property]))))
		{
			if (ModelPaths.Offers(input.Use, field.Property.Kind) && ModelUse.PathIn(scope, field) is string path)
			{
				string text = input.Write(path);
				options.Add((path.StartsWith(PlaceholderPath.Root, StringComparison.Ordinal), new PathOption(text, DesignerStrings.FormatPathOptionOf(path, ModelPaths.Describe(field.Property)))));
			}
		}

		return options.OrderBy(option => option.FromRoot).Select(option => option.Option).ToList();
	}

	/// <summary>
	/// Says what's wrong with a path, if the model is known where it's used.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="model">The model.</param>
	/// <param name="input">Where the path is used, and for what.</param>
	/// <param name="path">The path.</param>
	/// <returns>That it isn't in the model, or is of a kind that doesn't fit; or <see langword="null"/>.</returns>
	public static string? Problem(DesignDocument document, DesignModel model, PathInput input, string path)
	{
		ArgumentNullException.ThrowIfNull(input);

		if (!ModelPaths.TryScope(document, model, input.Target, input.Use, out List<DocumentModelProperty>? scope) || PlaceholderPath.Parse(path) is not PlaceholderPath read)
		{
			return null;
		}

		if (read.IsIndex)
		{
			return scope is null ? DesignerStrings.PathNotInModel
				: input.Use is TemplatePathUse.Repeat or TemplatePathUse.Image ? DesignerStrings.PathWrongKind
				: null;
		}

		return ModelPaths.Follow(model, scope, read) is not DocumentModelProperty property ? DesignerStrings.PathNotInModel
			: ModelPaths.Fits(input.Use, property.Kind) ? null
			: DesignerStrings.PathWrongKind;
	}

	/// <summary>
	/// Finds the property a text's placeholder reads.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="model">The model.</param>
	/// <param name="target">The text.</param>
	/// <param name="path">The placeholder's path.</param>
	/// <returns>The steps to it from the root, or <see langword="null"/> if it isn't in the model.</returns>
	public static IReadOnlyList<DocumentModelProperty>? StepsTo(DesignDocument document, DesignModel model, OutlineTarget target, string path)
	{
		if (!ModelPaths.TryScope(document, model, target, TemplatePathUse.Text, out List<DocumentModelProperty>? scope)
			|| PlaceholderPath.Parse(path) is not { IsIndex: false } read)
		{
			return null;
		}

		return ModelPaths.Steps(model, scope, read);
	}

	/// <summary>
	/// Lists the properties of an object's or a collection's type. A type already on the way isn't opened again, so a
	/// model that refers to itself ends.
	/// </summary>
	/// <param name="field">The object or the collection.</param>
	/// <returns>Its properties; none for a value or an image.</returns>
	public static IEnumerable<ModelField> Below(ModelField field)
	{
		ArgumentNullException.ThrowIfNull(field);

		return field.Property.Type is DocumentModelType type && field.Steps.Count < ModelPaths.MaxDepth
			&& field.Steps.Take(field.Steps.Count - 1).All(step => !ReferenceEquals(step.Type, type))
				? type.Properties.Select(field.Child)
				: [];
	}

	/// <summary>
	/// Says what a property holds, in a word or two.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <returns>Such as "number" or "list".</returns>
	public static string Describe(DocumentModelProperty property)
	{
		ArgumentNullException.ThrowIfNull(property);

		return property.Kind switch
		{
			DocumentModelPropertyKind.Object     => DesignerStrings.ModelKindObject,
			DocumentModelPropertyKind.Collection => DesignerStrings.ModelKindCollection,
			DocumentModelPropertyKind.Image      => DesignerStrings.ModelKindImage,
			_                                    => ModelValueSorts.Of(property.ValueType) switch
			{
				ModelValueSort.Number  => DesignerStrings.ModelSortNumber,
				ModelValueSort.Date    => DesignerStrings.ModelSortDate,
				ModelValueSort.Time    => DesignerStrings.ModelSortTime,
				ModelValueSort.Boolean => DesignerStrings.ModelSortBoolean,
				_                      => DesignerStrings.ModelSortText,
			},
		};
	}

	/// <summary>
	/// Lists a property and those below it, depth first.
	/// </summary>
	/// <param name="field">The property.</param>
	/// <returns>The properties.</returns>
	private static IEnumerable<ModelField> SelfAndBelow(ModelField field)
	{
		return ModelPaths.Below(field).SelectMany(ModelPaths.SelfAndBelow).Prepend(field);
	}

	/// <summary>
	/// Finds the collection whose items are in scope where a path is used.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="model">The model.</param>
	/// <param name="target">Where the path is used.</param>
	/// <param name="use">What for: a repeat is read outside itself, anything else inside it.</param>
	/// <param name="scope">The steps to the collection, or <see langword="null"/> outside any.</param>
	/// <returns>Whether what's in scope is known.</returns>
	private static bool TryScope(DesignDocument document, DesignModel model, OutlineTarget target, TemplatePathUse use, out List<DocumentModelProperty>? scope)
	{
		scope = null;

		try
		{
			IReadOnlyList<string> repeats = ModelUse.RepeatsAround(document, target, includeOwn: use != TemplatePathUse.Repeat);
			scope = ModelUse.Scope(model, repeats);

			return true;
		}
		catch (InvalidOperationException)
		{
			return false;
		}
	}

	/// <summary>
	/// Follows a path to the property it reaches.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <param name="scope">The collection whose items are in scope, or <see langword="null"/>.</param>
	/// <param name="path">The path.</param>
	/// <returns>The property, or <see langword="null"/> if it isn't in the model.</returns>
	private static DocumentModelProperty? Follow(DesignModel model, List<DocumentModelProperty>? scope, PlaceholderPath path)
	{
		return ModelPaths.Steps(model, scope, path)?[^1];
	}

	/// <summary>
	/// Follows a path, one name at a time, through objects.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <param name="scope">The collection whose items are in scope, or <see langword="null"/>.</param>
	/// <param name="path">The path.</param>
	/// <returns>The steps from the root, or <see langword="null"/> if it isn't in the model.</returns>
	private static List<DocumentModelProperty>? Steps(DesignModel model, List<DocumentModelProperty>? scope, PlaceholderPath path)
	{
		List<DocumentModelProperty> steps = path.FromRoot || scope is null ? [] : [.. scope];
		DocumentModelType? type = steps.Count == 0 ? model.Root : steps[^1].Type;

		for (int index = 0; index < path.Names.Length; index++)
		{
			if ((index > 0 && steps[^1].Kind != DocumentModelPropertyKind.Object) || type?.Find(path.Names[index]) is not DocumentModelProperty property)
			{
				return null;
			}

			steps.Add(property);
			type = property.Type;
		}

		return steps;
	}

	/// <summary>
	/// Gets whether a kind of property is offered for a use.
	/// </summary>
	/// <param name="use">The use.</param>
	/// <param name="kind">The kind.</param>
	/// <returns>Whether it is: for a condition, only values, though a list or a picture can be typed.</returns>
	private static bool Offers(TemplatePathUse use, DocumentModelPropertyKind kind)
	{
		return kind == use switch
		{
			TemplatePathUse.Repeat => DocumentModelPropertyKind.Collection,
			TemplatePathUse.Image  => DocumentModelPropertyKind.Image,
			_                      => DocumentModelPropertyKind.Value,
		};
	}

	/// <summary>
	/// Gets whether the template can use a kind of property.
	/// </summary>
	/// <param name="use">The use.</param>
	/// <param name="kind">The kind.</param>
	/// <returns>Whether it can: a condition can use any.</returns>
	private static bool Fits(TemplatePathUse use, DocumentModelPropertyKind kind)
	{
		return use == TemplatePathUse.Condition || ModelPaths.Offers(use, kind);
	}
}
