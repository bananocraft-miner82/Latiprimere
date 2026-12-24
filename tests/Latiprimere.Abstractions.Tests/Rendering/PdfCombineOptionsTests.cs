using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Abstractions.Tests.Rendering;

/// <summary>
/// The options for combining PDFs into one (ADR 0087).
/// </summary>
public sealed class PdfCombineOptionsTests
{
	[Fact]
	public void GivenDefaultsWhenReadThenAddsNoBlankPages()
	{
		// Act
		int multiple = PdfCombineOptions.Default.PageMultiple;

		// Assert
		Assert.Equal(1, multiple);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(200)]
	public void GivenPositiveMultipleWhenInitialisedThenKeepsIt(int multiple)
	{
		// Act
		PdfCombineOptions options = new PdfCombineOptions { PageMultiple = multiple };

		// Assert
		Assert.Equal(multiple, options.PageMultiple);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-2)]
	public void GivenMultipleBelowOneWhenInitialisedThenThrowsArgumentOutOfRangeException(int multiple)
	{
		// Act
		Func<PdfCombineOptions> create = () => new PdfCombineOptions { PageMultiple = multiple };

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(nameof(PdfCombineOptions.PageMultiple), exception.ParamName);
	}
}
