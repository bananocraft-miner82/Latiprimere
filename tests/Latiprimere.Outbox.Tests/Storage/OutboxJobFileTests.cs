using System.Collections;
using System.Reflection;
using System.Text;
using Latiprimere.Outbox.Storage;
using Xunit;

namespace Latiprimere.Outbox.Tests.Storage;

public sealed class OutboxJobFileTests
{
	/// <summary>
	/// The settings that are secrets, which the outbox refuses and never writes (ADR 0088, Q5).
	/// </summary>
	internal static readonly PrintOptionKinds Secrets = PrintOptionKinds.ReleasePin | PrintOptionKinds.AccountId | PrintOptionKinds.AccountingUserId;

	/// <summary>
	/// Every setting but the secrets set to something other than its default.
	/// </summary>
	internal static readonly PrintOptions EveryOption = new PrintOptions
	{
		JobName        = "Invoice 2026-0042",
		Copies         = 3,
		PageRanges     = [new PageRange(1, 2), new PageRange(4, 4)],
		Collate        = false,
		Quality        = PrintQuality.High,
		Finishings     = [Finishing.Staple, Finishing.PunchDualLeft],
		OutputBin      = new OutputBin { Id = "face-down", Name = "Face down" },
		MediaType      = new MediaType { Id = "stationery-letterhead", Name = "Letterhead" },
		Borderless     = true,
		Hold           = true,
		Priority       = 70,
		Resolution     = new PrintResolution(600, 300),
		PagesPerSheet  = 2,
		BannerPages    = BannerPages.Start,
		OptimizeFor    = ContentOptimization.Photo,
		Booklet        = true,
		Darkness       = -20,
		PrintSpeed     = 50.25,
		MediaTracking  = MediaTracking.Gap,
		Duplex         = DuplexMode.LongEdge,
		Orientation    = PageOrientation.ReverseLandscape,
		MediaSize      = MediaSize.Custom(101.6, 152.4),
		ColorMode      = ColorMode.Monochrome,
		Scaling        = ScalingMode.Fill,
		InputTray      = new InputTray { Id = "tray-2", Name = "Tray 2" },
		VendorOptions  = new Dictionary<string, string> { ["ipp:print-scaling"] = "fit", ["windows:feature:PageMirror"] = "On" },
		OutputFile     = "C:\\Printed\\invoice.pdf"
	};

	[Fact]
	public void GivenTheSampleWhenEachSettingIsComparedWithItsDefaultThenEveryOneButTheSecretsIsSet()
	{
		// Arrange — a setting added to PrintOptions, with its PrintOptionKinds value, without a place in the format fails
		// here first, then in the round trip below
		IEnumerable<string> settings = Enum.GetValues<PrintOptionKinds>()
			.Where(kind => kind != PrintOptionKinds.None && !OutboxJobFileTests.Secrets.HasFlag(kind) && kind.ToString() != "All")
			.Select(kind => kind.ToString());

		// Act
		List<string> unset = settings
			.Where(name => OutboxJobFileTests.AreEqual(OutboxJobFileTests.Read(PrintOptions.Default, name), OutboxJobFileTests.Read(OutboxJobFileTests.EveryOption, name)))
			.ToList();

		// Assert
		Assert.Empty(unset);
	}

