using System.Globalization;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// One of the printer's supplies, as a level bar.
/// </summary>
/// <param name="Supply">The supply, as the printer reported it.</param>
internal sealed record SupplyViewModel(PrinterSupply Supply)
{
	/// <summary>Gets the supply's name.</summary>
	public string Name
	{
		get
		{
			return this.Supply.Name;
		}
	}

	/// <summary>Gets what it is, as an IPP keyword, such as <c>toner</c> or <c>waste-ink</c>.</summary>
	public string Type
	{
		get
		{
			return this.Supply.Type;
		}
	}

	/// <summary>Gets the bar's length, from 0 to 100; 0 when the level isn't known.</summary>
	public double Level
	{
		get
		{
			return this.Supply.Level ?? 0;
		}
	}

	/// <summary>Gets a value indicating whether the level is known.</summary>
	public bool HasLevel
	{
		get
		{
			return this.Supply.Level.HasValue;
		}
	}

	/// <summary>Gets a value indicating whether it fills as the printer works, such as a waste tank.</summary>
	public bool IsReceptacle
	{
		get
		{
			return this.Supply.IsReceptacle;
		}
	}

	/// <summary>Gets its colours, as <c>#RRGGBB</c>, which the bar is drawn in.</summary>
	public IReadOnlyList<string> Colors
	{
		get
		{
			return this.Supply.Colors;
		}
	}

	/// <summary>Gets what the level says: a percentage, how full a receptacle is, or that it isn't known.</summary>
	public string LevelText
	{
		get
		{
			if (this.Supply.Level is not int level)
			{
				return DemoStrings.LevelUnknown;
			}

			string percent = level.ToString(CultureInfo.CurrentCulture);

			return this.Supply.IsReceptacle
				? DemoStrings.FormatLevelFull(percent)
				: DemoStrings.FormatLevelLeft(percent);
		}
	}
}
