using System.Reflection;
using Xunit;

namespace Latiprimere.Common.Tests.Options;

public sealed class PrintOptionCopierTests
{
	/// <summary>Options with every setting at other than its default.</summary>
	private static readonly PrintOptions EverythingSet = new PrintOptions
	{
		JobName = "Invoice",
		Copies = 2,
		PageRanges = [new PageRange(1, 2)],
		Collate = true,
		Quality = PrintQuality.High,
		Finishings = [Finishing.Staple],
		OutputBin = new OutputBin { Id = "face-up", Name = "Face up" },
		MediaType = new MediaType { Id = "labels", Name = "Labels" },
		Borderless = true,
		Hold = true,
		Priority = 80,
		Resolution = new PrintResolution(600, 600),
		PagesPerSheet = 2,
		ReleasePin = "1234",
		AccountId = "42",
		AccountingUserId = "someone",
		BannerPages = BannerPages.Both,
		OptimizeFor = ContentOptimization.Photo,
		Booklet = true,
		Darkness = 10,
		PrintSpeed = 100,
		MediaTracking = MediaTracking.Gap,
		Duplex = DuplexMode.LongEdge,
		Orientation = PageOrientation.Landscape,
		MediaSize = MediaSize.A5,
		ColorMode = ColorMode.Monochrome,
		Scaling = ScalingMode.Fill,
		InputTray = new InputTray { Id = "tray-1", Name = "Tray 1" },
		VendorOptions = new Dictionary<string, string> { ["ipp:x"] = "y" },
		OutputFile = "out.prn"
	};

	/// <summary>Gets every setting there is, so one added later is tested too.</summary>
	public static TheoryData<PrintOptionKinds> Kinds
	{
		get
		{
			return [.. Enum.GetValues<PrintOptionKinds>().Where(kind => kind != PrintOptionKinds.None)];
		}
	}

	[Theory]
	[MemberData(nameof(PrintOptionCopierTests.Kinds))]
	public void GivenASettingWhenTakenThenItAloneChanges(PrintOptionKinds kind)
	{
		// Arrange — each kind has the name of its setting
		PropertyInfo[] settings =
		[
			.. Enum.GetNames<PrintOptionKinds>().Where(name => name != "None").Select(PrintOptionCopierTests.GetSetting)
		];

		PropertyInfo setting = PrintOptionCopierTests.GetSetting(kind.ToString());

		// Act
		PrintOptions set = PrintOptionCopier.Take(PrintOptions.Default, PrintOptionCopierTests.EverythingSet, kind);
		PrintOptions cleared = PrintOptionCopier.Take(PrintOptionCopierTests.EverythingSet, PrintOptions.Default, kind);

		// Assert — the comparer finds the same one setting, or none against itself
		Assert.Equal(kind, PrintOptionComparer.FindDifferences(set, PrintOptions.Default));
		Assert.Equal(kind, PrintOptionComparer.FindDifferences(cleared, PrintOptionCopierTests.EverythingSet));

		Assert.Equal
		(
			PrintOptionKinds.None,
			PrintOptionComparer.FindDifferences(PrintOptionCopierTests.EverythingSet, PrintOptionCopierTests.EverythingSet)
		);

		Assert.NotEqual(setting.GetValue(PrintOptions.Default), setting.GetValue(PrintOptionCopierTests.EverythingSet));

		Assert.All(settings, other => Assert.Equal
		(
			other.GetValue(other.Name == setting.Name ? PrintOptionCopierTests.EverythingSet : PrintOptions.Default),
			other.GetValue(set)
		));

		Assert.All(settings, other => Assert.Equal
		(
			other.GetValue(other.Name == setting.Name ? PrintOptions.Default : PrintOptionCopierTests.EverythingSet),
			other.GetValue(cleared)
		));
	}

	/// <summary>Finds a setting by its name.</summary>
	private static PropertyInfo GetSetting(string name)
	{
		return typeof(PrintOptions).GetProperty(name) ?? throw new InvalidOperationException(name);
	}
}
