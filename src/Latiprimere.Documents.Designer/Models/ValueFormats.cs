using System.Globalization;
using System.Text.Json;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// The formats that suit a placeholder's value, each shown by an example: the sample data's value, or one made up
/// (ADR 0081, VD-8 step 2).
/// </summary>
internal sealed class ValueFormats
{
	/// <summary>A made-up number, with thousands and decimals to show how each format writes them.</summary>
	private const decimal MadeUpNumber = 1234.5m;

	/// <summary>A made-up date, its day after the 12th, so it can't be taken for the month.</summary>
	private static readonly DateTime MadeUpDate = new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Unspecified);

	/// <summary>A made-up time.</summary>
	private static readonly TimeSpan MadeUpTime = new TimeSpan(9, 30, 0);

	/// <summary>The culture the document writes values in.</summary>
	private readonly CultureInfo culture;

	/// <summary>The values examples are made of, with the formats for each.</summary>
	private readonly IReadOnlyList<(IFormattable Value, string[] Formats)> examples;

	/// <summary>
	/// Initialises a new instance of the <see cref="ValueFormats"/> class.
	/// </summary>
	/// <param name="culture">The culture the document writes values in.</param>
	/// <param name="examples">The values examples are made of, with the formats for each.</param>
	private ValueFormats(CultureInfo culture, IReadOnlyList<(IFormattable Value, string[] Formats)> examples)
	{
		this.culture = culture;
		this.examples = examples;
	}

	/// <summary>Gets a value indicating whether a format changes how the value is written: not for text, or true or
	/// false.</summary>
	public bool HasFormats
	{
		get
		{
			return this.examples.Count > 0;
		}
	}

	/// <summary>
	/// Finds the formats for a placeholder's value.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="model">The model.</param>
	/// <param name="input">The placeholder.</param>
	/// <returns>The formats: those for any value where the model doesn't say what sort it is.</returns>
	public static ValueFormats For(DesignDocument document, DesignModel model, FormatInput input)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(model);
		ArgumentNullException.ThrowIfNull(input);

		IReadOnlyList<DocumentModelProperty>? steps = ModelPaths.StepsTo(document, model, input.Target, input.Path);
		ModelValueSort sort = steps is null ? ModelValueSort.Text : ModelValueSorts.Of(steps[^1].ValueType);

		// A model guessed from the template's own placeholders knows their names only
		bool isKnown = input.Path == PlaceholderPath.Index || (steps is not null && model.Source != ModelSource.Template);

		if (!isKnown)
		{
			return new ValueFormats(document.Culture, [ValueFormats.Of(ModelValueSort.Number, null, null), ValueFormats.Of(ModelValueSort.Date, null, null)]);
		}

		if (input.Path == PlaceholderPath.Index)
		{
			return new ValueFormats(document.Culture, [(1, ["00", "000"])]);
		}

		if (sort is ModelValueSort.Text or ModelValueSort.Boolean)
		{
			return new ValueFormats(document.Culture, []);
		}

		object? sample = model.Sample is null ? null : ValueFormats.Sample(model.Data, steps!);

		return new ValueFormats(document.Culture, [ValueFormats.Of(sort, steps![^1].ValueType, sample)]);
	}

	/// <summary>
	/// Gets whether a number is whole in the sample data's first item, which a model known only from a description or
	/// from the data doesn't say.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <param name="steps">The properties to the number.</param>
	/// <returns>Whether it is, or <see langword="false"/> with no sample data.</returns>
	public static bool IsWholeInSample(DesignModel model, IReadOnlyList<DocumentModelProperty> steps)
	{
		ArgumentNullException.ThrowIfNull(model);
		ArgumentNullException.ThrowIfNull(steps);

		return model.Sample is not null
			&& ValueFormats.Sample(model.Data, steps) is JsonElement { ValueKind: JsonValueKind.Number } json
			&& json.TryGetInt64(out _);
	}

	/// <summary>
	/// Lists the formats to choose from: none, those that suit the value, and one's own.
	/// </summary>
	/// <returns>The choices.</returns>
	public IReadOnlyList<FormatChoice> Choices()
	{
		List<FormatChoice> choices = [new FormatChoice(string.Empty, DesignerStrings.FormatFormatNone(string.Join(", ", this.examples.Select(example => example.Value.ToString(null, this.culture)))))];

		foreach ((IFormattable value, string[] formats) in this.examples)
		{
			choices.AddRange(formats.Select(format => new FormatChoice(format, DesignerStrings.FormatFormatOption(value.ToString(format, this.culture), format))));
		}

		choices.Add(new FormatChoice(null, DesignerStrings.FormatOwn));

		return choices;
	}

	/// <summary>
	/// Writes the example in a format.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <returns>The example, or <see langword="null"/> if the format isn't one for this sort of value.</returns>
	public string? Example(string format)
	{
		ArgumentNullException.ThrowIfNull(format);

		foreach ((IFormattable value, _) in this.examples)
		{
			try
			{
				return value.ToString(format, this.culture);
			}
			catch (FormatException)
			{
				// Another sort of value may take it, where the sort isn't known
			}
		}

		return null;
	}

	/// <summary>
	/// Gives a sort's formats and an example value.
	/// </summary>
	/// <param name="sort">The sort: a number, a date or a time.</param>
	/// <param name="type">The value's type, or <see langword="null"/> if only its sort is known.</param>
	/// <param name="sample">The sample data's value, or <see langword="null"/>.</param>
	/// <returns>The example and the formats, each of which any type of that sort takes.</returns>
	private static (IFormattable Value, string[] Formats) Of(ModelValueSort sort, Type? type, object? sample)
	{
		return sort switch
		{
			ModelValueSort.Date => (sample as DateTime? ?? ValueFormats.MadeUpDate, ["d", "D", "d MMM yyyy", "yyyy-MM-dd", "MMMM yyyy"]),

			ModelValueSort.Time when type == typeof(TimeOnly) => (sample as TimeOnly? ?? TimeOnly.FromTimeSpan(ValueFormats.MadeUpTime), ["t", "T", "HH:mm"]),

			// A model description says a time, not whether it's a time of day or a duration, and both take these
			ModelValueSort.Time => (sample as TimeSpan? ?? ValueFormats.MadeUpTime, ["t", @"hh\:mm"]),

			_ => (sample is JsonElement { ValueKind: JsonValueKind.Number } json && json.TryGetDecimal(out decimal number) ? number : ValueFormats.MadeUpNumber, ["C", "N2", "N0", "0.##", "P0"]),
		};
	}

	/// <summary>
	/// Reads a property's value in the sample data: in a list, the first item's.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <param name="steps">The steps to the property.</param>
	/// <returns>The value, or <see langword="null"/> if there's none.</returns>
	private static object? Sample(JsonElement data, IReadOnlyList<DocumentModelProperty> steps)
	{
		JsonElement at = data;

		foreach (DocumentModelProperty step in steps)
		{
			if (at.ValueKind == JsonValueKind.Array)
			{
				if (at.GetArrayLength() == 0)
				{
					return null;
				}

				at = at[0];
			}

			if (at.ValueKind != JsonValueKind.Object || !at.TryGetProperty(step.Name, out at))
			{
				return null;
			}
		}

		return SampleData.Typed(steps[^1], at);
	}
}