	[Fact]
	public void GivenAJobWithEverySettingWhenWrittenAndReadThenEachSettingIsTheSame()
	{
		// Arrange
		OutboxJobRecord record = OutboxJobFileTests.CreateRecord(OutboxJobFileTests.EveryOption);

		// Act
		OutboxJobRecord read = OutboxJobFile.Read(OutboxJobFile.Write(record), "job.json");

		// Assert
		foreach (PropertyInfo property in typeof(PrintOptions).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.CanRead && property.GetIndexParameters().Length == 0))
		{
			object? expected = property.GetValue(record.Options);
			object? actual = property.GetValue(read.Options);
			Assert.True(OutboxJobFileTests.AreEqual(expected, actual), $"{property.Name}: expected {expected}, read {actual}");
		}
	}

	[Fact]
	public void GivenTheDefaultOptionsWhenWrittenAndReadThenTheyAreTheDefaults()
	{
		// Arrange
		OutboxJobRecord record = OutboxJobFileTests.CreateRecord(PrintOptions.Default);

		// Act
		OutboxJobRecord read = OutboxJobFile.Read(OutboxJobFile.Write(record), "job.json");

		// Assert
		Assert.Equal(1, read.Options.Copies);
		Assert.Empty(read.Options.PageRanges);
		Assert.Empty(read.Options.VendorOptions);
		Assert.Null(read.Options.MediaSize);
	}

	[Fact]
	public void GivenAJobPartWayThroughWhenWrittenAndReadThenItsStateIsTheSame()
	{
		// Arrange
		DateTimeOffset queued = new DateTimeOffset(2026, 12, 24, 8, 30, 0, TimeSpan.Zero);
		OutboxJobRecord record = OutboxJobFileTests.CreateRecord(PrintOptions.Default) with
		{
			State         = OutboxRecordState.Sent,
			Attempts      = 4,
			LastAttemptAt = queued.AddMinutes(9),
			NextAttemptAt = queued.AddMinutes(14),
			FinishedAt    = queued.AddMinutes(9).AddMilliseconds(250),
			PrinterJobId  = "ipp:77",
			Reason        = "The printer at 192.0.2.10 refused the connection."
		};

		// Act
		OutboxJobRecord read = OutboxJobFile.Read(OutboxJobFile.Write(record), "job.json");

		// Assert — the options are compared above, by setting
		Assert.Equal(record with { Options = read.Options, Documents = read.Documents }, read);
		Assert.Equal(record.Documents, read.Documents);
	}

	[Fact]
	public void GivenAJobWithASecretWhenWrittenThenTheSecretIsNotInTheFile()
	{
		// Arrange — the store refuses such jobs first; the format has no place for them either way
		PrintOptions options = new PrintOptions { ReleasePin = "4321", AccountId = "sales", AccountingUserId = "pat" };
		OutboxJobRecord record = OutboxJobFileTests.CreateRecord(options);

		// Act
		string json = Encoding.UTF8.GetString(OutboxJobFile.Write(record));

		// Assert
		Assert.DoesNotContain("4321", json, StringComparison.Ordinal);
		Assert.DoesNotContain("sales", json, StringComparison.Ordinal);
		Assert.DoesNotContain("\"pat\"", json, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAFileInALaterFormatWhenReadThenItIsRefusedNamingTheVersions()
	{
		// Arrange
		string json = Encoding.UTF8.GetString(OutboxJobFile.Write(OutboxJobFileTests.CreateRecord(PrintOptions.Default)))
			.Replace("\"version\": 1", "\"version\": 2", StringComparison.Ordinal);

		// Act
		FormatException exception = Assert.Throws<FormatException>(() => OutboxJobFile.Read(Encoding.UTF8.GetBytes(json), "job.json"));

		// Assert
		Assert.Contains("format 2", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAnOptionThisVersionDoesNotKnowWhenReadThenTheJobIsRefusedRatherThanSentWithoutIt()
	{
		// Arrange — as a later version might write, without changing the format's version
		string json = Encoding.UTF8.GetString(OutboxJobFile.Write(OutboxJobFileTests.CreateRecord(OutboxJobFileTests.EveryOption)))
			.Replace("\"copies\":", "\"foldInHalf\":true,\"copies\":", StringComparison.Ordinal);

		// Act
		FormatException exception = Assert.Throws<FormatException>(() => OutboxJobFile.Read(Encoding.UTF8.GetBytes(json), "job.json"));

		// Assert
		Assert.Contains("foldInHalf", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("")]
	[InlineData("{")]
	[InlineData("[]")]
	[InlineData("{\"format\":\"latiprimere-outbox-job\",\"version\":1}")]
	public void GivenADamagedFileWhenReadThenItIsRefusedWithFormatException(string json)
	{
		// Arrange — empty, cut short, not an object, and missing what every job has (provided by InlineData above)
		byte[] bytes = Encoding.UTF8.GetBytes(json);

		// Act
		Action read = () => OutboxJobFile.Read(bytes, "job.json");

		// Assert
		Assert.Throws<FormatException>(read);
	}

	[Fact]
	public void GivenAValueAPrintOptionRefusesWhenReadThenTheJobIsRefusedWithFormatException()
	{
		// Arrange — copies of 0, which PrintOptions refuses
		string json = Encoding.UTF8.GetString(OutboxJobFile.Write(OutboxJobFileTests.CreateRecord(OutboxJobFileTests.EveryOption)))
			.Replace("\"copies\": 3", "\"copies\": 0", StringComparison.Ordinal);

		// Act
		Action read = () => OutboxJobFile.Read(Encoding.UTF8.GetBytes(json), "job.json");

		// Assert
		Assert.Throws<FormatException>(read);
	}

	/// <summary>
	/// Makes a job record with two documents.
	/// </summary>
	/// <param name="options">Its options.</param>
	/// <returns>The record.</returns>
	internal static OutboxJobRecord CreateRecord(PrintOptions options)
	{
		return new OutboxJobRecord
		{
			Id        = "0193f2a4c1d87b3e9f4a2b6c8d0e1f23",
			Sequence  = 12,
			PrinterId = "ipp:ipp://192.0.2.10/ipp/print",
			Options   = options,
			Documents = [new OutboxDocumentRecord(DocumentFormat.Text, "utf-16"), new OutboxDocumentRecord(DocumentFormat.Pdf, null)],
			QueuedAt  = new DateTimeOffset(2026, 12, 24, 8, 30, 0, TimeSpan.FromHours(1))
		};
	}

	/// <summary>
	/// Reads a setting of options by its name.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <param name="name">The setting's name, as its <see cref="PrintOptionKinds"/> value.</param>
	/// <returns>Its value.</returns>
	private static object? Read(PrintOptions options, string name)
	{
		PropertyInfo property = typeof(PrintOptions).GetProperty(name) ?? throw new InvalidOperationException($"PrintOptions has no {name}.");

		return property.GetValue(options);
	}

	/// <summary>
	/// Compares two settings' values, lists and dictionaries by their items.
	/// </summary>
	/// <param name="first">One value.</param>
	/// <param name="second">The other.</param>
	/// <returns>Whether they are the same.</returns>
	private static bool AreEqual(object? first, object? second)
	{
		if (first is IDictionary<string, string> firstMap && second is IDictionary<string, string> secondMap)
		{
			return firstMap.Count == secondMap.Count && firstMap.All(item => secondMap.TryGetValue(item.Key, out string? value) && value == item.Value);
		}

		if (first is IReadOnlyDictionary<string, string> firstReadOnly && second is IReadOnlyDictionary<string, string> secondReadOnly)
		{
			return firstReadOnly.Count == secondReadOnly.Count && firstReadOnly.All(item => secondReadOnly.TryGetValue(item.Key, out string? value) && value == item.Value);
		}

		if (first is IEnumerable firstItems and not string && second is IEnumerable secondItems and not string)
		{
			return firstItems.Cast<object?>().SequenceEqual(secondItems.Cast<object?>());
		}

		return Equals(first, second);
	}
}
