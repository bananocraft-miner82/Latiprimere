using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Designer.Dialogs;
using Latiprimere.Designer.Printing;
using Latiprimere.Designer.Resources;
using Latiprimere.Documents;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Designer;

/// <summary>
/// The main window: the file open in the designer, and making, opening and saving templates (ADR 0081, D11). Asks
/// before losing changes that aren't saved.
/// </summary>
internal sealed partial class MainWindowViewModel : ObservableObject
{
	/// <summary>The designer.</summary>
	private readonly IDesignerSurface designer;

	/// <summary>What the user is asked.</summary>
	private readonly IDialogs dialogs;

	/// <summary>Printing, made the first time it's needed, or <see langword="null"/> where there's none.</summary>
	private readonly Lazy<IPrinting>? printing;

	/// <summary>
	/// Initialises a new instance of the <see cref="MainWindowViewModel"/> class.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="dialogs">What the user is asked.</param>
	/// <param name="printing">Makes the printing, the first time the user prints; <see langword="null"/> where
	/// there's none.</param>
	public MainWindowViewModel(IDesignerSurface designer, IDialogs dialogs, Func<IPrinting>? printing = null)
	{
		ArgumentNullException.ThrowIfNull(designer);
		ArgumentNullException.ThrowIfNull(dialogs);

		this.designer = designer;
		this.dialogs = dialogs;
		this.printing = printing is null ? null : new Lazy<IPrinting>(printing);
		this.designer.DocumentChanged += (sender, e) => this.OnPropertyChanged(nameof(this.Title));
	}

	/// <summary>Gets or sets the path of the file open, or <see langword="null"/> for a document not yet saved.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Title))]
	[NotifyPropertyChangedFor(nameof(DocumentName))]
	public partial string? FilePath { get; set; }

	/// <summary>Gets or sets what went wrong last, or <see langword="null"/>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasError))]
	public partial string? Error { get; set; }

	/// <summary>Gets a value indicating whether something went wrong.</summary>
	public bool HasError
	{
		get
		{
			return this.Error is not null;
		}
	}

	/// <summary>Gets the document's name: its file's name, or "Untitled".</summary>
	public string DocumentName
	{
		get
		{
			return this.FilePath is null ? AppStrings.Untitled : Path.GetFileName(this.FilePath);
		}
	}

	/// <summary>Gets the window's title: the document's name, marked if it has changes not saved.</summary>
	public string Title
	{
		get
		{
			string name = this.designer.IsModified ? this.DocumentName + " •" : this.DocumentName;

			return string.Format(CultureInfo.CurrentCulture, AppStrings.WindowTitle, name);
		}
	}

	/// <summary>
	/// Opens a template from a file, reporting why if it can't be.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <returns><see langword="true"/> if it was opened.</returns>
	public bool OpenFile(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		try
		{
			DocumentTemplate template;

			using (FileStream stream = File.OpenRead(path))
			{
				template = DocumentTemplate.Load(stream);
			}

			this.designer.Open(template);
			this.FilePath = path;
			this.Error = null;
			this.OnPropertyChanged(nameof(this.Title));

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DocumentTemplateException or InvalidDataException or ArgumentException)
		{
			this.Error = string.Format(CultureInfo.CurrentCulture, AppStrings.OpenFailed, Path.GetFileName(path), exception.Message);

			return false;
		}
	}

	/// <summary>
	/// Asks whether to save changes that aren't saved, and saves them if asked to.
	/// </summary>
	/// <returns><see langword="true"/> to go on, losing the document; <see langword="false"/> to keep it open.</returns>
	public async Task<bool> ConfirmCloseAsync()
	{
		if (!this.designer.IsModified)
		{
			return true;
		}

		return await this.dialogs.AskToSaveAsync(this.DocumentName) switch
		{
			UnsavedChoice.Save    => await this.SaveCoreAsync(this.FilePath),
			UnsavedChoice.Discard => true,
			_                     => false,
		};
	}

	/// <summary>
	/// Starts a new document: an empty A4 page.
	/// </summary>
	/// <returns>A task that completes when it's done.</returns>
	[RelayCommand]
	private async Task NewAsync()
	{
		if (!await this.ConfirmCloseAsync())
		{
			return;
		}

		this.designer.Open(DocumentTemplate.Create(PageSettings.For(MediaSize.A4), document => document.Content(content => { })));
		this.FilePath = null;
		this.Error = null;
		this.OnPropertyChanged(nameof(this.Title));
	}

	/// <summary>
	/// Asks for a template, and opens it.
	/// </summary>
	/// <returns>A task that completes when it's done.</returns>
	[RelayCommand]
	private async Task OpenAsync()
	{
		if (!await this.ConfirmCloseAsync())
		{
			return;
		}

		if (await this.dialogs.PickTemplateToOpenAsync() is string path)
		{
			this.OpenFile(path);
		}
	}

	/// <summary>
	/// Opens a model description, whose model the template is then designed for (ADR 0081, D9).
	/// </summary>
	/// <returns>A task that completes when it's done.</returns>
	[RelayCommand]
	private async Task OpenModelDescriptionAsync()
	{
		if (await this.dialogs.PickModelDescriptionAsync() is string path)
		{
			this.ReadInto(path, this.designer.OpenModelDescription);
		}
	}

