using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Printing;

public sealed class PrinterEntryTests
{
	[Fact]
	public void GivenPrintersWhenListedThenTheDefaultIsFirstAndSharedNamesAreToldApart()
	{
		// Arrange — two print systems with a default each, and a printer reached both ways
		PrinterInfo[] printers =
		[
			new PrinterInfo { Id = "a:1", Name = "Lobby", State = PrinterState.Stopped, Location = "Hall", PrintSystemName = "A" },
			new PrinterInfo { Id = "a:2", Name = "Office", State = PrinterState.Idle, IsDefault = true, PrintSystemName = "A" },
			new PrinterInfo { Id = "b:2", Name = "Office", State = PrinterState.Unknown, IsDefault = true, PrintSystemName = "B" }
		];

		// Act
		IReadOnlyList<PrinterEntry> entries = PrinterEntry.MakeList(printers);

		// Assert
		Assert.Equal(["a:2", "a:1", "b:2"], entries.Select(entry => entry.Info.Id));
		Assert.Equal($"{DialogStrings.PrinterIsDefault} · {DialogStrings.PrinterIdle} · A", entries[0].Detail);
		Assert.Equal($"{DialogStrings.PrinterStopped} · Hall", entries[1].Detail);
		Assert.Equal("B", entries[2].Detail);

		// What a screen reader says
		Assert.Equal("Office, B", entries[2].ToString());
		Assert.Equal("Attic", new PrinterEntry(new PrinterInfo { Id = "c:1", Name = "Attic" }, false, false).ToString());
	}
}
