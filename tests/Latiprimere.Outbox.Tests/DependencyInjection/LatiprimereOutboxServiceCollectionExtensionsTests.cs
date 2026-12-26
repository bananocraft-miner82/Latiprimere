using System.Text;
using Latiprimere.Outbox.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Latiprimere.Outbox.Tests.DependencyInjection;

public sealed class LatiprimereOutboxServiceCollectionExtensionsTests : IDisposable
{
	private const string Office = "ipp:ipp://192.0.2.10/ipp/print";     // A printer by its address

	private readonly TemporaryFolder folder = new TemporaryFolder();

	[Fact]
	public async Task GivenTheOutboxRegisteredWhenTheHostStartsThenItSendsAndWhenItStopsItStops()
	{
		// Arrange
		ScriptedCatalog catalog = new ScriptedCatalog();
		ScriptedPrinter office = catalog.Add(LatiprimereOutboxServiceCollectionExtensionsTests.Office);
		ServiceCollection services = new ServiceCollection();
		services.AddSingleton<IPrinterCatalog>(catalog);
		services.AddLatiprimereOutbox(options => options.Directory = this.folder.Path);
		await using ServiceProvider provider = services.BuildServiceProvider();
		IHostedService hosted = Assert.Single(provider.GetServices<IHostedService>());
		PrintOutbox outbox = provider.GetRequiredService<PrintOutbox>();

		// Act
		await hosted.StartAsync(TestContext.Current.CancellationToken);
		OutboxJob job = await outbox.EnqueueAsync(LatiprimereOutboxServiceCollectionExtensionsTests.Office, PrintContent.FromRaw(new MemoryStream(Encoding.ASCII.GetBytes("page"))), PrintOptions.Default, TestContext.Current.CancellationToken);
		await office.WaitForSubmissionsAsync(1);
		await hosted.StopAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Same(outbox, provider.GetRequiredService<PrintOutbox>());
		Assert.Equal(OutboxJobState.Sent, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		await Assert.ThrowsAsync<InvalidOperationException>(() => outbox.EnqueueAsync(LatiprimereOutboxServiceCollectionExtensionsTests.Office, PrintContent.FromText("late"), PrintOptions.Default, TestContext.Current.CancellationToken));
	}

	[Fact]
	public void GivenTheOutboxRegisteredTwiceWhenResolvedThenThereIsOneOutboxAndOneHostedService()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();
		services.AddSingleton<IPrinterCatalog>(new ScriptedCatalog());

		// Act
		services.AddLatiprimereOutbox(options => options.Directory = this.folder.Path);
		services.AddLatiprimereOutbox(options => options.Directory = this.folder.Path);
		using ServiceProvider provider = services.BuildServiceProvider();

		// Assert
		Assert.Single(provider.GetServices<IHostedService>());
		Assert.Single(provider.GetServices<PrintOutbox>());
	}

	[Fact]
	public void GivenOptionsWithoutAFolderWhenRegisteredThenTheyAreRefusedThere()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();

		// Act
		Action register = () => services.AddLatiprimereOutbox(options => options.RetryFor = TimeSpan.FromHours(2));

		// Assert
		Assert.ThrowsAny<ArgumentException>(register);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}
}
