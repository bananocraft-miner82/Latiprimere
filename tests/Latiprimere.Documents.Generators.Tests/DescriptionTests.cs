using System.Text.Json;
using Microsoft.CodeAnalysis;
using NJsonSchema;
using NJsonSchema.Validation;
using Xunit;

namespace Latiprimere.Documents.Generators.Tests;

/// <summary>
/// The model description the generator writes for Latiprimere Designer when a project sets
/// <c>LatiprimereWriteDocumentModels</c> (ADR 0081, D9): each type's properties, kinds and types, and a value's sort,
/// in a comment of a generated file the build copies out.
/// </summary>
public sealed class DescriptionTests
{
	[Fact]
	public void GivenAProjectThatDoesntAskWhenGeneratedThenNoDescriptionIsWritten()
	{
		// Act
		GeneratorRun run = GeneratorRun.Of(ModelGenerationTests.Shop);

		// Assert
		Assert.DoesNotContain(run.Sources, source => source.HintName.EndsWith(".lpdm.g.cs", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenAProjectThatAsksWhenGeneratedThenEachModelIsDescribedAsItsSchemaSays()
	{
		// Act
		GeneratorRun run = GeneratorRun.Described(ModelGenerationTests.Shop);

		// Assert
		GeneratedSourceResult source = Assert.Single(run.Sources, source => source.HintName.EndsWith(".lpdm.g.cs", StringComparison.Ordinal));
		Assert.Equal("Shop.ShopModels.lpdm.g.cs", source.HintName);
		Assert.Empty(run.CompileProblems);

		string json = DescriptionTests.Json(source);
		JsonSchema schema = await JsonSchema.FromFileAsync(Path.Combine(AppContext.BaseDirectory, "document-model-1.json"), TestContext.Current.CancellationToken);
		ICollection<ValidationError> errors = schema.Validate(json);
		Assert.Empty(errors.Select(error => error.ToString()));

		using JsonDocument description = JsonDocument.Parse(json);
		JsonElement root = description.RootElement;
		Assert.Equal(1, root.GetProperty("formatVersion").GetInt32());
		Assert.Equal("Shop.ShopModels", root.GetProperty("context").GetString());
		Assert.Equal(["Order"], root.GetProperty("models").EnumerateArray().Select(model => model.GetString()));

		Dictionary<string, Dictionary<string, JsonElement>> types = root.GetProperty("types").EnumerateArray().ToDictionary(
			type => type.GetProperty("name").GetString()!,
			type => type.GetProperty("properties").EnumerateArray().ToDictionary(property => property.GetProperty("name").GetString()!));
		Assert.Equal(["Address", "IParty", "Line", "Order"], types.Keys.Order(StringComparer.Ordinal));

		Dictionary<string, JsonElement> order = types["Order"];
		DescriptionTests.AssertProperty(order["Number"], "value", null, "text");
		DescriptionTests.AssertProperty(order["Date"], "value", null, "date");
		DescriptionTests.AssertProperty(order["Status"], "value", null, "text");
		DescriptionTests.AssertProperty(order["Buyer"], "object", "IParty", null);
		DescriptionTests.AssertProperty(order["Lines"], "collection", "Line", null);
		DescriptionTests.AssertProperty(order["Logo"], "image", null, null);
		DescriptionTests.AssertProperty(types["Line"]["Quantity"], "value", null, "number");
		DescriptionTests.AssertProperty(types["Line"]["Price"], "value", null, "number");
		DescriptionTests.AssertProperty(types["IParty"]["Address"], "object", "Address", null);
	}

	[Fact]
	public void GivenAnInvalidContextWhenGeneratedThenNoDescriptionIsWritten()
	{
		// Arrange
		const string source = """
			using Latiprimere.Documents.Templates;

			public sealed record Item(string Name);

			[DocumentModel(typeof(Item))]
			public sealed class NotPartial : DocumentModelContext { }
			""";

		// Act
		GeneratorRun run = GeneratorRun.Described(source);

		// Assert
		Assert.DoesNotContain(run.Sources, source => source.HintName.EndsWith(".lpdm.g.cs", StringComparison.Ordinal));
	}

	[Fact]
	public void GivenPropertiesWithDocumentationWhenGeneratedThenTheirSummariesAreDescribedAndValuesTyped()
	{
		// Arrange
		const string source = """
			using System;
			using System.Collections.Generic;
			using Latiprimere.Documents.Templates;

			namespace Shop;

			public sealed class Invoice
			{
				/// <summary>
				///   The invoice's number, as <see cref="Invoice"/> prints it: see <paramref name="x"/>, never <see langword="null"/>.
				/// </summary>
				public string Number { get; init; } = "";

				/// <summary>When it's due.</summary>
				public DateOnly? Due { get; init; }

				public List<string?> Notes { get; init; } = new();

				public dynamic? Extra { get; init; }
			}

			[DocumentModel(typeof(Invoice))]
			public sealed partial class InvoiceModels : DocumentModelContext { }
			""";

		// Act
		GeneratorRun run = GeneratorRun.Described(source);

		// Assert — the summary as plain text, and each value's type in the context's code, which compiles
		Assert.Empty(run.CompileProblems);
		using JsonDocument description = JsonDocument.Parse(DescriptionTests.Json(Assert.Single(run.Sources, generated => generated.HintName.EndsWith(".lpdm.g.cs", StringComparison.Ordinal))));
		JsonElement[] properties = description.RootElement.GetProperty("types")[0].GetProperty("properties").EnumerateArray().ToArray();
		Assert.Equal("The invoice's number, as Invoice prints it: see x, never null.", properties[0].GetProperty("summary").GetString());
		Assert.Equal("When it's due.", properties[1].GetProperty("summary").GetString());

		string context = Assert.Single(run.Sources, generated => !generated.HintName.EndsWith(".lpdm.g.cs", StringComparison.Ordinal) && generated.SourceText.ToString().Contains("DocumentModelProperty(", StringComparison.Ordinal)).SourceText.ToString();
		Assert.Contains("{ ValueType = typeof(string) }", context, StringComparison.Ordinal);
		Assert.Contains("{ ValueType = typeof(global::System.DateOnly?) }", context, StringComparison.Ordinal);
		Assert.DoesNotContain("When it's due", context, StringComparison.Ordinal);
		Assert.False(properties[2].TryGetProperty("summary", out _));
	}

	private static string Json(GeneratedSourceResult source)
	{
		// The JSON is the file's one line that starts with a brace, as the build targets read it
		return Assert.Single(source.SourceText.ToString().Split('\n'), line => line.StartsWith('{')).TrimEnd('\r');
	}

	private static void AssertProperty(JsonElement property, string kind, string? type, string? value)
	{
		Assert.Equal(kind, property.GetProperty("kind").GetString());
		Assert.Equal(type, property.TryGetProperty("type", out JsonElement named) ? named.GetString() : null);
		Assert.Equal(value, property.TryGetProperty("value", out JsonElement sort) ? sort.GetString() : null);
	}
}
