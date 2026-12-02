namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// Where reading what a tab shows has got to.
/// </summary>
internal enum LoadState
{
	/// <summary>Not read yet.</summary>
	NotLoaded = 0,

	/// <summary>Being read.</summary>
	Loading = 1,

	/// <summary>Read.</summary>
	Loaded = 2,

	/// <summary>Reading it failed; the tab's error says why.</summary>
	Failed = 3,
}
