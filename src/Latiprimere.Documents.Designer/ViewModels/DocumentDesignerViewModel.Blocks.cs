using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// The user's own blocks (ADR 0081 as amended on 2026-12-26, step 7): saving what's chosen as one, renaming one and
/// deleting one, each asked about first. They aren't part of the document, so none of it is undone. The application
/// keeps them: until it gives a list, nothing here is offered.
/// </summary>
internal sealed partial class DocumentDesignerViewModel
{
	/// <summary>
	/// Raised when the user changes the blocks, once the list has the change.
	/// </summary>
	public event EventHandler<SavedBlocksChangedEventArgs>? SavedBlocksChanged;

	/// <summary>Raised when something is asked about a block, for the view to show.</summary>
	public event EventHandler? AskingAboutBlock;

	/// <summary>Gets the user's blocks, or <see langword="null"/> while saving them isn't offered.</summary>
	public IReadOnlyList<SavedBlock>? SavedBlocks { get; private set; }

	/// <summary>Gets what's being asked about a block, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial BlockPromptViewModel? BlockPrompt { get; private set; }

	/// <summary>
	/// Shows an application's blocks.
	/// </summary>
	/// <param name="blocks">The blocks, or <see langword="null"/> to offer none.</param>
	/// <exception cref="ArgumentException">One is <see langword="null"/>, or two have the same name.</exception>
	public void UseSavedBlocks(IReadOnlyList<SavedBlock>? blocks)
	{
		HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (SavedBlock? block in blocks ?? [])
		{
			if (block is null)
			{
				throw new ArgumentException(DesignerStrings.SavedBlockMissing, nameof(blocks));
			}

			if (!names.Add(block.Name))
			{
				throw new ArgumentException(DesignerStrings.FormatSavedBlockTwice(block.Name), nameof(blocks));
			}
		}

		this.ShowBlocks(blocks?.ToList());
	}

	/// <summary>
	/// Asks what to call the chosen elements, to save them as a block.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanSaveAsBlock))]
	private void SaveAsBlock()
	{
		DesignDocument document = this.Document;
		IReadOnlyList<ElementPath> paths = this.ChosenElements;
		string name = BlockSaving.SuggestName(document, paths, taken => this.BlockCalled(taken) is not null);

		this.AskAboutBlock(new BlockPromptViewModel(DesignerStrings.BlockSaveTitle, name, null, this.CheckNewName, chosen => this.SaveBlock(document, paths, chosen)));
	}

	/// <summary>
	/// Gets a value indicating whether what's chosen can be saved as a block.
	/// </summary>
	/// <returns>Whether elements are chosen, and the application keeps blocks.</returns>
	private bool CanSaveAsBlock()
	{
		return this.SavedBlocks is not null && this.AreElementsChosen();
	}

	/// <summary>
	/// Asks for a block's new name.
	/// </summary>
	/// <param name="tile">The block's tile.</param>
	[RelayCommand(CanExecute = nameof(CanChangeBlock))]
	private void RenameBlock(ToolboxTileViewModel? tile)
	{
		if (tile?.Saved is SavedBlock block)
		{
			this.AskAboutBlock(new BlockPromptViewModel(DesignerStrings.FormatBlockRenameTitle(block.Name), block.Name, tile, name => this.CheckOtherName(block, name), name => this.Rename(block, name)));
		}
	}

	/// <summary>
	/// Asks whether to delete a block.
	/// </summary>
	/// <param name="tile">The block's tile.</param>
	[RelayCommand(CanExecute = nameof(CanChangeBlock))]
	private void DeleteBlock(ToolboxTileViewModel? tile)
	{
		if (tile?.Saved is SavedBlock block)
		{
			this.AskAboutBlock(new BlockPromptViewModel(DesignerStrings.FormatBlockDeleteTitle(block.Name), null, tile, _ => (true, DesignerStrings.BlockDeleteHint, DesignerStrings.BlockDelete), _ => this.Delete(block)));
		}
	}

	/// <summary>
	/// Gets a value indicating whether a block can be renamed and deleted.
	/// </summary>
	/// <param name="tile">The block's tile.</param>
	/// <returns>Whether it's a saved block that isn't read-only.</returns>
	private static bool CanChangeBlock(ToolboxTileViewModel? tile)
	{
		return tile?.Saved is { IsReadOnly: false };
	}

	/// <summary>
	/// Says that a block can't be renamed or deleted, as when a key is pressed to.
	/// </summary>
	/// <param name="block">The block.</param>
	public void SayReadOnly(SavedBlock block)
	{
		ArgumentNullException.ThrowIfNull(block);

		this.Canvas.Status = DesignerStrings.FormatBlockReadOnly(block.Name);
	}

