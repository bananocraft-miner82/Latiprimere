using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Scanning;
using Latiprimere.Scanning.Dialogs.Avalonia;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels;

/// <summary>
/// The Scan page (ADR 0091): the scanners listed, what the one chosen offers, and a scan saved, shown and printed.
/// </summary>
public sealed class ScanPageViewModelTests : IDisposable
{
	private readonly TemporaryDirectory folder = new TemporaryDirectory(); // Where the scan is kept
	private readonly FakeScanServices scanning = new FakeScanServices();   // The scanner
	private readonly FakeViewServices view = new FakeViewServices();       // The save dialog
	private readonly DesignHandoff handoff = new DesignHandoff();          // What the Print tab takes
	private readonly FakeScanDialogs dialogs = new FakeScanDialogs();      // The scan dialog
	private readonly CurrentSettings settings = TestPrinters.Settings(new FakeSettingsStore());

	private readonly FakePrintServices printing = new FakePrintServices { Rasterizer = new FakeRasterizer() };

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}

	[Fact]
	public async Task GivenAScannerWhenThePageOpensThenItIsChosenAndWhatItDoesIsOffered()
	{
		// Arrange
		using ScanPageViewModel page = this.CreatePage();

		// Act
		await ScanPageViewModelTests.OpenAsync(page);

		// Assert
		Assert.Equal(FakeScanServices.ScannerId, page.SelectedScanner?.Id);
		Assert.Equal("Idle. Feeder: has paper.", page.StatusText);
		Assert.Equal(["Automatic", "Glass", "Feeder"], page.Sources.Select(choice => choice.Label));
		Assert.Equal(["Automatic", "Grey", "Colour"], page.Colours.Select(choice => choice.Label));
		Assert.Equal([null, 100, 300], page.Resolutions.Select(choice => choice.Value));
		Assert.Equal([null, MediaSize.A4, MediaSize.A5, MediaSize.Letter, MediaSize.Legal], page.Papers.Select(choice => choice.Value));
		Assert.False(page.CanScanTwoSided);
		Assert.True(page.ScanCommand.CanExecute(null));
		Assert.Null(page.Error);
	}

	[Fact]
	public async Task GivenNoScannerWhenThePageOpensThenSaysSoAndCannotScan()
	{
		// Arrange
		this.scanning.HasScanner = false;
		using ScanPageViewModel page = this.CreatePage();

		// Act
		await ScanPageViewModelTests.OpenAsync(page);

		// Assert
		Assert.Contains("No scanners found", page.ListMessage, StringComparison.Ordinal);
		Assert.False(page.ScanCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenOptionsChosenWhenScannedThenTheScannerGetsThemAndThePagesAreShownSavedAndPrinted()
	{
		// Arrange
		string saved = Path.Combine(this.folder.FullPath, "kept.pdf");
		this.view.OutputFile = saved;
		using ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);
		page.SelectedSource = page.Sources[2];
		page.SelectedColour = page.Colours[1];
		page.SelectedResolution = page.Resolutions[1];
		page.SelectedPaper = page.Papers[1];

		// Act
		await page.ScanCommand.ExecuteAsync(null);
		await page.NextPageCommand.ExecuteAsync(null);
		await page.SaveCommand.ExecuteAsync(null);
		page.PrintCommand.Execute(null);

		// Assert
		ScanOptions options = Assert.Single(this.scanning.Started);
		Assert.Equal(new ScanOptions { Source = ScanSource.Feeder, ColorMode = ScanColorMode.Grayscale, Resolution = 100, MediaSize = MediaSize.A4 }, options);
		Assert.True(this.scanning.Job.IsDisposed);
		Assert.Null(page.Error);
		Assert.Null(page.StatusText);
		Assert.Equal("Page 2 of 2", page.PageText);
		Assert.NotNull(page.Picture?.Pixels);
		Assert.False(page.NextPageCommand.CanExecute(null));
		Assert.Equal("%PDF"u8.ToArray(), (await File.ReadAllBytesAsync(saved, TestContext.Current.CancellationToken))[..4]);
		Assert.Equal(Path.Combine(this.folder.FullPath, ScanPageViewModel.ScannedFileName), this.handoff.Pending);
	}

	[Fact]
	public async Task GivenAJamPartwayWhenScannedThenShowsThePagesBeforeItAndWhy()
	{
		// Arrange
		this.scanning.Job = new FakeScanJob { Failure = new ScanException("Paper jam.") { Reason = ScanFailureReason.FeederJam } };
		using ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);

		// Act
		await page.ScanCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("Scanning failed", page.Error?.Title);
		Assert.Equal("Paper jam.", page.Error?.Message);
		Assert.Contains("partway", page.Result, StringComparison.Ordinal);
		Assert.True(page.SaveCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenNothingScannedWhenItFailsThenThereIsNothingToSave()
	{
		// Arrange
		this.scanning.Job = new FakeScanJob { Pages = 0, Failure = new ScanException("The feeder is empty.") { Reason = ScanFailureReason.FeederEmpty } };
		using ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);

		// Act
		await page.ScanCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("The feeder is empty.", page.Error?.Message);
		Assert.Null(page.Result);
		Assert.False(page.SaveCommand.CanExecute(null));
		Assert.False(page.PrintCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenAScanWhenTheDemoClosesThenItsCopyIsDeleted()
	{
		// Arrange
		ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);
		await page.ScanCommand.ExecuteAsync(null);
		string copy = page.ScannedFile!;
		bool before = File.Exists(copy);

		// Act
		page.Dispose();

		// Assert
		Assert.True(before);
		Assert.False(File.Exists(copy));
	}

	[Fact]
	public async Task GivenAScanGoingOnWhenAnotherPageIsOpenedThenItGoesOnUntilCancelled()
	{
		// Arrange
		this.scanning.Job = new FakeScanJob { Waits = true };
		using ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);
		Task scan = page.ScanCommand.ExecuteAsync(null);

		// Act
		page.Deactivate();
		bool refresh = page.RefreshCommand.CanExecute(null);
		bool goesOn = !scan.IsCompleted;
		page.ScanCancelCommand.Execute(null);
		await scan;

		// Assert
		Assert.True(goesOn);
		Assert.False(refresh);
		Assert.True(page.RefreshCommand.CanExecute(null));
		Assert.Equal("Cancelled.", page.Result);
		Assert.Null(page.Error);
		Assert.True(this.scanning.Job.IsDisposed);
		Assert.False(page.SaveCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenAScanWhenItStartsAndEndsThenTheOtherButtonsAreToldEachTime()
	{
		// Arrange — a button asks whether it can be used only when it is told to
		this.scanning.Job = new FakeScanJob { Waits = true };
		using ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);
		IRelayCommand[] commands = [page.RefreshCommand, page.SaveAddressesCommand, page.ScanWithDialogCommand, page.TrustCommand];
		bool[] shown = [true, true, true, true];

		for (int index = 0; index < commands.Length; index++)
		{
			int button = index;
			commands[button].CanExecuteChanged += (_, _) => shown[button] = commands[button].CanExecute(null);
		}

		// Act
		Task scan = page.ScanCommand.ExecuteAsync(null);
		bool[] during = [.. shown];
		page.ScanCancelCommand.Execute(null);
		await scan;

		// Assert — no certificate was refused, so there is none to trust
		Assert.Equal([false, false, false, false], during);
		Assert.Equal([true, true, true, false], shown);
	}

	[Fact]
	public async Task GivenAddressesTypedWhenSavedThenTheyAreKeptAndThoseRefusedAreNot()
	{
		// Arrange
		using ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);

		// Act
		page.Addresses = "http://192.0.2.20/eSCL\r\n http://192.0.2.21/eSCL";
		await page.SaveAddressesCommand.ExecuteAsync(null);
		IReadOnlyList<string> kept = this.settings.Current.Scanning.Scanners;

		this.scanning.SettingsFailure = new ArgumentException("Not an address.");
		page.Addresses = "upstairs";
		await page.SaveAddressesCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(["http://192.0.2.20/eSCL", "http://192.0.2.21/eSCL"], kept);
		Assert.Same(kept, this.settings.Current.Scanning.Scanners);
		Assert.Equal("Not an address.", page.Error?.Message);
	}

	[Fact]
	public async Task GivenACertificateRefusedWhenTrustedThenItsFingerprintIsKeptAndTheScannerListed()
	{
		// Arrange
		this.scanning.ListingFailure = new ScanCertificateException("Not trusted.") { CertificateFingerprint = "AB12" };
		using ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);
		await page.RefreshCommand.ExecuteAsync(null);
		string? refused = page.RefusedFingerprint;
		this.scanning.ListingFailure = null;

		// Act
		await page.TrustCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("AB12", refused);
		Assert.Equal(["AB12"], this.settings.Current.Scanning.TrustedCertificateFingerprints);
		Assert.Null(page.RefusedFingerprint);
		Assert.Null(page.Error);
		Assert.Single(page.Scanners);
	}

	/// <summary>
	/// Opens the page, and waits for its scanner to be read.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>A task that completes when it is.</returns>
	private static async Task OpenAsync(ScanPageViewModel page)
	{
		page.Activate();
		await page.ActivationTask;
		await page.SelectionTask;
	}

	[Fact]
	public async Task GivenTheDialogWhenPagesAreScannedThenTheyAreShownAsOnePdf()
	{
		// Arrange
		this.dialogs.Pages = new ScannedPages([new ScannedPage(FakeScanJob.Page, 100), new ScannedPage(FakeScanJob.Page, 100)]);
		using ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);

		// Act
		await page.ScanWithDialogCommand.ExecuteAsync(null);

		// Assert
		Assert.Null(page.Error);
		Assert.Equal([FakeScanServices.ScannerId], this.dialogs.Shown);
		Assert.True(page.PrintCommand.CanExecute(null));
		Assert.StartsWith("Scanned to a PDF of", page.Result, StringComparison.Ordinal);
		Assert.StartsWith("%PDF", await File.ReadAllTextAsync(page.ScannedFile!, TestContext.Current.CancellationToken), StringComparison.Ordinal);
		Assert.Throws<ObjectDisposedException>(() => this.dialogs.Pages[0].Jpeg);
	}

	[Fact]
	public async Task GivenAScanWhenTheDialogIsCancelledThenTheScanStays()
	{
		// Arrange
		using ScanPageViewModel page = this.CreatePage();
		await ScanPageViewModelTests.OpenAsync(page);
		await page.ScanCommand.ExecuteAsync(null);
		(string? File, string? Result) before = (page.ScannedFile, page.Result);

		// Act
		await page.ScanWithDialogCommand.ExecuteAsync(null);
		page.HasTextButtons = true;
		await page.ScanWithDialogCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal([PageButtonStyle.Icons, PageButtonStyle.Text], this.dialogs.Buttons);
		Assert.NotNull(before.File);
		Assert.Equal(before, (page.ScannedFile, page.Result));
		Assert.Null(page.Error);
	}

	/// <summary>
	/// Makes the page.
	/// </summary>
	/// <returns>The page.</returns>
	private ScanPageViewModel CreatePage()
	{
		return new ScanPageViewModel(this.scanning, this.printing, this.settings, new DemoPaths(this.folder.FullPath), this.view, this.handoff, this.dialogs);
	}
}
