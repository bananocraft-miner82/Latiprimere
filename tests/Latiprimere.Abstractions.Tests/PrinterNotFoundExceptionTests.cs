using Xunit;

namespace Latiprimere.Abstractions.Tests;

public sealed class PrinterNotFoundExceptionTests
{
	[Fact]
	public void GivenPrinterIdWhenFromPrinterIdThenRecordsIdAndNamesItInMessage()
	{
		// Arrange
		const string printerId = "Office-Laser";

		// Act
		PrinterNotFoundException exception = PrinterNotFoundException.FromPrinterId(printerId);

		// Assert
		Assert.Equal(printerId, exception.PrinterId);
		Assert.Contains(printerId, exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("ipp:ipps://alice:s3cret@printer.local/ipp/print", "ipp:ipps://printer.local/ipp/print")]
	[InlineData("socket://alice:p@ss@10.0.0.7:9100", "socket://10.0.0.7:9100")]
	[InlineData("ipp:ipp://10.0.0.5/ipp/print?x=a@b", "ipp:ipp://10.0.0.5/ipp/print?x=a@b")]
	[InlineData("windows:Office@Floor 2", "windows:Office@Floor 2")]
	public void GivenPrinterIdWithCredentialsWhenFromPrinterIdThenTheMessageLeavesThemOutAndTheIdKeepsThem(string printerId, string shown)
	{
		// Arrange — IDs with and without a user name and password in their address (provided by InlineData above)
		string requested = printerId;

		// Act
		PrinterNotFoundException exception = PrinterNotFoundException.FromPrinterId(requested);

		// Assert
		Assert.Contains($"'{shown}'", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("alice", exception.Message, StringComparison.Ordinal);
		Assert.Equal(requested, exception.PrinterId);
	}

	[Fact]
	public void GivenNoArgumentsWhenCreatedThenHasDefaultMessageAndNoPrinterId()
	{
		// Arrange
		PrinterNotFoundException exception;

		// Act
		exception = new PrinterNotFoundException();

		// Assert
		Assert.False(string.IsNullOrWhiteSpace(exception.Message));
		Assert.Null(exception.PrinterId);
	}

	[Fact]
	public void GivenPrinterNotFoundExceptionWhenCaughtAsPrintExceptionThenIsCaught()
	{
		// Arrange
		PrinterNotFoundException exception = PrinterNotFoundException.FromPrinterId("Missing");

		// Act
		bool isPrintException = exception is PrintException;

		// Assert
		Assert.True(isPrintException);
	}
}
