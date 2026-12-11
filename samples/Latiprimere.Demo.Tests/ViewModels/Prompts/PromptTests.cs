using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Printing;
using Latiprimere.Demo.ViewModels.Prompts;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Prompts;

public sealed class PromptTests
{
	private static readonly Uri PrinterUri = new Uri("ipps://192.168.1.20/ipp/print");

	private readonly FakeSettingsStore store = new FakeSettingsStore();           // Where the prompts save
	private readonly FakePrintServices printServices = new FakePrintServices();  // Built again by the prompts
	private readonly SessionPasswords passwords = new SessionPasswords();        // Where a password goes
	private readonly CupsCertificateTrust cupsTrust = new CupsCertificateTrust(); // Knows the CUPS certificate refused
	private readonly CurrentSettings settings;                                    // The settings in use
	private readonly SettingsChanges changes;                                     // Saves and applies
	private int closed;                                                           // How often a prompt closed

	public PromptTests()
	{
		this.settings = TestPrinters.Settings(this.store);
		this.changes = TestPrinters.Changes(this.settings, this.printServices, this.passwords, this.cupsTrust);
	}

	[Fact]
	public async Task GivenASignInForCupsWhenConfirmedThenThePasswordIsKeptTheUserNameSavedAndCupsBuiltAgain()
	{
		// Arrange
		SignInPromptViewModel prompt = new SignInPromptViewModel("CUPS", this.changes, this.passwords, this.Close);

		prompt.UserName = " latiprimere ";
		prompt.Password = "test-password";

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		Assert.False(prompt.CanChooseTarget);
		Assert.Equal(PrintSystemScope.CupsServer, prompt.Target.Scope);
		Assert.Equal("test-password", this.passwords.Get(new PasswordKey(PrintSystemScope.CupsServer)));
		Assert.Equal("latiprimere", Assert.Single(this.store.Saved).Cups.SignInUserName);
		Assert.Single(this.printServices.Applied);
		Assert.Null(prompt.Error);
		Assert.Equal(1, this.closed);
	}

	[Fact]
	public async Task GivenASignInForWindowsWhenConfirmedThenGoesToItsPdfsOverIpp()
	{
		// Arrange
		SignInPromptViewModel prompt = new SignInPromptViewModel("Windows", this.changes, this.passwords, this.Close)
		{
			UserName = "office",
			Password = "office-password",
		};

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("office-password", this.passwords.Get(new PasswordKey(PrintSystemScope.WindowsIpp)));
		Assert.Equal("office", Assert.Single(this.store.Saved).Windows.IppSignInUserName);
	}

	[Fact]
	public async Task GivenASignInForAnUnknownPrintSystemWhenOpenedThenOffersAChoiceNetworkPrintersFirstWithTheSavedUserName()
	{
		// Arrange
		await this.settings.SaveAsync(new DemoSettings { Ipp = new IppSettings { SignInUserName = "everyone" }, Cups = new CupsSettings { SignInUserName = "cups-user" } }, TestContext.Current.CancellationToken);

		// Act
		SignInPromptViewModel prompt = new SignInPromptViewModel(null, this.changes, this.passwords, this.Close);
		string first = prompt.UserName;

		prompt.Target = PrintSystemChoice.For("CUPS")!;

		// Assert
		Assert.True(prompt.CanChooseTarget);
		Assert.Equal("everyone", first);
		Assert.Equal("cups-user", prompt.UserName);
	}

	[Fact]
	public async Task GivenASignInWithoutAPasswordWhenConfirmedThenSaysSoAndChangesNothing()
	{
		// Arrange
		SignInPromptViewModel prompt = new SignInPromptViewModel("IPP", this.changes, this.passwords, this.Close) { UserName = "everyone" };

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(DemoStrings.PasswordMissing, prompt.Error);
		Assert.Empty(this.store.Saved);
		Assert.Empty(this.printServices.Applied);
		Assert.Equal(0, this.closed);
	}

