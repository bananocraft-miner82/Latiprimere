using Xunit;

namespace Latiprimere.Common.Tests.Streams;

/// <summary>
/// A stream lent to a reader: read as itself, and handed back once, still open.
/// </summary>
public sealed class BorrowedStreamTests
{
	[Fact]
	public async Task GivenAStreamWhenBorrowedThenItIsReadFromWhereItIs()
	{
		// Arrange
		using MemoryStream inner = new MemoryStream([1, 2, 3, 4]) { Position = 1 };
		await using BorrowedStream borrowed = new BorrowedStream(inner, () => { });
		byte[] first = new byte[1];
		using MemoryStream rest = new MemoryStream();

		// Act
		int read = borrowed.Read(first, 0, 1);
		await borrowed.CopyToAsync(rest, TestContext.Current.CancellationToken);
		long end = borrowed.Position;
		borrowed.Position = 2;

		// Assert
		Assert.Equal((1, 2, 4L, 4L), (read, first[0], end, borrowed.Length));
		Assert.Equal([3, 4], rest.ToArray());
		Assert.Equal(3, borrowed.ReadByte());
		Assert.True(borrowed is { CanRead: true, CanSeek: true, CanWrite: false });
	}

	[Fact]
	public async Task GivenABorrowedStreamWhenCancelledThenNoReadGoesThrough()
	{
		// Arrange
		using CancellationTokenSource cancellation = new CancellationTokenSource();
		using MemoryStream inner = new MemoryStream([1, 2, 3, 4]);
		await using BorrowedStream borrowed = new BorrowedStream(inner, () => { }, cancellation.Token);
		byte[] buffer = new byte[1];
		int before = borrowed.Read(buffer);

		// Act
		await cancellation.CancelAsync();

		// Assert — whichever way it is read
		Assert.Equal(1, before);
		Assert.Throws<OperationCanceledException>(() => borrowed.Read(buffer, 0, 1));
		Assert.Throws<OperationCanceledException>(() => borrowed.Read(buffer.AsSpan()));
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => borrowed.ReadAsync(buffer, 0, 1, CancellationToken.None));
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => borrowed.ReadAsync(buffer, CancellationToken.None).AsTask());
		Assert.Equal(1, inner.Position);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenABorrowedStreamWhenDisposedTwiceThenItIsHandedBackOnceAndStaysOpen(bool isAsync)
	{
		// Arrange
		int handedBack = 0;
		using MemoryStream inner = new MemoryStream([1, 2]);
		BorrowedStream borrowed = new BorrowedStream(inner, () => handedBack++);

		// Act
		for (int times = 0; times < 2; times++)
		{
			if (isAsync)
			{
				await borrowed.DisposeAsync();
			}
			else
			{
				borrowed.Dispose();
			}
		}

		// Assert
		Assert.Equal(1, handedBack);
		Assert.True(inner.CanRead);
		Assert.False(borrowed.CanRead);
		Assert.Throws<ObjectDisposedException>(() => borrowed.ReadByte());
	}
}
