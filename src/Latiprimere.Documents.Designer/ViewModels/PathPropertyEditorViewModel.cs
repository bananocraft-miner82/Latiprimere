using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property that's a path in the model: a list of the properties that fit, and a box to type any other. One that
/// isn't in the model is kept, and says so.
/// </summary>
internal sealed partial class PathPropertyEditorViewModel : TextPropertyEditorViewModel
{
	/// <summary>Gives the model as it now is.</summary>
	private readonly Func<DesignModel> model;

	/// <summary>
	/// Initialises a new instance of the <see cref="PathPropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property, whose <see cref="TextDesignProperty.Input"/> is a
	/// <see cref="PathInput"/>.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused.</param>
	/// <param name="model">Gives the model as it now is.</param>
	public PathPropertyEditorViewModel(TextDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change, Func<DesignModel> model)
		: base(property, change)
	{
		ArgumentNullException.ThrowIfNull(model);

		this.model = model;
		this.Options = [];
	}

	/// <summary>Gets the properties that fit.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<PathOption> Options { get; private set; }

	/// <summary>Gets what's wrong with the path the document has, such as that it isn't in the model, or
	/// <see langword="null"/>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasWarning))]
	public partial string? Warning { get; private set; }

	/// <summary>Gets a value indicating whether something's wrong with the path the document has.</summary>
	public bool HasWarning
	{
		get
		{
			return this.Warning is not null;
		}
	}

	/// <summary>Gets what the path is for.</summary>
	private PathInput Input
	{
		get
		{
			return (PathInput)this.TextProperty.Input!;
		}
	}

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		DesignModel now = this.model();
		IReadOnlyList<PathOption> options = ModelPaths.For(document, now, this.Input);

		// A new list would clear the box for a moment, so it's only given when it differs
		if (!options.SequenceEqual(this.Options))
		{
			this.Options = options;
		}

		base.Show(document);
		this.Warning = this.Input.Read(this.Shown) is string path ? ModelPaths.Problem(document, now, this.Input, path) : null;
	}
}
