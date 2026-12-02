using System.Globalization;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// One of the printer's vendor options: a setting beyond <see cref="PrintOptions"/>' own, set by its key.
/// </summary>
/// <param name="Option">The option.</param>
internal sealed record VendorOptionRowViewModel(VendorOption Option)
{
	private const string ChoiceSeparator = ", "; // Between the choices offered

	/// <summary>Gets the key a job sets it by, such as <c>ipp:print-quality</c>.</summary>
	public string Key
	{
		get
		{
			return this.Option.Key;
		}
	}

	/// <summary>Gets its name to show.</summary>
	public string DisplayName
	{
		get
		{
			return this.Option.DisplayName;
		}
	}

	/// <summary>Gets its kind: a choice, a number or text.</summary>
	public string KindText
	{
		get
		{
			return DisplayNames.For(this.Option.Kind);
		}
	}

	/// <summary>Gets what it takes: its choices, its limits, or any text.</summary>
	public string ValuesText
	{
		get
		{
			if (this.Option.Choices.Count > 0)
			{
				return string.Join(VendorOptionRowViewModel.ChoiceSeparator, this.Option.Choices.Select(choice => choice.DisplayName));
			}

			if (this.Option.MinValue.HasValue || this.Option.MaxValue.HasValue)
			{
				return DemoStrings.FormatVendorRange(
					this.Option.MinValue?.ToString(CultureInfo.CurrentCulture) ?? string.Empty,
					this.Option.MaxValue?.ToString(CultureInfo.CurrentCulture) ?? string.Empty);
			}

			return DemoStrings.VendorAnyValue;
		}
	}

	/// <summary>Gets its default, or that the printer doesn't say.</summary>
	public string DefaultText
	{
		get
		{
			return DisplayNames.OrNotReported(this.Option.DefaultValue);
		}
	}

	/// <summary>Gets whether it takes several values at once.</summary>
	public string SeveralText
	{
		get
		{
			return DisplayNames.ForYesNo(this.Option.AllowsSeveralValues);
		}
	}
}
