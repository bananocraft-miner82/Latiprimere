using Latiprimere.CloudPrinting.Proxy.Connections;
using Latiprimere.CloudPrinting.Proxy.Mapping;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;
using Xunit;
using IppRange = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.CloudPrinting.Proxy.Tests.Mapping;

public sealed class JobTicketReaderTests
{
	private static readonly PrinterCapabilities Capabilities = new PrinterCapabilities
	{
		MaxCopies     = 50,
		VendorOptions =
		[
			new VendorOption { Key = "ipp:x-mode", DisplayName = "Mode", Choices = [new VendorOptionChoice { Value = "a", DisplayName = "A" }] },
			new VendorOption { Key = "ipp:x-level", DisplayName = "Level", Kind = VendorOptionKind.Number, MinValue = 1, MaxValue = 5 }
		]
	};

	public static TheoryData<string, object> Refused { get; } = new TheoryData<string, object>
	{
		{ "copies", 51 },
		{ "copies", 0 },
		{ "copies", "many" },
		{ "sides", "three-sided" },
		{ "print-quality", 99 },
		{ "print-scaling", "stretch" },
		{ "media", "not a size" },
		{ "number-up", 100_000 },
		{ "job-password", "1234" },
		{ "job-account-id", "42" },
		{ "job-hold-until", "indefinite" },
		{ "document-password", "secret" },
		{ "document-uri", "file:///etc/passwd" },
		{ "output-file", "C:\\Windows\\notepad.exe" },
		{ "x-mode", "b" },
		{ "x-mode", "no-hold" },
		{ "x-level", 6 },
		{ "x-unknown", "a" }
	};

	[Theory]
	[MemberData(nameof(JobTicketReaderTests.Refused))]
	public void GivenASettingThatCantBeAppliedWhenReadThenTheJobIsRefusedNamingIt(string name, object value)
	{
		// Arrange
		IppAttributeSet job = new IppAttributeSet().Add(Tag.Integer, "job-id", 1);

		if (value is int number)
		{
			job.Add(Tag.Integer, name, number);
		}
		else
		{
			job.Add(Tag.Keyword, name, (string)value);
		}

		// Act
		DocumentRefusedException exception = Assert.Throws<DocumentRefusedException>(() => JobTicketReader.Read(job, JobTicketReaderTests.Capabilities));

		// Assert
		Assert.Contains($"\"{name}\"", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("auto", ScalingMode.PrinterDefault)]
	[InlineData("auto-fit", ScalingMode.PrinterDefault)]
	[InlineData("fit", ScalingMode.Fit)]
	[InlineData("fill", ScalingMode.Fill)]
	[InlineData("none", ScalingMode.None)]
	public void GivenAScalingWhenReadThenItIsLatiprimeresOwn(string keyword, ScalingMode expected)
	{
		// Act
		PrintOptions options = JobTicketReader.Read(new IppAttributeSet().Add(Tag.Keyword, "print-scaling", keyword), null);

		// Assert
		Assert.Equal(expected, options.Scaling);
	}

	[Fact]
	public void GivenPageRangesBackwardsOrTooManyWhenReadThenTheJobIsRefused()
	{
		// Arrange
		IppAttributeSet backwards = new IppAttributeSet().Add("page-ranges", new IppRange(5, 2));
		IppAttributeSet many = new IppAttributeSet();

		for (int page = 1; page <= 2000; page++)
		{
			many.Add("page-ranges", new IppRange(page, page));
		}

		// Act and assert
		Assert.Throws<DocumentRefusedException>(() => JobTicketReader.Read(backwards, null));
		Assert.Throws<DocumentRefusedException>(() => JobTicketReader.Read(many, null));
	}

	[Fact]
	public void GivenPaperWithAMemberThatCantBeAppliedWhenReadThenTheJobIsRefused()
	{
		// Arrange
		IppAttributeSet job = new IppAttributeSet().Add("media-col", new IppAttributeSet().Add(Tag.Keyword, "media-hole-count", "3"));

		// Act and assert
		Assert.Throws<DocumentRefusedException>(() => JobTicketReader.Read(job, null));
	}

	[Theory]
	[InlineData(423, 423, 300, 300, true, false)]
	[InlineData(0, 0, 0, 0, true, true)]
	[InlineData(423, 423, 300, 2000, false, false)]
	[InlineData(0, 423, 300, 300, false, false)]
	public void GivenMarginsWhenReadThenOnlyThePrintersOwnOrNoneAreTaken(int top, int bottom, int left, int right, bool isTaken, bool isBorderless)
	{
		// Arrange
		PageMargins margins = new PageMargins { TopMillimeters = 4.23, BottomMillimeters = 4.23, LeftMillimeters = 3, RightMillimeters = 3 };
		PrinterCapabilities capabilities = new PrinterCapabilities { PrintableAreas = [new PrintableArea { Size = MediaSize.A4, Margins = margins }] };
		IppAttributeSet paper = new IppAttributeSet()
			.Add(Tag.Integer, "media-top-margin", top)
			.Add(Tag.Integer, "media-bottom-margin", bottom)
			.Add(Tag.Integer, "media-left-margin", left)
			.Add(Tag.Integer, "media-right-margin", right);
		IppAttributeSet job = new IppAttributeSet().Add("media-col", paper);

		// Act
		PrintOptions? options = isTaken ? JobTicketReader.Read(job, capabilities) : null;

		// Assert
		Assert.Equal(isBorderless, options?.Borderless == true);

		if (!isTaken)
		{
			Assert.Throws<DocumentRefusedException>(() => JobTicketReader.Read(job, capabilities));
		}
	}

	[Fact]
	public void GivenWhatOnlyDescribesAJobWhenReadThenItIsLeftOut()
	{
		// Arrange
		IppAttributeSet job = new IppAttributeSet()
			.Add(Tag.Integer, "job-id", 1)
			.Add(Tag.Uri, "job-uri", "ipps://print.example.com/1")
			.Add(Tag.NameWithoutLanguage, "job-name", "Order\u0007 7")
			.Add(Tag.Keyword, "job-hold-until", "no-hold")
			.Add(Tag.Keyword, "x-mode", "a")
			.Add(Tag.Integer, "x-level", 5);

		// Act
		PrintOptions options = JobTicketReader.Read(job, JobTicketReaderTests.Capabilities);

		// Assert
		Assert.Equal("Order 7", options.JobName);
		Assert.False(options.Hold);
		Assert.Null(options.OutputFile);
		Assert.Equal("a", options.VendorOptions["ipp:x-mode"]);
		Assert.Equal("5", options.VendorOptions["ipp:x-level"]);
	}
}
