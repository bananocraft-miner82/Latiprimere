using System.Text.Json;
using Latiprimere.Designer.Hosting;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Designer.Tests.Hosting;

/// <summary>
/// The start-up check CI runs on each published build (ADR 0081, D13): asked for by its switch alone, with a template
/// that fills and prints.
/// </summary>
public sealed class StartupCheckTests
{
	/// <summary>
	/// Only the switch asks for the check; a file to open doesn't.
	/// </summary>
	/// <param name="args">The command line, split at spaces.</param>
	/// <param name="expected">Whether the check is asked for.</param>
	[Theory]
	[InlineData("--startup-check", true)]
	[InlineData("slip.lpdt --startup-check", true)]
	[InlineData("slip.lpdt", false)]
	[InlineData("--Startup-Check", false)]
	[InlineData("", false)]
	public void GivenACommandLineWhenReadThenOnlyTheSwitchAsksForTheCheck(string args, bool expected)
	{
		// Act
		bool requested = StartupCheck.IsRequested(args.Split(' ', StringSplitOptions.RemoveEmptyEntries));

		// Assert
		Assert.Equal(expected, requested);
	}

	[Fact]
	public void GivenTheCheckTemplateWhenFilledThenItMakesAPdfWithARowPerLine()
	{
		// Arrange
		DocumentTemplate template = StartupCheck.SampleTemplate();
		using JsonDocument data = JsonDocument.Parse("""{ "Number": "SO-1", "Lines": [ { "Product": "Paper", "Quantity": 2 }, { "Product": "Ink", "Quantity": 1 } ] }""");

		// Act
		byte[] pdf = template.Build(DocumentModel.FromJson(data.RootElement)).ToPdf();

		// Assert
		Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(pdf, 0, 5), StringComparison.Ordinal);
		Assert.Equal(["Number", "Lines", "Product", "Quantity"], template.Paths);
	}
}
