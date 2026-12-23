using System.Reflection;
using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// A PIN, accounting, banner pages and what the pages hold as typed options (ADR 0084).
/// </summary>
public sealed class OfficeSettingsTests
{
	[Fact]
	public void GivenDefaultOptionsWhenReadThenNoOfficeSettingIsSent()
	{
		// Arrange
		PrintOptions options = PrintOptions.Default;

		// Act
		(string? pin, string? account, string? user) = (options.ReleasePin, options.AccountId, options.AccountingUserId);

		// Assert
		Assert.Null(pin);
		Assert.Null(account);
		Assert.Null(user);
		Assert.Equal(BannerPages.PrinterDefault, options.BannerPages);
		Assert.Equal(ContentOptimization.PrinterDefault, options.OptimizeFor);
		Assert.Equal(255, PrintOptions.MaximumJobTextLength);
	}

	[Fact]
	public void GivenDefaultCapabilitiesWhenReadThenTheyListNoOfficeSettings()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities();

		// Act
		int? pinLength = capabilities.MaxReleasePinLength;

		// Assert: not known, rather than not taken
		Assert.Null(pinLength);
		Assert.Null(capabilities.SupportsAccountId);
		Assert.Null(capabilities.SupportsAccountingUserId);
		Assert.Empty(capabilities.BannerPages);
		Assert.Empty(capabilities.ContentOptimizations);
	}

	[Theory]
	[InlineData(nameof(PrintOptions.BannerPages), 99)]
	[InlineData(nameof(PrintOptions.BannerPages), -1)]
	[InlineData(nameof(PrintOptions.OptimizeFor), 99)]
	[InlineData(nameof(PrintOptions.MediaTracking), 99)]
	public void GivenAValueTheEnumDoesntDefineWhenSetThenThrowsArgumentOutOfRangeExceptionNamingIt(string property, int value)
	{
		// Arrange (provided by InlineData above): a cast integer, which no printer lists and none can be sent

		// Act
		Func<PrintOptions> create = () => property switch
		{
			nameof(PrintOptions.BannerPages) => new PrintOptions { BannerPages = (BannerPages)value },
			nameof(PrintOptions.OptimizeFor) => new PrintOptions { OptimizeFor = (ContentOptimization)value },
			_                                => new PrintOptions { MediaTracking = (MediaTracking)value },
		};

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(property, exception.ParamName);
	}

	[Fact]
	public void GivenEveryValueTheEnumsDefineWhenSetThenEachIsKept()
	{
		// Arrange
		BannerPages[] banners = Enum.GetValues<BannerPages>();
		ContentOptimization[] optimizations = Enum.GetValues<ContentOptimization>();
		MediaTracking[] trackings = Enum.GetValues<MediaTracking>();

		// Act
		BannerPages[] keptBanners = banners.Select(banner => new PrintOptions { BannerPages = banner }.BannerPages).ToArray();
		ContentOptimization[] keptOptimizations = optimizations.Select(optimization => new PrintOptions { OptimizeFor = optimization }.OptimizeFor).ToArray();
		MediaTracking[] keptTrackings = trackings.Select(tracking => new PrintOptions { MediaTracking = tracking }.MediaTracking).ToArray();

		// Assert
		Assert.Equal(banners, keptBanners);
		Assert.Equal(optimizations, keptOptimizations);
		Assert.Equal(trackings, keptTrackings);
	}

	[Theory]
	[InlineData(nameof(PrintOptions.ReleasePin))]
	[InlineData(nameof(PrintOptions.AccountId))]
	[InlineData(nameof(PrintOptions.AccountingUserId))]
	public void GivenEmptyTextWhenSetThenThrowsArgumentExceptionNamingIt(string property)
	{
		// Arrange (provided by InlineData above)

		// Act
		Func<PrintOptions> create = () => OfficeSettingsTests.With(property, string.Empty);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Equal(property, exception.ParamName);
	}

	[Theory]
	[InlineData(nameof(PrintOptions.ReleasePin), "12\u00003")]       // NUL, which no panel can type
	[InlineData(nameof(PrintOptions.ReleasePin), "1234\n")]
	[InlineData(nameof(PrintOptions.ReleasePin), "12\t34")]
	[InlineData(nameof(PrintOptions.AccountId), "Sales\r\nAdmin")] // A line of its own in the printer's log
	[InlineData(nameof(PrintOptions.AccountId), "\u001b[2JSales")]  // An escape sequence
	[InlineData(nameof(PrintOptions.AccountId), "Sales\u007f")]     // DEL
	[InlineData(nameof(PrintOptions.AccountingUserId), "jo\u0085e")] // NEL, a C1 control character
	public void GivenTextWithAControlCharacterWhenSetThenThrowsArgumentExceptionWithoutTheText(string property, string text)
	{
		// Arrange (provided by InlineData above)

		// Act
		Func<PrintOptions> create = () => OfficeSettingsTests.With(property, text);

		// Assert — named, but never repeated, as it may be a PIN
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Equal(property, exception.ParamName);
		Assert.DoesNotContain(text, exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(nameof(PrintOptions.ReleasePin), "0042")]
	[InlineData(nameof(PrintOptions.AccountId), "Ventes & Marketing, Zürich")]
	[InlineData(nameof(PrintOptions.AccountingUserId), "Jo Ann O'Brien")]
	public void GivenPrintableTextWhenSetThenItIsKept(string property, string text)
	{
		// Arrange (provided by InlineData above)

		// Act
		PrintOptions options = OfficeSettingsTests.With(property, text);

		// Assert
		Assert.Contains(text, new[] { options.ReleasePin, options.AccountId, options.AccountingUserId });
	}

	[Theory]
	[InlineData(nameof(PrintOptions.ReleasePin))]
	[InlineData(nameof(PrintOptions.AccountId))]
	[InlineData(nameof(PrintOptions.AccountingUserId))]
	public void GivenTextOfMoreThan255BytesOfUtf8WhenSetThenThrowsArgumentException(string property)
	{
		// Arrange: 128 characters of two bytes each, 256 bytes, though fewer than 255 characters
		string text = new string('é', 128);

		// Act
		Func<PrintOptions> create = () => OfficeSettingsTests.With(property, text);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Equal(property, exception.ParamName);
		Assert.Contains("255", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(nameof(PrintOptions.ReleasePin))]
	[InlineData(nameof(PrintOptions.AccountId))]
	[InlineData(nameof(PrintOptions.AccountingUserId))]
	public void GivenTextOfExactly255BytesWhenSetThenItIsKept(string property)
	{
		// Arrange
		string text = new string('7', 255);

		// Act
		PrintOptions options = OfficeSettingsTests.With(property, text);

		// Assert
		Assert.Equal(text, typeof(PrintOptions).GetProperty(property)!.GetValue(options));
	}

	[Fact]
	public void GivenPinWhenOptionsAreWrittenAsTextThenThePinIsNotShown()
	{
		// Arrange
		PrintOptions options = new PrintOptions { ReleasePin = "48151623", AccountId = "sales" };

		// Act
		string text = options.ToString();

		// Assert: logs and debuggers show only that there is one, and the rest as before
		Assert.DoesNotContain("48151623", text, StringComparison.Ordinal);
		Assert.Contains("ReleasePin = (set)", text, StringComparison.Ordinal);
		Assert.Contains("AccountId = sales", text, StringComparison.Ordinal);
		Assert.StartsWith("PrintOptions { JobName = , Copies = 1, ", text, StringComparison.Ordinal);
		Assert.Contains("ReleasePin = ,", PrintOptions.Default.ToString(), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenEveryPropertyOfPrintOptionsWhenWrittenAsTextThenEachIsNamed()
	{
		// Arrange: ToString is written by hand to hide the PIN, so a property added later must be added to it too
		string text = PrintOptions.Default.ToString();

		// Act
		string[] missing = typeof(PrintOptions)
			.GetProperties(BindingFlags.Public | BindingFlags.Instance)
			.Select(property => property.Name)
			.Where(name => !text.Contains(" " + name + " = ", StringComparison.Ordinal))
			.ToArray();

		// Assert
		Assert.Empty(missing);
	}

	/// <summary>
	/// Makes options with one text setting set.
	/// </summary>
	/// <param name="property">The setting's name.</param>
	/// <param name="value">Its value.</param>
	/// <returns>The options.</returns>
	private static PrintOptions With(string property, string value)
	{
		return property switch
		{
			nameof(PrintOptions.ReleasePin)       => new PrintOptions { ReleasePin = value },
			nameof(PrintOptions.AccountId)        => new PrintOptions { AccountId = value },
			nameof(PrintOptions.AccountingUserId) => new PrintOptions { AccountingUserId = value },
			_                                     => throw new ArgumentOutOfRangeException(nameof(property)),
		};
	}
}
