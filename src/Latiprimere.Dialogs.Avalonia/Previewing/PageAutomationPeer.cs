using Avalonia.Automation.Peers;

namespace Latiprimere.Dialogs.Avalonia.Previewing;

/// <summary>
/// Gives a screen reader the page shown, as a picture with the name and help text set on it.
/// </summary>
/// <param name="owner">The page.</param>
internal sealed class PageAutomationPeer(PageView owner) : ControlAutomationPeer(owner)
{
	/// <inheritdoc/>
	protected override AutomationControlType GetAutomationControlTypeCore()
	{
		return AutomationControlType.Image;
	}
}
