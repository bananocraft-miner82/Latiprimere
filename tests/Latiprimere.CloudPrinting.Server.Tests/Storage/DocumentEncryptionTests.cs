using System.Security.Cryptography;
using Latiprimere.CloudPrinting.Server.Storage;
using Xunit;

namespace Latiprimere.CloudPrinting.Server.Tests.Storage;

/// <summary>
/// Tests for documents' encryption.
/// </summary>
public sealed class DocumentEncryptionTests
{
	private const int Block = DocumentCipher.BlockBytes;                 // A whole block
	private const int EncryptedBlock = DocumentCipher.EncryptedBlockBytes; // And encrypted

	private readonly byte[] key = RandomNumberGenerator.GetBytes(DocumentCipher.KeyBytes);

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(DocumentEncryptionTests.Block - 1)]
	[InlineData(DocumentEncryptionTests.Block)]
	[InlineData(DocumentEncryptionTests.Block + 1)]
	[InlineData((3 * DocumentEncryptionTests.Block) + 100)]
	public async Task GivenADocumentWhenEncryptedAndDecryptedThenItIsTheSame(int length)
	{
		// Arrange
		byte[] document = RandomNumberGenerator.GetBytes(length);

		// Act
		byte[] encrypted = await this.EncryptAsync(document);
		byte[] decrypted = await this.DecryptAsync(encrypted);

		// Assert
		Assert.Equal(document, decrypted);
		Assert.Equal(length + (((length / DocumentEncryptionTests.Block) + 1) * DocumentCipher.TagBytes), encrypted.Length);
	}

	[Theory]
	[InlineData("cut")]
	[InlineData("cut after a whole block")]
	[InlineData("swapped")]
	[InlineData("changed")]
	[InlineData("added to")]
	[InlineData("empty")]
	public async Task GivenAnEncryptedDocumentThatWasTamperedWithWhenDecryptedThenItFails(string how)
	{
		// Arrange
		byte[] encrypted = await this.EncryptAsync(RandomNumberGenerator.GetBytes((2 * DocumentEncryptionTests.Block) + 10));
		byte[] first = encrypted[..DocumentEncryptionTests.EncryptedBlock];
		byte[] second = encrypted[DocumentEncryptionTests.EncryptedBlock..(2 * DocumentEncryptionTests.EncryptedBlock)];
		byte[] last = encrypted[(2 * DocumentEncryptionTests.EncryptedBlock)..];

		byte[] tampered = how switch
		{
			"cut"                     => encrypted[..^3],
			"cut after a whole block" => [.. first, .. second],
			"swapped"                 => [.. second, .. first, .. last],
			"changed"                 => [(byte)(encrypted[0] ^ 1), .. encrypted[1..]],
			"added to"                => [.. encrypted, 1, 2, 3],
			_                         => []
		};

		// Act
		Task<byte[]> decrypting = this.DecryptAsync(tampered);

		// Assert
		await Assert.ThrowsAnyAsync<CryptographicException>(() => decrypting);
	}

	[Fact]
	public async Task GivenADocumentOverTheLimitWhenEncryptedThenItStops()
	{
		// Arrange
		using MemoryStream document = new MemoryStream(new byte[101]);
		using EncryptingStream encrypting = new EncryptingStream(document, this.key, maxBytes: 100);

		// Act, Assert
		await Assert.ThrowsAsync<DocumentTooLargeException>(() => encrypting.CopyToAsync(Stream.Null, TestContext.Current.CancellationToken));
	}

	private async Task<byte[]> EncryptAsync(byte[] document)
	{
		using MemoryStream source = new MemoryStream(document);
		using MemoryStream target = new MemoryStream();
		using EncryptingStream encrypting = new EncryptingStream(source, this.key, long.MaxValue);
		await encrypting.CopyToAsync(target, TestContext.Current.CancellationToken);
		Assert.Equal(document.Length, encrypting.DocumentBytes);

		return target.ToArray();
	}

	private async Task<byte[]> DecryptAsync(byte[] encrypted)
	{
		using MemoryStream target = new MemoryStream();
		using DecryptingStream decrypting = new DecryptingStream(new MemoryStream(encrypted), this.key);
		await decrypting.CopyToAsync(target, TestContext.Current.CancellationToken);

		return target.ToArray();
	}
}
