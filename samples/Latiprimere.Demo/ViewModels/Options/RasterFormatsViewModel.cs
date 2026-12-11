using System.Collections.ObjectModel;
using Latiprimere.Ipp;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// The raster formats a print system may send, in the order it prefers them: each turned on or off, and moved up or
/// down.
/// </summary>
internal sealed class RasterFormatsViewModel : EditableViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="RasterFormatsViewModel"/> class.
	/// </summary>
	/// <param name="edited">Tells the page it was edited.</param>
	public RasterFormatsViewModel(Action edited)
		: base(edited)
	{
	}

	/// <summary>Gets every format, those turned on first, in the order they are preferred.</summary>
	public ObservableCollection<RasterFormatViewModel> Formats { get; } = [];

	/// <summary>
	/// Shows saved formats: those chosen, in their order, then the rest, turned off.
	/// </summary>
	/// <param name="chosen">The formats chosen, in order.</param>
	public void Load(IReadOnlyList<IppRasterFormat> chosen)
	{
		ArgumentNullException.ThrowIfNull(chosen);

		this.Formats.Clear();

		foreach (IppRasterFormat format in chosen.Distinct())
		{
			this.Formats.Add(new RasterFormatViewModel(format, isOn: true, this.Edited, this.Move));
		}

		foreach (IppRasterFormat format in Enum.GetValues<IppRasterFormat>().Except(chosen))
		{
			this.Formats.Add(new RasterFormatViewModel(format, isOn: false, this.Edited, this.Move));
		}

		this.Edited();
	}

	/// <summary>
	/// Reads the formats turned on, in order.
	/// </summary>
	/// <returns>The formats.</returns>
	public IReadOnlyList<IppRasterFormat> Read()
	{
		return [.. this.Formats.Where(format => format.IsOn).Select(format => format.Format)];
	}

	/// <summary>
	/// Moves a format up or down the order.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <param name="offset">-1 for up, 1 for down.</param>
	private void Move(RasterFormatViewModel format, int offset)
	{
		int index = this.Formats.IndexOf(format);
		int target = index + offset;

		if (index < 0 || target < 0 || target >= this.Formats.Count)
		{
			return;
		}

		this.Formats.Move(index, target);
		this.Edited();
	}
}
