namespace Latiprimere.Dialogs.Avalonia.Sources;

/// <summary>
/// A <see cref="PrintSource"/>'s document while it is being read.
/// </summary>
internal sealed class OpenedDocument : IAsyncDisposable
{
	/// <summary>What to do once it has been read; <see langword="null"/> after that is done.</summary>
	private Func<ValueTask>? close;

	/// <summary>
	/// Initialises a new instance of the <see cref="OpenedDocument"/> class.
	/// </summary>
	/// <param name="content">The document.</param>
	/// <param name="close">What to do once it has been read, such as disposing its stream.</param>
	public OpenedDocument(PrintContent content, Func<ValueTask> close)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(close);

		this.Content = content;
		this.close = close;
	}

	/// <summary>Gets the document.</summary>
	public PrintContent Content { get; }

	/// <inheritdoc/>
	public ValueTask DisposeAsync()
	{
		return Interlocked.Exchange(ref this.close, null)?.Invoke() ?? ValueTask.CompletedTask;
	}
}
