namespace Latiprimere.CloudPrinting.Server.Storage;

/// <summary>
/// Reads a document encrypted, counting it as it goes. The document's own stream stays the caller's to dispose.
/// </summary>
internal sealed class EncryptingStream : BlockReadStream
{
	private readonly Stream document;       // The document
	private readonly DocumentCipher cipher; // Its key
	private readonly long maxBytes;         // The most it can hold
	private readonly byte[] block;          // The block being encrypted

	/// <summary>
	/// Initialises a new instance of the <see cref="EncryptingStream"/> class.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="key">Its key.</param>
	/// <param name="maxBytes">The most it can hold.</param>
	internal EncryptingStream(Stream document, byte[] key, long maxBytes)
		: base(DocumentCipher.EncryptedBlockBytes)
	{
		this.document = document;
		this.cipher = new DocumentCipher(key);
		this.maxBytes = maxBytes;
		this.block = new byte[DocumentCipher.BlockBytes];
	}

	/// <summary>
	/// Gets how much of the document has been read.
	/// </summary>
	internal long DocumentBytes { get; private set; }

	/// <inheritdoc/>
	protected override async ValueTask<(int Length, bool IsLast)> MakeBlockAsync(byte[] output, CancellationToken cancellationToken)
	{
		int read = await this.document.ReadAtLeastAsync(this.block, this.block.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
		this.DocumentBytes += read;

		if (this.DocumentBytes > this.maxBytes)
		{
			throw new DocumentTooLargeException();
		}

		bool isLast = read < this.block.Length;

		return (this.cipher.Encrypt(this.block.AsSpan(0, read), output, isLast), isLast);
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.cipher.Dispose();
		}

		base.Dispose(disposing);
	}
}
