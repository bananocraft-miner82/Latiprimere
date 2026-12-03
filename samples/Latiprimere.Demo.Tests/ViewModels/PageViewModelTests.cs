using Latiprimere.Demo.ViewModels;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels;

public sealed class PageViewModelTests
{
	[Fact]
	public void GivenAClosedPageWhenActivatedThenIsActiveWithALiveToken()
	{
		// Arrange
		using TestPage page = new TestPage();

		// Act
		page.Activate();

		// Assert
		Assert.True(page.IsActive);
		Assert.False(page.ActiveToken.IsCancellationRequested);
	}

	[Fact]
	public void GivenAClosedPageWhenTokenReadThenIsCancelled()
	{
		// Arrange
		using TestPage page = new TestPage();

		// Act
		CancellationToken token = page.ActiveToken;

		// Assert
		Assert.False(page.IsActive);
		Assert.True(token.IsCancellationRequested);
	}

	[Fact]
	public void GivenAnOpenPageWhenDeactivatedThenCancelsItsToken()
	{
		// Arrange
		using TestPage page = new TestPage();

		page.Activate();

		CancellationToken token = page.ActiveToken;

		// Act
		page.Deactivate();

		// Assert
		Assert.False(page.IsActive);
		Assert.True(token.IsCancellationRequested);
	}

	[Fact]
	public void GivenAnOpenPageWhenActivatedAgainThenCancelsTheOldTokenAndGivesANewOne()
	{
		// Arrange
		using TestPage page = new TestPage();

		page.Activate();

		CancellationToken first = page.ActiveToken;

		// Act
		page.Activate();

		// Assert
		Assert.True(first.IsCancellationRequested);
		Assert.False(page.ActiveToken.IsCancellationRequested);
	}

	[Fact]
	public void GivenAClosedPageWhenDeactivatedThenStaysClosedWithoutNotifying()
	{
		// Arrange
		using TestPage page = new TestPage();
		List<string?> changed = [];

		page.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		// Act
		page.Deactivate();

		// Assert
		Assert.False(page.IsActive);
		Assert.Empty(changed);
	}

	private sealed class TestPage : PageViewModel
	{
		public TestPage()
			: base("Test", "A page for the tests.")
		{
		}
	}
}
