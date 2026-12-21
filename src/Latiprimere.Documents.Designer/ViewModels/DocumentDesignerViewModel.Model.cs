using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// The designer's model (ADR 0081, D9 and D10): where it came from, the panel offering its properties, putting one
/// into an element, the paths not in it, and the canvas filled with its data.
/// </summary>
internal sealed partial class DocumentDesignerViewModel
{
	/// <summary>The largest sample data file read, in bytes: 16 MiB.</summary>
	private const int MaxSampleBytes = 16 * 1024 * 1024;

	/// <summary>The model, kept in step with the document when it's guessed from the template or sample data.</summary>
	private DesignModel model = null!;

	/// <summary>The model whose properties the panel shows, or <see langword="null"/> before it shows any.</summary>
	private DesignModel? fieldsOf;

	/// <summary>Gets the model panel.</summary>
	public ModelPanelViewModel ModelPanel { get; } = new ModelPanelViewModel();

	/// <summary>Gets the model the document is designed for.</summary>
	public DesignModel Model
	{
		get
		{
			return this.model;
		}
	}

	/// <summary>Gets or sets a value indicating whether the canvas shows the document filled with the model's data,
	/// rather than with its placeholders (ADR 0081, D10).</summary>
	[ObservableProperty]
	public partial bool IsFilled { get; set; }

	/// <summary>
	/// Designs for an application's own model type, as an app that has one does (ADR 0081, D9). The document is
	/// named for it, as one edit.
	/// </summary>
	/// <param name="type">The model's type.</param>
	public void UseModelType(DocumentModelType type)
	{
		ArgumentNullException.ThrowIfNull(type);

		DesignModel chosen = DesignModel.FromType(type);
		this.SetModel(this.model.Sample is JsonElement sample ? chosen.WithSample(sample, this.model.SampleName) : chosen, nameIt: true);
	}

	/// <summary>
	/// Designs for the model a description describes. The document is named for the model it already names, if the
	/// description has it, or else for the description's first.
	/// </summary>
	/// <param name="stream">The <c>.lpdm</c> file. It isn't disposed.</param>
	/// <param name="fileName">Its name, which the panel shows, or <see langword="null"/>.</param>
	/// <exception cref="InvalidDataException">The file isn't a description the designer reads.</exception>
	public void OpenModelDescription(Stream stream, string? fileName)
	{
		ArgumentNullException.ThrowIfNull(stream);

		DesignModel read = ModelDescriptionReader.Read(stream, fileName, this.Document.ModelName);
		this.SetModel(this.model.Sample is JsonElement sample ? read.WithSample(sample, this.model.SampleName) : read, nameIt: true);
	}

	/// <summary>
	/// Fills the template with sample data, from a JSON file, and shows it filled. Without a description or a type,
	/// the data's shape is the model.
	/// </summary>
	/// <param name="stream">The JSON file. It isn't disposed.</param>
	/// <param name="fileName">Its name, which the panel shows, or <see langword="null"/>.</param>
	/// <exception cref="InvalidDataException">The file isn't a JSON object.</exception>
	public void OpenSampleData(Stream stream, string? fileName)
	{
		ArgumentNullException.ThrowIfNull(stream);

		JsonElement sample = DocumentDesignerViewModel.ReadSample(stream);
		this.SetModel(this.model.NamesModel ? this.model.WithSample(sample, fileName) : ModelInference.FromSample(sample, fileName, this.Document), nameIt: false);
		this.IsFilled = true;
	}

	/// <summary>
	/// Puts a property of the model into an element or a table's row, as dropping it there does.
	/// </summary>
	/// <param name="field">The property.</param>
	/// <param name="target">Where it goes.</param>
	/// <returns>Why it was refused, or <see langword="null"/> if it was put there.</returns>
	public string? UseField(ModelField field, OutlineTarget target)
	{
		ArgumentNullException.ThrowIfNull(field);
		ArgumentNullException.ThrowIfNull(target);

		return this.Edit(document => ModelUse.Use(document, target, this.model, field, this.ModelPanel.Format));
	}