	[Fact]
	public async Task GivenACertificateRefusedByANetworkPrinterWhenTrustedAtItsAddressThenItsFingerprintIsSavedForThatAddress()
	{
		// Arrange
		ErrorFix fix = new ErrorFix(ErrorFixKind.TrustCertificate, "IPP", PrintSystemSetupTests.Fingerprint, PromptTests.PrinterUri);
		TrustCertificatePromptViewModel prompt = new TrustCertificatePromptViewModel(fix, this.cupsTrust, this.changes, this.Close);

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		DemoSettings saved = Assert.Single(this.store.Saved);
		PrinterFingerprint pinned = Assert.Single(saved.Ipp.PrinterCertificateFingerprints);

		Assert.True(prompt.CanTrustAtAddress);
		Assert.Equal(PromptTests.PrinterUri.AbsoluteUri, pinned.PrinterUri);
		Assert.Equal(PrintSystemSetupTests.Fingerprint, pinned.Fingerprint);
		Assert.Empty(saved.Ipp.TrustedCertificateFingerprints);
		Assert.Single(this.printServices.Applied);
		Assert.Equal(1, this.closed);
	}

	[Fact]
	public async Task GivenACertificateAlreadyPinnedAtAnAddressWhenAnotherIsTrustedThereThenItTakesItsPlace()
	{
		// Arrange
		await this.settings.SaveAsync(
			new DemoSettings { Ipp = new IppSettings { PrinterCertificateFingerprints = [new PrinterFingerprint { PrinterUri = PromptTests.PrinterUri.AbsoluteUri, Fingerprint = PrintSystemSetupTests.OtherFingerprint }] } },
			TestContext.Current.CancellationToken);
		ErrorFix fix = new ErrorFix(ErrorFixKind.TrustCertificate, "IPP", PrintSystemSetupTests.Fingerprint, PromptTests.PrinterUri);
		TrustCertificatePromptViewModel prompt = new TrustCertificatePromptViewModel(fix, this.cupsTrust, this.changes, this.Close);

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(PrintSystemSetupTests.Fingerprint, Assert.Single(this.settings.Current.Ipp.PrinterCertificateFingerprints).Fingerprint);
	}

	[Fact]
	public async Task GivenACertificateRefusedByANetworkPrinterWhenTrustedAtAnyAddressThenItsFingerprintIsSavedForEvery()
	{
		// Arrange
		ErrorFix fix = new ErrorFix(ErrorFixKind.TrustCertificate, "IPP", PrintSystemSetupTests.Fingerprint, PromptTests.PrinterUri);
		TrustCertificatePromptViewModel prompt = new TrustCertificatePromptViewModel(fix, this.cupsTrust, this.changes, this.Close) { TrustAtAddress = false };

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		DemoSettings saved = Assert.Single(this.store.Saved);

		Assert.Equal([PrintSystemSetupTests.Fingerprint], saved.Ipp.TrustedCertificateFingerprints);
		Assert.Empty(saved.Ipp.PrinterCertificateFingerprints);
	}

	[Fact]
	public async Task GivenACertificateRefusedForAWindowsPdfOverIppWhenTrustedThenGoesToWindowsOptions()
	{
		// Arrange
		ErrorFix atAddress = new ErrorFix(ErrorFixKind.TrustCertificate, "Windows", PrintSystemSetupTests.Fingerprint, PromptTests.PrinterUri);
		ErrorFix anywhere = new ErrorFix(ErrorFixKind.TrustCertificate, "Windows", PrintSystemSetupTests.OtherFingerprint);

		// Act
		await new TrustCertificatePromptViewModel(atAddress, this.cupsTrust, this.changes, this.Close).ConfirmCommand.ExecuteAsync(null);
		await new TrustCertificatePromptViewModel(anywhere, this.cupsTrust, this.changes, this.Close).ConfirmCommand.ExecuteAsync(null);

		// Assert
		WindowsSettings windows = this.settings.Current.Windows;

		Assert.Equal(PrintSystemSetupTests.Fingerprint, Assert.Single(windows.IppPrinterCertificateFingerprints).Fingerprint);
		Assert.Equal([PrintSystemSetupTests.OtherFingerprint], windows.IppTrustedCertificateFingerprints);
		Assert.Empty(this.settings.Current.Ipp.TrustedCertificateFingerprints);
	}

	[Fact]
	public async Task GivenACupsServerCertificateRefusedByTheDemosCheckWhenTrustedThenItsFingerprintIsSavedForCups()
	{
		// Arrange
		using X509Certificate2 certificate = CupsCertificateTrustTests.SelfSigned();

		this.cupsTrust.CreateCallback([])(this, certificate, null, SslPolicyErrors.RemoteCertificateChainErrors);

		ErrorFix fix = new ErrorFix(ErrorFixKind.TrustCupsCertificate, "CUPS");
		TrustCertificatePromptViewModel prompt = new TrustCertificatePromptViewModel(fix, this.cupsTrust, this.changes, this.Close);

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(PrintSystemScope.CupsServer, prompt.Target.Scope);
		Assert.False(prompt.CanTrustAtAddress);
		Assert.Equal([CupsCertificateTrust.FingerprintOf(certificate)], this.settings.Current.Cups.TrustedCertificateFingerprints);
		Assert.True(this.cupsTrust.CreateCallback(this.settings.Current.Cups.TrustedCertificateFingerprints)(this, certificate, null, SslPolicyErrors.RemoteCertificateChainErrors));
	}

