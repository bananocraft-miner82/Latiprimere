using Latiprimere.Documents.Tests.Fonts;
using Xunit;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Font faces read from files, streams and bytes (ADR 0089, D8): checked when made, refused when their licence
/// forbids embedding (D2), and equal by their files' contents.
/// </summary>
public sealed class FontFaceTests
{
	private static readonly string NotoSansPath = Path.Combine(AppContext.BaseDirectory, "Fonts", "Files", "NotoSans-Regular.ttf");

	[Fact]
	public void GivenAFontFileWhenReadFromAFileAStreamAndBytesThenEachIsTheSameFace()
	{
		// Arrange
		byte[] bytes = File.ReadAllBytes(FontFaceTests.NotoSansPath);
		using MemoryStream stream = new MemoryStream(bytes);

		// Act
		FontFace fromFile = FontFace.FromFile(FontFaceTests.NotoSansPath);
		FontFace fromStream = FontFace.FromStream(stream);
		FontFace fromBytes = FontFace.FromBytes(bytes);

		// Assert — the stream left open, as PrintContent leaves its own
		Assert.Equal("Noto Sans Regular", fromFile.Name);
		Assert.Equal("Noto Sans Regular", fromFile.ToString());
		Assert.Equal(0, fromFile.Index);
		Assert.Equal(fromFile, fromStream);
		Assert.Equal(fromFile, fromBytes);
		Assert.True(fromFile == fromBytes);
		Assert.Equal(fromFile.GetHashCode(), fromBytes.GetHashCode());
		Assert.True(stream.CanRead);
	}

	[Fact]
	public async Task GivenAStreamWhenReadWithoutBlockingThenItIsTheSameFaceAndTheStreamIsLeftOpen()
	{
		// Arrange
		byte[] bytes = File.ReadAllBytes(FontFaceTests.NotoSansPath);
		using MemoryStream stream = new MemoryStream(bytes);

		// Act
		FontFace face = await FontFace.FromStreamAsync(stream, cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(TestFonts.NotoSansFace, face);
		Assert.True(stream.CanRead);
	}

	[Fact]
	public async Task GivenAStreamTooLargeOrACancelledTokenWhenReadWithoutBlockingThenItIsRefused()
	{
		// Arrange
		using EndlessStream large = new EndlessStream(100 * 1024 * 1024);
		using MemoryStream font = new MemoryStream(File.ReadAllBytes(FontFaceTests.NotoSansPath));
		using CancellationTokenSource cancelled = new CancellationTokenSource();
		await cancelled.CancelAsync();

		// Act and Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => FontFace.FromStreamAsync(large, cancellationToken: TestContext.Current.CancellationToken));
		Assert.Contains("larger than the most a font may be", exception.Message, StringComparison.Ordinal);
		Assert.Equal("stream", exception.ParamName);
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => FontFace.FromStreamAsync(font, cancellationToken: cancelled.Token));
		await Assert.ThrowsAsync<ArgumentNullException>(() => FontFace.FromStreamAsync(null!, cancellationToken: TestContext.Current.CancellationToken));
	}

	[Fact]
	public void GivenAStreamPartWayThroughWhenReadThenTheFontIsReadFromItsPosition()
	{
		// Arrange
		byte[] font = File.ReadAllBytes(FontFaceTests.NotoSansPath);
		using MemoryStream stream = new MemoryStream([1, 2, 3, .. font]);
		stream.Position = 3;

		// Act
		FontFace face = FontFace.FromStream(stream);

		// Assert
		Assert.Equal("Noto Sans Regular", face.Name);
	}

	[Fact]
	public void GivenACollectionWhenEachFaceIsReadThenTheyDifferByNumber()
	{
		// Arrange
		TestFontBuilder first = new TestFontBuilder();
		first.Names[4] = "First";
		TestFontBuilder second = new TestFontBuilder();
		second.Names[4] = "Second";
		byte[] collection = TestFontBuilder.BuildCollection(first, second);

		// Act
		FontFace zero = FontFace.FromBytes(collection);
		FontFace one = FontFace.FromBytes(collection, 1);

		// Assert
		Assert.Equal("First", zero.Name);
		Assert.Equal("Second", one.Name);
		Assert.Equal(1, one.Index);
		Assert.NotEqual(zero, one);
		Assert.Throws<ArgumentOutOfRangeException>(() => FontFace.FromBytes(collection, 2));
	}

