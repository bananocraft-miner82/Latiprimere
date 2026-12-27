using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Documents.Designer;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Designer page (ADR 0081, D1): Latiprimere's visual designer, opening the demo's sample documents or a template
/// file, and handing what's designed to a printer's Print tab to preview and print.
/// </summary>
internal sealed partial class DesignerPageViewModel : PageViewModel
{
	/// <summary>The file a design is saved to, to hand to the Print tab, in the demo's data folder.</summary>
	public const string DesignedFileName = "designed" + DocumentTemplate.FileExtension;

	/// <summary>Where the demo keeps its files.</summary>
	private readonly IDemoPaths paths;

	/// <summary>The file dialogs.</summary>
	private readonly IFileDialogs dialogs;

	/// <summary>The hand-off to the Printers page.</summary>
	private readonly DesignHandoff handoff;

	/// <summary>Where the user's saved blocks are kept.</summary>
	private readonly BlockFolder blocks;

	/// <summary>The designer that was given the blocks, or <see langword="null"/>.</summary>
	private IDesignerHost? hasBlocks;

	/// <summary>Whether a document has been opened in the designer yet.</summary>
	private bool opened;

	/// <summary>
	/// Initialises a new instance of the <see cref="DesignerPageViewModel"/> class.
	/// </summary>
	/// <param name="paths">Where the demo keeps its files.</param>
	/// <param name="dialogs">The file dialogs.</param>
	/// <param name="handoff">The hand-off to the Printers page.</param>
	public DesignerPageViewModel(IDemoPaths paths, IFileDialogs dialogs, DesignHandoff handoff)
		: base(DemoStrings.DesignerPageTitle, DemoStrings.DesignerPageDescription)
	{
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(dialogs);
		ArgumentNullException.ThrowIfNull(handoff);

		this.paths = paths;
		this.dialogs = dialogs;
		this.handoff = handoff;
		this.blocks = new BlockFolder(paths.BlocksDirectory);
		this.SelectedSample = this.Samples[0];
	}

	/// <summary>Gets the demo's sample documents.</summary>
	public IReadOnlyList<OptionChoice> Samples { get; } = [.. DocumentSamples.Choices.Where(choice => choice.Value is not null)];

	/// <summary>Gets or sets the sample chosen.</summary>
	[ObservableProperty]
	public partial OptionChoice SelectedSample { get; set; }

	/// <summary>Gets or sets the designer, which the view gives once it's shown.</summary>
	public IDesignerHost? Designer { get; set; }

	/// <summary>Gets or sets what went wrong, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial string? Problem { get; set; }

	/// <summary>
	/// Opens the sample chosen in the designer: the packing slip as a template with its sample data, the others as
	/// documents without placeholders.
	/// </summary>
	[RelayCommand]
	public void OpenSample()
	{
		if (this.Designer is not IDesignerHost designer || this.SelectedSample.Value is not string name)
		{
			return;
		}

		if (name == DocumentSamples.PackingSlip)
		{
			designer.Open(DocumentSamples.CreateTemplate());
			designer.OpenSampleData(DocumentSamples.SampleJson, DemoStrings.DesignerSampleDataName);
		}
		else
		{
			designer.Open(DocumentTemplate.FromDocument(DocumentSamples.Build(name)));
		}

		this.opened = true;
		this.Problem = null;
	}

	/// <summary>
	/// Gives the designer the saved blocks once it's shown, and opens the first sample if nothing is open yet.
	/// </summary>
	public void OnDesignerShown()
	{
		if (this.Designer is IDesignerHost designer && !ReferenceEquals(designer, this.hasBlocks))
		{
			designer.UseBlocks(this.blocks.Load(), this.KeepBlock);
			this.hasBlocks = designer;
		}

		if (!this.opened)
		{
			this.OpenSample();
		}
	}

	/// <summary>
	/// Keeps what the user changed in the saved blocks, or says why it can't.
	/// </summary>
	/// <param name="change">The change.</param>
	private void KeepBlock(SavedBlocksChangedEventArgs change)
	{
		try
		{
			this.blocks.Keep(change);
			this.Problem = null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			this.Problem = DemoStrings.FormatDesignerBlockFailed((change.Added ?? change.Removed)!.Name, exception.Message);
		}
	}

	/// <inheritdoc/>
	protected override Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		this.OnDesignerShown();

		return Task.CompletedTask;
	}

	/// <summary>
	/// Opens a template file in the designer.
	/// </summary>
	/// <returns>A task that completes when it's open.</returns>
	[RelayCommand]
	private async Task OpenFileAsync()
	{
		if (this.Designer is not IDesignerHost designer || await this.dialogs.PickFileToPrintAsync() is not string path)
		{
			return;
		}

		try
		{
			using FileStream stream = File.OpenRead(path);
			designer.Open(DocumentTemplate.Load(stream));
			this.opened = true;
			this.Problem = null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DocumentTemplateException)
		{
			this.Problem = DemoStrings.FormatDesignerOpenFailed(Path.GetFileName(path), exception.Message);
		}
	}

	/// <summary>
	/// Saves what's designed and hands it to the Printers page, whose Print tab previews and prints it.
	/// </summary>
	[RelayCommand]
	private void Print()
	{
		if (this.Designer is not IDesignerHost designer)
		{
			return;
		}

		string path = Path.Combine(this.paths.DataDirectory, DesignerPageViewModel.DesignedFileName);

		try
		{
			Directory.CreateDirectory(this.paths.DataDirectory);

			using (FileStream stream = File.Create(path))
			{
				designer.ToTemplate().Save(stream);
			}

			this.Problem = null;
			this.handoff.Offer(path);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			this.Problem = DemoStrings.FormatDesignerSaveFailed(exception.Message);
		}
	}
}
