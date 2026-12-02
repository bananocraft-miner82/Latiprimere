using Latiprimere.Demo.ViewModels;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels;

public sealed class PageViewModelTests
{
	[Fact]
	public void GivenAClosedPageWhenActivatedThenIsActiveWithALiveToken()
	{
		// Arrange
		using PrintersPageViewModel page = new PrintersPageViewModel();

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
		using PrintersPageViewModel page = new PrintersPageViewModel();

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
		using PrintersPageViewModel page = new PrintersPageViewModel();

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
		using PrintersPageViewModel page = new PrintersPageViewModel();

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
		using PrintersPageViewModel page = new PrintersPageViewModel();
		List<string?> changed = [];

		page.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		// Act
		page.Deactivate();

		// Assert
		Assert.False(page.IsActive);
		Assert.Empty(changed);
	}
}
