using Latiprimere.Demo.Presentation;
using Xunit;

namespace Latiprimere.Demo.Tests.Presentation;

public sealed class ErrorPresenterTests
{
	[Fact]
	public void GivenAnUntrustedCertificateWhenDescribedThenGivesItsFingerprint()
	{
		// Arrange
		PrintCertificateException exception = new PrintCertificateException("The printer's certificate isn't trusted.")
		{
			PrinterUri = new Uri("ipps://printer.local/ipp/print"),
			CertificateFingerprint = "AB:CD",
		};

		// Act
		ErrorInfo error = ErrorPresenter.Describe(exception);

		// Assert
		Assert.Equal("The printer's certificate isn't trusted", error.Title);
		Assert.Contains("AB:CD", error.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAPrintExceptionWithANativeCodeWhenDescribedThenGivesTheCode()
	{
		// Arrange
		PrintException exception = new PrintException("The spooler refused the job.") { NativeErrorCode = 1801 };

		// Act
		ErrorInfo error = ErrorPresenter.Describe(exception);

		// Assert
		Assert.Equal("The print system failed", error.Title);
		Assert.Contains("1801", error.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenNoPrintSystemWhenDescribedThenSaysWhatToDo()
	{
		// Arrange
		PrintSystemUnavailableException exception = new PrintSystemUnavailableException();

		// Act
		ErrorInfo error = ErrorPresenter.Describe(exception);

		// Assert
		Assert.Equal("No print system is available", error.Title);
		Assert.Contains("Settings", error.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(typeof(PrinterNotFoundException), "The printer has gone")]
	[InlineData(typeof(PrintAuthenticationException), "The printer wants a user name and password")]
	[InlineData(typeof(NotSupportedException), "Not supported")]
	[InlineData(typeof(InvalidOperationException), "Something went wrong")]
	public void GivenAnExceptionWhenDescribedThenGivesItsTitle(Type type, string title)
	{
		// Arrange — type is one of the exceptions the demo explains, or one it doesn't expect
		Exception exception = (Exception)Activator.CreateInstance(type, "What went wrong.")!;

		// Act
		ErrorInfo error = ErrorPresenter.Describe(exception);

		// Assert
		Assert.Equal(title, error.Title);
		Assert.Equal("What went wrong.", error.Message);
	}
}
