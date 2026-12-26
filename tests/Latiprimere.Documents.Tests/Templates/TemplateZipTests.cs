using System.Buffers.Binary;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// ZIPs whose end records say one thing to the entry count made before unpacking and another to
/// <see cref="System.IO.Compression.ZipArchive"/> (ADR 0079, amendment of 2026-12-12): each is refused from its
/// records, before any entry is read, as an honest ZIP of as many entries is.
/// </summary>
public sealed class TemplateZipTests
{
	private const int Entries = 5_000;

	[Theory]
	[InlineData(ZipTrick.None)]
	[InlineData(ZipTrick.EntryCountInZip64)]
	[InlineData(ZipTrick.DiskNumberInZip64)]
	[InlineData(ZipTrick.OffsetInZip64)]
	public void GivenAZipOfManyEntriesWhenLoadedThenItIsRefusedBeforeItsEntriesAreRead(ZipTrick trick)
	{
		// Arrange
		byte[] file = TemplateZipTests.CentralDirectoryOnly(TemplateZipTests.Entries, trick);

		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => DocumentTemplate.Load(new MemoryStream(file)));

		// Assert — the message of the count from the records, not of the one ZipArchive makes after reading them all
		Assert.Contains("more than 1000 files", exception.Message.Replace(",", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAZipWhoseRecordsDeclareFewEntriesWhenItHasManyThenItIsRefusedBeforeTheyAreRead()
	{
		// Arrange — the Zip64 record says 10 entries, and its central directory has 5,000
		byte[] file = TemplateZipTests.CentralDirectoryOnly(TemplateZipTests.Entries, ZipTrick.EntryCountInZip64, declared: 10);

		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => DocumentTemplate.Load(new MemoryStream(file)));

		// Assert
		Assert.Contains("more than 1000 files", exception.Message.Replace(",", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
	}

	/// <summary>
	/// Makes a ZIP of only a central directory of entries named <c>a</c>, with an end record that sends
	/// <see cref="System.IO.Compression.ZipArchive"/> to a Zip64 record, in one of the ways it takes, while the end
	/// record's own offset points at that record rather than at the central directory.
	/// </summary>
	/// <param name="count">The headers in the central directory.</param>
	/// <param name="trick">Which of the end record's fields sends ZipArchive to the Zip64 record.</param>
	/// <param name="declared">The entries the records say there are, or <see langword="null"/> for
	/// <paramref name="count"/>.</param>
	/// <returns>The file.</returns>
	private static byte[] CentralDirectoryOnly(int count, ZipTrick trick, int? declared = null)
	{
		using MemoryStream stream = new MemoryStream();
		byte[] header = new byte[47];

		for (int index = 0; index < count; index++)
		{
			Array.Clear(header);
			BinaryPrimitives.WriteUInt32LittleEndian(header, 0x02014b50);
			BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(4), 20);
			BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(6), 20);
			BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(28), 1);
			header[46] = (byte)'a';
			stream.Write(header);
		}

		long size = stream.Length;
		long zip64 = stream.Length;
		ulong said = (ulong)(declared ?? count);

		if (trick != ZipTrick.None)
		{
			byte[] record = new byte[56];
			BinaryPrimitives.WriteUInt32LittleEndian(record, 0x06064b50);
			BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(4), 44);
			BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(12), 45);
			BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(14), 45);
			BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(24), said);
			BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(32), said);
			BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(40), (ulong)size);
			BinaryPrimitives.WriteUInt64LittleEndian(record.AsSpan(48), 0);
			stream.Write(record);

			byte[] locator = new byte[20];
			BinaryPrimitives.WriteUInt32LittleEndian(locator, 0x07064b50);
			BinaryPrimitives.WriteUInt64LittleEndian(locator.AsSpan(8), (ulong)zip64);
			BinaryPrimitives.WriteUInt32LittleEndian(locator.AsSpan(16), 1);
			stream.Write(locator);
		}

		byte[] end = new byte[22];
		ushort shortCount = trick == ZipTrick.EntryCountInZip64 ? ushort.MaxValue : (ushort)Math.Min((long)said, ushort.MaxValue - 1);
		ushort disk = trick == ZipTrick.DiskNumberInZip64 ? ushort.MaxValue : (ushort)0;
		BinaryPrimitives.WriteUInt32LittleEndian(end, 0x06054b50);
		BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(4), disk);
		BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(6), disk);
		BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(8), shortCount);
		BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(10), shortCount);
		BinaryPrimitives.WriteUInt32LittleEndian(end.AsSpan(12), (uint)size);
		BinaryPrimitives.WriteUInt32LittleEndian(end.AsSpan(16), trick switch
		{
			ZipTrick.None          => 0,
			ZipTrick.OffsetInZip64 => uint.MaxValue,
			_                      => (uint)zip64,
		});
		stream.Write(end);

		return stream.ToArray();
	}

	/// <summary>
	/// Which of the end record's fields sends ZipArchive to the Zip64 record.
	/// </summary>
	public enum ZipTrick
	{
		/// <summary>None: an honest ZIP.</summary>
		None,

		/// <summary>The entry count, 0xFFFF.</summary>
		EntryCountInZip64,

		/// <summary>The disk number, 0xFFFF.</summary>
		DiskNumberInZip64,

		/// <summary>The offset, 0xFFFFFFFF, the one case the count already followed.</summary>
		OffsetInZip64,
	}
}
