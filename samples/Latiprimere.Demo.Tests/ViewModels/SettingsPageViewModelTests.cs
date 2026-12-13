using System.Text.Json;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Printing;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Demo.ViewModels.Options;
using Latiprimere.Demo.ViewModels.Printers;
using Latiprimere.Ipp;
using Latiprimere.Windows;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels;

public sealed class SettingsPageViewModelTests
{
	private readonly FakeSettingsStore store = new FakeSettingsStore();          // Where the page saves
	private readonly FakePrintServices printServices = new FakePrintServices(); // Built again when applied
	private readonly SessionPasswords passwords = new SessionPasswords();       // The session's passwords
	private readonly CurrentSettings settings;                                   // The settings in use

	public SettingsPageViewModelTests()
	{
		this.settings = TestPrinters.Settings(this.store);
	}

	[Fact]
	public async Task GivenSavedSettingsWhenShownThenEveryOptionIsShownAndNothingIsToApply()
	{
		// Arrange
		DemoSettings saved = SettingsChangesTests.EveryOption();

		await this.settings.SaveAsync(saved, TestContext.Current.CancellationToken);

		// Act
		using SettingsPageViewModel page = this.CreatePage();

		// Assert
		Assert.False(page.IsDirty);
		Assert.False(page.ApplyCommand.CanExecute(null));
		Assert.False(page.RevertCommand.CanExecute(null));
		Assert.False(page.Demo.UseCups);
		Assert.Equal(2m, page.Demo.StatusPollInterval.Value);
		Assert.Equal("localhost:631", page.Cups.Server.Text);
		Assert.Equal("latiprimere", page.Cups.SignIn.UserName.Text);
		Assert.Equal("Office", Assert.Single(page.Windows.QueueUris.Rows).First);
		Assert.True(page.Windows.FindWsdPrintersByUuid);
		Assert.True(page.Windows.RequireIppsForWsdPrinters);
		Assert.Equal(300m, page.Windows.MaxRenderDpi.Value);
		Assert.Equal(WindowsPdfRendering.Vector, page.Windows.PdfRendering);
		Assert.Equal(4m, page.Ipp.DiscoveryDuration.Value);
		Assert.Null(page.Ipp.UploadStallTimeout.Value);
		Assert.Equal(0m, page.Ipp.BusyRetryDuration.Value);
		Assert.Equal("office", Assert.Single(page.Ipp.SignIn.PrinterSignIns!.Rows).Second);
		Assert.Equal([IppRasterFormat.AppleRaster, IppRasterFormat.PwgRaster, IppRasterFormat.Pclm], page.Ipp.RasterFormats.Formats.Select(format => format.Format));
		Assert.False(page.Ipp.RasterFormats.Formats[2].IsOn);
		Assert.Null(page.Pdfium.RenderTimeout.Value);
	}

	[Fact]
	public async Task GivenEverySectionShownWhenAppliedUnchangedThenTheSavedSettingsAreKeptAsTheyWere()
	{
		// Arrange
		DemoSettings saved = SettingsChangesTests.EveryOption();

		await this.settings.SaveAsync(saved, TestContext.Current.CancellationToken);
		using SettingsPageViewModel page = this.CreatePage();

		// Act: an edit and its undoing, so there is something to apply
		page.Demo.UseCups = true;
		page.Demo.UseCups = false;
		bool dirtyAfterUndo = page.IsDirty;
		page.Cups.Server.Text = "printserver:631";
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.False(dirtyAfterUndo);
		Assert.Equivalent(saved with { Cups = saved.Cups with { Server = "printserver:631" } }, this.settings.Current, strict: true);
		Assert.Single(this.printServices.Applied);
		Assert.False(page.IsDirty);
	}

	[Fact]
	public void GivenAnEditWhenMadeThenItCanBeAppliedOrRevertedAndRevertPutsItBack()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		// Act
		page.Ipp.EnableDiscovery = false;
		bool dirty = page.IsDirty;
		bool canApply = page.ApplyCommand.CanExecute(null);
		page.RevertCommand.Execute(null);

