using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Presentation;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// Something shown only while open, such as a page or a printer's tab, which starts its work when opened and stops it
/// when closed.
/// </summary>
/// <remarks>
/// Each time it opens it gets a cancellation token, cancelled when it closes, and its <see cref="OnActivatedAsync"/>
/// runs. Work that ends because it closed ends quietly; anything else that goes wrong is shown as its
/// <see cref="Error"/>.
/// </remarks>
internal abstract partial class ActivatableViewModel : ObservableObject, IDisposable
{
	private CancellationTokenSource? activeCancellation; // Cancelled when it closes; null while it's closed

	/// <summary>Gets a value indicating whether it is open.</summary>
	public bool IsActive
	{
		get
		{
			return this.activeCancellation != null;
		}
	}

	/// <summary>
	/// Gets the token cancelled when it closes, or a cancelled token while it is closed.
	/// </summary>
	public CancellationToken ActiveToken
	{
		get
		{
			return this.activeCancellation?.Token ?? new CancellationToken(canceled: true);
		}
	}

	/// <summary>Gets the work started when it last opened, which the tests wait for.</summary>
	public Task ActivationTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets or sets what went wrong in that work, or null.</summary>
	[ObservableProperty]
	public partial ErrorInfo? Error { get; set; }

	/// <summary>
	/// Opens it, cancelling anything left from the last time it was open, and starts its work.
	/// </summary>
	public void Activate()
	{
		this.CancelActiveWork();
		this.activeCancellation = new CancellationTokenSource();
		this.OnPropertyChanged(nameof(this.IsActive));
		this.ActivationTask = this.RunActivationAsync(this.activeCancellation.Token);
	}

	/// <summary>
	/// Closes it, cancelling what it started while open.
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
		this.Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// Called each time it opens, to start what it shows.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when it closes.</param>
	/// <returns>The work, which may go on until it closes.</returns>
	protected virtual Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		return Task.CompletedTask;
	}

	/// <summary>
	/// Called when it closes, after what it started was cancelled.
	/// </summary>
	protected virtual void OnDeactivated()
	{
	}

	/// <summary>
	/// Stops its work, and lets go of what it holds.
	/// </summary>
	/// <param name="disposing">Whether called from <see cref="Dispose()"/>.</param>
	protected virtual void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.CancelActiveWork();
		}
	}

	/// <summary>
	/// Runs the work started when it opened: an end because it closed is quiet, and anything else is shown.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when it closes.</param>
	/// <returns>The work.</returns>
	private async Task RunActivationAsync(CancellationToken cancellationToken)
	{
		try
		{
			this.Error = null;
			await this.OnActivatedAsync(cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// Closed: nothing to show
		}
		catch (Exception exception)
		{
			// Nothing awaits this work, so anything it doesn't handle itself is shown rather than lost
			this.Error = ErrorPresenter.Describe(exception);
		}
	}

	/// <summary>
	/// Cancels and lets go of the token given when it last opened.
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
