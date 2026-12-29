using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Ipp.Raw;
using Latiprimere.Outbox.Tests.Fakes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.CloudPrinting.Server.Tests;

/// <summary>
/// Tests for software that isn't let in, or is and then tries to reach or use more than its own.
/// </summary>
public sealed class HostileClientTests : IDisposable
{
	private const string Labels = "amsterdam/labels";                // The printer

	private readonly TemporaryFolder folder = new TemporaryFolder(); // The application's folder

	[Fact]
	public async Task GivenAnotherClientsJobWhenAskedForThenItIsAsIfItDidntExist()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient owner = host.ConnectClient("shop", "amsterdam");
		PrintClient other = host.ConnectClient("Shop2", "amsterdam");
		await owner.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		IPrintJob own = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Act, Assert
		foreach (int jobId in new[] { 1, 2 })
		{
			foreach (IppOperation operation in new[] { IppOperation.GetJobAttributes, IppOperation.CancelJob })
			{
				OfficeAnswer answer = await other.SendAsync(operation, HostileClientTests.Labels, OfficeClient.Job(jobId), cancellationToken: TestContext.Current.CancellationToken);
				Assert.Equal(IppStatusCode.ClientErrorNotFound, answer.Status);
				Assert.Empty(answer.Jobs);
			}
		}

		foreach (string which in new[] { "all", "not-completed", "completed", "fetchable" })
		{
			OfficeAnswer listed = await other.SendAsync(IppOperation.GetJobs, HostileClientTests.Labels, new IppAttributeSet().Add(Tag.Keyword, "which-jobs", which), cancellationToken: TestContext.Current.CancellationToken);
			Assert.Equal(IppStatusCode.SuccessfulOk, listed.Status);
			Assert.Empty(listed.Jobs);
		}

