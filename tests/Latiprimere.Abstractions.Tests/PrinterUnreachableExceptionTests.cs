using Xunit;

namespace Latiprimere.Abstractions.Tests;

public sealed class PrinterUnreachableExceptionTests
{
	[Fact]
	public void GivenNoArgumentsWhenCreatedThenHasDefaultMessageAndIsAPrintException()
	{
		// Arrange
		PrinterUnreachableException exception;

		// Act
		exception = new PrinterUnreachableException();

		// Assert — a catch for PrintException still catches it
		Assert.False(string.IsNullOrWhiteSpace(exception.Message));
		Assert.IsAssignableFrom<PrintException>(exception);
		Assert.Null(exception.NativeErrorCode);
	}

	[Fact]
	public void GivenMessageAndCauseWhenCreatedThenKeepsBoth()
	{
		// Arrange
		const string message = "The printer at 192.0.2.10 refused the connection.";
		InvalidOperationException cause = new InvalidOperationException("Refused.");

		// Act
		PrinterUnreachableException exception = new PrinterUnreachableException(message, cause);

		// Assert
		Assert.Equal(message, exception.Message);
		Assert.Same(cause, exception.InnerException);
	}
}