	/// <summary>
	/// Asks something about a block.
	/// </summary>
	/// <param name="prompt">What.</param>
	private void AskAboutBlock(BlockPromptViewModel prompt)
	{
		prompt.Done += (_, _) => this.BlockPrompt = null;
		this.BlockPrompt = prompt;
		this.AskingAboutBlock?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Checks a name for a new block: one that a block has already replaces it, unless that's read-only.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>Whether it will do, any words about it, and what the button says.</returns>
	private (bool Can, string? Message, string Action) CheckNewName(string name)
	{
		return this.BlockCalled(name) switch
		{
			{ IsReadOnly: true } taken => (false, DesignerStrings.FormatBlockTakenReadOnly(taken.Name), DesignerStrings.BlockSave),
			SavedBlock taken           => (true, DesignerStrings.FormatBlockTaken(taken.Name), DesignerStrings.BlockReplace),
			_                          => (name.Length > 0, null, DesignerStrings.BlockSave)
		};
	}

	/// <summary>
	/// Checks a block's new name: it can't be another's.
	/// </summary>
	/// <param name="block">The block.</param>
	/// <param name="name">The name.</param>
	/// <returns>Whether it will do, any words about it, and what the button says.</returns>
	private (bool Can, string? Message, string Action) CheckOtherName(SavedBlock block, string name)
	{
		return this.BlockCalled(name) is SavedBlock taken && !ReferenceEquals(taken, block)
			? (false, DesignerStrings.FormatBlockTakenByOther(taken.Name), DesignerStrings.BlockRename)
			: (name.Length > 0, null, DesignerStrings.BlockRename);
	}

	/// <summary>
	/// Saves elements as a block, in place of one of the same name.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements.</param>
	/// <param name="name">The name.</param>
	private void SaveBlock(DesignDocument document, IReadOnlyList<ElementPath> paths, string name)
	{
		SavedBlock block;

		try
		{
			block = BlockSaving.Save(document, paths, name);
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
		{
			this.Canvas.Status = exception.Message;

			return;
		}

		this.ChangeBlocks(block, this.BlockCalled(name), DesignerStrings.FormatBlockSaved(name));
	}

	/// <summary>
	/// Gives a block another name.
	/// </summary>
	/// <param name="block">The block.</param>
	/// <param name="name">The name.</param>
	private void Rename(SavedBlock block, string name)
	{
		if (block.Name != name)
		{
			this.ChangeBlocks(BlockSaving.Rename(block, name), block, DesignerStrings.FormatBlockRenamed(block.Name, name));
		}
	}

	/// <summary>
	/// Deletes a block.
	/// </summary>
	/// <param name="block">The block.</param>
	private void Delete(SavedBlock block)
	{
		this.ChangeBlocks(null, block, DesignerStrings.FormatBlockDeleted(block.Name));
	}

	/// <summary>
	/// Changes the list of blocks, and tells the application.
	/// </summary>
	/// <param name="added">The new block, or <see langword="null"/>.</param>
	/// <param name="removed">The block it takes the place of, or that goes, or <see langword="null"/>.</param>
	/// <param name="said">What the status line says.</param>
	private void ChangeBlocks(SavedBlock? added, SavedBlock? removed, string said)
	{
		List<SavedBlock> blocks = this.SavedBlocks?.ToList() ?? [];
		int at = removed is null ? -1 : blocks.IndexOf(removed);

		if (at >= 0)
		{
			blocks.RemoveAt(at);
		}

		if (added is not null)
		{
			blocks.Insert(at >= 0 ? at : blocks.Count, added);
		}

		this.ShowBlocks(blocks);

		if (added is not null)
		{
			// Where the new block is, whatever was looked for before
			this.Toolbox.Filter = string.Empty;
			this.Toolbox.SelectedTile = this.Toolbox.Tiles.First(tile => ReferenceEquals(tile.Saved, added));
		}

		this.Canvas.Status = said;
		this.SavedBlocksChanged?.Invoke(this, new SavedBlocksChangedEventArgs(added, removed));
	}

	/// <summary>
	/// Shows a list of blocks in the toolbox and the menus.
	/// </summary>
	/// <param name="blocks">The blocks, or <see langword="null"/>.</param>
	private void ShowBlocks(List<SavedBlock>? blocks)
	{
		this.SavedBlocks = blocks?.AsReadOnly();
		this.Toolbox.ShowSaved(this.SavedBlocks);
		this.OnPropertyChanged(nameof(this.SavedBlocks));
		this.SaveAsBlockCommand.NotifyCanExecuteChanged();
	}

	/// <summary>
	/// Finds the block with a name, whatever its case.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The block, or <see langword="null"/>.</returns>
	private SavedBlock? BlockCalled(string name)
	{
		return this.SavedBlocks?.FirstOrDefault(block => string.Equals(block.Name, name, StringComparison.OrdinalIgnoreCase));
	}
}