		// Assert
		Assert.True(dirty);
		Assert.True(canApply);
		Assert.True(page.Ipp.EnableDiscovery);
		Assert.False(page.IsDirty);
		Assert.Empty(this.store.Saved);
	}

	[Fact]
	public async Task GivenValuesTheLibraryRefusesWhenAppliedThenEachIsShownBesideItsFieldAndNothingIsSaved()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		page.Demo.StatusPollInterval.Value = 0;
		page.Ipp.DiscoveryDuration.Value = -1;
		page.Ipp.PrinterUris.AddCommand.Execute(null);
		page.Ipp.PrinterUris.Rows[0].First = "printer.local";
		page.Cups.Fingerprints.AddCommand.Execute(null);
		page.Cups.Fingerprints.AddCommand.Execute(null);
		page.Cups.Fingerprints.Rows[0].First = PrintSystemSetupTests.Fingerprint;
		page.Cups.Fingerprints.Rows[1].First = "AB:CD";
		page.Pdfium.MaxDocumentBytes.Value = 1.5m;

		// Act
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.True(page.HasRefusals);
		Assert.Equal(DemoStrings.PollIntervalInvalid, page.Demo.StatusPollInterval.Error);
		Assert.NotNull(page.Ipp.DiscoveryDuration.Error);
		Assert.Equal(DemoStrings.FormatPrinterUriInvalid("printer.local"), page.Ipp.PrinterUris.Rows[0].Error);
		Assert.Null(page.Cups.Fingerprints.Rows[0].Error);
		Assert.Equal(DemoStrings.FingerprintInvalid, page.Cups.Fingerprints.Rows[1].Error);
		Assert.Equal(DemoStrings.WholeNumberNeeded, page.Pdfium.MaxDocumentBytes.Error);
		Assert.Empty(page.OtherErrors);
		Assert.True(page.IsDirty);
		Assert.Empty(this.store.Saved);
		Assert.Empty(this.printServices.Applied);
	}

	[Fact]
	public async Task GivenARefusedValueCorrectedWhenAppliedAgainThenItIsSavedAndTheErrorsCleared()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		page.Ipp.ConnectTimeout.Value = -3;
		await page.ApplyCommand.ExecuteAsync(null);

		// Act
		page.Ipp.ConnectTimeout.Value = 3;
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.False(page.HasRefusals);
		Assert.Null(page.Ipp.ConnectTimeout.Error);
		Assert.Equal(TimeSpan.FromSeconds(3), this.settings.Current.Ipp.ConnectTimeout);
		Assert.Single(this.printServices.Applied);
	}

	[Fact]
	public async Task GivenPasswordsTypedWhenAppliedThenTheyAreKeptForTheSessionAndNeverSaved()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		page.Ipp.SignIn.UserName.Text = "everyone";
		page.Ipp.SignIn.Password = "every-password";
		page.Ipp.SignIn.PrinterSignIns!.AddCommand.Execute(null);
		page.Ipp.SignIn.PrinterSignIns.Rows[0].First = "ipps://192.168.1.20/ipp/print";
		page.Ipp.SignIn.PrinterSignIns.Rows[0].Second = "office";
		page.Ipp.SignIn.PrinterSignIns.Rows[0].Password = "office-password";
		page.Cups.SignIn.UserName.Text = "latiprimere";
		page.Cups.SignIn.Password = "test-password";

		// Act
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		string json = JsonSerializer.Serialize(this.settings.Current, DemoSettingsJsonContext.Default.DemoSettings);

		Assert.Equal("every-password", this.passwords.Get(new PasswordKey(PrintSystemScope.IppPrinters)));
		Assert.Equal("office-password", this.passwords.Get(new PasswordKey(PrintSystemScope.IppPrinters, "ipps://192.168.1.20/ipp/print")));
		Assert.Equal("test-password", this.passwords.Get(new PasswordKey(PrintSystemScope.CupsServer)));
		Assert.DoesNotContain("every-password", json, StringComparison.Ordinal);
		Assert.DoesNotContain("office-password", json, StringComparison.Ordinal);
		Assert.DoesNotContain("test-password", json, StringComparison.Ordinal);
		Assert.Equal(string.Empty, page.Ipp.SignIn.Password);
		Assert.True(page.Ipp.SignIn.PasswordGiven);
		Assert.True(page.Ipp.SignIn.PrinterSignIns.Rows[0].PasswordGiven);
		Assert.False(page.Windows.SignIn.PasswordGiven);
		Assert.False(page.IsDirty);
	}

	[Fact]
	public void GivenOnlyAPasswordTypedWhenShownThenThereIsSomethingToApply()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		// Act
		page.Windows.SignIn.Password = "every-password";

		// Assert
		Assert.True(page.IsDirty);
	}

	[Fact]
	public async Task GivenPasswordsTypedWhenTheSettingsAreRefusedThenThePasswordsGivenBeforeAreKept()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		this.passwords.Set(new PasswordKey(PrintSystemScope.IppPrinters), "before");
		page.Ipp.SignIn.Password = "after";
		page.Ipp.ConnectTimeout.Value = -1;

		// Act
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("before", this.passwords.Get(new PasswordKey(PrintSystemScope.IppPrinters)));
		Assert.Equal("after", page.Ipp.SignIn.Password);
	}

	[Fact]
	public async Task GivenASectionChangedWhenItsDefaultsAreRestoredThenItShowsThemAndTheOthersKeepTheirEdits()
	{
		// Arrange
		await this.settings.SaveAsync(SettingsChangesTests.EveryOption(), TestContext.Current.CancellationToken);
		using SettingsPageViewModel page = this.CreatePage();

		// Act
		page.Ipp.RestoreDefaultsCommand.Execute(null);

		// Assert
		Assert.True(page.Ipp.EnableDiscovery);
		Assert.Empty(page.Ipp.PrinterUris.Rows);
		Assert.Equal((decimal)IppNetworkOptions.DefaultUploadStallTimeout.TotalSeconds, page.Ipp.UploadStallTimeout.Value);
		Assert.Equal("localhost:631", page.Cups.Server.Text);
		Assert.True(page.IsDirty);
		Assert.Empty(this.store.Saved.Skip(1));
	}

	[Fact]
	public async Task GivenAPrinterOnPort9100AddedWhenAppliedThenItIsSavedWithItsName()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		page.AppSocket.Printers.AddCommand.Execute(null);
		page.AppSocket.Printers.Rows[0].First = " socket://192.168.1.30 ";
		page.AppSocket.Printers.Rows[0].Second = "Dock 3 labels";
		page.AppSocket.DefaultPrinterAddress.Text = "socket://192.168.1.30";
		page.AppSocket.BusyRetryDuration.Value = 0;

		// Act
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.False(page.HasRefusals);
		SocketPrinter printer = Assert.Single(this.settings.Current.AppSocket.Printers);
		Assert.Equal("socket://192.168.1.30", printer.Address);
		Assert.Equal("Dock 3 labels", printer.Name);
		Assert.Equal("socket://192.168.1.30", this.settings.Current.AppSocket.DefaultPrinterAddress);
		Assert.Equal(TimeSpan.Zero, this.settings.Current.AppSocket.BusyRetryDuration);
		Assert.Single(this.printServices.Applied);
	}

	[Fact]
	public async Task GivenAPrinterOnPort9100WithABadAddressWhenAppliedThenTheRowSaysWhyAndNothingIsSaved()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		page.AppSocket.Printers.AddCommand.Execute(null);
		page.AppSocket.Printers.Rows[0].First = "192.168.1.30:9100";
		page.AppSocket.UploadStallTimeout.Value = 0;

		// Act
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.True(page.HasRefusals);
		Assert.Equal(DemoStrings.FormatSocketAddressInvalid("192.168.1.30:9100"), page.AppSocket.Printers.Rows[0].Error);
		Assert.NotNull(page.AppSocket.UploadStallTimeout.Error);
		Assert.Empty(this.store.Saved);
	}

	[Fact]
	public async Task GivenEmptyTimesThatMayBeWhenAppliedThenTheyHaveNoLimit()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		page.Ipp.UploadStallTimeout.Value = null;
		page.AppSocket.UploadStallTimeout.Value = null;
		page.Pdfium.RenderTimeout.Value = null;
		page.Pdfium.MaxOpenDocumentBytes.Value = 4_194_304;

		// Act
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(Timeout.InfiniteTimeSpan, this.settings.Current.Ipp.UploadStallTimeout);
		Assert.Equal(Timeout.InfiniteTimeSpan, this.settings.Current.AppSocket.UploadStallTimeout);
		Assert.Equal(Timeout.InfiniteTimeSpan, this.settings.Current.Pdfium.RenderTimeout);
		Assert.Equal(4_194_304, this.settings.Current.Pdfium.MaxOpenDocumentBytes);
	}

	[Fact]
	public async Task GivenAnEmptyTimeThatMustBeGivenWhenAppliedThenItIsRefused()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();

		page.Cups.ConnectTimeout.Value = null;

		// Act
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(DemoStrings.ValueMissing, page.Cups.ConnectTimeout.Error);
		Assert.Empty(this.store.Saved);
	}

	[Fact]
	public async Task GivenRasterFormatsReorderedAndOneTurnedOffWhenAppliedThenSavedInTheirNewOrder()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();
		RasterFormatViewModel pclm = page.Windows.RasterFormats.Formats.Single(format => format.Format == IppRasterFormat.Pclm);
		RasterFormatViewModel apple = page.Windows.RasterFormats.Formats.Single(format => format.Format == IppRasterFormat.AppleRaster);

		// Act
		pclm.MoveUpCommand.Execute(null);
		pclm.MoveUpCommand.Execute(null);
		pclm.MoveUpCommand.Execute(null);
		apple.IsOn = false;
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal([IppRasterFormat.Pclm, IppRasterFormat.PwgRaster], this.settings.Current.Windows.IppRasterFormats);
	}

	[Fact]
	public async Task GivenARowRemovedWhenAppliedThenItIsGone()
	{
		// Arrange
		await this.settings.SaveAsync(SettingsChangesTests.EveryOption(), TestContext.Current.CancellationToken);
		using SettingsPageViewModel page = this.CreatePage();

		// Act
		page.Ipp.PrinterUris.Rows[0].RemoveCommand.Execute(null);
		await page.ApplyCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(this.settings.Current.Ipp.PrinterUris);
	}

	[Fact]
	public async Task GivenThePageUneditedWhenTheSettingsChangeElsewhereThenItShowsThem()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();
		SettingsChanges changes = TestPrinters.Changes(this.settings, this.printServices, this.passwords);

		// Act
		await changes.ApplyAsync(this.settings.Current with { Ipp = new IppSettings { PrinterUris = ["ipp://localhost:8631/ipp/print"] } }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("ipp://localhost:8631/ipp/print", Assert.Single(page.Ipp.PrinterUris.Rows).First);
		Assert.False(page.IsDirty);
		Assert.Null(page.Notice);
	}

	[Fact]
	public async Task GivenThePageEditedWhenTheSettingsChangeElsewhereThenItKeepsTheEditsAndSaysSo()
	{
		// Arrange
		using SettingsPageViewModel page = this.CreatePage();
		SettingsChanges changes = TestPrinters.Changes(this.settings, this.printServices, this.passwords);

		page.Cups.Server.Text = "printserver:631";

		// Act
		await changes.ApplyAsync(this.settings.Current with { Ipp = new IppSettings { PrinterUris = ["ipp://localhost:8631/ipp/print"] } }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("printserver:631", page.Cups.Server.Text);
		Assert.Empty(page.Ipp.PrinterUris.Rows);
		Assert.Equal(DemoStrings.SettingsChangedElsewhere, page.Notice);
	}

	[Fact]
	public async Task GivenPrintSystemsRefusedOrSkippedWhenThePageOpensThenItShowsThem()
	{
		// Arrange
		this.printServices.RefusedSettings = [new ErrorInfo("Refused", "Why")];
		this.printServices.RecordListing(new PrinterListing
		{
			Printers = [],
			SkippedPrintSystems = [new SkippedPrintSystem { PrintSystemName = "CUPS", Exception = new PrintException("CUPS isn't running.") }],
		});
		using SettingsPageViewModel page = this.CreatePage();

		// Act
		page.Activate();
		await page.ActivationTask;

		// Assert
		Assert.Equal("Refused", Assert.Single(page.RefusedSettings).Title);
		Assert.Equal("CUPS", Assert.Single(page.SkippedPrintSystems).Skipped.PrintSystemName);
	}

	[Fact]
	public async Task GivenEditsThatLeaveAPrintSystemSkippedWhenAppliedThenThePageSaysWhichAndWhy()
	{
		// Arrange: print systems that, once built again, skip CUPS for want of a password
		FakePrinterCatalog catalog = new FakePrinterCatalog();

		catalog.Skipped.Add(new SkippedPrintSystem { PrintSystemName = "CUPS", Exception = new PrintAuthenticationException("CUPS asked for a password.") });
		this.printServices.Catalog = catalog;

		using SettingsPageViewModel page = this.CreatePage();

		page.Activate();
		page.Cups.Server.Text = "localhost:631";

		// Act
		await page.ApplyCommand.ExecuteAsync(null);
		await page.StatusTask;

		// Assert
		SkippedPrintSystemViewModel skipped = Assert.Single(page.SkippedPrintSystems);

		Assert.Equal(ErrorFixKind.SignIn, skipped.Fix?.Kind);
		Assert.Single(this.printServices.SkippedPrintSystems);
	}

	private SettingsPageViewModel CreatePage()
	{
		return new SettingsPageViewModel(
			TestPrinters.Changes(this.settings, this.printServices, this.passwords),
			this.printServices,
			this.passwords,
			TestPrinters.Paths);
	}
}