	/// <summary>
	/// Puts a property of the model into the element it's dropped on, on the canvas. A collection dropped inside a
	/// table's cell repeats its row, and one dropped inside a column repeats the column.
	/// </summary>
	/// <param name="field">The property.</param>
	/// <param name="path">The element under the pointer.</param>
	/// <returns>Why it was refused, or <see langword="null"/> if it was put there.</returns>
	public string? UseFieldAt(ModelField field, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(field);
		ArgumentNullException.ThrowIfNull(path);

		OutlineTarget target = OutlineTarget.Element(path);

		if (field.Property.Kind == DocumentModelPropertyKind.Collection)
		{
			for (ElementPath at = path; ; at = at.Parent())
			{
				if (Panels.IsStack(this.Document.Get(at)))
				{
					target = OutlineTarget.Element(at);
					break;
				}

				if (at.IsRoot)
				{
					break;
				}

				if (this.Document.Get(at.Parent()) is TableElement table)
				{
					TableCellLocation cell = ElementTree.Locate(table, at.Indexes[^1]);
					target = OutlineTarget.TableRow(at.Parent(), cell.Section, cell.Row);
					break;
				}
			}
		}

		return this.UseField(field, target);
	}

	/// <summary>
	/// Reads sample data, within its limit.
	/// </summary>
	/// <param name="stream">The file.</param>
	/// <returns>The data, a JSON object.</returns>
	/// <exception cref="InvalidDataException">It's too large, or not a JSON object.</exception>
	private static JsonElement ReadSample(Stream stream)
	{
		using MemoryStream copy = new MemoryStream();
		byte[] buffer = new byte[81920];
		int read;

		while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
		{
			if (copy.Length + read > DocumentDesignerViewModel.MaxSampleBytes)
			{
				throw new InvalidDataException(string.Format(CultureInfo.CurrentCulture, DesignerStrings.ModelSampleInvalid, string.Format(CultureInfo.CurrentCulture, DesignerStrings.ModelSampleTooLarge, DocumentDesignerViewModel.MaxSampleBytes / (1024 * 1024))));
			}

			copy.Write(buffer, 0, read);
		}

		try
		{
			using JsonDocument json = JsonDocument.Parse(copy.ToArray(), new JsonDocumentOptions { MaxDepth = 64 });

			return json.RootElement.ValueKind == JsonValueKind.Object
				? json.RootElement.Clone()
				: throw new InvalidDataException(string.Format(CultureInfo.CurrentCulture, DesignerStrings.ModelSampleInvalid, DesignerStrings.ModelSampleNotObject));
		}
		catch (JsonException exception)
		{
			throw new InvalidDataException(string.Format(CultureInfo.CurrentCulture, DesignerStrings.ModelSampleInvalid, exception.Message), exception);
		}
	}

	/// <summary>
	/// Sets up the model panel, with the model guessed from the document, as the designer starts.
	/// </summary>
	private void StartModel()
	{
		this.model = ModelInference.FromTemplate(this.Document);
		this.ModelPanel.PropertyChanged += this.OnModelPanelChanged;
		this.RefreshModel();
	}

	/// <summary>
	/// Changes the model, and names the document for it if it says so.
	/// </summary>
	/// <param name="changed">The model.</param>
	/// <param name="nameIt">Whether the document is to be named for it.</param>
	private void SetModel(DesignModel changed, bool nameIt)
	{
		this.model = changed;

		if (nameIt && changed.NamesModel && this.Document.ModelName != changed.Root.Name)
		{
			// As an edit of its own, which the Show after it refreshes the model from
			this.Change(document => document with { ModelName = changed.Root.Name });

			return;
		}

		this.RefreshModel();
	}

