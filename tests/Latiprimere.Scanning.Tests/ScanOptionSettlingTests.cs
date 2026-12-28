using Latiprimere.Scanning.Tests.Fakes;
using Xunit;

namespace Latiprimere.Scanning.Tests;

/// <summary>
/// What a scan's options become for a scanner, and what is refused before it starts, through the catalog.
/// </summary>
public sealed class ScanOptionSettlingTests
{
	[Theory]
	[InlineData(ScanFeederState.Loaded, ScanSource.Feeder)]
	[InlineData(ScanFeederState.Empty, ScanSource.Flatbed)]
	[InlineData(ScanFeederState.Unknown, ScanSource.Flatbed)]
	public async Task GivenDefaultOptionsWhenStartedThenPaperInTheFeederDecidesWhereFrom(ScanFeederState feederState, ScanSource expected)
	{
		// Arrange
		FakeScanner scanner = new FakeScanner { FeederState = feederState };

		// Act
		await using IScanJob job = await ScanOptionSettlingTests.StartAsync(scanner, ScanOptions.Default);

		// Assert
		ScanOptions started = Assert.Single(scanner.Started);
		Assert.Equal(expected, started.Source);
		Assert.Equal(ScanColorMode.Color, started.ColorMode);
		Assert.Equal(300, started.Resolution);
		Assert.Equal(started, job.Options);
	}

	[Theory]
	[InlineData(ScanSource.Flatbed, false)]
	[InlineData(ScanSource.Feeder, false)]
	[InlineData(ScanSource.Automatic, true)]
	public async Task GivenWhereFromIsSettledWithoutItWhenStartedThenTheStatusIsntRead(ScanSource source, bool isDuplex)
	{
		// Arrange
		FakeScanner scanner = new FakeScanner();

		// Act
		await using IScanJob job = await ScanOptionSettlingTests.StartAsync(scanner, new ScanOptions { Source = source, Duplex = isDuplex });

		// Assert — both sides take the feeder, even one that reports itself empty: the scanner says so if it is
		Assert.Equal(source == ScanSource.Flatbed ? ScanSource.Flatbed : ScanSource.Feeder, Assert.Single(scanner.Started).Source);
		Assert.Equal(0, scanner.StatusReads);
	}

	[Fact]
	public async Task GivenAScannerWithOnlyAFeederWhenStartedWithDefaultsThenItIsUsed()
	{
		// Arrange
		FakeScanner scanner = new FakeScanner { Capabilities = new ScannerCapabilities { Feeder = FakeScanner.SheetFeeder } };

		// Act
		await using IScanJob job = await ScanOptionSettlingTests.StartAsync(scanner, ScanOptions.Default);

		// Assert
		Assert.Equal(ScanSource.Feeder, Assert.Single(scanner.Started).Source);
	}

	[Theory]
	[InlineData(new[] { 75, 200, 600 }, 200)]
	[InlineData(new[] { 200, 400 }, 400)]
	[InlineData(new[] { 600, 1200 }, 600)]
	[InlineData(new int[0], 300)]
	public async Task GivenNoResolutionAskedForWhenStartedThenTheNearestTo300IsUsed(int[] offered, int expected)
	{
		// Arrange
		FakeScanner scanner = ScanOptionSettlingTests.WithGlass(FakeScanner.Glass with { Resolutions = offered });

		// Act
		await using IScanJob job = await ScanOptionSettlingTests.StartAsync(scanner, ScanOptions.Default);

		// Assert
		Assert.Equal(expected, Assert.Single(scanner.Started).Resolution);
	}

	[Theory]
	[InlineData(new[] { ScanColorMode.BlackAndWhite, ScanColorMode.Grayscale }, ScanColorMode.Grayscale)]
	[InlineData(new[] { ScanColorMode.BlackAndWhite }, ScanColorMode.BlackAndWhite)]
	[InlineData(new ScanColorMode[0], ScanColorMode.Color)]
	public async Task GivenNoColoursAskedForWhenStartedThenTheMostTheScannerHasAreUsed(ScanColorMode[] offered, ScanColorMode expected)
	{
		// Arrange
		FakeScanner scanner = ScanOptionSettlingTests.WithGlass(FakeScanner.Glass with { ColorModes = offered });

		// Act
		await using IScanJob job = await ScanOptionSettlingTests.StartAsync(scanner, ScanOptions.Default);

		// Assert
		Assert.Equal(expected, Assert.Single(scanner.Started).ColorMode);
	}

	[Fact]
	public async Task GivenAScannerThatListsNothingWhenStartedWithAnythingThenItIsAskedAsItIs()
	{
		// Arrange
		ScanSourceCapabilities silent = new ScanSourceCapabilities { MaximumWidthMillimeters = 216, MaximumHeightMillimeters = 297 };
		FakeScanner scanner = ScanOptionSettlingTests.WithGlass(silent);

		ScanOptions options = new ScanOptions
		{
			Source     = ScanSource.Flatbed,
			ColorMode  = ScanColorMode.BlackAndWhite,
			Resolution = 150,
			Format     = ScanFormat.Pdf,
			MediaSize  = MediaSize.A4
		};

		// Act
		await using IScanJob job = await ScanOptionSettlingTests.StartAsync(scanner, options);

		// Assert
		Assert.Equal(options, Assert.Single(scanner.Started));
	}

