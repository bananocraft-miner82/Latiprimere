using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;

namespace Latiprimere.Dialogs.Avalonia.Sources;

/// <summary>
/// One document read several times, by one reader at a time: a preview may still be reading it when it is printed.
/// </summary>
[SuppressMessage
(
	"Reliability",
	"CA1001:Types that own disposable fields should be disposable",
	Justification = "A SemaphoreSlim needs disposing only when its AvailableWaitHandle is used, and a source has no end the app would tell it of."
)]
internal sealed class SharedDocument
{
	/// <summary>How much of a stream that can't seek is read at a time, in bytes.</summary>
	private const int CopyBufferSize = 81920;

	/// <summary>The document, on the app's stream.</summary>
	private readonly PrintContent content;

	/// <summary>Where the document starts in a stream that can seek.</summary>
	private readonly long start;

	/// <summary>Lets one reader at a time use the app's stream.</summary>
	private readonly SemaphoreSlim turn = new SemaphoreSlim(1, 1);

	/// <summary>What has been read of a stream that can't seek.</summary>
	private readonly MemoryStream copy = new MemoryStream();

	/// <summary>Whether <see cref="copy"/> is the whole document.</summary>
	private bool isCopied;

	/// <summary>What kept a stream that can't seek from being read, which is part read since; or <see langword="null"/>.</summary>
	private ExceptionDispatchInfo? failure;

	/// <summary>
	/// Initialises a new instance of the <see cref="SharedDocument"/> class.
	/// </summary>
	/// <param name="content">The document, from its stream's position now.</param>
	public SharedDocument(PrintContent content)
	{
		ArgumentNullException.ThrowIfNull(content);

		this.content = content;
		this.start = content.Content.CanSeek ? content.Content.Position : 0;
	}

	/// <summary>
	/// Opens the document from its start, once no one else is reading it.
	/// </summary>
	/// <param name="cancellationToken">Cancels waiting, and stops reading a stream that can't seek: the next reader goes on
	/// from there.</param>
	/// <returns>The document.</returns>
	public async Task<OpenedDocument> OpenAsync(CancellationToken cancellationToken)
	{
		if (!this.content.Content.CanSeek)
		{
			await this.CopyAsync(cancellationToken).ConfigureAwait(false);
			MemoryStream stream = new MemoryStream(this.copy.GetBuffer(), 0, (int)this.copy.Length, writable: false);

			return new OpenedDocument
			(
				PrintContents.Create(this.content.Format, stream, this.content.TextEncoding, this.content.Password),
				stream.DisposeAsync
			);
		}

		await this.turn.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			this.content.Content.Position = this.start;
		}
		catch
		{
			this.turn.Release();

			throw;
		}

		// Disposing it lets the next reader have the app's stream
		BorrowedStream borrowed = new BorrowedStream(this.content.Content, () => this.turn.Release());

		return new OpenedDocument
		(
			PrintContents.Create(this.content.Format, borrowed, this.content.TextEncoding, this.content.Password),
			borrowed.DisposeAsync
		);
	}

	/// <summary>
	/// Reads the document into memory, or what is left of it.
	/// </summary>
	/// <param name="cancellationToken">Stops it, once a read under way has ended.</param>
	/// <returns>A task that completes once all of it is there.</returns>
	private async Task CopyAsync(CancellationToken cancellationToken)
	{
		await this.turn.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			this.failure?.Throw();

			if (!this.isCopied)
			{
				await Task.Run(() => this.CopyRestAsync(cancellationToken), CancellationToken.None).ConfigureAwait(false);
			}
		}
		finally
		{
			this.turn.Release();
		}
	}

	/// <summary>
	/// Reads the app's stream from where the last reader stopped, to its end.
	/// </summary>
	/// <param name="cancellationToken">Stops it between two reads, so none of the document is lost.</param>
	/// <returns>A task that completes once all of it is there.</returns>
	private async Task CopyRestAsync(CancellationToken cancellationToken)
	{
		byte[] buffer = new byte[SharedDocument.CopyBufferSize];

		while (!this.isCopied)
		{
			cancellationToken.ThrowIfCancellationRequested();

			try
			{
				int count = await this.content.Content.ReadAsync(buffer, CancellationToken.None).ConfigureAwait(false);
				this.copy.Write(buffer, 0, count);
				this.isCopied = count == 0;
			}
			catch (Exception exception)
			{
				// What this read would have given may be gone, so going on could leave a hole in the document
				this.failure = ExceptionDispatchInfo.Capture(exception);

				throw;
			}
		}
	}
}
