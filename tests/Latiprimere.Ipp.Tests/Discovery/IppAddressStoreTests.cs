using Latiprimere.Ipp.Discovery;
using Latiprimere.Ipp.Testing.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Ipp.Tests.Discovery;

public sealed class IppAddressStoreTests : IDisposable
{
	private readonly string directory = Path.Combine(Path.GetTempPath(), "latiprimere-tests", Guid.NewGuid().ToString("N")); // This test's folder

	[Fact]
	public void GivenPrintersSavedWhenLoadedThenTheyComeBackAsSaved()
	{
		// Arrange — in a folder that doesn't exist yet
		string path = Path.Combine(this.directory, "store", "printers.json");
		IppAddressStore store = new IppAddressStore(path, NullLogger.Instance);

		DiscoveredIppPrinter office = new DiscoveredIppPrinter
		{
			InstanceName = "Office Laser",
			PrinterUri   = new Uri("ipp://192.168.1.20:631/ipp/print"),
			SecureUri    = new Uri("ipps://192.168.1.20:443/ipp/print"),
			Uuid         = "1c852a4d-b800-1f08-abcd-a0d3c1d9e51b",
			MakeAndModel = "HP ENVY 5640 series",
			Location     = "Floor 2"
		};

		DiscoveredIppPrinter label = new DiscoveredIppPrinter { InstanceName = "Labels", PrinterUri = new Uri("ipps://192.168.1.30:631/ipp/print") };

		// Act
		store.Save([office, label]);
		IReadOnlyList<DiscoveredIppPrinter> loaded = new IppAddressStore(path, NullLogger.Instance).Load();

		// Assert
		Assert.Equal(2, loaded.Count);
		Assert.Contains(office, loaded);
		Assert.Contains(label, loaded);
		Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.tmp"));
	}

	[Fact]
	public void GivenNoFileWhenLoadedThenNothingIsRemembered()
	{
		// Arrange
		IppAddressStore store = new IppAddressStore(Path.Combine(this.directory, "missing.json"), NullLogger.Instance);

		// Act
		IReadOnlyList<DiscoveredIppPrinter> loaded = store.Load();

		// Assert
		Assert.Empty(loaded);
	}

	[Theory]
	[InlineData("not json")]
	[InlineData("{\"version\": 1, \"printers\": 5}")]
	[InlineData("")]
	public void GivenUnreadableFileWhenLoadedThenNothingIsRememberedAndNothingThrows(string content)
	{
		// Arrange (provided by InlineData above)
		string path = this.WriteFile(content);

		// Act
		IReadOnlyList<DiscoveredIppPrinter> loaded = new IppAddressStore(path, NullLogger.Instance).Load();

		// Assert
		Assert.Empty(loaded);
	}

	[Fact]
	public void GivenEntriesThatMakeNoSenseWhenLoadedThenOnlyTheGoodOnesAreKept()
	{
		// Arrange — no name, an http address, a bad IPPS address, and one good entry with an announced-form UUID
		string path = this.WriteFile
		(
			"""
			{
			  "version": 1,
			  "printers": [
			    { "name": "", "printerUri": "ipp://192.168.1.1/ipp/print" },
			    { "name": "Web", "printerUri": "http://192.168.1.2/ipp/print" },
			    { "name": "Half", "printerUri": "ipp://192.168.1.3/ipp/print", "secureUri": "https://192.168.1.3/ipp/print" },
			    { "name": "Good", "printerUri": "ipp://192.168.1.4/ipp/print", "uuid": "urn:uuid:ABCDEF00-0000-0000-0000-000000000001" }
			  ]
			}
			"""
		);

		// Act
		IReadOnlyList<DiscoveredIppPrinter> loaded = new IppAddressStore(path, NullLogger.Instance).Load();

		// Assert
		DiscoveredIppPrinter good = Assert.Single(loaded);
		Assert.Equal("Good", good.InstanceName);
		Assert.Equal("abcdef00-0000-0000-0000-000000000001", good.Uuid);
	}