	[Theory]
	[InlineData(0x0002, "restricted licence")]
	[InlineData(0x0200, "only its bitmaps")]
	public void GivenAFontWhoseLicenceForbidsEmbeddingWhenReadThenItIsRefusedNamingItAndWhy(int fsType, string why)
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { FsType = (ushort)fsType };
		builder.Names[4] = "Forbidden Sans";

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => FontFace.FromBytes(builder.Build()));

		// Assert
		Assert.Contains("Forbidden Sans", exception.Message, StringComparison.Ordinal);
		Assert.Contains(why, exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(0x0000)]
	[InlineData(0x0004)]
	[InlineData(0x0008)]
	[InlineData(0x0100)]
	public void GivenAFontWhoseLicenceAllowsEmbeddingWhenReadThenItIsAccepted(int fsType)
	{
		// Arrange — installable, preview and print, editable, and no subsetting, which is embedded whole
		TestFontBuilder builder = new TestFontBuilder { FsType = (ushort)fsType };

		// Act
		FontFace face = FontFace.FromBytes(builder.Build());

		// Assert
		Assert.Equal(fsType == 0x0100, face.Font.Embedding.NoSubsetting);
	}

	[Fact]
	public void GivenBytesThatArentAFontWhenReadFromAStreamThenTheMessageSaysWhereTheyCameFrom()
	{
		// Arrange
		using MemoryStream stream = new MemoryStream("not a font, not at all"u8.ToArray());

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => FontFace.FromStream(stream));

		// Assert
		Assert.Contains("from a stream", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAStreamLargerThanAFontMayBeWhenReadThenItIsRefusedWithoutReadingItAll()
	{
		// Arrange — 100 MB, never held whole
		using EndlessStream stream = new EndlessStream(100 * 1024 * 1024);

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => FontFace.FromStream(stream));

		// Assert
		Assert.Contains("larger than the most a font may be", exception.Message, StringComparison.Ordinal);
		Assert.True(stream.Position < stream.Length);
	}

	[Fact]
	public void GivenTwoFilesWhenReadThenTheirFacesDiffer()
	{
		// Act and Assert
		Assert.NotEqual(TestFonts.NotoSansFace, TestFonts.NotoSansBoldFace);
		Assert.True(TestFonts.NotoSansFace != TestFonts.NotoSansBoldFace);
		Assert.False(TestFonts.NotoSansFace.Equals(null));
	}

	[Fact]
	public void GivenAMissingFileWhenReadThenFileNotFoundExceptionIsThrown()
	{
		// Act and Assert
		Assert.Throws<FileNotFoundException>(() => FontFace.FromFile(Path.Combine(AppContext.BaseDirectory, "no such font.ttf")));
		Assert.Throws<ArgumentNullException>(() => FontFace.FromFile(null!));
		Assert.Throws<ArgumentNullException>(() => FontFace.FromStream(null!));
	}

	/// <summary>
	/// A stream of zeros of a length, read without being held.
	/// </summary>
	/// <param name="length">Its length.</param>
	private sealed class EndlessStream(long length) : Stream
	{
		private long position; // Where reading has got to

		/// <inheritdoc/>
		public override bool CanRead
		{
			get
			{
				return true;
			}
		}

		/// <inheritdoc/>
		public override bool CanSeek
		{
			get
			{
				return false;
			}
		}

		/// <inheritdoc/>
		public override bool CanWrite
		{
			get
			{
				return false;
			}
		}

		/// <inheritdoc/>
		public override long Length
		{
			get
			{
				return length;
			}
		}

		/// <inheritdoc/>
		public override long Position
		{
			get
			{
				return this.position;
			}

			set
			{
				throw new NotSupportedException();
			}
		}

		/// <inheritdoc/>
		public override int Read(byte[] buffer, int offset, int count)
		{
			int read = (int)Math.Min(count, length - this.position);
			Array.Clear(buffer, offset, read);
			this.position += read;

			return read;
		}

		/// <inheritdoc/>
		public override void Flush()
		{
		}

		/// <inheritdoc/>
		public override long Seek(long offset, SeekOrigin origin)
		{
			throw new NotSupportedException();
		}

		/// <inheritdoc/>
		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}

		/// <inheritdoc/>
		public override void Write(byte[] buffer, int offset, int count)
		{
			throw new NotSupportedException();
		}
	}
}
