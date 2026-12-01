using Latiprimere.Ipp;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Windows.DirectIpp;
using Xunit;

namespace Latiprimere.Windows.Tests.DirectIpp;

/// <summary>
/// What of a job a queue's IPP printer can't carry out as the queue says it can, so the queue prints it (ADR 0067).
/// </summary>
public sealed class WindowsIppMatchTests : IDisposable
{
	private readonly FakeIppClient client = new FakeIppClient(); // Never asked

	[Theory]
	[InlineData(true, PageOrientation.ReverseLandscape, ColorMode.PrinterDefault, "ReverseLandscape")]
	[InlineData(false, PageOrientation.ReverseLandscape, ColorMode.PrinterDefault, null)]
	[InlineData(true, PageOrientation.ReversePortrait, ColorMode.PrinterDefault, null)]
	[InlineData(true, PageOrientation.Landscape, ColorMode.BiLevel, "BiLevel")]
	[InlineData(false, PageOrientation.Landscape, ColorMode.BiLevel, null)]
	[InlineData(false, PageOrientation.Portrait, ColorMode.Auto, "Auto")]
	[InlineData(true, PageOrientation.Portrait, ColorMode.Monochrome, null)]
	public void GivenWhatThePrinterListsWhenAJobIsCheckedThenWhatItCantCarryOutIsFound
	(
		bool            takesPdf,
		PageOrientation orientation,
		ColorMode       colorMode,
		string?         expected
	)
	{
		// Arrange — a printer listing reverse portrait but not reverse landscape, and monochrome and colour; raster
		// Latiprimere renders is turned and made black and white whatever it lists (provided by InlineData above)
		WindowsIppMatch match = new WindowsIppMatch
		{
			Printer      = new IppPrinter(new IppPrintContextBuilder().WithClient(this.client).Build(), new Uri("ipp://printer.local/ipp/print"), new PrinterInfo { Id = "windows:Office", Name = "Office" }),
			TakesPdf     = takesPdf,
			Orientations = [PageOrientation.Portrait, PageOrientation.Landscape, PageOrientation.ReversePortrait],
			ColorModes   = ["monochrome", "color"]
		};

		// Act
		string? unsupported = match.FindUnsupported(new PrintOptions { Orientation = orientation, ColorMode = colorMode });

		// Assert
		Assert.Equal(expected, unsupported);
	}

	/// <summary>
	/// Disposes the fake client.
	/// </summary>
	public void Dispose()
	{
		this.client.Dispose();
	}
}
