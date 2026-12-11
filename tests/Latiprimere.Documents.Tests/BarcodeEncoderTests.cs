using Latiprimere.Documents.Barcodes;
using Xunit;
using ZXing;
using ZXing.Common;
using ZXing.Datamatrix;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Symbols compared, module for module, with ZXing.Net's encoders where both must make the same one (ADR 0078, D8).
/// </summary>
public sealed class BarcodeEncoderTests
{
	[Theory]
	[InlineData(1, 10)]
	[InlineData(100, 40)]
	[InlineData(200, 52)]
	[InlineData(300, 72)]
	[InlineData(500, 88)]
	[InlineData(1000, 120)]
	[InlineData(1300, 132)]
	[InlineData(1500, 144)]
	public void GivenDigitsWhenEncodedAsDataMatrixThenTheSymbolIsZxingsModuleForModule(int pairs, int size)
	{
		// Arrange — digits, which both encode as ASCII in pairs; 144 by 144 has blocks of two lengths
		string data = new string(Enumerable.Range(0, pairs * 2).Select(index => (char)('0' + (index % 10))).ToArray());

		// Act
		BarcodeSymbol ours = DataMatrixEncoder.Encode(data)!;
		BitMatrix theirs = new DataMatrixWriter().encode(data, BarcodeFormat.DATA_MATRIX, 0, 0);

		// Assert
		Assert.Equal((size, size), (ours.Columns, ours.Rows));
		Assert.Equal((size, size), (theirs.Width, theirs.Height));

		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				Assert.True(theirs[x, y] == ours.IsDark(y, x), $"Module {x}, {y} differs");
			}
		}
	}
}
