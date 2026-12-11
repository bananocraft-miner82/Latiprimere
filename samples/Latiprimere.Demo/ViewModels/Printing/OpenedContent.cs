namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// A document ready to print, with the stream it reads, which is disposed once the job has been submitted, as
/// <see cref="PrintContent"/> asks.
/// </summary>
internal sealed class OpenedContent : IDisposable
{
	private readonly Stream? stream; // The stream the content reads, or null for typed text

	/// <summary>
	/// Initialises a new instance of the <see cref="OpenedContent"/> class.
	/// </summary>
	/// <param name="content">The content.</param>
	/// <param name="stream">The stream it reads, or null.</param>
	public OpenedContent(PrintContent content, Stream? stream)
	{
		ArgumentNullException.ThrowIfNull(content);

		this.Content = content;
		this.stream = stream;
	}

	/// <summary>Gets the content.</summary>
	public PrintContent Content { get; }

	/// <inheritdoc/>
	public void Dispose()
	{
		this.stream?.Dispose();
	}
}