	/// <summary>
	/// Opens sample data, which the template is then shown filled with (ADR 0081, D10).
	/// </summary>
	/// <returns>A task that completes when it's done.</returns>
	[RelayCommand]
	private async Task OpenSampleDataAsync()
	{
		if (await this.dialogs.PickSampleDataAsync() is string path)
		{
			this.ReadInto(path, this.designer.OpenSampleData);
		}
	}

	/// <summary>
	/// Exports the document as PDF, as the pages are shown: filled, or with their placeholders.
	/// </summary>
	/// <returns>A task that completes when it's done.</returns>
	[RelayCommand]
	private async Task ExportPdfAsync()
	{
		if (await this.dialogs.PickPdfToSaveAsync(Path.ChangeExtension(this.DocumentName, ".pdf")) is not string path)
		{
			return;
		}

		try
		{
			Document document = this.designer.ToDocument(this.designer.IsFilled);

			using (FileStream stream = File.Create(path))
			{
				document.WritePdf(stream);
			}

			this.Error = null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DocumentTemplateException or ArgumentException)
		{
			this.Error = string.Format(CultureInfo.CurrentCulture, AppStrings.ExportFailed, Path.GetFileName(path), exception.Message);
		}
	}

	/// <summary>
	/// Prints the document, as the pages are shown, through the print dialog (ADR 0081, D11).
	/// </summary>
	/// <returns>A task that completes when the dialog closes.</returns>
	[RelayCommand(CanExecute = nameof(CanPrint))]
	private async Task PrintAsync()
	{
		byte[] pdf;
		DocumentTemplate template;

		try
		{
			pdf = this.designer.ToDocument(this.designer.IsFilled).ToPdf();
			template = this.designer.ToTemplate();
		}
		catch (Exception exception) when (exception is DocumentTemplateException or ArgumentException)
		{
			this.Error = string.Format(CultureInfo.CurrentCulture, AppStrings.PrintNotBuilt, exception.Message);

			return;
		}

		this.Error = null;
		await this.dialogs.ShowPrintAsync(new PrintDialogViewModel(this.printing!.Value, pdf, template.Page.Size, Path.GetFileNameWithoutExtension(this.DocumentName)));
	}

	/// <summary>
	/// Gets a value indicating whether the app can print.
	/// </summary>
	/// <returns>Whether it has printing.</returns>
	private bool CanPrint()
	{
		return this.printing is not null;
	}

	/// <summary>
	/// Gives a file to the designer, reporting why if it can't be read.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <param name="read">What reads it.</param>
	/// <returns><see langword="true"/> if it was read.</returns>
	internal bool ReadInto(string path, Action<Stream, string> read)
	{
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(read);

		try
		{
			using FileStream stream = File.OpenRead(path);
			read(stream, Path.GetFileName(path));
			this.Error = null;

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
		{
			this.Error = string.Format(CultureInfo.CurrentCulture, AppStrings.OpenFailed, Path.GetFileName(path), exception.Message);

			return false;
		}
	}

	/// <summary>
	/// Saves the document to its file, asking where for one never saved.
	/// </summary>
	/// <returns>A task that completes when it's done.</returns>
	[RelayCommand]
	private async Task SaveAsync()
	{
		await this.SaveCoreAsync(this.FilePath);
	}

	/// <summary>
	/// Asks where to save the document, and saves it there.
	/// </summary>
	/// <returns>A task that completes when it's done.</returns>
	[RelayCommand]
	private async Task SaveAsAsync()
	{
		await this.SaveCoreAsync(null);
	}

	/// <summary>
	/// Clears the last error.
	/// </summary>
	[RelayCommand]
	private void DismissError()
	{
		this.Error = null;
	}

	/// <summary>
	/// Saves the document, writing a new file beside the old and then putting it in place, so a failed save never
	/// leaves a broken file.
	/// </summary>
	/// <param name="path">Where to save, or <see langword="null"/> to ask.</param>
	/// <returns><see langword="true"/> if it was saved.</returns>
	private async Task<bool> SaveCoreAsync(string? path)
	{
		path ??= await this.dialogs.PickTemplateToSaveAsync(this.FilePath is null ? AppStrings.Untitled + DocumentTemplate.FileExtension : Path.GetFileName(this.FilePath));

		if (path is null)
		{
			return false;
		}

		string temporary = path + ".saving";

		try
		{
			DocumentTemplate template = this.designer.ToTemplate();

			using (FileStream stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				template.Save(stream);
			}

			File.Move(temporary, path, overwrite: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
		{
			this.Error = string.Format(CultureInfo.CurrentCulture, AppStrings.SaveFailed, Path.GetFileName(path), exception.Message);
			MainWindowViewModel.DeleteQuietly(temporary);

			return false;
		}

		this.designer.MarkSaved();
		this.FilePath = path;
		this.Error = null;
		this.OnPropertyChanged(nameof(this.Title));

		return true;
	}

	/// <summary>
	/// Deletes a file, if it can.
	/// </summary>
	/// <param name="path">The file.</param>
	private static void DeleteQuietly(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
