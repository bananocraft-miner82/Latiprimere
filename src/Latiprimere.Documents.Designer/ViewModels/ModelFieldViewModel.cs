using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property in the model panel's tree (ADR 0081, D9): its name, what it holds, and an object's or a collection's
/// properties below it.
/// </summary>
internal sealed partial class ModelFieldViewModel : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ModelFieldViewModel"/> class, with what's below it.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <param name="field">The property.</param>
	public ModelFieldViewModel(DesignModel model, ModelField field)
	{
		ArgumentNullException.ThrowIfNull(model);
		ArgumentNullException.ThrowIfNull(field);

		this.Field = field;
		DocumentModelProperty property = field.Property;
		this.Name = property.Name;
		this.Documentation = property.Summary;
		this.Summary = property.Kind == DocumentModelPropertyKind.Collection
			? string.Format(CultureInfo.CurrentCulture, "{0} ({1})", DesignerStrings.ModelKindCollection, property.Type!.Name)
			: ModelPaths.Describe(property);

		foreach (ModelField child in ModelPaths.Below(field))
		{
			this.Children.Add(new ModelFieldViewModel(model, child));
		}
	}

	/// <summary>Gets the property.</summary>
	public ModelField Field { get; }

	/// <summary>Gets its name.</summary>
	public string Name { get; }

	/// <summary>Gets what the property is, from its documentation comment, or <see langword="null"/>.</summary>
	public string? Documentation { get; }

	/// <summary>Gets what it holds, in a word or two.</summary>
	public string Summary { get; }

	/// <summary>Gets an object's or a collection's properties.</summary>
	public ObservableCollection<ModelFieldViewModel> Children { get; } = new ObservableCollection<ModelFieldViewModel>();

	/// <summary>Gets or sets a value indicating whether its properties are shown.</summary>
	[ObservableProperty]
	public partial bool IsExpanded { get; set; }

	/// <summary>
	/// Makes the tree of a model's properties.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <returns>Its root's properties.</returns>
	public static IEnumerable<ModelFieldViewModel> Tree(DesignModel model)
	{
		ArgumentNullException.ThrowIfNull(model);

		return model.Root.Properties.Select(property => new ModelFieldViewModel(model, new ModelField([property])));
	}

	/// <summary>
	/// Lists this property and those below it, depth first.
	/// </summary>
	/// <returns>The properties.</returns>
	public IEnumerable<ModelFieldViewModel> SelfAndBelow()
	{
		yield return this;

		foreach (ModelFieldViewModel below in this.Children.SelectMany(child => child.SelfAndBelow()))
		{
			yield return below;
		}
	}
}
