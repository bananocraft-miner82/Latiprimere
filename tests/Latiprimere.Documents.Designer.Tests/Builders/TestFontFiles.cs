using System.Buffers.Binary;
using Latiprimere.Documents.Designer.Fonts;

namespace Latiprimere.Documents.Designer.Tests.Builders;

/// <summary>
/// The fonts the tests use, beside them: Noto Sans's regular and bold, and a subset of Noto Sans SC.
/// </summary>
internal static class TestFontFiles
{
	/// <summary>Noto Sans's regular face's file.</summary>
	public static readonly string Regular = Path.Combine(AppContext.BaseDirectory, "Files", "NotoSans-Regular.ttf");

	/// <summary>Noto Sans's bold face's file.</summary>
	public static readonly string Bold = Path.Combine(AppContext.BaseDirectory, "Files", "NotoSans-Bold.ttf");

	/// <summary>Noto Sans SC's subset's file.</summary>
	public static readonly string Chinese = Path.Combine(AppContext.BaseDirectory, "Files", "NotoSansSC-Subset.otf");

	/// <summary>
	/// Gives Noto Sans as the computer's font list would find it.
	/// </summary>
	/// <returns>The family.</returns>
	public static FoundFamily NotoSans()
	{
		return new FoundFamily("Noto Sans", [new FoundFace(TestFontFiles.Regular, 0, "Noto Sans", false, false, 400, null), new FoundFace(TestFontFiles.Bold, 0, "Noto Sans", true, false, 700, null)]);
	}

	/// <summary>
	/// Gives Noto Sans SC as the computer's font list would find it.
	/// </summary>
	/// <returns>The family.</returns>
	public static FoundFamily NotoSansSC()
	{
		return new FoundFamily("Noto Sans SC", [new FoundFace(TestFontFiles.Chinese, 0, "Noto Sans SC", false, false, 400, null)]);
	}

	/// <summary>
	/// Gives a family whose licence forbids embedding, as the computer's font list would find it.
	/// </summary>
	/// <returns>The family.</returns>
	public static FoundFamily Forbidden()
	{
		return new FoundFamily("Forbidden Sans", [new FoundFace(TestFontFiles.Regular, 0, "Forbidden Sans", false, false, 400, "its licence is 'restricted licence'")]);
	}

	/// <summary>
	/// Gives Noto Sans's regular face with its OS/2 table's embedding permissions set to restricted.
	/// </summary>
	/// <returns>The file's bytes.</returns>
	public static byte[] RestrictedRegular()
	{
		byte[] data = File.ReadAllBytes(TestFontFiles.Regular);
		int tables = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));

		for (int record = 0; record < tables; record++)
		{
			int at = 12 + (record * 16);

			if (data.AsSpan(at, 4).SequenceEqual("OS/2"u8))
			{
				int offset = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at + 8));
				BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(offset + 8), 0x0002);

				return data;
			}
		}

		throw new InvalidOperationException("No OS/2 table");
	}
}