	[Fact]
	public void GivenEntriesOnThisMachineWhenLoadedThenTheyAreKeptAsTheApplicationsOwn()
	{
		// Arrange — printers on loopback and localhost, as an application or a test harness seeds the file, beside one
		// that was reached over IPPS. Announcements are held to the address rules before they are stored, not the file.
		string path = this.WriteFile
		(
			"""
			{
			  "version": 1,
			  "printers": [
			    { "name": "Loopback", "printerUri": "ipp://127.0.0.1:631/ipp/print" },
			    { "name": "Local", "printerUri": "ipp://localhost:631/ipp/print", "secureUri": "ipps://[::1]:443/ipp/print" },
			    { "name": "Secure", "printerUri": "ipp://192.168.1.4/ipp/print", "reachedOverIpps": true }
			  ]
			}
			"""
		);

		// Act
		IReadOnlyList<DiscoveredIppPrinter> loaded = new IppAddressStore(path, NullLogger.Instance).Load();

		// Assert
		Assert.Equal(new[] { "Loopback", "Local", "Secure" }, loaded.Select(printer => printer.InstanceName));
		Assert.Equal(new[] { false, false, true }, loaded.Select(printer => printer.ReachedOverIpps));
	}

	[Fact]
	public void GivenNullEntriesWhenLoadedThenTheyAreSkippedAndNothingThrows()
	{
		// Arrange — JSON's null where an entry belongs, around a good one
		string path = this.WriteFile
		(
			"""
			{ "version": 1, "printers": [ null, { "name": "Good", "printerUri": "ipp://192.168.1.4/ipp/print" }, null ] }
			"""
		);

		// Act
		IReadOnlyList<DiscoveredIppPrinter> loaded = new IppAddressStore(path, NullLogger.Instance).Load();

		// Assert
		DiscoveredIppPrinter good = Assert.Single(loaded);
		Assert.Equal("Good", good.InstanceName);
	}

	[Fact]
	public void GivenAFileInALaterFormatWhenLoadedAndSavedThenNothingIsRememberedAndTheFileIsLeftAsItIs()
	{
		// Arrange — written by a later version of Latiprimere sharing the file
		const string content = """{ "version": 2, "printers": [ { "name": "Office", "printerUri": "ipp://192.168.1.20/ipp/print" } ] }""";
		string path = this.WriteFile(content);
		IppAddressStore store = new IppAddressStore(path, NullLogger.Instance);

		// Act
		IReadOnlyList<DiscoveredIppPrinter> loaded = store.Load();
		store.Save([new DiscoveredIppPrinter { InstanceName = "Other", PrinterUri = new Uri("ipp://192.168.1.30/ipp/print") }]);

		// Assert
		Assert.Empty(loaded);
		Assert.Equal(content, File.ReadAllText(path));
	}

	[Fact]
	public void GivenTwoWritersWhenTheLaterNeverReachedThePrinterOverIppsThenTheFileStillSaysItWas()
	{
		// Arrange — two processes sharing the file, both started before either saved; the first then reaches the
		// printer over IPPS, and the second only ever sees its announcement
		string path = Path.Combine(this.directory, "printers.json");
		IppAddressStore first = new IppAddressStore(path, NullLogger.Instance);
		IppAddressStore second = new IppAddressStore(path, NullLogger.Instance);
		first.Load();
		second.Load();

		// Act
		first.Save([IppAddressStoreTests.Office(reachedOverIpps: true)]);
		second.Save([IppAddressStoreTests.Office(reachedOverIpps: false)]);
		IReadOnlyList<DiscoveredIppPrinter> loaded = new IppAddressStore(path, NullLogger.Instance).Load();

		// Assert — once over IPPS, always over IPPS (ADR 0058), whoever wrote last
		Assert.True(Assert.Single(loaded).ReachedOverIpps);
	}

