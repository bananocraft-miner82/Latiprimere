using System.Text;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// A model description (ADR 0081, D9 and D13): read with each property's kind, type, value's type and summary, and a
/// file that isn't one refused within limits, as a file from anywhere may be. And the generator's context giving
/// each value's type.
/// </summary>
public sealed class DocumentModelDescriptionTests
{
	/// <summary>An order and its lines, and an invoice, as the generator writes them.</summary>
	private const string Shop = """
		{"formatVersion":1,"context":"Shop.ShopModels","models":["Order","Invoice"],"types":[
		{"name":"Order","properties":[
			{"name":"Number","kind":"value","value":"text","summary":"The order's number, such as SO-1."},
			{"name":"Date","kind":"value","value":"date"},
			{"name":"Paid","kind":"value","value":"boolean"},
			{"name":"Logo","kind":"image"},
			{"name":"Lines","kind":"collection","type":"Line"}]},
		{"name":"Line","properties":[{"name":"Product","kind":"value"},{"name":"Quantity","kind":"value","value":"number"},{"name":"At","kind":"value","value":"time"}]},
		{"name":"Invoice","properties":[{"name":"Order","kind":"object","type":"Order"}]}]}
		""";

	[Fact]
	public void GivenADescriptionWhenReadThenItsModelsAndTheirPropertiesAreDescribed()
	{
		// Act
		DocumentModelDescription description = DocumentModelDescriptionTests.Read(DocumentModelDescriptionTests.Shop);

		// Assert
		Assert.Equal("Shop.ShopModels", description.Context);
		Assert.Equal(["Order", "Invoice"], description.Models.Select(model => model.Name));
		DocumentModelType order = description.Find("Order")!;
		Assert.Same(order, description.Find("Invoice")!.Find("Order")!.Type);
		Assert.Null(description.Find("Line"));
		Assert.Equal(typeof(string), order.Find("Number")!.ValueType);
		Assert.Equal("The order's number, such as SO-1.", order.Find("Number")!.Summary);
		Assert.Equal(typeof(DateTime), order.Find("Date")!.ValueType);
		Assert.Equal(typeof(bool), order.Find("Paid")!.ValueType);
		Assert.Null(order.Find("Logo")!.ValueType);
		Assert.Equal(DocumentModelPropertyKind.Collection, order.Find("Lines")!.Kind);
		DocumentModelType line = order.Find("Lines")!.Type!;
		Assert.Equal([typeof(string), typeof(decimal), typeof(TimeSpan)], line.Properties.Select(property => property.ValueType));
		Assert.Null(line.Find("Product")!.GetValue(new object()));
	}

	[Fact]
	public void GivenAGeneratedContextWhenItsValuesAreReadThenEachHasItsType()
	{
		// Act
		DocumentModelType order = TestModels.Order;

		// Assert
		Assert.Equal(typeof(DateTime), order.Find("Date")!.ValueType);
		Assert.Equal(typeof(decimal), order.Find("Total")!.ValueType);
		Assert.Equal(typeof(string), order.Find("Note")!.ValueType);
		Assert.Null(order.Find("Lines")!.ValueType);
		Assert.Null(order.Find("Logo")!.ValueType);
	}

	[Fact]
	public void GivenAPropertyThatIsntAValueWhenGivenAValueTypeThenItIsRefused()
	{
		// Act & assert
		Assert.Throws<ArgumentException>(() => new DocumentModelProperty("Logo", DocumentModelPropertyKind.Image, null, static _ => null) { ValueType = typeof(byte[]) });
		Assert.Equal(typeof(int?), new DocumentModelProperty("Count", DocumentModelPropertyKind.Value, null, static _ => null) { ValueType = typeof(int?) }.ValueType);
	}

	[Theory]
	[InlineData("[]")]
	[InlineData("not json")]
	[InlineData("""{"formatVersion":2,"models":["A"],"types":[{"name":"A","properties":[]}]}""")]
	[InlineData("""{"formatVersion":1,"models":[],"types":[{"name":"A","properties":[]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["B"],"types":[{"name":"A","properties":[]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[]},{"name":"A","properties":[]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"X","kind":"value"},{"name":"X","kind":"value"}]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"X","kind":"collection","type":"Missing"}]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"X","kind":"value","type":"A"}]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"X","kind":"script"}]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"X","kind":"value","value":"money"}]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[]}],"run":"this"}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"X","kind":"value","summary":1}]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"X","kind":"image","value":"text"}]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"","kind":"value"}]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"X.Y","kind":"value"}]}]}""")]
	[InlineData("""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[[[[[[[[[[]]]]]]]]]]}]}""")]
	public void GivenAFileThatIsntADescriptionWhenReadThenItIsRefused(string json)
	{
		// Act & assert
		InvalidDataException exception = Assert.Throws<InvalidDataException>(() => DocumentModelDescriptionTests.Read(json));
		Assert.StartsWith("The model description can't be read: ", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenASummaryLongerThanTheLimitWhenReadThenItIsRefused()
	{
		// Arrange
		string summary = new string('x', DocumentModelDescription.MaxSummaryLength + 1);

		// Act & assert
		Assert.Throws<InvalidDataException>(() => DocumentModelDescriptionTests.Read($$"""{"formatVersion":1,"models":["A"],"types":[{"name":"A","properties":[{"name":"X","kind":"value","summary":"{{summary}}"}]}]}"""));
	}

	[Fact]
	public void GivenAFileLargerThanTheLimitWhenReadThenItIsRefusedWithoutReadingItAll()
	{
		// Arrange — a stream that never ends
		using EndlessStream stream = new EndlessStream();

		// Act & assert
		Assert.Throws<InvalidDataException>(() => DocumentModelDescription.Read(stream));
		Assert.InRange(stream.Given, DocumentModelDescription.MaxBytes, DocumentModelDescription.MaxBytes + (1024 * 1024));
	}

	private static DocumentModelDescription Read(string json)
	{
		using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

		return DocumentModelDescription.Read(stream);
	}

	/// <summary>
	/// A stream of spaces that never ends, counting what it gave.
	/// </summary>
	private sealed class EndlessStream : Stream
	{
		public long Given { get; private set; }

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
				return false;
			}
		}

		public override long Length
		{
			get
			{
				throw new NotSupportedException();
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

		public override int Read(byte[] buffer, int offset, int count)
		{
			buffer.AsSpan(offset, count).Fill((byte)' ');
			this.Given += count;

			return count;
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

		public override void Write(byte[] buffer, int offset, int count)
		{
			throw new NotSupportedException();
		}
	}
}
