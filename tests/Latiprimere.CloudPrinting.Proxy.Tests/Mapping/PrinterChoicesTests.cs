using Latiprimere.CloudPrinting.Proxy.Mapping;
using Xunit;

namespace Latiprimere.CloudPrinting.Proxy.Tests.Mapping;

public sealed class PrinterChoicesTests
{
	[Fact]
	public void GivenAnyIdentifiersWhenNamedThenEachHasItsOwnKeywordAndIsFoundByIt()
	{
		// Arrange
		InputTray[] trays =
		[
			new InputTray { Id = "tray-1", Name = "Tray 1" },
			new InputTray { Id = "15", Name = "Tray 1" },
			new InputTray { Id = "16", Name = "Tray 1" },
			new InputTray { Id = "17", Name = "  Côté gauche (A4)  " },
			new InputTray { Id = "18", Name = "トレイ" },
			new InputTray { Id = "19", Name = "トレイ" },
			new InputTray { Id = "Lade één", Name = string.Empty }
		];

		// Act
		IReadOnlyList<(string Keyword, InputTray Tray)> named = PrinterChoices.Name(trays, tray => (tray.Id, tray.Name));

		// Assert
		Assert.Equal(["tray-1", "tray-1-15", "tray-1-16", "cote-gauche-a4", "other", "other-19", "other-lade-een"], named.Select(choice => choice.Keyword));
		Assert.All(named, choice => Assert.Same(choice.Tray, PrinterChoices.Find(trays, tray => (tray.Id, tray.Name), choice.Keyword, _ => throw new InvalidOperationException())));
		Assert.Null(PrinterChoices.Find(trays, tray => (tray.Id, tray.Name), "15", _ => throw new InvalidOperationException()));
		Assert.Equal("top", PrinterChoices.Find([], tray => (tray.Id, tray.Name), "top", id => new InputTray { Id = id, Name = id })?.Id);
	}
}
