using Latiprimere.Designer.Dialogs;
using Latiprimere.Designer.Printing;
using Latiprimere.Designer.Starters;

namespace Latiprimere.Designer.Tests.Fakes;

/// <summary>
/// Dialogs that answer as told, and count what they were asked.
/// </summary>
internal sealed class FakeDialogs : IDialogs
{
	/// <summary>Gets or sets what a new document starts from, or <see langword="null"/> when that's cancelled.</summary>
	public Starter? Starter { get; set; } = Starter.Blank;

	/// <inheritdoc/>
	public Task<Starter?> PickStarterAsync()
	{
		return Task.FromResult(this.Starter);
	}

	public string? OpenPath { get; set; }

	public string? SavePath { get; set; }

	public UnsavedChoice Choice { get; set; } = UnsavedChoice.Cancel;

	public int SaveAsked { get; private set; }

	public int UnsavedAsked { get; private set; }

	public string? ModelPath { get; set; }

	public string? SamplePath { get; set; }

	/// <summary>Gets or sets the path given when asked where to export a PDF.</summary>
	public string? PdfPath { get; set; }

	/// <summary>Gets the name offered when asked where to export a PDF, or <see langword="null"/>.</summary>
	public string? PdfSuggested { get; private set; }

	/// <summary>Gets the print dialogs shown.</summary>
	public List<PrintDialogViewModel> PrintShown { get; } = new List<PrintDialogViewModel>();

	/// <inheritdoc/>
	public Task<string?> PickPdfToSaveAsync(string suggestedName)
	{
		this.PdfSuggested = suggestedName;

		return Task.FromResult(this.PdfPath);
	}

	/// <inheritdoc/>
	public Task<bool> ShowPrintAsync(PrintDialogViewModel viewModel)
	{
		this.PrintShown.Add(viewModel);

		return Task.FromResult(false);
	}

	/// <inheritdoc/>
	public Task<string?> PickModelDescriptionAsync()
	{
		return Task.FromResult(this.ModelPath);
	}

	public Task<string?> PickSampleDataAsync()
	{
		return Task.FromResult(this.SamplePath);
	}

	public Task<string?> PickTemplateToOpenAsync()
	{
		return Task.FromResult(this.OpenPath);
	}

	public Task<string?> PickTemplateToSaveAsync(string suggestedName)
	{
		this.SaveAsked++;

		return Task.FromResult(this.SavePath);
	}

	public Task<UnsavedChoice> AskToSaveAsync(string documentName)
	{
		this.UnsavedAsked++;

		return Task.FromResult(this.Choice);
	}
}