	/// <summary>Gives options the default scanner can't do, and what the message must say.</summary>
	/// <returns>The options and the text.</returns>
	public static TheoryData<ScanOptions, string> Refused()
	{
		return new TheoryData<ScanOptions, string>
		{
			{ new ScanOptions { Source = ScanSource.Flatbed, Duplex = true }, "glass" },
			{ new ScanOptions { Source = ScanSource.Flatbed, Resolution = 450 }, "75, 200, 300, 600, 1200" },
			{ new ScanOptions { Source = ScanSource.Feeder, Resolution = 600 }, "75, 200, 300." },
			{ new ScanOptions { Source = ScanSource.Flatbed, ColorMode = ScanColorMode.BlackAndWhite }, "Grayscale, Color" },
			{ new ScanOptions { Source = ScanSource.Flatbed, MediaSize = MediaSize.A3 }, "A3" },
			{ new ScanOptions { Source = ScanSource.Flatbed, MediaSize = MediaSize.Custom(5, 5) }, "10" }
		};
	}

	[Theory]
	[MemberData(nameof(ScanOptionSettlingTests.Refused))]
	public async Task GivenOptionsTheScannerCantDoWhenStartedThenRefusedSayingWhatItCanAndNothingStarts(ScanOptions options, string expected)
	{
		// Arrange
		FakeScanner scanner = new FakeScanner();

		// Act
		Func<Task> start = () => ScanOptionSettlingTests.StartAsync(scanner, options);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(start);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
		Assert.Empty(scanner.Started);
	}

	/// <summary>Gives scanners without something, and options that need it.</summary>
	/// <returns>The scanner's capabilities and the options.</returns>
	public static TheoryData<ScannerCapabilities, ScanOptions> Missing()
	{
		ScannerCapabilities glassOnly = new ScannerCapabilities { Flatbed = FakeScanner.Glass };
		ScannerCapabilities oneSided = new ScannerCapabilities { Flatbed = FakeScanner.Glass, Feeder = FakeScanner.SheetFeeder };
		ScannerCapabilities feederOnly = new ScannerCapabilities { Feeder = FakeScanner.SheetFeeder };
		ScannerCapabilities jpegOnly = new ScannerCapabilities { Flatbed = FakeScanner.Glass with { Formats = [ScanFormat.Jpeg] } };

		return new TheoryData<ScannerCapabilities, ScanOptions>
		{
			{ new ScannerCapabilities(), ScanOptions.Default },
			{ glassOnly, new ScanOptions { Source = ScanSource.Feeder } },
			{ glassOnly, new ScanOptions { Duplex = true } },
			{ oneSided, new ScanOptions { Duplex = true } },
			{ feederOnly, new ScanOptions { Source = ScanSource.Flatbed } },
			{ jpegOnly, new ScanOptions { Format = ScanFormat.Pdf } }
		};
	}

	[Theory]
	[MemberData(nameof(ScanOptionSettlingTests.Missing))]
	public async Task GivenAScannerWithoutWhatIsAskedForWhenStartedThenRefused(ScannerCapabilities capabilities, ScanOptions options)
	{
		// Arrange
		FakeScanner scanner = new FakeScanner { Capabilities = capabilities };

		// Act
		Func<Task> start = () => ScanOptionSettlingTests.StartAsync(scanner, options);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(start);
		Assert.Empty(scanner.Started);
	}

	[Theory]
	[InlineData(210, 297, true)]
	[InlineData(210, 296.5, true)]
	[InlineData(210, 295, false)]
	[InlineData(208, 297, false)]
	public void GivenAnAreaRoundedDownWhenFittingA4ThenAMillimetreIsForgiven(double width, double height, bool expected)
	{
		// Arrange
		ScanSourceCapabilities source = new ScanSourceCapabilities { MaximumWidthMillimeters = width, MaximumHeightMillimeters = height };

		// Act
		bool fits = source.Fits(MediaSize.A4);

		// Assert
		Assert.Equal(expected, fits);
	}

	[Fact]
	public void GivenValuesNoScanCanHaveWhenOptionsMadeThenThrowsNamingTheProperty()
	{
		// Arrange
		(string Name, Action Make)[] cases =
		[
			("Resolution", () => _ = new ScanOptions { Resolution = 0 }),
			("MaxDocumentBytes", () => _ = new ScanOptions { MaxDocumentBytes = 0 }),
			("Source", () => _ = new ScanOptions { Source = (ScanSource)9 }),
			("ColorMode", () => _ = new ScanOptions { ColorMode = (ScanColorMode)9 }),
			("Format", () => _ = new ScanOptions { Format = (ScanFormat)9 })
		];

		foreach ((string name, Action make) in cases)
		{
			// Act
			ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(make);

			// Assert
			Assert.Equal(name, exception.ParamName);
		}
	}

	/// <summary>
	/// Creates a scanner with only a glass.
	/// </summary>
	/// <param name="glass">What the glass does.</param>
	/// <returns>The scanner.</returns>
	private static FakeScanner WithGlass(ScanSourceCapabilities glass)
	{
		return new FakeScanner { Capabilities = new ScannerCapabilities { Flatbed = glass } };
	}

	/// <summary>
	/// Starts a scan through a catalog.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="options">The options.</param>
	/// <returns>The scan.</returns>
	private static async Task<IScanJob> StartAsync(FakeScanner scanner, ScanOptions options)
	{
		ScannerCatalog catalog = new ScannerCatalog([new FakeScanSystem("Fake", scanner)]);
		IScanner found = await catalog.GetScannerAsync(scanner.Info.Id, TestContext.Current.CancellationToken);

		return await found.StartScanAsync(options, TestContext.Current.CancellationToken);
	}
}
