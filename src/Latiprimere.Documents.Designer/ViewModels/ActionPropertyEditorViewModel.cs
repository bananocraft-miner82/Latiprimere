using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A button in the properties panel, as <see cref="ActionDesignProperty"/> describes.
/// </summary>
internal sealed partial class ActionPropertyEditorViewModel : PropertyEditorViewModel
{
	/// <summary>Does what the button does.</summary>
	private readonly Func<ActionDesignProperty, Task> run;

	/// <summary>
	/// Initialises a new instance of the <see cref="ActionPropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The button.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused, or <see langword="null"/> if
	/// it was made.</param>
	/// <param name="run">Does what the button does.</param>
	public ActionPropertyEditorViewModel(ActionDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change, Func<ActionDesignProperty, Task> run)
		: base(property, change)
	{
		ArgumentNullException.ThrowIfNull(run);

		this.run = run;
	}

	/// <summary>Gets or sets a value indicating whether the button can be used.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(RunCommand))]
	public partial bool CanRun { get; set; }

	/// <summary>Gets the button.</summary>
	private ActionDesignProperty ActionProperty
	{
		get
		{
			return (ActionDesignProperty)this.Property;
		}
	}

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		this.CanRun = this.ActionProperty.CanRun(document);
	}

	/// <summary>
	/// Does what the button does.
	/// </summary>
	/// <returns>A task for it.</returns>
	[RelayCommand(CanExecute = nameof(CanRun))]
	private Task Run()
	{
		return this.run(this.ActionProperty);
	}
}
