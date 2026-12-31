using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Views;

/// <summary>
/// Goes from page to page with the mouse wheel, over the list of pages and the page shown beside it.
/// </summary>
internal sealed class PageWheel
{
	/// <summary>How far the wheel has to turn for a page: one notch, or a little less, as a touchpad's small parts of one may not
	/// add up to it exactly.</summary>
	private const double Notch = 0.99;

	/// <summary>The pages.</summary>
	private readonly PageList pages;

	/// <summary>What drags them.</summary>
	private readonly PageDragger dragger;

	/// <summary>How far the wheel has turned since the last page, up if more than 0.</summary>
	private double turned;

	/// <summary>
	/// Initialises a new instance of the <see cref="PageWheel"/> class.
	/// </summary>
	/// <param name="side">The part of the window with the pages.</param>
	/// <param name="pages">The pages.</param>
	/// <param name="dragger">What drags them.</param>
	public PageWheel(Control side, PageList pages, PageDragger dragger)
	{
		ArgumentNullException.ThrowIfNull(side);
		ArgumentNullException.ThrowIfNull(pages);
		ArgumentNullException.ThrowIfNull(dragger);

		this.pages = pages;
		this.dragger = dragger;

		// Before the list, which would scroll by a part of a page
		side.AddHandler(InputElement.PointerWheelChangedEvent, this.Side_PointerWheelChanged, RoutingStrategies.Tunnel);
	}

	/// <summary>
	/// Chooses the page before or after, one for each notch. While a page is dragged the wheel does nothing, as another page
	/// would be chosen meanwhile.
	/// </summary>
	/// <param name="sender">The part of the window with the pages.</param>
	/// <param name="e">How far the wheel turned.</param>
	private void Side_PointerWheelChanged(object? sender, PointerWheelEventArgs e)
	{
		if (this.dragger.IsDragging || this.pages.IsFrozen || e.KeyModifiers != KeyModifiers.None || e.Delta.Y == 0)
		{
			return;
		}

		e.Handled = true;

		// Turned back, it starts anew
		this.turned = Math.Sign(e.Delta.Y) == Math.Sign(this.turned) ? this.turned + e.Delta.Y : e.Delta.Y;

		if (Math.Abs(this.turned) >= PageWheel.Notch)
		{
			this.pages.ChooseBeside(isLater: this.turned < 0);
			this.turned = 0;
		}
	}
}
