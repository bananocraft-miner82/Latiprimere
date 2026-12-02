using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// A page of the main window, with a tab of its own.
/// </summary>
/// <remarks>
/// A page is active while its tab is open. It gets a cancellation token each time it opens, cancelled when it closes,
/// so the work it starts, such as following a printer's status, stops when the user leaves it.
/// </remarks>
internal abstract class PageViewModel : ObservableObject, IDisposable
{
	private CancellationTokenSource? activeCancellation; // Cancelled when the page closes; null while it's closed

	/// <summary>
	/// Initialises a new instance of the <see cref="PageViewModel"/> class.
	/// </summary>
	/// <param name="title">The page's tab.</param>
	/// <param name="description">What the page shows.</param>
	protected PageViewModel(string title, string description)
	{
		this.Title = title;
		this.Description = description;
	}

	/// <summary>Gets the page's tab.</summary>
	public string Title { get; }

	/// <summary>Gets what the page shows.</summary>
	public string Description { get; }

	/// <summary>Gets a value indicating whether the page's tab is open.</summary>
	public bool IsActive
	{
		get
		{
			return this.activeCancellation != null;
		}
	}

	/// <summary>
	/// Gets the token cancelled when the page closes, or a cancelled token while it is closed.
	/// </summary>
	public CancellationToken ActiveToken
	{
		get
		{
			return this.activeCancellation?.Token ?? new CancellationToken(canceled: true);
		}
	}

	/// <summary>
	/// Opens the page, cancelling anything left from the last time it was open.
	/// </summary>
	public void Activate()
	{
		this.CancelActiveWork();
		this.activeCancellation = new CancellationTokenSource();
		this.OnPropertyChanged(nameof(this.IsActive));
		this.OnActivated(this.activeCancellation.Token);
	}

	/// <summary>
	/// Closes the page, cancelling what it started while open.
	/// </summary>
	public void Deactivate()
	{
		if (this.activeCancellation == null)
		{
			return;
		}

		this.CancelActiveWork();
		this.OnPropertyChanged(nameof(this.IsActive));
		this.OnDeactivated();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.CancelActiveWork();
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// Called when the page opens, to start what it shows.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	protected virtual void OnActivated(CancellationToken cancellationToken)
	{
	}

	/// <summary>
	/// Called when the page closes, after what it started was cancelled.
	/// </summary>
	protected virtual void OnDeactivated()
	{
	}

	/// <summary>
	/// Cancels and lets go of the token given when the page last opened.
	/// </summary>
	private void CancelActiveWork()
	{
		CancellationTokenSource? cancellation = this.activeCancellation;

		this.activeCancellation = null;

		if (cancellation != null)
		{
			cancellation.Cancel();
			cancellation.Dispose();
		}
	}
}
