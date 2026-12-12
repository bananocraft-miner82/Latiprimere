using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// The model panel (ADR 0081, D9): where the model came from, its properties to use as placeholders, the format to
/// write a value in, and the template's paths that aren't in it.
/// </summary>
internal sealed partial class ModelPanelViewModel : ObservableObject
{
	/// <summary>Gets the common .NET formats offered, the first none; any other can be typed.</summary>
	public static IReadOnlyList<string> Formats { get; } = ["", "d", "D", "t", "g", "yyyy-MM-dd", "N0", "N2", "C", "P0"];

	/// <summary>Gets the model's properties.</summary>
	public ObservableCollection<ModelFieldViewModel> Fields { get; } = new ObservableCollection<ModelFieldViewModel>();

	/// <summary>Gets the models a description offers, when it offers more than one.</summary>
	public ObservableCollection<string> ModelNames { get; } = new ObservableCollection<string>();

	/// <summary>Gets the paths that aren't in the model.</summary>
	public ObservableCollection<ModelProblemViewModel> Problems { get; } = new ObservableCollection<ModelProblemViewModel>();

	/// <summary>Gets or sets the property chosen, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial ModelFieldViewModel? SelectedField { get; set; }

	/// <summary>Gets or sets the format a value is written in, such as <c>d</c>, or empty for none.</summary>
	[ObservableProperty]
	public partial string? Format { get; set; }

	/// <summary>Gets or sets where the model came from.</summary>
	[ObservableProperty]
	public partial string Source { get; set; } = string.Empty;

	/// <summary>Gets or sets what the filled view is filled with.</summary>
	[ObservableProperty]
	public partial string SampleSource { get; set; } = string.Empty;

	/// <summary>Gets or sets the model designed for, among <see cref="ModelNames"/>.</summary>
	[ObservableProperty]
	public partial string? ChosenModelName { get; set; }

	/// <summary>Gets or sets the problem chosen, whose place is then chosen.</summary>
	[ObservableProperty]
	public partial ModelProblemViewModel? SelectedProblem { get; set; }

	/// <summary>Gets a value indicating whether there are models to choose between.</summary>
	public bool HasModelChoice
	{
		get
		{
			return this.ModelNames.Count > 1;
		}
	}

	/// <summary>Gets a value indicating whether the model has no properties to offer.</summary>
	public bool IsEmpty
	{
		get
		{
			return this.Fields.Count == 0;
		}
	}

	/// <summary>Gets a value indicating whether some paths aren't in the model.</summary>
	public bool HasProblems
	{
		get
		{
			return this.Problems.Count > 0;
		}
	}

	/// <summary>
	/// Tells the panel's views that the lists' counts may have changed.
	/// </summary>
	public void ListsChanged()
	{
		this.OnPropertyChanged(nameof(this.HasModelChoice));
		this.OnPropertyChanged(nameof(this.IsEmpty));
		this.OnPropertyChanged(nameof(this.HasProblems));
	}
}
