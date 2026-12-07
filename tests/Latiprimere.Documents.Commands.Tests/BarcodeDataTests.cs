using Xunit;

namespace Latiprimere.Documents.Commands.Tests;

public sealed class BarcodeDataTests
{
	[Theory]
	[InlineData("400638133393", 1)]
	[InlineData("9638507", 4)]
	[InlineData("03600029145", 2)]
	[InlineData("12345678901", 2)]
	[InlineData("0000000", 0)]
	public void GivenDigitsWhenTheirCheckDigitIsWorkedOutThenItIsGs1s(string digits, int expected)
	{
		// Act
		int checkDigit = BarcodeData.CheckDigit(digits);

		// Assert
		Assert.Equal(expected, checkDigit);
	}

	[Theory]
	[InlineData("4006381333931", "400638133393")]
	[InlineData("400638133393", "400638133393")]
	public void GivenAnEan13WithOrWithoutItsCheckDigitWhenCheckedThenItIsGivenWithout(string data, string expected)
	{
		// Act
		string checkedData = BarcodeData.Ean13(data, "barcode");

		// Assert
		Assert.Equal(expected, checkedData);
	}

	[Fact]
	public void GivenAWrongCheckDigitWhenCheckedThenItIsRefusedWithTheRightOne()
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeData.Ean13("4006381333932", "barcode"));

		// Assert
		Assert.Equal("barcode", exception.ParamName);
		Assert.Contains("2", exception.Message, StringComparison.Ordinal);
		Assert.Contains("1", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("12345")]
	[InlineData("12345678901234")]
	[InlineData("40063813339A")]
	[InlineData("")]
	public void GivenAnEan13OfTheWrongLengthOrNotDigitsWhenCheckedThenItIsRefused(string data)
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeData.Ean13(data, "barcode"));

		// Assert
		Assert.Equal("barcode", exception.ParamName);
	}

	[Theory]
	[InlineData("96385074", "9638507")]
	[InlineData("9638507", "9638507")]
	public void GivenAnEan8WhenCheckedThenItIsGivenWithoutItsCheckDigit(string data, string expected)
	{
		// Act
		string checkedData = BarcodeData.Ean8(data, "barcode");

		// Assert
		Assert.Equal(expected, checkedData);
	}

	[Theory]
	[InlineData("036000291452", "03600029145")]
	[InlineData("03600029145", "03600029145")]
	public void GivenAUpcAWhenCheckedThenItIsGivenWithoutItsCheckDigit(string data, string expected)
	{
		// Act
		string checkedData = BarcodeData.UpcA(data, "barcode");

		// Assert
		Assert.Equal(expected, checkedData);
	}

	[Fact]
	public void GivenAnOddNumberOfDigitsWhenCheckedForInterleaved2Of5ThenItIsRefused()
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeData.Interleaved2Of5("12345", "barcode"));

		// Assert
		Assert.Equal("barcode", exception.ParamName);
		Assert.Contains("5", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("abc")]
	[InlineData("A*B")]
	public void GivenCharactersCode39LacksWhenCheckedThenTheyAreRefused(string data)
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeData.Code39(data, "barcode"));

		// Assert
		Assert.Equal("barcode", exception.ParamName);
		Assert.Contains("Code 39", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("é")]
	[InlineData("a\tb")]
	[InlineData("")]
	public void GivenCharactersOutsidePrintableAsciiWhenCheckedForCode128ThenTheyAreRefused(string data)
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeData.Code128(data, "barcode"));

		// Assert
		Assert.Equal("barcode", exception.ParamName);
	}

	[Fact]
	public void GivenTwoDimensionalDataWhenCheckedThenItIsUtf8WithinItsCapacity()
	{
		// Act
		byte[] bytes = BarcodeData.TwoDimensional("é", 2, "QR", "barcode");
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeData.TwoDimensional("éa", 2, "QR", "barcode"));

		// Assert
		Assert.Equal([0xC3, 0xA9], bytes);
		Assert.Contains("QR", exception.Message, StringComparison.Ordinal);
	}
}
