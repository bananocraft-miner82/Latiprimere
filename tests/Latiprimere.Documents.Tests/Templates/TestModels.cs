using Latiprimere.Documents.Templates;
using Latiprimere.Ipp.Tests.Documents;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// The tests' model types and an order to fill templates with.
/// </summary>
public static class TestModels
{
	/// <summary>Gets an order's line's type, as the generator describes it.</summary>
	public static DocumentModelType<TestOrderLine> Line
	{
		get
		{
			return TestOrderModels.Default.TestOrderLine;
		}
	}

	/// <summary>Gets an order's type, as the generator describes it.</summary>
	public static DocumentModelType<TestOrder> Order
	{
		get
		{
			return TestOrderModels.Default.TestOrder;
		}
	}

	/// <summary>Gets a logo: a small PNG.</summary>
	public static byte[] Logo { get; } = PngTestEncoder.Encode(64, 48, 2, 8, ImageTestData.Quadrant);

	/// <summary>
	/// Makes an order.
	/// </summary>
	/// <param name="isPaid">Whether it is paid.</param>
	/// <param name="note">Its note.</param>
	/// <returns>The order.</returns>
	public static TestOrder MakeOrder(bool isPaid = false, string? note = "Leave at the door")
	{
		return new TestOrder("SO-4711", "Ada Lovelace", new DateTime(2026, 12, 10), 31.5m, isPaid, note, [new TestOrderLine("Widget", 2, 10.25m), new TestOrderLine("Gadget", 1, 11m)], TestModels.Logo);
	}
}
