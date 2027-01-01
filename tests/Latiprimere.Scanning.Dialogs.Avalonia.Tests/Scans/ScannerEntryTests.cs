using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Scans;

/// <summary>
/// <see cref="ScannerEntry"/>: how scanners are told apart in the list.
/// </summary>
public sealed class ScannerEntryTests
{
	[Fact]
	public void GivenScannersOfOneNameWhenListedThenMoreIsSaidOfThoseOnly()
	{
		// Arrange
		ScannerInfo[] scanners =
		[
			new ScannerInfo { Id = "a", Name = "Canon", Location = "Hall", MakeAndModel = "TS7500", ScanSystemName = "eSCL" },
			new ScannerInfo { Id = "b", Name = "Canon", Location = " ", ScanSystemName = "eSCL" },
			new ScannerInfo { Id = "c", Name = "HP", Location = "Attic", MakeAndModel = "ENVY" }
		];

		// Act
		IReadOnlyList<ScannerEntry> entries = ScannerEntry.MakeList(scanners);

		// Assert
		Assert.Equal(["Hall · TS7500 · eSCL", "eSCL", "Attic"], entries.Select(entry => entry.Detail));
		Assert.Equal(["Canon, Hall · TS7500 · eSCL", "Canon, eSCL", "HP, Attic"], entries.Select(entry => entry.ToString()));
		Assert.Equal("Epson", new ScannerEntry(new ScannerInfo { Id = "d", Name = "Epson" }, false).ToString());
	}
}