	/// <summary>
	/// Brings the model in step with the document, and shows both: the panel, the paths not in the model, and the
	/// canvas. Called after every change to either.
	/// </summary>
	private void RefreshModel()
	{
		this.model = this.model.Source switch
		{
			ModelSource.Template                                         => ModelInference.FromTemplate(this.Document),
			ModelSource.Sample when this.model.Sample is JsonElement data => ModelInference.FromSample(data, this.model.SampleName, this.Document),
			_                                                            => this.model.WithRoot(this.Document.ModelName),
		};

		ModelPanelViewModel panel = this.ModelPanel;

		panel.Source = this.model.Source switch
		{
			ModelSource.Description => string.Format(CultureInfo.CurrentCulture, DesignerStrings.ModelFromDescription, this.model.SourceName ?? this.model.Root.Name),
			ModelSource.Sample      => string.Format(CultureInfo.CurrentCulture, DesignerStrings.ModelFromSample, this.model.SampleName),
			ModelSource.Type        => DesignerStrings.ModelFromType,
			_                       => DesignerStrings.ModelFromTemplate,
		};

		panel.SampleSource = this.model.Sample is null
			? DesignerStrings.ModelSampleMadeUp
			: string.Format(CultureInfo.CurrentCulture, DesignerStrings.ModelSampleFrom, this.model.SampleName);

		if (!ReferenceEquals(this.fieldsOf, this.model))
		{
			this.ShowFields();
			this.fieldsOf = this.model;
		}

		// The model's names, to choose one when a description has several
		List<string> names = this.model.Models.Select(type => type.Name).ToList();

		if (!panel.ModelNames.SequenceEqual(names))
		{
			panel.ModelNames.Clear();

			foreach (string name in names)
			{
				panel.ModelNames.Add(name);
			}
		}

		panel.ChosenModelName = this.model.Root.Name;
		panel.Problems.Clear();

		foreach (TemplateProblem problem in TemplateProblems.Of(this.Document, this.model))
		{
			panel.Problems.Add(new ModelProblemViewModel(problem.Message, problem.Target));
		}

		panel.ListsChanged();
		this.Canvas.Show(new CanvasView(this.Document, this.model, this.IsFilled));
		this.UseFieldCommand.NotifyCanExecuteChanged();
	}

	/// <summary>
	/// Shows the model's properties, keeping which are open and chosen where they still are.
	/// </summary>
	private void ShowFields()
	{
		ModelPanelViewModel panel = this.ModelPanel;
		HashSet<string> open = panel.Fields.SelectMany(field => field.SelfAndBelow()).Where(field => field.IsExpanded).Select(field => field.Field.FullPath).ToHashSet(StringComparer.Ordinal);
		string? chosen = panel.SelectedField?.Field.FullPath;

		panel.Fields.Clear();

		foreach (ModelFieldViewModel field in ModelFieldViewModel.Tree(this.model))
		{
			panel.Fields.Add(field);
		}

		ModelFieldViewModel? reselected = null;

		foreach (ModelFieldViewModel field in panel.Fields.SelectMany(field => field.SelfAndBelow()))
		{
			field.IsExpanded = open.Contains(field.Field.FullPath);

			if (field.Field.FullPath == chosen)
			{
				reselected = field;
			}
		}

		panel.SelectedField = reselected;
	}

	/// <summary>
	/// Follows the panel: another model chosen, a problem chosen, or a property chosen.
	/// </summary>
	/// <param name="sender">The panel.</param>
	/// <param name="e">What changed.</param>
	private void OnModelPanelChanged(object? sender, PropertyChangedEventArgs e)
	{
		switch (e.PropertyName)
		{
			case nameof(ModelPanelViewModel.ChosenModelName) when this.ModelPanel.ChosenModelName is string name && name != this.model.Root.Name:
				this.SetModel(this.model.WithRoot(name), nameIt: true);
				break;

			case nameof(ModelPanelViewModel.SelectedProblem) when this.ModelPanel.SelectedProblem is ModelProblemViewModel problem:
				OutlineTarget found = this.ElementTarget(problem.Target);
				this.root.Reveal(found);

				if (this.root.Find(found) is OutlineNodeViewModel node)
				{
					this.SelectedNode = node;
				}

				break;

			case nameof(ModelPanelViewModel.SelectedField):
				this.UseFieldCommand.NotifyCanExecuteChanged();
				break;
		}
	}

	/// <summary>
	/// Shows the canvas filled or not.
	/// </summary>
	/// <param name="value">Whether it's filled.</param>
	partial void OnIsFilledChanged(bool value)
	{
		this.Canvas.Show(new CanvasView(this.Document, this.model, value));
	}

	/// <summary>
	/// Puts the property chosen in the model panel into what's chosen.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanUseField))]
	private void UseField()
	{
		if (this.ModelPanel.SelectedField is ModelFieldViewModel field)
		{
			this.UseField(field.Field, this.ChosenTarget);
		}
	}

	/// <summary>
	/// Gets a value indicating whether a property and an element or a row are chosen.
	/// </summary>
	/// <returns>Whether they are.</returns>
	private bool CanUseField()
	{
		return this.ModelPanel.SelectedField is not null && this.ChosenTarget.Kind != OutlineTargetKind.Document;
	}
}
