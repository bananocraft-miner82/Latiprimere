using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Dialogs.Avalonia;
using Xunit;

namespace Latiprimere.Demo.Tests.Presentation;

/// <summary>
/// Latiprimere's print dialog as the demo keeps it: starting from the printer asked for, and made again when the
/// printers are.
/// </summary>
/// <param name="headless">Avalonia without a screen.</param>
public sealed class AvaloniaPrintDialogsTests(HeadlessSessionFixture headless)
{
	[Fact]
	public async Task GivenThePrintersFoundAnewWhenPrintedAgainThenTheNewOnesAreUsed()
	{
		await headless.Session.Dispatch(
			async () =>
			{
				// Arrange: the same two printers in each catalog, the first the default
				using FakePrinterCatalog before = AvaloniaPrintDialogsTests.Catalog();
				using FakePrinterCatalog after = AvaloniaPrintDialogsTests.Catalog();
				FakePrintServices services = new FakePrintServices(before);
				Window owner = new Window();
				owner.Show();
				AvaloniaPrintDialogs dialogs = new AvaloniaPrintDialogs(services, () => owner);

				// Act
				IPrintJob? first = await AvaloniaPrintDialogsTests.PrintAsync(dialogs, owner);
				services.Catalog = after;
				IPrintJob? second = await AvaloniaPrintDialogsTests.PrintAsync(dialogs, owner);

				// Assert
				Assert.Equal(("labels", "labels"), (first?.PrinterId, second?.PrinterId));
				Assert.Single(before.Printers[1].Submitted);
				Assert.Single(after.Printers[1].Submitted);
				owner.Close();

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenNoWindowWhenPrintedThenThereIsNoJob()
	{
		// Arrange
		AvaloniaPrintDialogs dialogs = new AvaloniaPrintDialogs(new FakePrintServices(), () => null);

		// Act
		IPrintJob? job = await dialogs.PrintAsync(PrintSource.FromContent(PrintContent.FromText("Hello")), "labels", "Hello");

		// Assert
		Assert.Null(job);
	}

	/// <summary>
	/// Makes a catalog of two printers.
	/// </summary>
	/// <returns>The catalog.</returns>
	private static FakePrinterCatalog Catalog()
	{
		return new FakePrinterCatalog { DefaultPrinterId = "office", Printers = { TestPrinters.Printer("office"), TestPrinters.Printer("labels") } };
	}

	/// <summary>
	/// Prints on the second printer, pressing Enter once the dialog has its settings.
	/// </summary>
	/// <param name="dialogs">The dialog.</param>
	/// <param name="owner">Its window.</param>
	/// <returns>The job.</returns>
	private static async Task<IPrintJob?> PrintAsync(AvaloniaPrintDialogs dialogs, Window owner)
	{
		Task<IPrintJob?> printing = dialogs.PrintAsync(PrintSource.FromContent(PrintContent.FromText("Hello")), "labels", "Hello");
		Window dialog = Assert.Single(owner.OwnedWindows);
		await TestPrinters.WaitUntilAsync(() => dialog.GetVisualDescendants().OfType<NumericUpDown>().Any());
		dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);

		return await printing;
	}
}
