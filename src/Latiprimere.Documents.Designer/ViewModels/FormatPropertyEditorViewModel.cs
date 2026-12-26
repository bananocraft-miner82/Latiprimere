using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// How a placeholder's value is written: a list of formats that suit it, each shown by an example, and a box to type
/// one's own.
/// </summary>
internal sealed partial class FormatPropertyEditorViewModel : TextPropertyEditorViewModel
{
	/// <summary>Gives the model as it now is.</summary>
	private readonly Func<DesignModel> model;

	/// <summary>The formats that suit the value.</summary>
	private ValueFormats? formats;

	/// <summary>
	/// Initialises a new instance of the <see cref="FormatPropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property, whose <see cref="TextDesignProperty.Input"/> is a
	/// <see cref="FormatInput"/>.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused.</param>
	/// <param name="model">Gives the model as it now is.</param>
	public FormatPropertyEditorViewModel(TextDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change, Func<DesignModel> model)
		: base(property, change)
	{
		ArgumentNullException.ThrowIfNull(model);

		this.model = model;
		this.Choices = [];
		this.SelectedIndex = -1;
	}

	/// <summary>Gets the formats to choose from, the last one's own.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<FormatChoice> Choices { get; private set; }

	/// <summary>Gets or sets the format chosen, among <see cref="Choices"/>.</summary>
	[ObservableProperty]
	public partial int SelectedIndex { get; set; }

	/// <summary>Gets a value indicating whether a format of one's own is typed.</summary>
	[ObservableProperty]
	public partial bool IsOwn { get; private set; }

	/// <summary>Gets a value indicating whether there's anything to choose: not for text, which has no format.</summary>
	[ObservableProperty]
	public partial bool IsShown { get; private set; }

	/// <summary>Gets what the format typed gives, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial string? Example { get; private set; }

	/// <summary>Gets the name of the box for one's own, for a screen reader.</summary>
	public string OwnName
	{
		get
		{
			return DesignerStrings.FormatFormatOwnOf(((FormatInput)this.TextProperty.Input!).Path);
		}
	}

	/// <inheritdoc/>
	private protected override string? Check(string text)
	{
		return base.Check(text)
			?? (text.Length > 0 && this.formats is { HasFormats: true } known && known.Example(text) is null ? DesignerStrings.FormatFormatDoesNotFit(text) : null);
	}

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		this.formats = ValueFormats.For(document, this.model(), (FormatInput)this.TextProperty.Input!);
		IReadOnlyList<FormatChoice> choices = this.formats.Choices();

		if (!choices.SequenceEqual(this.Choices))
		{
			this.Choices = choices;
		}

		base.Show(document);

		int index = choices.ToList().FindIndex(choice => choice.Format == this.Shown);
		this.IsShown = this.formats.HasFormats || this.Shown.Length > 0 || this.IsMixed;
		this.IsOwn = index < 0 && !this.IsMixed;
		this.SelectedIndex = this.IsMixed ? -1 : index < 0 ? choices.Count - 1 : index;
	}

	/// <inheritdoc/>
	private protected override void OnTextShown(string value)
	{
		string? example = value.Length == 0 ? null : this.formats?.Example(value);
		this.Example = example is null ? null : DesignerStrings.FormatFormatShowsAs(example);
	}

	/// <summary>
	/// Changes the document to the format chosen, or shows the box to type one.
	/// </summary>
	/// <param name="value">The choice.</param>
	partial void OnSelectedIndexChanged(int value)
	{
		if (this.IsRefreshing || value < 0 || value >= this.Choices.Count)
		{
			return;
		}

		if (this.Choices[value].Format is not string format)
		{
			this.IsOwn = true;

			return;
		}

		this.IsOwn = false;
		this.Text = format;

		if (format.Length == 0)
		{
			// None is a choice too where there are several
			this.Clear();
		}

		this.Commit();
	}
}
