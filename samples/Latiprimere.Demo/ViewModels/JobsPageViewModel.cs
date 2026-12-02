using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Jobs page: the jobs printed in this session, followed as they print, and jobs looked up by their IDs.
/// </summary>
internal sealed class JobsPageViewModel : PageViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="JobsPageViewModel"/> class.
	/// </summary>
	public JobsPageViewModel()
		: base(DemoStrings.JobsPageTitle, DemoStrings.JobsPageDescription)
	{
	}
}
