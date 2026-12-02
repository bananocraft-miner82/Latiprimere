using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Ipp;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// One raster format, turned on or off, that can be moved up or down the order.
/// </summary>
internal sealed partial class RasterFormatViewModel : EditableViewModel
{
	private readonly Action<RasterFormatViewModel, int> move; // Moves it up or down the order

	/// <summary>
	/// Initialises a new instance of the <see cref="RasterFormatViewModel"/> class.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <param name="isOn">Whether it is turned on.</param>
	/// <param name="edited">Tells the page it was edited.</param>
	/// <param name="move">Moves it up or down the order.</param>
	public RasterFormatViewModel(IppRasterFormat format, bool isOn, Action edited, Action<RasterFormatViewModel, int> move)
		: base(edited)
	{
		ArgumentNullException.ThrowIfNull(move);

		this.Format = format;
		this.IsOn = isOn;
		this.move = move;
	}

	/// <summary>Gets the format.</summary>
	public IppRasterFormat Format { get; }

	/// <summary>Gets the format's name, as its specification gives it.</summary>
	public string Name
	{
		get
		{
			return this.Format switch
			{
				IppRasterFormat.PwgRaster => "PWG Raster",
				IppRasterFormat.AppleRaster => "Apple Raster",
				IppRasterFormat.Pclm => "PCLm",
				_ => this.Format.ToString(),
			};
		}
	}

	/// <summary>Gets or sets a value indicating whether it may be sent.</summary>
	[ObservableProperty]
	public partial bool IsOn { get; set; }

	/// <summary>
	/// Moves it up the order.
	/// </summary>
	[RelayCommand]
	private void MoveUp()
	{
		this.move(this, -1);
	}

	/// <summary>
	/// Moves it down the order.
	/// </summary>
	[RelayCommand]
	private void MoveDown()
	{
		this.move(this, 1);
	}
}
