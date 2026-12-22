using System.Linq;
using System.Text;
using Latiprimere;
using Latiprimere.Documents;
using Xunit;

namespace LatiprimereExamples.Tests;

/// <summary>
/// The page of cards of "Making documents": as many across as fit, going on on the next page.
/// </summary>
public sealed class ShelfCardsTests
{
	[Theory]
	[InlineData(18, 1)]
	[InlineData(19, 2)]
	public void GivenProductsWhenTheirCardsAreLaidOutThenSixLinesOfThreeFitOnAPage(int count, int pages)
	{
		// Arrange
		PageSettings page = PageSettings.For(MediaSize.A4).WithMargins(Length.FromMillimeters(10));
		OrderLine[] products = Enumerable.Range(1, count).Select(number => new OrderLine($"SKU-{number:000}", $"Product {number}", 1, 4.50m)).ToArray();

		// Act
		Document cards = MakingDocuments.ShelfCards(page, products);

		// Assert
		Assert.Equal(pages, cards.CountPages());
		Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(cards.ToPdf().Take(5).ToArray()));
	}
}
