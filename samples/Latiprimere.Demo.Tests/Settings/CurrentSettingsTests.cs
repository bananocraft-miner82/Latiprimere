using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Xunit;

namespace Latiprimere.Demo.Tests.Settings;

public sealed class CurrentSettingsTests
{
	[Fact]
	public async Task GivenSavedSettingsWhenLoadedThenTheyAreInUse()
	{
		// Arrange
		DemoSettings saved = new DemoSettings { LastPrinterId = "cups:Office" };
		FakeSettingsStore store = new FakeSettingsStore { LoadResult = new SettingsLoadResult(saved, SettingsLoadOutcome.Loaded) };
		CurrentSettings settings = TestPrinters.Settings(store);

		// Act
		await settings.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Same(saved, settings.Current);
	}

	[Fact]
	public async Task GivenASaveThatFailsWhenSavedThenTheSettingsAreStillInUse()
	{
		// Arrange
		FakeSettingsStore store = new FakeSettingsStore { SaveFailure = new IOException("The disk is full.") };
		CurrentSettings settings = TestPrinters.Settings(store);
		DemoSettings changed = new DemoSettings { LastPrinterId = "ipp:Office" };

		// Act
		await settings.SaveAsync(changed, TestContext.Current.CancellationToken);

		// Assert
		Assert.Same(changed, settings.Current);
	}
}
