using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Latiprimere.Testing.Fixtures;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using Xunit;

namespace Latiprimere.Windows.Tests;

/// <summary>
/// The driver's settings window, as an application asks for it (ADR 0096).
/// </summary>
public sealed class WindowsPrinterSettingsWindowTests
{
	private readonly FakeGdiPrinter gdi = new FakeGdiPrinter { StartingDevMode = MakeDevMode(DevModeConstants.OrientationPortrait) };

	[Fact]
	public async Task GivenOptionsWhenTheWindowIsAcceptedThenItStartedFromThemOnAThreadOfItsOwn()
	{
		// Arrange
		this.gdi.ChangeSettings = _ => MakeDevMode(DevModeConstants.OrientationLandscape);
		PrintOptions options = new PrintOptions { MediaSize = MediaSize.A4, Copies = 2 };

		// Act
		PrintOptions? result = await this.MakePrinter().ShowSettingsAsync(options, 42, TestContext.Current.CancellationToken);

		// Assert
		(GdiJobSettings shown, nint owner, bool isPoolThread, ApartmentState apartment) = Assert.NotNull(this.gdi.LastShown);
		Assert.Equal(("Office", (short?)9, 2, (nint)42), (shown.PrinterName, shown.PaperId, shown.Options.Copies, owner));
		Assert.False(isPoolThread);
		Assert.True(!OperatingSystem.IsWindows() || apartment == ApartmentState.STA);
		Assert.Equal((PageOrientation.Landscape, MediaSize.A4, 2), (result?.Orientation, result?.MediaSize, result?.Copies));
		Assert.Contains("windows:devmode", result!.VendorOptions.Keys); // Checked by the line above
	}

	[Fact]
	public async Task GivenTheWindowWhenCancelledThenThereAreNoOptions()
	{
		// Arrange
		this.gdi.ChangeSettings = _ => null;

		// Act
		PrintOptions? result = await this.MakePrinter().ShowSettingsAsync(PrintOptions.Default, 0, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(result);
	}

	[Fact]
	public async Task GivenSettingsChosenBeforeWhenTheWindowIsShownAgainThenItStartsFromThem()
	{
		// Arrange
		byte[] chosen = MakeDevMode(DevModeConstants.OrientationLandscape);
		this.gdi.ChangeSettings = _ => chosen;
		WindowsPrinter printer = this.MakePrinter();
		PrintOptions? first = await printer.ShowSettingsAsync(PrintOptions.Default, 0, TestContext.Current.CancellationToken);

		// Act
		await printer.ShowSettingsAsync(first!, 0, TestContext.Current.CancellationToken); // The window was accepted

		// Assert
		Assert.Equal(chosen, this.gdi.LastShown?.Settings.SavedDevMode);
	}

	[Fact]
	public async Task GivenAFailingDriverWhenTheWindowIsShownThenItsFailureIsGiven()
	{
		// Arrange
		this.gdi.ChangeSettings = _ => throw new PrintException("The driver failed.");

		// Act
		Exception? failure = await Record.ExceptionAsync
		(
			() => this.MakePrinter().ShowSettingsAsync(PrintOptions.Default, 0, TestContext.Current.CancellationToken)
		);

		// Assert
		Assert.Equal("The driver failed.", Assert.IsType<PrintException>(failure).Message);
	}

	[Fact]
	[Trait("Category", "Integration")]
	[Trait("OS", "Windows")]
	[SupportedOSPlatform("windows")]
	public async Task GivenARealDriversWindowWhenTheTokenIsCancelledThenItCloses()
	{
		// Arrange — shows a window for a moment, so only where the test printers are installed
		string? output = Environment.GetEnvironmentVariable(IntegrationEnvironment.WindowsOutputVariable);
		Assert.SkipWhen(string.IsNullOrEmpty(output), "The test printers aren't installed.");
		GdiRasterPrinter driver = new GdiRasterPrinter();
		GdiJobSettings settings = new GdiJobSettings { PrinterName = "Latiprimere Retained", Options = PrintOptions.Default };
		using CancellationTokenSource cancellation = new CancellationTokenSource();
		Task<DriverSettings?> showing = StaThread.RunAsync(() => driver.ShowSettings(settings, 0, cancellation.Token), cancellation.Token);

		// Act
		await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
		bool wasOpen = !showing.IsCompleted;
		await cancellation.CancelAsync();

		// Assert
		Assert.True(wasOpen);
		await Assert.ThrowsAnyAsync<OperationCanceledException>
		(
			() => showing.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)
		);
	}

	/// <summary>Makes a DEVMODE for A4.</summary>
	private static byte[] MakeDevMode(short orientation)
	{
		DevMode devMode = new DevMode
		{
			Size = (ushort)Marshal.SizeOf<DevMode>(),
			Fields = DevModeConstants.FieldPaperSize | DevModeConstants.FieldOrientation,
			PaperSize = 9,
			Orientation = orientation
		};

		return MemoryMarshal.AsBytes(new ReadOnlySpan<DevMode>(in devMode)).ToArray();
	}

	/// <summary>Makes a printer that lists A4.</summary>
	private WindowsPrinter MakePrinter()
	{
		FakeWinSpool spool = new FakeWinSpool();
		WindowsPaperRecord paper = new WindowsPaperRecord
		{
			Id = 9,
			Name = "A4",
			WidthTenthsOfMillimetre = 2100,
			HeightTenthsOfMillimetre = 2970
		};

		spool.SetCapabilities("Office", new WindowsCapabilitiesRecord { Papers = [paper] });
		spool.AddPrinter(new WindowsPrinterRecord { Name = "Office" });
		WindowsPrintContext context = new WindowsPrintContextBuilder().WithSpool(spool).WithGdi(this.gdi).Build();

		PrinterInfo info = new PrinterInfo { Id = "windows:Office", Name = "Office" };

		return new WindowsPrinter(context, "Office", driverName: null, portName: null, info);
	}
}
