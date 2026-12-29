using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Latiprimere.CloudPrinting.Server.Storage;

/// <summary>
/// Encrypts and decrypts one document, in blocks, so a large one is never in memory whole.
/// </summary>
/// <remarks>
/// <para>AES-256-GCM. Each document has a random key of its own, kept with its job, which ASP.NET Core Data Protection
/// encrypts; Data Protection itself only takes what fits in memory.</para>
/// <para>Each block of 64 KB is followed by its tag. Its nonce is its place in the document, which is safe as a key is
/// used for one document, written once. Whether it is the last block is authenticated with it, so a document cut short,
/// added to or put in another order isn't accepted. The last block is always shorter than the others, and can be
/// empty.</para>
/// </remarks>
internal sealed class DocumentCipher : IDisposable
{
	/// <summary>
	/// The size of a document's key.
	/// </summary>
	internal const int KeyBytes = 32;

	/// <summary>
	/// The size of every block but the last, before it is encrypted.
	/// </summary>
	internal const int BlockBytes = 64 * 1024;

	/// <summary>
	/// The size of every block but the last, with its tag.
	/// </summary>
	internal const int EncryptedBlockBytes = DocumentCipher.BlockBytes + DocumentCipher.TagBytes;

	/// <summary>
	/// The size of a block's tag.
	/// </summary>
	internal const int TagBytes = 16;

	private const int NonceBytes = 12;

	private readonly AesGcm aes;   // The document's key
	private long nextBlock;        // The next block's place

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentCipher"/> class.
	/// </summary>
	/// <param name="key">The document's key.</param>
	internal DocumentCipher(byte[] key)
	{
		this.aes = new AesGcm(key, DocumentCipher.TagBytes);
	}

	/// <summary>
	/// Encrypts the next block.
	/// </summary>
	/// <param name="block">The block.</param>
	/// <param name="output">Where to put it and its tag.</param>
	/// <param name="isLast">Whether it is the last.</param>
	/// <returns>How much was put there.</returns>
	internal int Encrypt(ReadOnlySpan<byte> block, Span<byte> output, bool isLast)
	{
		Span<byte> nonce = stackalloc byte[DocumentCipher.NonceBytes];
		this.WriteNextNonce(nonce);
		this.aes.Encrypt(nonce, block, output[..block.Length], output.Slice(block.Length, DocumentCipher.TagBytes), [isLast ? (byte)1 : (byte)0]);

		return block.Length + DocumentCipher.TagBytes;
	}

	/// <summary>
	/// Decrypts the next block.
	/// </summary>
	/// <param name="block">The block and its tag.</param>
	/// <param name="output">Where to put it.</param>
	/// <param name="isLast">Whether it should be the last.</param>
	/// <returns>How much was put there.</returns>
	/// <exception cref="CryptographicException">It isn't what was encrypted.</exception>
	internal int Decrypt(ReadOnlySpan<byte> block, Span<byte> output, bool isLast)
	{
		int length = block.Length - DocumentCipher.TagBytes;

		if (length < 0)
		{
			throw new CryptographicException("The document has been cut short.");
		}

		Span<byte> nonce = stackalloc byte[DocumentCipher.NonceBytes];
		this.WriteNextNonce(nonce);
		this.aes.Decrypt(nonce, block[..length], block[length..], output[..length], [isLast ? (byte)1 : (byte)0]);

		return length;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.aes.Dispose();
	}

	/// <summary>
	/// Writes the next block's nonce.
	/// </summary>
	/// <param name="nonce">Where to write it.</param>
	private void WriteNextNonce(Span<byte> nonce)
	{
		nonce.Clear();
		BinaryPrimitives.WriteInt64BigEndian(nonce[4..], this.nextBlock++);
	}
}