	[Fact]
	public void GivenTwoWritersWhenEachRemembersAPrinterTheOtherDoesntThenBothAreKept()
	{
		// Arrange
		string path = Path.Combine(this.directory, "printers.json");
		ManualTimeProvider clock = new ManualTimeProvider(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
		IppAddressStore first = new IppAddressStore(path, NullLogger.Instance, clock);
		IppAddressStore second = new IppAddressStore(path, NullLogger.Instance, clock);

		DiscoveredIppPrinter labels = new DiscoveredIppPrinter
		{
			InstanceName = "Labels",
			PrinterUri   = new Uri("ipp://192.168.1.30/ipp/print"),
			LastSeen     = clock.GetUtcNow()
		};

		// Act
		first.Save([labels]);
		second.Save([IppAddressStoreTests.Office(reachedOverIpps: false) with { LastSeen = clock.GetUtcNow() }]);
		IReadOnlyList<DiscoveredIppPrinter> loaded = new IppAddressStore(path, NullLogger.Instance).Load();

		// Assert
		Assert.Equal(["Labels", "Office"], loaded.Select(printer => printer.InstanceName));
	}

	[Fact]
	public void GivenAPrinterOnlyTheFileRemembersWhenItWasSeenTooLongAgoThenItIsForgotten()
	{
		// Arrange — another writer's printer, last seen a day longer ago than printers are remembered
		ManualTimeProvider clock = new ManualTimeProvider(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
		DateTimeOffset seen = clock.GetUtcNow() - IppAddressStore.RememberedFor - TimeSpan.FromDays(1);
		string path = this.WriteFile($$"""{ "version": 1, "printers": [ { "name": "Old", "printerUri": "ipp://192.168.1.40/ipp/print", "lastSeen": "{{seen:O}}" } ] }""");
		IppAddressStore store = new IppAddressStore(path, NullLogger.Instance, clock);

		// Act
		store.Save([IppAddressStoreTests.Office(reachedOverIpps: false)]);
		IReadOnlyList<DiscoveredIppPrinter> loaded = new IppAddressStore(path, NullLogger.Instance).Load();

		// Assert
		Assert.Equal("Office", Assert.Single(loaded).InstanceName);
	}

	[Fact]
	public void GivenAFileALaterVersionWroteAfterItWasLoadedWhenSavedThenItIsLeftAsItIs()
	{
		// Arrange — read while empty, then replaced by a later version of Latiprimere sharing it
		string path = Path.Combine(this.directory, "printers.json");
		IppAddressStore store = new IppAddressStore(path, NullLogger.Instance);
		store.Load();
		const string content = """{ "version": 2, "printers": [] }""";
		this.WriteFile(content);

		// Act
		store.Save([IppAddressStoreTests.Office(reachedOverIpps: false)]);

		// Assert
		Assert.Equal(content, File.ReadAllText(path));
	}

	[Fact]
	public void GivenAFileWithoutAVersionWhenLoadedThenItIsReadAsTheCurrentFormat()
	{
		// Arrange
		string path = this.WriteFile("""{ "printers": [ { "name": "Office", "printerUri": "ipp://192.168.1.20/ipp/print" } ] }""");

		// Act
		IReadOnlyList<DiscoveredIppPrinter> loaded = new IppAddressStore(path, NullLogger.Instance).Load();

		// Assert
		Assert.Equal("Office", Assert.Single(loaded).InstanceName);
	}

	[Fact]
	public void GivenAPathThatCantBeWrittenWhenSavedThenNothingThrows()
	{
		// Arrange — the path is a folder
		Directory.CreateDirectory(this.directory);
		IppAddressStore store = new IppAddressStore(this.directory, NullLogger.Instance);

		// Act
		Exception? exception = Record.Exception(() => store.Save([new DiscoveredIppPrinter { InstanceName = "Office", PrinterUri = new Uri("ipp://192.168.1.20/ipp/print") }]));

		// Assert
		Assert.Null(exception);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (Directory.Exists(this.directory))
		{
			Directory.Delete(this.directory, recursive: true);
		}
	}

	/// <summary>
	/// Writes a store file with the given content.
	/// </summary>
	/// <param name="content">The file's text.</param>
	/// <returns>The file's path.</returns>
	private string WriteFile(string content)
	{
		Directory.CreateDirectory(this.directory);
		string path = Path.Combine(this.directory, "printers.json");
		File.WriteAllText(path, content);

		return path;
	}

	/// <summary>
	/// Makes the office printer, with an IPPS address and a UUID, as announced.
	/// </summary>
	/// <param name="reachedOverIpps">Whether it has been reached over IPPS.</param>
	/// <returns>The printer.</returns>
	private static DiscoveredIppPrinter Office(bool reachedOverIpps)
	{
		return new DiscoveredIppPrinter
		{
			InstanceName    = "Office",
			PrinterUri      = new Uri("ipp://192.168.1.20:631/ipp/print"),
			SecureUri       = new Uri("ipps://192.168.1.20:631/ipp/print"),
			Uuid            = "4509a320-00a0-008f-00b6-002507510eca",
			ReachedOverIpps = reachedOverIpps
		};
	}
}
