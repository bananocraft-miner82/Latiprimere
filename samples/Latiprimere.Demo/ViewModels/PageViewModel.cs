namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// A page of the main window, with a tab of its own, active while its tab is open.
/// </summary>
internal abstract class PageViewModel : ActivatableViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PageViewModel"/> class.
	/// </summary>
	/// <param name="title">The page's tab.</param>
	/// <param name="description">What the page shows.</param>
	protected PageViewModel(string title, string description)
	{
		this.Title = title;
		this.Description = description;
	}

	/// <summary>Gets the page's tab.</summary>
	public string Title { get; }

	/// <summary>Gets what the page shows.</summary>
	public string Description { get; }
}
