using Latiprimere.CloudPrinting.Proxy.Tests.Fakes;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Outbox.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Latiprimere.CloudPrinting.Proxy.Tests;

/// <summary>
/// Tests for what the office end keeps on disk, and a cloud end whose own is lost or put back.
/// </summary>
public sealed class ProxyFolderTests : IDisposable
{
	private readonly TemporaryFolder cloud = new TemporaryFolder();   // The cloud end's folder
	private readonly TemporaryFolder other = new TemporaryFolder();   // Another for it
	private readonly ProxyTestOffice office = new ProxyTestOffice();  // The office

	[Fact]
	public async Task GivenACloudEndThatLostItsFolderWhenItGivesTheSameNumbersThenTheNewJobPrints()
	{
		// Arrange
		CloudTestHost first = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(first);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		IPrintJob before = await first.PrintAsync(options: new PrintOptions { JobName = "before" }, cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(before, PrintJobState.Completed);
		await first.DisposeAsync();
		await Eventually.StandsAsync(proxy, SharedPrinterState.Unreachable);

		// Act
		await using CloudTestHost second = await CloudTestHost.StartAsync(this.other, previous: first);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		IPrintJob after = await second.PrintAsync(options: new PrintOptions { JobName = "after" }, cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(after, PrintJobState.Completed);

		// Assert
		Assert.Equal(before.Id, after.Id);
		Assert.Equal(["before", "after"], this.office.Printer.Printed.Select(printed => printed.Options.JobName));
	}

	[Fact]
	public async Task GivenACloudEndPutBackFromABackupWhenItOffersAPrintedJobThenItIsntPrintedAgain()
	{
		// Arrange
		CloudTestHost first = await CloudTestHost.StartAsync(this.cloud);

		await using (CloudPrintProxy shares = await this.office.StartAsync(first))
		{
			await Eventually.StandsAsync(shares, SharedPrinterState.Connected);
		}

		IPrintJob job = await first.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await first.DisposeAsync();
		ProxyFolderTests.Copy(this.cloud.Path, this.other.Path);

		CloudTestHost second = await CloudTestHost.StartAsync(this.cloud, previous: first);
		// Jobs are looked for now and then as well, as a cloud end put back numbers its events from before
		await using CloudPrintProxy proxy = await this.office.StartAsync(second, timings: ProxyTestOffice.Timings with { CollectAnyway = TimeSpan.FromMilliseconds(200) });
		await Eventually.TrueAsync(() => this.office.Printer.Printed.Count == 1 && proxy.GetPrinters()[0].UnfinishedJobs == 0, "the job to print");
		await second.DisposeAsync();

		// Act
		await using CloudTestHost third = await CloudTestHost.StartAsync(this.other, previous: first);
		IPrinter printer = await third.Catalog.GetPrinterAsync("cloud:amsterdam/labels", TestContext.Current.CancellationToken);
		IPrintJob? offered = await printer.GetJobAsync(job.Id, TestContext.Current.CancellationToken);
		Assert.NotNull(offered);
		PrintJobStatus refused = await Eventually.StandsAsync(offered, PrintJobState.Aborted);

		// Assert
		Assert.Contains("collected this job before", refused.StateMessage, StringComparison.Ordinal);
		Assert.Single(this.office.Printer.Printed);
	}

	[Fact]
	public async Task GivenAFolderInUseWhenAnotherProxyStartsThenItFails()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);

		// Act and assert
		await Assert.ThrowsAsync<IOException>(() => this.office.StartAsync(host));
		await Assert.ThrowsAsync<InvalidOperationException>(() => proxy.StartAsync(TestContext.Current.CancellationToken));
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
	}

	[Fact]
	public async Task GivenAFolderThatCantBeWrittenWhenAJobIsCollectedThenItPrintsOnceItCan()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		string obstacle = Path.Combine(this.office.Folder, "printer-labels.collecting.new");
		Directory.CreateDirectory(obstacle);

		// Act
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(() => this.office.Log.Entries.Any(entry => entry.Message.Contains("can't be kept on disk", StringComparison.Ordinal)), "the failure to be logged");
		int printedBefore = this.office.Printer.Printed.Count;
		Directory.Delete(obstacle);
		await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert
		Assert.Equal(0, printedBefore);
		Assert.Single(this.office.Printer.Printed);
	}

	[Fact]
	public async Task GivenAHostWhenItRunsThenTheProxyRunsWithIt()
	{
		// Arrange
		await using CloudTestHost cloudEnd = await CloudTestHost.StartAsync(this.cloud);
		HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(null);
		builder.Services.AddSingleton<IPrinterCatalog>(new OfficeCatalog(this.office.Printer));

		void configure(CloudPrintProxyOptions options)
		{
			options.Server = new Uri(cloudEnd.Address, "ipp/print");
			options.OfficeId = "amsterdam";
			options.Secret = cloudEnd.AmsterdamSecret;
			options.Directory = this.office.Folder;
			options.Printers["labels"] = ProxyTestOffice.PrinterId;
		}

		builder.Services.AddLatiprimereCloudPrintProxy(configure);
		builder.Services.AddLatiprimereCloudPrintProxy(configure);

		// Act
		using IHost host = builder.Build();
		await host.StartAsync(TestContext.Current.CancellationToken);
		CloudPrintProxy proxy = host.Services.GetRequiredService<CloudPrintProxy>();
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		await host.StopAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Single(host.Services.GetServices<IHostedService>());
		Assert.Equal(SharedPrinterState.Stopped, proxy.GetPrinters()[0].State);
		Assert.Throws<ArgumentException>(() => builder.Services.AddLatiprimereCloudPrintProxy(options => configure(new CloudPrintProxyOptions())));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.office.Dispose();
		this.cloud.Dispose();
		this.other.Dispose();
	}

	private static void Copy(string from, string to)
	{
		foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
		{
			string copy = Path.Combine(to, Path.GetRelativePath(from, file));
			Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
			File.Copy(file, copy);
		}
	}
}
