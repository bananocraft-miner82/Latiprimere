using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Latiprimere.Designer.Starters;

namespace Latiprimere.Designer.Dialogs;

/// <summary>
/// Asks what a new document starts from: a blank page or one of the examples, each with a picture. Closes with the
/// <see cref="Starter"/> chosen, or <see langword="null"/>.
/// </summary>
public sealed partial class NewDocumentWindow : Window
{
	/// <summary>
	/// Initialises a new instance of the <see cref="NewDocumentWindow"/> class.
	/// </summary>
	public NewDocumentWindow()
	{
		this.InitializeComponent();
		this.StarterList.ItemsSource = Starter.All.Select(StarterTile.For).ToList();
		this.StarterList.SelectedIndex = 0;

		// Before the list, which takes Enter to choose the item it's on, so it never reaches Create
		this.StarterList.AddHandler(InputElement.KeyDownEvent, this.OnListKeyDown, RoutingStrategies.Tunnel);
	}

	/// <inheritdoc/>
	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);

		this.StarterList.ContainerFromIndex(0)?.Focus(NavigationMethod.Tab);
	}

	private void OnListKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
		{
			e.Handled = true;
			this.Finish();
		}
	}

	private void OnDoubleTapped(object? sender, TappedEventArgs e)
	{
		if ((e.Source as Avalonia.Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not null)
		{
			this.Finish();
		}
	}

	private void OnCreate(object? sender, RoutedEventArgs e)
	{
		this.Finish();
	}

	private void OnCancel(object? sender, RoutedEventArgs e)
	{
		this.Close(null);
	}

	/// <summary>
	/// Closes with what's chosen.
	/// </summary>
	private void Finish()
	{
		this.Close((this.StarterList.SelectedItem as StarterTile)?.Starter);
	}
}
