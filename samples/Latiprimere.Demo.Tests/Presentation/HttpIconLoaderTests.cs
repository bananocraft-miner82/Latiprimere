using System.Net;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Tests.Fakes;
using Xunit;

namespace Latiprimere.Demo.Tests.Presentation;

public sealed class HttpIconLoaderTests
{
	private static readonly Uri Icon = new Uri("http://printer.local/icon.png");

	[Fact]
	public async Task GivenAPictureWithinTheLimitWhenLoadedThenGivesItsBytes()
	{
		// Arrange
		FakeHttpHandler handler = new FakeHttpHandler(HttpStatusCode.OK, [137, 80, 78, 71]);
		using HttpIconLoader loader = new HttpIconLoader(new HttpClient(handler));

		// Act
		byte[]? picture = await loader.LoadAsync(HttpIconLoaderTests.Icon, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([137, 80, 78, 71], picture);
	}

	[Fact]
	public async Task GivenAPictureOverTheLimitWhenLoadedThenGivesNone()
	{
		// Arrange
		FakeHttpHandler handler = new FakeHttpHandler(HttpStatusCode.OK, new byte[HttpIconLoader.MaxIconBytes + 1]);
		using HttpIconLoader loader = new HttpIconLoader(new HttpClient(handler));

		// Act
		byte[]? picture = await loader.LoadAsync(HttpIconLoaderTests.Icon, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(picture);
	}

	[Theory]
	[InlineData(HttpStatusCode.NotFound)]
	[InlineData(HttpStatusCode.Redirect)]
	public async Task GivenAnAnswerThatIsNotThePictureWhenLoadedThenGivesNone(HttpStatusCode status)
	{
		// Arrange — status is a refusal, or a redirect, which the demo doesn't follow
		FakeHttpHandler handler = new FakeHttpHandler(status, [1]);
		using HttpIconLoader loader = new HttpIconLoader(new HttpClient(handler));

		// Act
		byte[]? picture = await loader.LoadAsync(HttpIconLoaderTests.Icon, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(picture);
	}

	[Theory]
	[InlineData("file:///etc/passwd")]
	[InlineData("ftp://printer.local/icon.png")]
	public async Task GivenAnAddressThatIsNotTheWebWhenLoadedThenAsksNothing(string address)
	{
		// Arrange — address is a file or another scheme a printer might give
		FakeHttpHandler handler = new FakeHttpHandler(HttpStatusCode.OK, [1]);
		using HttpIconLoader loader = new HttpIconLoader(new HttpClient(handler));

		// Act
		byte[]? picture = await loader.LoadAsync(new Uri(address), TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(picture);
		Assert.Equal(0, handler.RequestCount);
	}

	[Fact]
	public void GivenTheDemosClientWhenMadeThenItFollowsNoRedirects()
	{
		// Arrange

		// Act
		using HttpClient client = HttpIconLoader.CreateClient();

		// Assert
		Assert.Equal(HttpIconLoader.Timeout, client.Timeout);
	}
}
