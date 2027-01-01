using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Scanning.Dialogs.Avalonia;
using Xunit;

namespace Latiprimere.Demo.Tests.Presentation;

/// <summary>
/// Latiprimere's scan dialog as the demo keeps it: starting from the scanner asked for, and made again when the scanners
/// are found anew.
/// </summary>
/// <param name="headless">Avalonia without a screen.</param>
public sealed class AvaloniaScanDialogsTests(HeadlessSessionFixture headless)
{
	[Fact]
	public async Task GivenTheScannersFoundAnewWhenScannedAgainThenTheNewOnesAreUsed()
	{
		await headless.Session.Dispatch(
			async () =>
			{
				// Arrange
				FakeScanServices before = new FakeScanServices();
				FakeScanServices after = new FakeScanServices();
				Window owner = new Window();
				owner.Show();
				AvaloniaScanDialogs dialogs = new AvaloniaScanDialogs(() => owner);

				// Act
				using ScannedPages? first = await AvaloniaScanDialogsTests.ScanAsync(dialogs, before, owner);
				using ScannedPages? second = await AvaloniaScanDialogsTests.ScanAsync(dialogs, after, owner);

				// Assert
				Assert.NotNull(first);
				Assert.NotNull(second);
				Assert.Single(before.Started);
				Assert.Single(after.Started);
				owner.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenNoWindowWhenScannedThenThereAreNoPages()
	{
		// Arrange
		FakeScanServices scanning = new FakeScanServices();
		AvaloniaScanDialogs dialogs = new AvaloniaScanDialogs(() => null);

		// Act
		ScannedPages? pages = await dialogs.ScanAsync(scanning, FakeScanServices.ScannerId, PageButtonStyle.Icons, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(pages);
		Assert.Empty(scanning.Started);
	}

	/// <summary>
	/// Scans once with the dialog, and finishes.
	/// </summary>
	/// <param name="dialogs">The dialog.</param>
	/// <param name="scanning">The scanners.</param>
	/// <param name="owner">Its window.</param>
	/// <returns>The pages.</returns>
	private static async Task<ScannedPages?> ScanAsync(AvaloniaScanDialogs dialogs, FakeScanServices scanning, Window owner)
	{
		Task<ScannedPages?> scan = dialogs.ScanAsync(scanning, FakeScanServices.ScannerId, PageButtonStyle.Icons, TestContext.Current.CancellationToken);
		Window dialog = Assert.Single(owner.OwnedWindows);
		await AvaloniaScanDialogsTests.PressAsync(dialog, "ScanButton");
		await AvaloniaScanDialogsTests.PressAsync(dialog, "DoneButton");

		return await scan;
	}

	/// <summary>
	/// Presses a button once it can be used.
	/// </summary>
	/// <param name="dialog">The dialog.</param>
	/// <param name="name">The button's name.</param>
	/// <returns>A task that completes when it is pressed.</returns>
	private static async Task PressAsync(Window dialog, string name)
	{
		Button button = dialog.GetVisualDescendants().OfType<Button>().Single(candidate => candidate.Name == name);
		await TestPrinters.WaitUntilAsync(() => button.IsEffectivelyEnabled);

		Assert.IsType<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(button), exactMatch: false).Invoke();
	}
}
