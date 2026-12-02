using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Printing;

namespace Latiprimere.Demo.ViewModels.Prompts;

/// <summary>
/// A prompt over the window, such as signing in: a question, a button that does it, and one that closes it.
/// </summary>
internal abstract partial class PromptViewModel : ObservableObject
{
	private readonly Action close; // Closes the prompt

	/// <summary>
	/// Initialises a new instance of the <see cref="PromptViewModel"/> class.
	/// </summary>
	/// <param name="title">What the prompt asks, in a few words.</param>
	/// <param name="confirmLabel">What its button that does it says.</param>
	/// <param name="close">Closes the prompt.</param>
	protected PromptViewModel(string title, string confirmLabel, Action close)
	{
		ArgumentNullException.ThrowIfNull(close);

		this.Title = title;
		this.ConfirmLabel = confirmLabel;
		this.close = close;
	}

	/// <summary>Gets what the prompt asks, in a few words.</summary>
	public string Title { get; }

	/// <summary>Gets what its button that does it says.</summary>
	public string ConfirmLabel { get; }

	/// <summary>Gets or sets why it couldn't be done, or null.</summary>
	[ObservableProperty]
	public partial string? Error { get; set; }

	/// <summary>Gets or sets a value indicating whether it is being done.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
	public partial bool IsBusy { get; set; }

	/// <summary>Gets a value indicating whether it can be done as it is filled in.</summary>
	protected virtual bool CanConfirm
	{
		get
		{
			return !this.IsBusy;
		}
	}

	/// <summary>
	/// Does what the prompt asks, given what was filled in.
	/// </summary>
	/// <param name="cancellationToken">Cancels it.</param>
	/// <returns>Null if it was done, else why not.</returns>
	protected abstract Task<string?> ConfirmCoreAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Gives the first thing the library refused, for the prompt to show.
	/// </summary>
	/// <param name="check">What was refused.</param>
	/// <returns>The first, or null when nothing was.</returns>
	protected static string? FirstError(OptionsCheck check)
	{
		ArgumentNullException.ThrowIfNull(check);

		return check.HasErrors ? check.Errors.Values.First() : null;
	}

	/// <summary>
	/// Tells the button that does it whether it can, after something it depends on changed.
	/// </summary>
	protected void RefreshCanConfirm()
	{
		this.ConfirmCommand.NotifyCanExecuteChanged();
	}

	/// <summary>
	/// Does what the prompt asks, and closes it if that worked; else says why not.
	/// </summary>
	/// <param name="cancellationToken">Cancels it.</param>
	/// <returns>A task that completes once it is done, or has failed.</returns>
	[RelayCommand(CanExecute = nameof(CanConfirm))]
	private async Task ConfirmAsync(CancellationToken cancellationToken)
	{
		this.IsBusy = true;
		this.Error = null;

		try
		{
			string? error = await this.ConfirmCoreAsync(cancellationToken);

			if (error == null)
			{
				this.close();
			}
			else
			{
				this.Error = error;
			}
		}
		finally
		{
			this.IsBusy = false;
		}
	}

	/// <summary>
	/// Closes the prompt without doing anything.
	/// </summary>
	[RelayCommand]
	private void Cancel()
	{
		this.close();
	}
}
