using Xunit;

namespace Latiprimere.Common.Tests.Jobs;

/// <summary>
/// Raw documents read one after another as one stream, for one upload or one spooler job (ADR 0087).
/// </summary>
public sealed class ConcatenatedStreamTests
{
	[Fact]
	public void GivenThreeStreamsWhenReadToTheEndThenTheirBytesComeInOrder()
	{
		// Arrange
		using ConcatenatedStream stream = new ConcatenatedStream([new MemoryStream([1, 2]), new MemoryStream([]), new MemoryStream([3, 4, 5])]);
		using MemoryStream read = new MemoryStream();

		// Act
		stream.CopyTo(read, bufferSize: 2);

		// Assert
		Assert.Equal([1, 2, 3, 4, 5], read.ToArray());
	}

	[Fact]
	public async Task GivenThreeStreamsWhenReadAsynchronouslyThenTheirBytesComeInOrder()
	{
		// Arrange
		using ConcatenatedStream stream = new ConcatenatedStream([new MemoryStream([1, 2]), new MemoryStream([3]), new MemoryStream([4, 5])]);
		using MemoryStream read = new MemoryStream();

		// Act
		await stream.CopyToAsync(read, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([1, 2, 3, 4, 5], read.ToArray());
	}

	[Fact]
	public void GivenAStreamPartReadWhenJoinedThenItIsReadFromWhereItWas()
	{
		// Arrange
		MemoryStream first = new MemoryStream([9, 1, 2]) { Position = 1 };
		using ConcatenatedStream stream = new ConcatenatedStream([first, new MemoryStream([3])]);
		using MemoryStream read = new MemoryStream();

		// Act
		stream.CopyTo(read);

		// Assert
		Assert.Equal([1, 2, 3], read.ToArray());
		Assert.Equal(3, stream.Length);
	}

	[Fact]
	public void GivenSeekableStreamsWhenRewoundThenEveryByteIsReadAgain()
	{
		// Arrange: as a retry or each copy of a raw job does
		MemoryStream first = new MemoryStream([9, 1, 2]) { Position = 1 };
		using ConcatenatedStream stream = new ConcatenatedStream([first, new MemoryStream([3, 4])]);
		stream.CopyTo(Stream.Null);

		// Act
		stream.Position = 0;
		using MemoryStream read = new MemoryStream();
		stream.CopyTo(read);

		// Assert
		Assert.True(stream.CanSeek);
		Assert.Equal([1, 2, 3, 4], read.ToArray());
	}

	[Fact]
	public void GivenSeekableStreamsWhenPositionedInTheSecondThenReadingStartsThere()
	{
		// Arrange
		using ConcatenatedStream stream = new ConcatenatedStream([new MemoryStream([1, 2]), new MemoryStream([3, 4, 5])]);

		// Act
		stream.Position = 3;
		int value = stream.ReadByte();

		// Assert
		Assert.Equal(4, value);
		Assert.Equal(4, stream.Position);
	}

	[Fact]
	public void GivenAStreamThatCantSeekWhenJoinedThenTheWholeCantSeek()
	{
		// Arrange
		using ConcatenatedStream stream = new ConcatenatedStream([new MemoryStream([1]), new ForwardOnlyStream([2])]);

		// Act
		bool canSeek = stream.CanSeek;

		// Assert
		Assert.False(canSeek);
		Assert.Throws<NotSupportedException>(() => stream.Length);
		Assert.Throws<NotSupportedException>(() => stream.Position = 0);
	}

	[Fact]
	public void GivenAStreamThatCantSeekWhenReadThenItsBytesStillFollowTheOthers()
	{
		// Arrange
		using ConcatenatedStream stream = new ConcatenatedStream([new MemoryStream([1]), new ForwardOnlyStream([2, 3])]);
		using MemoryStream read = new MemoryStream();

		// Act
		stream.CopyTo(read);

		// Assert
		Assert.Equal([1, 2, 3], read.ToArray());
	}

	[Fact]
	public void GivenTheJoinedStreamWhenWrittenThenRefused()
	{
		// Arrange
		using ConcatenatedStream stream = new ConcatenatedStream([new MemoryStream([1])]);

		// Act
		bool canWrite = stream.CanWrite;

		// Assert
		Assert.False(canWrite);
		Assert.Throws<NotSupportedException>(() => stream.Write([1], 0, 1));
		Assert.Throws<NotSupportedException>(() => stream.SetLength(0));
	}

	[Fact]
	public void GivenTheJoinedStreamWhenDisposedThenItsPartsAreLeftOpenForTheirOwner()
	{
		// Arrange
		MemoryStream part = new MemoryStream([1]);
		ConcatenatedStream stream = new ConcatenatedStream([part]);

		// Act
		stream.Dispose();

		// Assert
		Assert.True(part.CanRead);
	}

	/// <summary>
	/// A stream that can only be read forward, as a network stream is.
	/// </summary>
	/// <param name="bytes">What it holds.</param>
	private sealed class ForwardOnlyStream(byte[] bytes) : MemoryStream(bytes)
	{
		/// <inheritdoc/>
		public override bool CanSeek
		{
			get
			{
				return false;
			}
		}
	}
}
