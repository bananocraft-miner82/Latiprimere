using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Demo.Tests.Settings;

public sealed class JsonSettingsStoreTests
{
	[Fact]
	public async Task GivenNoSettingsFileWhenLoadedThenGivesTheDefaults()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		JsonSettingsStore store = JsonSettingsStoreTests.CreateStore(folder);

		// Act
		SettingsLoadResult result = await store.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(SettingsLoadOutcome.NoneSaved, result.Outcome);
		Assert.Equivalent(new DemoSettings(), result.Settings, strict: true);
		Assert.Null(result.SetAsidePath);
	}

	[Fact]
	public async Task GivenSavedSettingsWhenLoadedThenGivesThemBack()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		JsonSettingsStore store = JsonSettingsStoreTests.CreateStore(folder);
		DemoSettings saved = new DemoSettings
		{
			PrintSystems = new PrintSystemSettings { UseCups = false, UseAppSocket = false, UsePdfium = false },
			AppSocket = new AppSocketSettings
			{
				Printers = [new SocketPrinter { Address = "socket://192.168.1.30", Name = "Dock 3 labels" }, new SocketPrinter { Address = "socket://192.168.1.31" }],
				DefaultPrinterAddress = "socket://192.168.1.30",
				CloseTimeout = TimeSpan.FromSeconds(2),
				CheckConnectionForStatus = false,
			},
			Scanning = new ScanningSettings { Scanners = ["http://192.168.1.20/eSCL"], TrustedCertificateFingerprints = ["AB12"] }
		};

		await store.SaveAsync(saved, TestContext.Current.CancellationToken);

		// Act
		SettingsLoadResult result = await store.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(SettingsLoadOutcome.Loaded, result.Outcome);
		Assert.Equivalent(saved, result.Settings, strict: true);
	}

	[Fact]
	public async Task GivenAFileMissingSomeSettingsWhenLoadedThenGivesTheDefaultsForThem()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		JsonSettingsStore store = JsonSettingsStoreTests.CreateStore(folder);

		await File.WriteAllTextAsync(
			Path.Combine(folder.FullPath, "settings.json"),
			"""{ "version": 1, "printSystems": { "useIpp": false } }""",
			TestContext.Current.CancellationToken);

		// Act
		SettingsLoadResult result = await store.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(SettingsLoadOutcome.Loaded, result.Outcome);
		Assert.Equal(new PrintSystemSettings { UseIpp = false }, result.Settings.PrintSystems);
	}

	[Theory]
	[InlineData("{ this isn't JSON")]
	[InlineData("null")]
	[InlineData("""{ "printSystems": null }""")]
	public async Task GivenAFileThatIsNotSettingsWhenLoadedThenSetsItAsideAndGivesTheDefaults(string contents)
	{
		// Arrange — contents is broken JSON, no settings at all, or a null where the settings allow none
		using TemporaryDirectory folder = new TemporaryDirectory();
		JsonSettingsStore store = JsonSettingsStoreTests.CreateStore(folder);
		string settingsFile = Path.Combine(folder.FullPath, "settings.json");

		await File.WriteAllTextAsync(settingsFile, contents, TestContext.Current.CancellationToken);

		// Act
		SettingsLoadResult result = await store.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(SettingsLoadOutcome.SetAside, result.Outcome);
		Assert.Equivalent(new DemoSettings(), result.Settings, strict: true);
		Assert.Equal(settingsFile + ".bad", result.SetAsidePath);
		Assert.False(File.Exists(settingsFile));
		Assert.Equal(contents, await File.ReadAllTextAsync(settingsFile + ".bad", TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenALockedSettingsFileWhenLoadedThenGivesTheDefaultsAndLeavesItAlone()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to open a file another handle holds exclusively.");

		using TemporaryDirectory folder = new TemporaryDirectory();
		JsonSettingsStore store = JsonSettingsStoreTests.CreateStore(folder);
		string settingsFile = Path.Combine(folder.FullPath, "settings.json");

		await File.WriteAllTextAsync(settingsFile, "{}", TestContext.Current.CancellationToken);

		using FileStream locked = new FileStream(settingsFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

		// Act
		SettingsLoadResult result = await store.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(SettingsLoadOutcome.Unreadable, result.Outcome);
		Assert.Equivalent(new DemoSettings(), result.Settings, strict: true);
		Assert.True(File.Exists(settingsFile));
	}

	[Fact]
	public async Task GivenNoDataFolderWhenSavedThenCreatesItAndLeavesNoTemporaryFile()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		string dataDirectory = Path.Combine(folder.FullPath, "not-yet-created");
		JsonSettingsStore store = new JsonSettingsStore(new DemoPaths(dataDirectory), NullLogger<JsonSettingsStore>.Instance);

		// Act
		await store.SaveAsync(new DemoSettings(), TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["settings.json"], Directory.GetFiles(dataDirectory).Select(Path.GetFileName));
	}

	[Fact]
	public async Task GivenSavedSettingsWhenSavedAgainThenReplacesThem()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		JsonSettingsStore store = JsonSettingsStoreTests.CreateStore(folder);
		DemoSettings changed = new DemoSettings { PrintSystems = new PrintSystemSettings { UseWindows = false } };

		await store.SaveAsync(new DemoSettings(), TestContext.Current.CancellationToken);

		// Act
		await store.SaveAsync(changed, TestContext.Current.CancellationToken);

		// Assert
		SettingsLoadResult result = await store.LoadAsync(TestContext.Current.CancellationToken);

		Assert.Equivalent(changed, result.Settings, strict: true);
	}

	[Fact]
	public async Task GivenJobsToRememberWhenSavedAndLoadedThenGivesThemBackInOrder()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		JsonSettingsStore store = JsonSettingsStoreTests.CreateStore(folder);
		DateTimeOffset submitted = new DateTimeOffset(2026, 12, 2, 9, 30, 0, TimeSpan.FromHours(1));
		DemoSettings saved = new DemoSettings
		{
			RecentJobs =
			[
				new RememberedJob { PrinterId = "office", JobId = "7", PrinterName = "Office", ContentName = "Invoice.pdf", SubmittedAt = submitted },
				new RememberedJob { PrinterId = "labels", JobId = "3", PrinterName = "Labels", ContentName = "Test page", SubmittedAt = submitted.AddMinutes(-5) },
			],
		};

		// Act
		await store.SaveAsync(saved, TestContext.Current.CancellationToken);
		SettingsLoadResult result = await store.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(SettingsLoadOutcome.Loaded, result.Outcome);
		Assert.Equal(saved.RecentJobs, result.Settings.RecentJobs);
	}

	private static JsonSettingsStore CreateStore(TemporaryDirectory folder)
	{
		return new JsonSettingsStore(new DemoPaths(folder.FullPath), NullLogger<JsonSettingsStore>.Instance);
	}
}
