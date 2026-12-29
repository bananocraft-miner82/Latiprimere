namespace Latiprimere.CloudPrinting.Server.Storage;

/// <summary>
/// Reads an encrypted document as it was, and disposes the encrypted one's stream. Reading one that was changed fails.
/// </summary>
internal sealed class DecryptingStream : BlockReadStream
{
	private readonly Stream encrypted;      // The encrypted document
	private readonly DocumentCipher cipher; // Its key
	private readonly byte[] block;          // The block being decrypted

	/// <summary>
	/// Initialises a new instance of the <see cref="DecryptingStream"/> class.
	/// </summary>
	/// <param name="encrypted">The encrypted document.</param>
	/// <param name="key">Its key.</param>
	internal DecryptingStream(Stream encrypted, byte[] key)
		: base(DocumentCipher.BlockBytes)
	{
		this.encrypted = encrypted;
		this.cipher = new DocumentCipher(key);
		this.block = new byte[DocumentCipher.EncryptedBlockBytes];
	}

	/// <inheritdoc/>
	protected override async ValueTask<(int Length, bool IsLast)> MakeBlockAsync(byte[] output, CancellationToken cancellationToken)
	{
		int read = await this.encrypted.ReadAtLeastAsync(this.block, this.block.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
		bool isLast = read < this.block.Length;

		return (this.cipher.Decrypt(this.block.AsSpan(0, read), output, isLast), isLast);
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.cipher.Dispose();
			this.encrypted.Dispose();
		}

		base.Dispose(disposing);
	}
}
