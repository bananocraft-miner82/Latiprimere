using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// What's asked before a block is saved, renamed or deleted: its name, or whether it's to go (ADR 0081 as amended on
/// 2026-12-26, step 7).
/// </summary>
internal sealed partial class BlockPromptViewModel : ObservableObject
{
	/// <summary>Says whether a name will do, any words about it, and what the button says.</summary>
	private readonly Func<string, (bool Can, string? Message, string Action)> check;

	/// <summary>Does what was asked about, with the name.</summary>
	private readonly Action<string> act;

	/// <summary>
	/// Asks.
	/// </summary>
	/// <param name="title">The question's title.</param>
	/// <param name="name">The name to start from, or <see langword="null"/> when none is asked for.</param>
	/// <param name="tile">The block's tile, or <see langword="null"/> for a new one.</param>
	/// <param name="check">Says whether a name will do, any words about it, and what the button says.</param>
	/// <param name="act">Does what was asked about, with the name.</param>
	public BlockPromptViewModel(string title, string? name, ToolboxTileViewModel? tile, Func<string, (bool Can, string? Message, string Action)> check, Action<string> act)
	{
		ArgumentNullException.ThrowIfNull(title);
		ArgumentNullException.ThrowIfNull(check);
		ArgumentNullException.ThrowIfNull(act);

		this.check = check;
		this.act = act;
		this.Title = title;
		this.HasName = name is not null;
		this.Tile = tile;
		this.Name = name ?? string.Empty;
		this.Check();
	}

	/// <summary>Raised when it's been answered, so it closes.</summary>
	public event EventHandler? Done;

	/// <summary>Gets its title.</summary>
	public string Title { get; }

	/// <summary>Gets a value indicating whether it asks for a name.</summary>
	public bool HasName { get; }

	/// <summary>Gets the tile of the block it's about, or <see langword="null"/> for a new one.</summary>
	public ToolboxTileViewModel? Tile { get; }

	/// <summary>Gets or sets the name.</summary>
	[ObservableProperty]
	public partial string Name { get; set; }

	/// <summary>Gets what there is to say about the name, or about deleting it, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial string? Message { get; private set; }

	/// <summary>Gets what its button says, such as "Save", or "Replace" where a block has the name.</summary>
	[ObservableProperty]
	public partial string ActionText { get; private set; } = string.Empty;

	/// <summary>Gets a value indicating whether the name will do.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(ActCommand))]
	private partial bool CanAct { get; set; }

	/// <summary>
	/// Closes it, and does what it asked about.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanAct))]
	private void Act()
	{
		this.Done?.Invoke(this, EventArgs.Empty);
		this.act(this.Name.Trim());
	}

	/// <summary>
	/// Closes it, with nothing changed.
	/// </summary>
	[RelayCommand]
	private void Cancel()
	{
		this.Done?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Checks the name as it's typed.
	/// </summary>
	/// <param name="value">The name.</param>
	partial void OnNameChanged(string value)
	{
		this.Check();
	}

	/// <summary>
	/// Checks the name.
	/// </summary>
	private void Check()
	{
		(this.CanAct, this.Message, this.ActionText) = this.check(this.Name.Trim());
	}
}
