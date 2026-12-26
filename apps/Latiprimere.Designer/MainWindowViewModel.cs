using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Designer.Dialogs;
using Latiprimere.Designer.Printing;
using Latiprimere.Designer.Resources;
using Latiprimere.Designer.Starters;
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

	/// <summary>Whether the model and sample data are an example's, which go when another document is opened.</summary>
	private bool hasExampleModel;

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

	/// <summary>Gets or sets what a document not yet saved is called: the example it was started from, or
	/// "Untitled".</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Title))]
	[NotifyPropertyChangedFor(nameof(DocumentName))]
	public partial string NewName { get; set; } = AppStrings.Untitled;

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

	/// <summary>Gets the document's name: its file's name, or what it was started from.</summary>
	public string DocumentName
	{
		get
		{
			return this.FilePath is null ? this.NewName : Path.GetFileName(this.FilePath);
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

			this.DropExampleModel();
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
	/// Starts a new document from what the user chooses: a blank page or an example, filled (ADR 0081, VD-8 step 5).
	/// </summary>
	/// <returns>A task that completes when it's done.</returns>
	[RelayCommand]
	private async Task NewAsync()
	{
		// What to start from first, so cancelling it asks nothing about the document open now
		if (await this.dialogs.PickStarterAsync() is not Starter starter || !await this.ConfirmCloseAsync())
		{
			return;
		}

		// A model the user opened stays for a blank page, which may well be for it
		this.hasExampleModel |= starter.IsExample;
		this.DropExampleModel();
		starter.OpenIn(this.designer);
		this.hasExampleModel = starter.IsExample;
		this.FilePath = null;
		this.NewName = starter.IsExample ? starter.Name : AppStrings.Untitled;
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
			this.hasExampleModel &= !this.ReadInto(path, this.designer.OpenModelDescription);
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

			// Laid out before the file is opened, which empties it, so one that can't be leaves the last export there
			document.CountPages();

			using (FileStream stream = File.Create(path))
			{
				document.WritePdf(stream);
			}

			this.Error = null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DocumentTemplateException or DocumentLayoutException or ArgumentException)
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
		MediaSize paper;

		try
		{
			Document document = this.designer.ToDocument(this.designer.IsFilled);
			pdf = document.ToPdf();
			paper = document.GetPaper();
		}
		catch (Exception exception) when (exception is DocumentTemplateException or DocumentLayoutException or ArgumentException)
		{
			this.Error = string.Format(CultureInfo.CurrentCulture, AppStrings.PrintNotBuilt, exception.Message);

			return;
		}

		this.Error = null;
		await this.dialogs.ShowPrintAsync(new PrintDialogViewModel(this.printing!.Value, pdf, paper, Path.GetFileNameWithoutExtension(this.DocumentName)));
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
	/// Takes an example's model and sample data away, before another document that isn't for them is opened.
	/// </summary>
	private void DropExampleModel()
	{
		if (this.hasExampleModel)
		{
			this.designer.ClearModel();
			this.hasExampleModel = false;
		}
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
		path ??= await this.dialogs.PickTemplateToSaveAsync(this.FilePath is null ? this.NewName + DocumentTemplate.FileExtension : Path.GetFileName(this.FilePath));

		if (path is null)
		{
			return false;
		}

		// A name of its own each time, beside the file so the move stays on one volume: a file an earlier save left,
		// or another copy of the app saving the same file, is never written over or taken for this one
		string temporary = $"{path}.{Guid.NewGuid():N}.saving";

		try
		{
			DocumentTemplate template = this.designer.ToTemplate();

			using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				template.Save(stream);

				// On the disk before it takes the old file's place, so a crash then leaves one file or the other whole
				stream.Flush(flushToDisk: true);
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