		OfficeAnswer owned = await owner.SendAsync(IppOperation.GetJobs, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken);
		IPrinter printer = await host.Catalog.GetPrinterAsync($"cloud:{HostileClientTests.Labels}", TestContext.Current.CancellationToken);
		Assert.Equal(1, Assert.Single(owned.Jobs).GetInteger("job-id"));
		Assert.Equal(2, (await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken)).Count);
		Assert.Equal(PrintJobState.Pending, (await own.GetStatusAsync(TestContext.Current.CancellationToken)).State);
	}

	[Fact]
	public async Task GivenAPrinterTheClientMayNotUseWhenAskedThenItIsAsIfItDidntExist()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		await host.Connect().ShareAsync("salaries", TestContext.Current.CancellationToken);
		await host.Connect("utrecht").ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("shop", HostileClientTests.Labels, "utrecht/nothing", "", "*", "amster", "amsterdam/", "/labels");
		PrintClient nowhere = host.ConnectClient("idle");
		IppOperation[] operations = [IppOperation.GetPrinterAttributes, IppOperation.ValidateJob, IppOperation.PrintJob, IppOperation.GetJobs, IppOperation.GetJobAttributes, IppOperation.CancelJob];

		// Act, Assert
		OfficeAnswer unknown = await host.ConnectClient("all", "amsterdam").SendAsync(IppOperation.GetPrinterAttributes, "amsterdam/none", cancellationToken: TestContext.Current.CancellationToken);

		foreach (IppOperation operation in operations)
		{
			foreach ((PrintClient asks, string printer) in new[] { (client, "amsterdam/salaries"), (client, "utrecht/labels"), (nowhere, HostileClientTests.Labels) })
			{
				OfficeAnswer answer = await asks.SendAsync(operation, printer, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
				Assert.Equal(IppStatusCode.ClientErrorNotFound, answer.Status);
				Assert.Equal(unknown.Operation.GetText("status-message"), answer.Operation.GetText("status-message"));
				Assert.Empty(answer.Printer.Names);
			}
		}

		OfficeAnswer allowed = await client.SendAsync(IppOperation.GetPrinterAttributes, "Amsterdam/LABELS", cancellationToken: TestContext.Current.CancellationToken);
		Assert.Equal(IppStatusCode.SuccessfulOk, allowed.Status);
		Assert.Contains(host.Log.Entries, entry => entry.Message.Contains("shop", StringComparison.Ordinal) && entry.Message.Contains("amsterdam/salaries", StringComparison.Ordinal));
	}

	[Theory]
	[InlineData("amsterdam/labels", true)]
	[InlineData("Amsterdam/Labels", true)]
	[InlineData("amsterdam", true)]
	[InlineData("cloud:amsterdam/labels", true)]
	[InlineData("CLOUD:Amsterdam", true)]
	[InlineData("cloud:amsterdam/salaries", false)]
	[InlineData("cloud:utrecht", false)]
	[InlineData("amsterdam/labels/1", false)]
	[InlineData("amsterdam /labels\r\nforged", false)]
	[InlineData("cloud:cloud:amsterdam/labels", false)]
	[InlineData("ipp:amsterdam/labels", false)]
	public async Task GivenAPrinterWrittenInSomeWayWhenAskedForThenOnlyItsNameOrIdLetsTheClientIn(string allowed, bool expected)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("shop", allowed);
		bool isReadable = expected || allowed.StartsWith("cloud:amsterdam/s", StringComparison.Ordinal) || allowed == "cloud:utrecht";

		// Act
		OfficeAnswer answer = await client.SendAsync(IppOperation.GetPrinterAttributes, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken);

		// Assert: a claim that can't be a printer is named in the log, on one line
		Assert.Equal(expected ? IppStatusCode.SuccessfulOk : IppStatusCode.ClientErrorNotFound, answer.Status);
		Assert.Equal(!isReadable, host.Log.Entries.Any(entry => entry.Message.Contains("which is ignored", StringComparison.Ordinal)));
		Assert.DoesNotContain(host.Log.Entries, entry => entry.Message.Contains("\nforged", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenCredentialsForTheOtherAddressWhenUsedThenTheyAreRefused()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient office = host.ConnectClientWith("amsterdam", host.AmsterdamSecret);
		OfficeClient client = host.Connect("shop", host.PrintClients.Add("shop", "amsterdam"), OfficeClient.DeviceId);
		PrintClient revoked = host.ConnectClient("gone", "amsterdam");
		OfficeAnswer before = await revoked.SendAsync(IppOperation.GetPrinterAttributes, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken);
		host.PrintClients.Revoke("gone");

		// Act
		OfficeAnswer[] answers = await Task.WhenAll
		(
			office.SendAsync(IppOperation.GetPrinterAttributes, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken),
			client.SendAsync(IppOperation.GetJobs, "labels", cancellationToken: TestContext.Current.CancellationToken),
			revoked.SendAsync(IppOperation.GetPrinterAttributes, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken),
			host.ConnectClientWith("shop", "wrong").SendAsync(IppOperation.GetPrinterAttributes, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken),
			host.ConnectClientWith("sh\nop", "wrong").SendAsync(IppOperation.GetPrinterAttributes, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken),
			host.ConnectClientWith(null, string.Empty).SendAsync(IppOperation.GetPrinterAttributes, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken)
		);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, before.Status);
		Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Unauthorized, answer.HttpStatus));
	}

	[Fact]
	public async Task GivenANameInAnotherCaseWhenSignedInThenItIsTheSameClient()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		string secret = host.PrintClients.Add("Shop", "amsterdam");
		await host.ConnectClientWith("Shop", secret).PrintAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Act
		OfficeAnswer jobs = await host.ConnectClientWith("SHOP", secret).SendAsync(IppOperation.GetJobs, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Single(jobs.Jobs);
	}

	[Fact]
	public async Task GivenAClientWithAllItsJobsWaitingWhenItPrintsMoreThenOnlyItIsRefused()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, options => options.MaxJobsPerClient = 2);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		await host.Connect().ShareAsync("other", TestContext.Current.CancellationToken);
		PrintClient busy = host.ConnectClient("busy", "amsterdam");
		await busy.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await busy.PrintAsync("amsterdam/other", cancellationToken: TestContext.Current.CancellationToken);

		// Act
		OfficeAnswer refused = await busy.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer another = await host.ConnectClient("shop", "amsterdam").PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await busy.SendAsync(IppOperation.CancelJob, HostileClientTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer after = await busy.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.ServerErrorTooManyJobs, refused.Status);
		Assert.DoesNotContain("Options", refused.Operation.GetText("status-message"), StringComparison.Ordinal);
		Assert.Equal(IppStatusCode.SuccessfulOk, another.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, after.Status);
	}

	[Fact]
	public async Task GivenDocumentsThatNeverEndWhenSentThenOnlySoManyAreTakenAndNothingIsLeftOfThem()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, options => options.MaxUploadsPerClient = 2);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		string secret = host.PrintClients.Add("slow", "amsterdam");
		PrintClient slow = host.ConnectClientWith("slow", secret);
		byte[] request = await slow.CreatePrintAsync(HostileClientTests.Labels, PrintClient.Format("application/pdf"));
		using TcpClient first = await HostileClientTests.SendPartlyAsync(host, "slow", secret, request);
		using TcpClient second = await HostileClientTests.SendPartlyAsync(host, "slow", secret, request);
		await HostileClientTests.EventuallyAsync(() => this.CountDocuments() == 2);

		// Act
		OfficeAnswer third = await slow.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer another = await host.ConnectClient("shop", "amsterdam").PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		first.Client.Close(0);                              // Broken off
		second.Client.Shutdown(SocketShutdown.Send);        // Ended, as if that were all of it
		await HostileClientTests.EventuallyAsync(() => this.CountDocuments() == 1);
		OfficeAnswer after = await HostileClientTests.PrintWhenFreeAsync(slow);
		OfficeAnswer jobs = await host.Connect().SendAsync(IppOperation.GetJobs, "labels", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.ServerErrorBusy, third.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, another.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, after.Status);
		Assert.Equal(2, jobs.Jobs.Count);
	}

	[Fact]
	public async Task GivenARequestThatNamesNoPrinterOrAnotherWhenAskedThenItIsRefused()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("shop", "amsterdam");
		await client.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Act
		const string job = "ipp://127.0.0.1/ipp/cloud/amsterdam/labels/1";
		OfficeAnswer none = await client.SendAsync(HostileClientTests.CreateCancel(null), HostileClientTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer other = await client.SendAsync(HostileClientTests.CreateCancel("ipp://127.0.0.1/ipp/cloud/amsterdam/other/1"), HostileClientTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer nonsense = await client.SendAsync("nothing like IPP"u8.ToArray(), HostileClientTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer unnumbered = await client.SendAsync(HostileClientTests.CreateCancel(job, bytes => bytes[7] = 0), HostileClientTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer old = await client.SendAsync(HostileClientTests.CreateCancel(job, bytes => bytes[0] = 0), HostileClientTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer swapped = await client.SendAsync(HostileClientTests.CreateCancel(job, isSwapped: true), HostileClientTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer right = await client.SendAsync(HostileClientTests.CreateCancel(job), $"{HostileClientTests.Labels}/1", TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.ClientErrorBadRequest, none.Status);
		Assert.Equal(IppStatusCode.ClientErrorBadRequest, other.Status);
		Assert.Equal(HttpStatusCode.BadRequest, nonsense.HttpStatus);
		Assert.Equal(IppStatusCode.ClientErrorBadRequest, unnumbered.Status);
		Assert.Equal(IppStatusCode.ServerErrorVersionNotSupported, old.Status);
		Assert.Equal(IppStatusCode.ClientErrorBadRequest, swapped.Status);
		Assert.Contains("begin", swapped.Operation.GetText("status-message"), StringComparison.Ordinal);
		Assert.Equal(IppStatusCode.SuccessfulOk, right.Status);
	}

	[Fact]
	public async Task GivenTheApplicationsOwnSignInWhenUsedThenItsClaimsSayWhatTheClientCanDo()
	{
		// Arrange
		WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
		builder.WebHost.UseUrls("http://127.0.0.1:0");
		builder.Logging.ClearProviders();
		builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();

		builder.Services.AddLatiprimereCloudPrintServer
		(
			options =>
			{
				options.Directory = this.folder.Path;
				options.AllowHttp = true;
				options.ClientClaimType = "sub";
				options.PrinterClaimType = "printers";
			}
		);

		builder.Services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, TokenHandler>("tokens", configureOptions: null);
		builder.Services.AddAuthorizationBuilder().AddPolicy("tokens", policy => policy.AddAuthenticationSchemes("tokens").RequireAuthenticatedUser());
		await using WebApplication application = builder.Build();
		application.UseAuthentication();
		application.UseAuthorization();
		application.MapLatiprimereCloudPrintClients(authorizationPolicy: "tokens");
		await application.StartAsync(TestContext.Current.CancellationToken);
		CloudPrintQueue queue = application.Services.GetRequiredService<CloudPrintQueue>();

		await queue.ChangePrinterAsync
		(
			"amsterdam",
			"labels",
			_ => new CloudPrinter { OfficeId = "amsterdam", Name = "labels", DeviceId = OfficeClient.DeviceId, IsShared = true, LastSeenAt = DateTimeOffset.UtcNow, Attributes = OfficeClient.CreatePrinterAttributes() },
			TestContext.Current.CancellationToken
		);

		using PrintClient client = new PrintClient(new Uri(application.Urls.Single()), null, string.Empty);

		// Act
		OfficeAnswer right = await HostileClientTests.AskWithAsync(client, "sub=shop;printers=amsterdam/labels");
		OfficeAnswer noPrinters = await HostileClientTests.AskWithAsync(client, "sub=shop");
		OfficeAnswer noName = await HostileClientTests.AskWithAsync(client, "printers=amsterdam");
		OfficeAnswer twoNames = await HostileClientTests.AskWithAsync(client, "sub=shop;sub=other;printers=amsterdam");
		OfficeAnswer badName = await HostileClientTests.AskWithAsync(client, "sub=sh%E2%80%A8op;printers=amsterdam");

		// Assert
		Assert.Equal("oauth", right.Printer.GetText("uri-authentication-supported"));
		Assert.Equal(IppStatusCode.ClientErrorNotFound, noPrinters.Status);
		Assert.All([noName, twoNames, badName], answer => Assert.Equal(HttpStatusCode.Forbidden, answer.HttpStatus));
	}

	[Fact]
	public void GivenNoSignInWhenMappedThenItRefusesToStart()
	{
		// Arrange
		WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
		builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
		builder.Services.AddLatiprimereCloudPrintServer(options => options.Directory = this.folder.Path);
		builder.Services.AddLatiprimereCloudPrintOfficeSignIn<TestOfficeDirectory>();
		using IDisposable application = builder.Build();

		// Act
		InvalidOperationException open = Assert.Throws<InvalidOperationException>(() => ((WebApplication)application).MapLatiprimereCloudPrintClients());
		InvalidOperationException unknown = Assert.Throws<InvalidOperationException>(() => ((WebApplication)application).MapLatiprimereCloudPrintClients(authorizationPolicy: "mine"));

		// Assert
		Assert.Contains("AddLatiprimereCloudPrintClientSignIn", open.Message, StringComparison.Ordinal);
		Assert.Contains("mine", unknown.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenSettingsTooLongToPassOnWhenPrintedThenTheJobIsRefusedAndOthersPrint(bool isOneValue)
	{
		// Arrange: one value over IPP's 1,023 bytes, or many that aren't
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("shop", "amsterdam");
		IppAttributeSet settings = new IppAttributeSet();

		for (int index = 0; index < (isOneValue ? 1 : 100); index++)
		{
			settings.Add(Tag.NameWithoutLanguage, $"setting-{index}", new string('x', isOneValue ? 19_803 : 1000));
		}

		// Act
		OfficeAnswer refused = await client.PrintAsync(job: settings, cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer validated = await client.SendAsync(IppOperation.ValidateJob, HostileClientTests.Labels, PrintClient.Format("application/pdf"), settings, TestContext.Current.CancellationToken);
		OfficeAnswer next = await client.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer waiting = await office.SendAsync(IppOperation.GetJobs, "labels", new IppAttributeSet().Add(Tag.Keyword, "which-jobs", "fetchable"), cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.ClientErrorRequestValueTooLong, refused.Status);
		Assert.Equal(IppStatusCode.ClientErrorRequestValueTooLong, validated.Status);
		Assert.Contains("longer than can be passed on", refused.Operation.GetText("status-message"), StringComparison.Ordinal);
		Assert.Equal(IppStatusCode.SuccessfulOk, next.Status);
		Assert.Single(waiting.Jobs);
	}

	[Fact]
	public async Task GivenAClientThatPrintsAndCancelsAgainAndAgainWhenCleanedUpThenOnlySoManyJobsAreKeptWithoutTheirSettings()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, options => options.MaxFinishedJobsPerPrinter = 3);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("shop", "amsterdam");
		IppAttributeSet settings = new IppAttributeSet().Add(Tag.Keyword, "sides", "two-sided-long-edge");
		List<int> ids = [];

		for (int number = 1; number <= 6; number++)
		{
			OfficeAnswer printed = await client.PrintAsync(job: settings, cancellationToken: TestContext.Current.CancellationToken);
			ids.Add(printed.Jobs[0].GetInteger("job-id")!.Value);

			// The last waits, so it doesn't count
			if (number < 6)
			{
				await client.SendAsync(IppOperation.CancelJob, HostileClientTests.Labels, OfficeClient.Job(ids[^1]), cancellationToken: TestContext.Current.CancellationToken);
			}
		}

		// Act
		await host.Queue.CleanUpAsync(isFirst: false, TestContext.Current.CancellationToken);
		IppAttributeSet all = new IppAttributeSet().Add(Tag.Keyword, "requested-attributes", "all");
		List<OfficeAnswer> jobs = [];

		foreach (int id in ids)
		{
			jobs.Add(await client.SendAsync(IppOperation.GetJobAttributes, HostileClientTests.Labels, OfficeClient.Job(id).Copy(all, "requested-attributes"), cancellationToken: TestContext.Current.CancellationToken));
		}

		// Assert
		Assert.Equal([false, false, true, true, true, true], jobs.Select(job => job.Status == IppStatusCode.SuccessfulOk));
		Assert.All(jobs[2..5], job => Assert.False(job.Jobs[0].Has("sides")));
		Assert.Equal("two-sided-long-edge", jobs[5].Jobs[0].GetText("sides"));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}

	/// <summary>
	/// Asks for the printer with a token.
	/// </summary>
	/// <param name="client">Who asks.</param>
	/// <param name="token">The token.</param>
	/// <returns>The answer.</returns>
	private static Task<OfficeAnswer> AskWithAsync(PrintClient client, string token)
	{
		client.Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

		return client.SendAsync(IppOperation.GetPrinterAttributes, HostileClientTests.Labels, cancellationToken: TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Sends a request's beginning over a connection of its own, and leaves it there.
	/// </summary>
	/// <param name="host">The server.</param>
	/// <param name="name">The client.</param>
	/// <param name="secret">Its secret.</param>
	/// <param name="request">The request, which is said to be longer than it is.</param>
	/// <returns>The connection.</returns>
	private static async Task<TcpClient> SendPartlyAsync(CloudTestHost host, string name, string secret, byte[] request)
	{
		TcpClient connection = new TcpClient();
		await connection.ConnectAsync(host.Address.Host, host.Address.Port, TestContext.Current.CancellationToken);
		string header = $"POST /ipp/cloud/{HostileClientTests.Labels} HTTP/1.1\r\nHost: localhost\r\nContent-Type: application/ipp\r\n"
			+ $"Authorization: Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes($"{name}:{secret}"))}\r\nContent-Length: {request.Length + 1000}\r\n\r\n";
		await connection.GetStream().WriteAsync((byte[])[.. Encoding.ASCII.GetBytes(header), .. request], TestContext.Current.CancellationToken);

		return connection;
	}

	/// <summary>
	/// Prints, waiting for the server to notice that earlier connections have gone.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <returns>The last answer.</returns>
	private static async Task<OfficeAnswer> PrintWhenFreeAsync(PrintClient client)
	{
		OfficeAnswer? answer = null;

		await HostileClientTests.EventuallyAsync
		(
			async () =>
			{
				answer = await client.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);

				return answer.Status != IppStatusCode.ServerErrorBusy;
			}
		);

		return answer!;
	}

	/// <summary>
	/// Waits until something is so.
	/// </summary>
	/// <param name="isSo">Checks it.</param>
	/// <returns>A task that completes once it is.</returns>
	private static Task EventuallyAsync(Func<bool> isSo)
	{
		return HostileClientTests.EventuallyAsync(() => Task.FromResult(isSo()));
	}

	/// <summary>
	/// Waits until something is so.
	/// </summary>
	/// <param name="isSo">Checks it.</param>
	/// <returns>A task that completes once it is.</returns>
	private static async Task EventuallyAsync(Func<Task<bool>> isSo)
	{
		using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		limit.CancelAfter(TimeSpan.FromSeconds(30));

		while (!await isSo())
		{
			await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
		}
	}

	/// <summary>
	/// Makes a request to cancel a job by its address, without a printer's.
	/// </summary>
	/// <param name="jobUri">The job's address, or <see langword="null"/> for only its number.</param>
	/// <param name="change">Changes the request's bytes, or <see langword="null"/> to leave them.</param>
	/// <param name="isSwapped">Whether the language comes before the character set.</param>
	/// <returns>The request.</returns>
	private static byte[] CreateCancel(string? jobUri, Action<byte[]>? change = null, bool isSwapped = false)
	{
		IppAttributeSet operation = isSwapped
			? new IppAttributeSet().Add(Tag.NaturalLanguage, "attributes-natural-language", "en").Add(Tag.Charset, "attributes-charset", "utf-8")
			: IppRawProtocol.CreateOperationAttributes();

		_ = jobUri is null ? operation.Add(Tag.Integer, "job-id", 1) : operation.Add(Tag.Uri, "job-uri", jobUri);

		IppRequestMessage message = new IppRequestMessage
		{
			Version = IppRawProtocol.Version,
			IppOperation = IppOperation.CancelJob, RequestId = 1
		};

		message.OperationAttributes.AddRange(operation.ToList());

		byte[] bytes = IppRawProtocol.ToBytesAsync(message).GetAwaiter().GetResult();
		change?.Invoke(bytes);

		return bytes;
	}

	/// <summary>
	/// Counts the documents stored, whole or not.
	/// </summary>
	/// <returns>How many there are.</returns>
	private int CountDocuments()
	{
		return Directory.GetFiles(this.folder.Path, "*.document*", SearchOption.AllDirectories).Length;
	}

	/// <summary>
	/// An application's own sign-in, which takes a token's word for what is in it.
	/// </summary>
	private sealed class TokenHandler : AuthenticationHandler<AuthenticationSchemeOptions>
	{
		/// <summary>
		/// Initialises a new instance of the <see cref="TokenHandler"/> class.
		/// </summary>
		/// <param name="options">The scheme's options.</param>
		/// <param name="logger">The application's logger factory.</param>
		/// <param name="encoder">Encodes URLs.</param>
		public TokenHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
			: base(options, logger, encoder)
		{
		}

		/// <inheritdoc/>
		protected override Task<AuthenticateResult> HandleAuthenticateAsync()
		{
			IEnumerable<Claim> claims = AuthenticationHeaderValue.Parse(this.Request.Headers.Authorization!).Parameter!
				.Split(';')
				.Select(part => part.Split('='))
				.Select(part => new Claim(part[0], Uri.UnescapeDataString(part[1])));

			return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, "tokens")), "tokens")));
		}
	}
}
