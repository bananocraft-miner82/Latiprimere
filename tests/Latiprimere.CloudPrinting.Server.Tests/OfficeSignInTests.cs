using System.Diagnostics;
using System.Net;
using Latiprimere.CloudPrinting.Server.Hosting;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Outbox.Tests.Fakes;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.CloudPrinting.Server.Tests;

/// <summary>
/// Tests for who is let in.
/// </summary>
public sealed class OfficeSignInTests : IDisposable
{
	private readonly TemporaryFolder folder = new TemporaryFolder(); // The application's folder

	[Fact]
	public async Task GivenTheRightSecretWhenAskedThenTheOfficeIsAnsweredUntilItIsRevoked()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();

		// Act
		OfficeAnswer before = await office.SendAsync(IppOperation.GetPrinterAttributes, "labels", cancellationToken: TestContext.Current.CancellationToken);
		host.Offices.Revoke("amsterdam");
		OfficeAnswer after = await office.SendAsync(IppOperation.GetPrinterAttributes, "labels", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, before.Status);
		Assert.Equal(HttpStatusCode.Unauthorized, after.HttpStatus);
	}

	[Theory]
	[InlineData("amsterdam", "wrong")]
	[InlineData("amsterdam", "")]
	[InlineData("nowhere", "wrong")]
	[InlineData("../amsterdam", "wrong")]
	public async Task GivenTheWrongNameOrSecretWhenAskedThenTheRefusalIsHeldBackAndLogged(string name, string secret)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect(name, secret, OfficeClient.DeviceId);
		long start = Stopwatch.GetTimestamp();

		// Act
		OfficeAnswer answer = await office.SendAsync(IppOperation.GetPrinterAttributes, "labels", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HttpStatusCode.Unauthorized, answer.HttpStatus);
		Assert.InRange(Stopwatch.GetElapsedTime(start), SignInDelay.Duration - TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(20));
		Assert.Contains(host.Log.Entries, entry => entry.Message.Contains("sign-in was refused", StringComparison.Ordinal));
		Assert.DoesNotContain(host.Log.Entries, entry => entry.Message.Contains("nowhere", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenNoCredentialsWhenAskedThenTheyAreAskedForAtOnce()
	{
		// Arrange — a clock that stands still, so a refusal held back would never come
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, clock: new ManualTimeProvider(DateTimeOffset.UtcNow));
		OfficeClient nobody = host.Connect(null, string.Empty, OfficeClient.DeviceId);

		// Act
		using HttpResponseMessage response = await nobody.Http.PostAsync(new Uri("ipp/print/labels", UriKind.Relative), null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
		Assert.Equal("Basic", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
	}

	[Fact]
	public async Task GivenManyWrongSecretsWhenAskedAtOnceThenOnlySoManyAreHeldAndTheRightOneIsLetIn()
	{
		// Arrange — a clock that stands still, so those held stay held
		ManualTimeProvider clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, clock: clock);
		OfficeClient wrong = host.Connect("amsterdam", "wrong", OfficeClient.DeviceId);

		Task<OfficeAnswer>[] held = Enumerable
			.Range(0, SignInDelay.MaxHeld)
			.Select(_ => wrong.SendAsync(IppOperation.GetPrinterAttributes, "labels", cancellationToken: TestContext.Current.CancellationToken))
			.ToArray();

		await clock.WaitForTimersAsync(SignInDelay.MaxHeld);

		// Act
		OfficeAnswer over = await wrong.SendAsync(IppOperation.GetPrinterAttributes, "labels", cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer right = await host.Connect().SendAsync(IppOperation.GetPrinterAttributes, "labels", cancellationToken: TestContext.Current.CancellationToken);
		bool wereHeld = held.All(answer => !answer.IsCompleted);
		clock.Advance(SignInDelay.Duration);
		OfficeAnswer[] answers = await Task.WhenAll(held);

		// Assert
		Assert.Equal(HttpStatusCode.TooManyRequests, over.HttpStatus);
		Assert.Equal(IppStatusCode.SuccessfulOk, right.Status);
		Assert.True(wereHeld);
		Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Unauthorized, answer.HttpStatus));

		// One over the limit isn't logged, so someone who keeps trying doesn't fill the log
		Assert.Equal(SignInDelay.MaxHeld, host.Log.Entries.Count(entry => entry.Message.Contains("sign-in was refused", StringComparison.Ordinal)));
	}

	[Fact]
	public async Task GivenEncryptionIsNeededWhenAskedWithoutItThenItIsRefusedWithoutAskingForASecret()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, allowHttp: false);
		OfficeClient plain = host.Connect();
		OfficeClient proxied = host.Connect();
		proxied.Http.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

		// Act
		using HttpResponseMessage refused = await plain.Http.PostAsync(new Uri("ipp/print/labels", UriKind.Relative), null, TestContext.Current.CancellationToken);
		OfficeAnswer answered = await proxied.SendAsync(IppOperation.GetPrinterAttributes, "labels", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
		Assert.Empty(refused.Headers.WwwAuthenticate);
		Assert.Contains(host.Log.Entries, entry => entry.Message.Contains("forwarded headers", StringComparison.Ordinal));
		Assert.Equal(IppStatusCode.SuccessfulOk, answered.Status);
		Assert.StartsWith("ipps://", answered.Printer.GetText("printer-uri-supported"), StringComparison.Ordinal);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}
}
