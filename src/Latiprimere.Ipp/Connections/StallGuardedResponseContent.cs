using System.Net;

namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Wraps an answer's body so an <see cref="IppStallWatch"/> times each read of it. The answer's headers end the wait
/// <see cref="IppStallGuardHandler"/> times, but its body is read afterwards; without this, a printer that sends the
/// headers and then nothing would hold the request forever, as Print-Job has no response timeout.
/// </summary>
/// <remarks>
/// The body is read as it arrives, through <see cref="StallGuardedReadStream"/>, never gathered here first. This
/// content owns the watch, which lives as long as the answer, and is disposed with it.
/// </remarks>
internal sealed class StallGuardedResponseContent : HttpContent
{
	private readonly HttpContent inner;   // The answer's body, owned and disposed with this content
	private readonly IppStallWatch watch; // Times the reads; owned and disposed with this content

	/// <summary>
	/// Initialises a new instance of the <see cref="StallGuardedResponseContent"/> class, with the body's headers.
	/// </summary>
	/// <param name="inner">The answer's body. This content owns it.</param>
	/// <param name="watch">The watch that times the reads. This content owns it.</param>
	/// <exception cref="ArgumentNullException"><paramref name="inner"/> or <paramref name="watch"/> is
	/// <see langword="null"/>.</exception>
	public StallGuardedResponseContent(HttpContent inner, IppStallWatch watch)
	{
		ArgumentNullException.ThrowIfNull(inner);
		ArgumentNullException.ThrowIfNull(watch);

		this.inner = inner;
		this.watch = watch;

		// Content-Type and the rest; the length, when the body gives it, comes from TryComputeLength
		foreach (KeyValuePair<string, IEnumerable<string>> header in inner.Headers)
		{
			this.Headers.TryAddWithoutValidation(header.Key, header.Value);
		}
	}

	/// <inheritdoc/>
	protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
	{
		return this.SerializeToStreamAsync(stream, context, CancellationToken.None);
	}

	/// <inheritdoc/>
	/// <exception cref="IppTransferStalledException">A read of the body took longer than the stall timeout.</exception>
	protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
	{
		Stream body = await this.CreateContentReadStreamAsync(cancellationToken).ConfigureAwait(false);

		await using (body.ConfigureAwait(false))
		{
			await body.CopyToAsync(stream, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <inheritdoc/>
	protected override Task<Stream> CreateContentReadStreamAsync()
	{
		return this.CreateContentReadStreamAsync(CancellationToken.None);
	}

	/// <inheritdoc/>
	protected override async Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
	{
		// Overridden, as HttpContent's own would gather the whole body here, without the reader's token
		Stream body = await this.inner.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

		return new StallGuardedReadStream(body, this.watch);
	}

	/// <inheritdoc/>
	protected override bool TryComputeLength(out long length)
	{
		long? innerLength = this.inner.Headers.ContentLength;
		length = innerLength ?? 0;

		return innerLength is not null;
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.inner.Dispose();
			this.watch.Dispose();
		}

		base.Dispose(disposing);
	}
}
