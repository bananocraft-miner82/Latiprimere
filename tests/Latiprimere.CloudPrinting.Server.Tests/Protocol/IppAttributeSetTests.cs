using System.Text;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;
using Xunit;
using Range = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.CloudPrinting.Server.Tests.Protocol;

/// <summary>
/// Tests for reading, changing and writing groups of attributes.
/// </summary>
public sealed class IppAttributeSetTests
{
	[Fact]
	public async Task GivenPaperSizesWhenWrittenAndReadTwiceThenTheyAreTheSame()
	{
		// Arrange
		IppAttributeSet sizes = IppAttributeSetTests.CreateSizes(21000, 14800, 10500);

		// Act
		IppAttributeSet once = await IppRawProtocol.FromBytesAsync(await IppRawProtocol.ToBytesAsync(sizes));
		IppAttributeSet twice = await IppRawProtocol.FromBytesAsync(await IppRawProtocol.ToBytesAsync(once));

		// Assert
		Assert.Equal([21000, 14800, 10500], IppAttributeSetTests.ReadWidths(twice));
		Assert.Equal(await IppRawProtocol.ToBytesAsync(once), await IppRawProtocol.ToBytesAsync(twice));
		Assert.Equal(["media-col-database", "sides-supported"], twice.Names);
		Assert.Equal(["one-sided", "two-sided-long-edge"], twice.GetTexts("sides-supported"));
	}

	[Theory]
	[InlineData("media-col-database.2", new[] { 1, 99, 3, 4 })]
	[InlineData("media-col-database.2-3", new[] { 1, 99, 4 })]
	[InlineData("media-col-database.5", new[] { 1, 2, 3, 4, 99 })]
	[InlineData("media-col-database", new[] { 99 })]
	public void GivenAnUpdateOfSomeValuesWhenAppliedThenOnlyThoseChange(string name, int[] expected)
	{
		// Arrange
		IppAttributeSet known = IppAttributeSetTests.CreateSizes(1, 2, 3, 4);
		IppAttributeSet update = IppAttributeSet.Read(IppAttributeSetTests.CreateSize(name, 99));

		// Act
		IppAttributeSet updated = known.Apply(update);

		// Assert
		Assert.Equal(expected, IppAttributeSetTests.ReadWidths(updated));
		Assert.Equal([1, 2, 3, 4], IppAttributeSetTests.ReadWidths(known));
		Assert.True(updated.Has("sides-supported"));
	}

	[Fact]
	public async Task GivenDeleteAttributeWhenAppliedThenTheValuesAreRemoved()
	{
		// Arrange — SharpIppNext has no name for this type and can't write it, so the bytes are changed to what an office sends
		byte[] bytes = await IppRawProtocol.ToBytesAsync
		(
			IppAttributeSet.Read
			(
				[
					new IppAttribute(Tag.NoValue, "media-col-database.2-3", NoValue.Instance),
					new IppAttribute(Tag.NoValue, "sides-supported", NoValue.Instance)
				]
			)
		);

		foreach (string name in new[] { "media-col-database.2-3", "sides-supported" })
		{
			int tag = bytes.AsSpan().IndexOf(Encoding.ASCII.GetBytes(name)) - 3;
			Assert.Equal((byte)Tag.NoValue, bytes[tag]);
			bytes[tag] = 0x16;
		}

		IppAttributeSet update = await IppRawProtocol.FromBytesAsync(bytes);

		// Act
		IppAttributeSet updated = IppAttributeSetTests.CreateSizes(1, 2, 3, 4).Apply(update);

		// Assert
		Assert.Equal([1, 4], IppAttributeSetTests.ReadWidths(updated));
		Assert.False(updated.Has("sides-supported"));
	}

	[Theory]
	[InlineData("media-col-database.0")]
	[InlineData("media-col-database.9")]
	[InlineData("media-col-database.3-2")]
	[InlineData("media-col-database.1-2-3")]
	[InlineData("media-col-database.x")]
	[InlineData("media-col-database.")]
	public void GivenAPlaceThatIsntThereWhenAppliedThenItIsRefused(string name)
	{
		// Arrange
		IppAttributeSet update = IppAttributeSet.Read(IppAttributeSetTests.CreateSize(name, 99));

		// Act, Assert
		Assert.Throws<FormatException>(() => IppAttributeSetTests.CreateSizes(1, 2).Apply(update));
	}