	[Fact]
	public void GivenACupsCertificateWhoseFingerprintIsNotKnownWhenOpenedThenItCannotBeTrustedFromThePrompt()
	{
		// Arrange
		ErrorFix fix = new ErrorFix(ErrorFixKind.TrustCupsCertificate, "CUPS");

		// Act
		TrustCertificatePromptViewModel prompt = new TrustCertificatePromptViewModel(fix, this.cupsTrust, this.changes, this.Close);

		// Assert
		Assert.False(prompt.HasFingerprint);
		Assert.False(prompt.ConfirmCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenAPrinterUriWhenAddedThenItIsSavedNetworkPrintersTurnedOnAndItIsChosen()
	{
		// Arrange
		await this.settings.SaveAsync(new DemoSettings { PrintSystems = new PrintSystemSettings { UseIpp = false } }, TestContext.Current.CancellationToken);
		AddPrinterPromptViewModel prompt = new AddPrinterPromptViewModel(this.changes, this.Close) { UriText = " ipp://localhost:8631/ipp/print " };

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		DemoSettings current = this.settings.Current;

		Assert.Null(prompt.Error);
		Assert.Equal(["ipp://localhost:8631/ipp/print"], current.Ipp.PrinterUris);
		Assert.True(current.PrintSystems.UseIpp);
		Assert.Equal("ipp:ipp://localhost:8631/ipp/print", current.LastPrinterId);
		Assert.Single(this.printServices.Applied);
		Assert.Equal(1, this.closed);
	}

	[Fact]
	public async Task GivenAPrinterUriAlreadyAddedWhenAddedAgainThenItIsListedOnce()
	{
		// Arrange
		await this.settings.SaveAsync(new DemoSettings { Ipp = new IppSettings { PrinterUris = ["ipp://localhost:8631/ipp/print"] } }, TestContext.Current.CancellationToken);
		AddPrinterPromptViewModel prompt = new AddPrinterPromptViewModel(this.changes, this.Close) { UriText = "IPP://LOCALHOST:8631/ipp/print" };

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		Assert.Single(this.settings.Current.Ipp.PrinterUris);
	}

	[Theory]
	[InlineData("printer.local")]
	[InlineData("ftp://printer.local/print")]
	[InlineData("")]
	public async Task GivenTextThatIsNotAPrinterUriWhenAddedThenSaysSoAndChangesNothing(string text)
	{
		// Arrange
		AddPrinterPromptViewModel prompt = new AddPrinterPromptViewModel(this.changes, this.Close) { UriText = text };

		// Act
		await prompt.ConfirmCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(DemoStrings.FormatPrinterUriInvalid(text), prompt.Error);
		Assert.Empty(this.store.Saved);
		Assert.Empty(this.printServices.Applied);
		Assert.Equal(0, this.closed);
	}

	[Fact]
	public void GivenAnErrorsFixWhenOpenedThenTheHostShowsItsPromptUntilCancelled()
	{
		// Arrange
		PromptHostViewModel host = TestPrinters.Prompts(this.settings, this.printServices);

		// Act
		host.OpenCommand.Execute(new ErrorFix(ErrorFixKind.SignIn, "IPP"));
		PromptViewModel? signIn = host.Current;
		bool openWhileShown = host.IsOpen;

		signIn?.CancelCommand.Execute(null);
		host.OpenCommand.Execute(new ErrorFix(ErrorFixKind.TrustCertificate, "IPP", PrintSystemSetupTests.Fingerprint));
		PromptViewModel? trust = host.Current;

		trust?.CancelCommand.Execute(null);
		host.AddPrinterCommand.Execute(null);

		// Assert
		Assert.IsType<SignInPromptViewModel>(signIn);
		Assert.True(openWhileShown);
		Assert.IsType<TrustCertificatePromptViewModel>(trust);
		Assert.IsType<AddPrinterPromptViewModel>(host.Current);
		Assert.Empty(this.printServices.Applied);
	}

	private void Close()
	{
		this.closed++;
	}
}
