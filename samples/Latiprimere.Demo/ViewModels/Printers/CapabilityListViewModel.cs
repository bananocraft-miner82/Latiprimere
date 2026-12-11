namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// One of the printer's capability lists, such as its colour modes, named, with the default marked.
/// </summary>
/// <param name="Title">What the list is.</param>
/// <param name="Items">Its entries, in the printer's order; empty when the printer doesn't report it.</param>
internal sealed record CapabilityListViewModel(string Title, IReadOnlyList<string> Items)
{
	/// <summary>Gets a value indicating whether the printer reported the list.</summary>
	public bool IsReported
	{
		get
		{
			return this.Items.Count > 0;
		}
	}
}