	[Fact]
	public async Task GivenEveryKindOfValueWhenWrittenAndReadThenEachIsTheSame()
	{
		// Arrange
		DateTimeOffset made = new DateTimeOffset(2026, 12, 28, 9, 30, 15, 200, TimeSpan.FromHours(1));
		IppAttributeSet paper = new IppAttributeSet()
			.Add("media-size", new IppAttributeSet().Add(Tag.Integer, "x-dimension", 21000).Add("y-dimension", new Range(100, 200)))
			.Add(Tag.Keyword, "media-source", "tray-1");

		IppAttributeSet set = new IppAttributeSet()
			.Add("media-col-database", paper)
			.Add("media-col-database", new IppAttributeSet().Add(Tag.Keyword, "media-type", "labels"))
			.Add("copies-supported", new Range(1, 99))
			.Add("printer-resolution-default", new Resolution(600, 300, ResolutionUnit.DotsPerInch))
			.Add("date-time-at-creation", made)
			.AddNoValue("sides-supported");

		// Act
		IppAttributeSet read = await IppRawProtocol.FromBytesAsync(await IppRawProtocol.ToBytesAsync(set));

		// Assert
		IReadOnlyList<IppAttributeSet> papers = read.GetCollections("media-col-database");
		Assert.Equal(2, papers.Count);
		Assert.Equal(["media-size", "media-source"], papers[0].Names);
		IppAttributeSet size = Assert.Single(papers[0].GetCollections("media-size"));
		Assert.Equal(21000, size.GetInteger("x-dimension"));
		Assert.Equal(new Range(21000, 21000), Assert.Single(size.GetRanges("x-dimension")));
		Assert.Equal(new Range(100, 200), Assert.Single(size.GetRanges("y-dimension")));
		Assert.Equal("labels", papers[1].GetText("media-type"));
		Assert.Equal(new Range(1, 99), Assert.Single(read.GetRanges("copies-supported")));
		Assert.Equal(new Resolution(600, 300, ResolutionUnit.DotsPerInch), read.GetResolution("printer-resolution-default"));
		Assert.Equal(made, read.GetTime("date-time-at-creation"));
		Assert.True(read.HasTag("sides-supported", Tag.NoValue));
		Assert.Empty(read.GetCollections("copies-supported"));
	}

	[Fact]
	public void GivenACollectionThatDoesntEndWhenReadThenItIsRefused()
	{
		// Act, Assert
		Assert.Throws<FormatException>(() => IppAttributeSet.Read([new IppAttribute(Tag.BegCollection, "media-col", NoValue.Instance)]));
		Assert.Throws<FormatException>(() => IppAttributeSet.Read([new IppAttribute(Tag.EndCollection, string.Empty, NoValue.Instance)]));
	}

	private static IppAttributeSet CreateSizes(params int[] widths)
	{
		List<IppAttribute> attributes = widths.SelectMany(width => IppAttributeSetTests.CreateSize("media-col-database", width)).ToList();
		attributes.Add(new IppAttribute(Tag.Keyword, "sides-supported", "one-sided"));
		attributes.Add(new IppAttribute(Tag.Keyword, "sides-supported", "two-sided-long-edge"));

		return IppAttributeSet.Read(attributes);
	}

	private static List<IppAttribute> CreateSize(string name, int width)
	{
		return
		[
			new IppAttribute(Tag.BegCollection, name, NoValue.Instance),
			new IppAttribute(Tag.MemberAttrName, string.Empty, "x-dimension"),
			new IppAttribute(Tag.Integer, string.Empty, width),
			new IppAttribute(Tag.EndCollection, string.Empty, NoValue.Instance)
		];
	}

	private static int[] ReadWidths(IppAttributeSet set)
	{
		return set.Where(name => name == "media-col-database").ToList().Select(attribute => attribute.Value).OfType<int>().ToArray();
	}
}
