using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// Settings shown together under a heading, which goes when none of them is shown.
/// </summary>
internal sealed class FormSection : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FormSection"/> class.
	/// </summary>
	/// <param name="title">The heading, or <see langword="null"/> for none.</param>
	/// <param name="options">The settings, in the order they are shown.</param>
	public FormSection(string? title, IReadOnlyList<FormOption> options)
	{
		ArgumentNullException.ThrowIfNull(options);

		this.Title = title;
		this.Options = options;

		foreach (FormOption option in options)
		{
			option.PropertyChanged += this.Option_PropertyChanged;
		}
	}

	/// <summary>Gets the heading, or <see langword="null"/> for none.</summary>
	public string? Title { get; }

	/// <summary>Gets the settings, shown or not.</summary>
	public IReadOnlyList<FormOption> Options { get; }

	/// <summary>Gets a value indicating whether any of them is shown.</summary>
	public bool IsShown
	{
		get
		{
			return this.Options.Any(option => option.IsOffered);
		}
	}

	/// <summary>Gets a value indicating whether any of them that is shown is set to other than the printer's default.</summary>
	public bool IsSet
	{
		get
		{
			return this.Options.Any(option => option.IsOffered && option.IsSet);
		}
	}

	/// <summary>
	/// Passes on that a setting is shown or not.
	/// </summary>
	/// <param name="sender">The setting.</param>
	/// <param name="e">What changed.</param>
	private void Option_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(FormOption.IsOffered))
		{
			this.OnPropertyChanged(nameof(this.IsShown));
		}
	}
}
