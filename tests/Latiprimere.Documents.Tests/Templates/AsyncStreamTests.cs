using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// Writing a PDF and loading a template without blocking, for a stream that refuses synchronous reads and writes, as
/// an ASP.NET Core request's and response's bodies do by default: the same PDF and template as the synchronous
/// methods give, within the same limits.
/// </summary>
public sealed class AsyncStreamTests
{
	[Fact]
	public async Task GivenAStreamThatRefusesSynchronousWritesWhenThePdfIsWrittenAsynchronouslyThenItGetsTheSamePdf()
	{
		// Arrange
		Document document = AsyncStreamTests.Template().Build(TestModels.MakeOrder());
		using AsyncOnlyStream output = new AsyncOnlyStream();

		// Act
		await document.WritePdfAsync(output, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(document.ToPdf(), output.ToArray());
	}

	[Fact]
	public async Task GivenAStreamThatRefusesSynchronousReadsWhenLoadedAsynchronouslyThenTheTemplateIsTheOneSaved()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = AsyncStreamTests.Template();
		using AsyncOnlyStream untypedInput = new AsyncOnlyStream(AsyncStreamTests.Save(template));
		using AsyncOnlyStream typedInput = new AsyncOnlyStream(AsyncStreamTests.Save(template));

		// Act
		DocumentTemplate untyped = await DocumentTemplate.LoadAsync(untypedInput, TestContext.Current.CancellationToken);
		DocumentTemplate<TestOrder> typed = await DocumentTemplate.LoadAsync(typedInput, TestModels.Order, TestContext.Current.CancellationToken);

		// Assert
		byte[] expected = template.Build(TestModels.MakeOrder()).ToPdf();
		Assert.Equal("TestOrder", untyped.ModelName);
		Assert.Equal(template.Paths, untyped.Paths);
		Assert.Equal(expected, typed.Build(TestModels.MakeOrder()).ToPdf());
	}

	[Fact]
	public async Task GivenAFileLargerThanTheLimitWhenLoadedAsynchronouslyThenItIsRefused()
	{
		// Arrange
		using AsyncOnlyStream input = new AsyncOnlyStream(AsyncStreamTests.Save(AsyncStreamTests.Template()));
		DocumentTemplateLimits limits = DocumentTemplateLimits.Default with { MaxSize = 300 };

		// Act
		DocumentTemplateException exception = await Assert.ThrowsAsync<DocumentTemplateException>(() => DocumentTemplate.LoadAsync(input, TestModels.Order, limits, TestContext.Current.CancellationToken));

		// Assert
		Assert.Contains("300 bytes", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenACanceledTokenWhenWrittenOrLoadedAsynchronouslyThenNeitherIsDone()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = AsyncStreamTests.Template();
		using AsyncOnlyStream output = new AsyncOnlyStream();
		using AsyncOnlyStream input = new AsyncOnlyStream(AsyncStreamTests.Save(template));
		using CancellationTokenSource canceled = new CancellationTokenSource();
		await canceled.CancelAsync();

		// Act and assert
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => template.Build(TestModels.MakeOrder()).WritePdfAsync(output, canceled.Token));
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => DocumentTemplate.LoadAsync(input, canceled.Token));
		Assert.Equal(0, output.Length);
	}

	[Fact]
	public void GivenNoStreamWhenWrittenOrLoadedAsynchronouslyThenTheCallIsRefusedAtOnce()
	{
		// Arrange
		Document document = AsyncStreamTests.Template().Build(TestModels.MakeOrder());

		// Act and assert
		Assert.Throws<ArgumentNullException>(() => { _ = document.WritePdfAsync(null!, TestContext.Current.CancellationToken); });
		Assert.Throws<ArgumentNullException>(() => { _ = DocumentTemplate.LoadAsync(null!, TestContext.Current.CancellationToken); });
		Assert.Throws<ArgumentNullException>(() => { _ = DocumentTemplate.LoadAsync(Stream.Null, TestModels.Order, null!, TestContext.Current.CancellationToken); });
	}

	/// <summary>
	/// Makes a small typed template.
	/// </summary>
	private static DocumentTemplate<TestOrder> Template()
	{
		return DocumentTemplate.Create(TestModels.Order, PageSettings.For(MediaSize.A6), document => document.Content(content =>
		{
			content.Text(Placeholder.For("Number"), TextStyle.Default.Bold());
			content.Repeat("Lines").Text(text => text.Value(Placeholder.For("Quantity")).Span(" x ").Value(Placeholder.For("Product")));
		}));
	}

	/// <summary>
	/// Saves a template.
	/// </summary>
	private static byte[] Save(DocumentTemplate template)
	{
		using MemoryStream output = new MemoryStream();
		template.Save(output);

		return output.ToArray();
	}

	/// <summary>
	/// A stream that, like ASP.NET Core's request and response bodies, refuses synchronous reads and writes.
	/// </summary>
	private sealed class AsyncOnlyStream : Stream
	{
		private readonly MemoryStream contents;

		public AsyncOnlyStream()
		{
			this.contents = new MemoryStream();
		}

		public AsyncOnlyStream(byte[] contents)
		{
			this.contents = new MemoryStream(contents);
		}

		public override bool CanRead
		{
			get
			{
				return true;
			}
		}

		public override bool CanSeek
		{
			get
			{
				return false;
			}
		}

		public override bool CanWrite
		{
			get
			{
				return true;
			}
		}

		public override long Length
		{
			get
			{
				return this.contents.Length;
			}
		}

		public override long Position
		{
			get
			{
				throw new NotSupportedException();
			}

			set
			{
				throw new NotSupportedException();
			}
		}

		public byte[] ToArray()
		{
			return this.contents.ToArray();
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			throw new InvalidOperationException("Synchronous reads are refused.");
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			throw new InvalidOperationException("Synchronous writes are refused.");
		}

		public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
		{
			return this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
		}

		public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return ValueTask.FromResult(this.contents.Read(buffer.Span));
		}

		public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
		{
			return this.WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
		}

		public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();
			this.contents.Write(buffer.Span);

			return ValueTask.CompletedTask;
		}

		public override void Flush()
		{
		}

		public override long Seek(long offset, SeekOrigin origin)
		{
			throw new NotSupportedException();
		}

		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this.contents.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
