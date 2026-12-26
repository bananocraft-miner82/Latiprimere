using Avalonia.Controls;
using Avalonia.Interactivity;
using Latiprimere.Demo.ViewModels;
using Latiprimere.Documents.Designer;

namespace Latiprimere.Demo.Views;

/// <summary>
/// The Designer page: the designer control, given to the page's view model once shown.
/// </summary>
public sealed partial class DesignerPageView : UserControl
{
	/// <summary>The control, as the view model uses it: one for as long as the view lives.</summary>
	private DesignerHost? host;

	/// <summary>
	/// Initialises a new instance of the <see cref="DesignerPageView"/> class.
	/// </summary>
	public DesignerPageView()
	{
		this.InitializeComponent();
	}

	/// <inheritdoc/>
	protected override void OnLoaded(RoutedEventArgs e)
	{
		base.OnLoaded(e);

		if (this.DataContext is DesignerPageViewModel viewModel)
		{
			this.host ??= new DesignerHost(this.FindControl<DocumentDesigner>("Designer")!);
			viewModel.Designer = this.host;
			viewModel.OnDesignerShown();
		}
	}
}
