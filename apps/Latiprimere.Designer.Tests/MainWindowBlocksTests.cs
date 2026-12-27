using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Designer.Tests.Fakes;
using Latiprimere.Documents.Designer;
using Xunit;

namespace Latiprimere.Designer.Tests;

/// <summary>
/// The user's saved blocks, kept in a folder beside the app's settings (ADR 0081 as amended on 2026-12-26, step 7).
/// </summary>
/// <param name="headless">The headless session, one for all the tests, as Avalonia has one UI thread.</param>
[Collection(HeadlessSession.Name)]
public sealed class MainWindowBlocksTests(HeadlessSession headless) : IDisposable
{
	private readonly string folder = Path.Combine(Path.GetTempPath(), "Latiprimere.Designer.Tests", Guid.NewGuid().ToString("N"));

	public void Dispose()
	{
		if (Directory.Exists(this.folder))
		{
			Directory.Delete(this.folder, recursive: true);
		}
	}

	[Fact]
	public async Task GivenABlockFileBesideTheSettingsWhenTheWindowIsMadeThenItIsOfferedAndWithoutSettingsNoneAre()
	{
		// Arrange
		Directory.CreateDirectory(Path.Combine(this.folder, "Blocks"));

		// Act
		(IReadOnlyList<SavedBlock>? unset, string[] names) = await headless.Session.Dispatch(
			() =>
			{
				MainWindow window = new MainWindow();
				IReadOnlyList<SavedBlock>? before = window.DesignerControl.SavedBlocks;

				using (FileStream stream = File.Create(Path.Combine(this.folder, "Blocks", "Letterhead.lpdt")))
				{
					window.DesignerControl.ToTemplate().Save(stream);
				}

				window.RememberSettingsIn(Path.Combine(this.folder, "settings.txt"));

				return Task.FromResult((before, window.DesignerControl.SavedBlocks!.Select(block => block.Name).ToArray()));
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(unset);
		Assert.Equal(["Letterhead"], names);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenABlockWhenDeletedInTheToolboxThenItsFileGoesOrTheWindowSaysWhyNot(bool isInUse)
	{
		// On Linux and macOS a file in use can be deleted
		Assert.SkipWhen(isInUse && !OperatingSystem.IsWindows(), "Only Windows keeps a file that's in use.");

		// Arrange
		string file = Path.Combine(this.folder, "Blocks", "Mine.lpdt");
		Directory.CreateDirectory(Path.GetDirectoryName(file)!);

		// Act
		(int left, string? error) = await headless.Session.Dispatch(
			() =>
			{
				MainWindow window = new MainWindow { Width = 1200, Height = 900 };
				window.DataContext = new MainWindowViewModel(window.Designer, new FakeDialogs());

				using (FileStream stream = File.Create(file))
				{
					window.DesignerControl.ToTemplate().Save(stream);
				}

				window.RememberSettingsIn(Path.Combine(this.folder, "settings.txt"));
				window.Show();
				Dispatcher.UIThread.RunJobs();
				ListBox toolbox = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "ToolboxList");
				toolbox.SelectedIndex = toolbox.ItemCount - 1;
				toolbox.ScrollIntoView(toolbox.SelectedIndex);
				Dispatcher.UIThread.RunJobs();
				toolbox.ContainerFromIndex(toolbox.SelectedIndex)!.Focus();
				window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
				Dispatcher.UIThread.RunJobs();

				using (isInUse ? File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None) : null)
				{
					Control asked = (Control)((Flyout)FlyoutBase.GetAttachedFlyout(toolbox)!).Content!;
					asked.GetVisualDescendants().OfType<Button>().First().Command!.Execute(null);
				}

				(int, string?) result = (window.DesignerControl.SavedBlocks!.Count, ((MainWindowViewModel)window.DataContext).Error);
				window.Close();

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(0, left);
		Assert.Equal(isInUse, File.Exists(file));
		Assert.Equal(isInUse, error?.Contains("Mine", StringComparison.Ordinal) == true);
	}
}
