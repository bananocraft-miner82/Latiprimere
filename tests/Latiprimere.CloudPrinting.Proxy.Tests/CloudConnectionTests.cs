using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Latiprimere.CloudPrinting.Proxy.Tests.Fakes;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Outbox.Tests.Fakes;
using Microsoft.AspNetCore.Http;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.CloudPrinting.Proxy.Tests;

/// <summary>
/// Tests for connecting: encryption, signing in, and a cloud end that answers wrongly.
/// </summary>
public sealed class CloudConnectionTests : IDisposable
{
	private readonly TemporaryFolder cloud = new TemporaryFolder();   // The cloud end's folder
	private readonly ProxyTestOffice office = new ProxyTestOffice();  // The office

	[Fact]
	public async Task GivenACertificateThatIsntTrustedWhenConnectingThenNothingIsSentUntilItsFingerprintIsAdded()
	{
		// Arrange
		using X509Certificate2 certificate = SelfSignedCertificate.Create();
		string fingerprint = Convert.ToHexString(SHA256.HashData(certificate.RawData));
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud, allowHttp: false, certificate: certificate);
		int asked = 0;

		host.Intercept = (_, _, answer) =>
		{
			Interlocked.Increment(ref asked);

			return answer();
		};

		// Act
		SharedPrinter refused;

		await using (CloudPrintProxy first = await this.office.StartAsync(host))
		{
			refused = await Eventually.StandsAsync(first, SharedPrinterState.Refused);
		}

		int askedBefore = asked;
		await using CloudPrintProxy proxy = await this.office.StartAsync(host, options => options.TrustedCertificateFingerprints.Add(fingerprint));
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert
		Assert.Equal("https", host.Address.Scheme);
		Assert.Equal(0, askedBefore);
		Assert.Contains(fingerprint, refused.Message!.Replace(":", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task GivenAnAccessTokenThatExpiresWhenRefusedThenANewOneIsAskedForOnce()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		string valid = "first";
		int refused = 0;

		host.Intercept = (_, context, answer) =>
		{
			if (context.Request.Headers.Authorization != $"Bearer {valid}")
			{
				Interlocked.Increment(ref refused);
				context.Response.StatusCode = StatusCodes.Status401Unauthorized;

				return Task.CompletedTask;
			}

			// As the application's own sign-in would
			context.Request.Headers.Authorization = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"amsterdam:{host.AmsterdamSecret}"));

			return answer();
		};

		string current = "first";

		void useTokens(CloudPrintProxyOptions options)
		{
			options.OfficeId = string.Empty;
			options.Secret = string.Empty;
			options.AccessTokenProvider = (request, _) =>
			{
				if (request.IsPreviousTokenRefused)
				{
					current = "second";
				}

				return ValueTask.FromResult<string?>(current);
			};
		}

		await using CloudPrintProxy proxy = await this.office.StartAsync(host, useTokens);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);

		// Act
		valid = "second";
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert
		Assert.InRange(refused, 1, 4);
		Assert.Equal(SharedPrinterState.Connected, proxy.GetPrinters()[0].State);
		Assert.DoesNotContain(this.office.Log.Entries, entry => entry.Message.Contains("second", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenNoAccessTokenWhenConnectingThenItSaysSo()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);

		foreach (Func<string?> token in new Func<string?>[] { () => null, () => "bad\r\ntoken", () => throw new InvalidOperationException("no network") })
		{
			// Act
			await using CloudPrintProxy proxy = await this.office.StartAsync
			(
				host,
				options =>
				{
					options.OfficeId = string.Empty;
					options.Secret = string.Empty;
					options.AccessTokenProvider = (_, _) => ValueTask.FromResult(token());
				}
			);

			SharedPrinter refused = await Eventually.StandsAsync(proxy, SharedPrinterState.Refused);

			// Assert
			Assert.Contains(nameof(CloudPrintProxyOptions.AccessTokenProvider), refused.Message, StringComparison.Ordinal);
		}
	}

	[Theory]
	[InlineData("garbage")]
	[InlineData("cut")]
	[InlineData("html")]
	[InlineData("error")]
	[InlineData("redirect")]
	[InlineData("ipp-error")]
	public async Task GivenACloudEndThatAnswersWronglyWhenItIsPutRightThenJobsPrintOnce(string wrong)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		int answered = 0;

		host.Intercept = (_, context, _) =>
		{
			Interlocked.Increment(ref answered);

			return CloudConnectionTests.AnswerAsync(context, wrong);
		};

		// Act
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.TrueAsync(() => proxy.GetPrinters()[0].State is SharedPrinterState.Refused or SharedPrinterState.Unreachable, "the connection to end");
		await Task.Delay(300, TestContext.Current.CancellationToken);
		int answers = answered;
		host.Intercept = null;
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert: it tries again, but doesn't hammer
		Assert.InRange(answers, 1, 40);
		Assert.Single(this.office.Printer.Printed);
	}

	[Fact]
	public async Task GivenAReverseProxyThatGivesUpWaitingWhenAskedForEventsThenTheConnectionGoesOn()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		int late = 0;

		host.Intercept = (operation, context, answer) =>
		{
			if (operation != IppOperation.GetNotifications || Interlocked.Increment(ref late) > 1)
			{
				return answer();
			}

			context.Response.StatusCode = StatusCodes.Status504GatewayTimeout;

			return Task.CompletedTask;
		};

		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);
		await Eventually.TrueAsync(() => late > 1, "events to be asked for again");

		// Act
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await Eventually.StandsAsync(job, PrintJobState.Completed);

		// Assert
		Assert.DoesNotContain(this.office.Log.Entries, entry => entry.Message.Contains("isn't connected", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenADocumentOverTheLimitWhenCollectedThenTheJobEndsSayingSo()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);
		await using CloudPrintProxy proxy = await this.office.StartAsync(host, options => options.MaxDocumentBytes = 10);
		await Eventually.StandsAsync(proxy, SharedPrinterState.Connected);

		// Act
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		PrintJobStatus ended = await Eventually.StandsAsync(job, PrintJobState.Aborted);

		// Assert
		Assert.Contains("larger than", ended.StateMessage, StringComparison.Ordinal);
		Assert.Empty(this.office.Printer.Printed);
		await Eventually.TrueAsync(() => Directory.GetFiles(this.office.Folder, "*.collecting").Length == 0, "nothing to be left of the job");
	}

	[Fact]
	public async Task GivenAPrinterThatNoLongerTakesTheDocumentWhenCollectedThenTheJobEndsSayingSo()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.cloud);

		await using (CloudPrintProxy first = await this.office.StartAsync(host))
		{
			await Eventually.StandsAsync(first, SharedPrinterState.Connected);
		}

		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		this.office.Printer.Capabilities = this.office.Printer.Capabilities with { DocumentFormats = [DocumentFormat.Jpeg] };

		// Act
		await using CloudPrintProxy proxy = await this.office.StartAsync(host);
		PrintJobStatus ended = await Eventually.StandsAsync(job, PrintJobState.Aborted);

		// Assert
		Assert.Contains("doesn't take a document of this kind", ended.StateMessage, StringComparison.Ordinal);
		Assert.Empty(this.office.Printer.Printed);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.office.Dispose();
		this.cloud.Dispose();
	}

	private static async Task AnswerAsync(HttpContext context, string wrong)
	{
		switch (wrong)
		{
			case "html":
				context.Response.ContentType = "text/html";
				await context.Response.WriteAsync("<html>Sign in to the hotel's network</html>", context.RequestAborted);

				break;

			case "error":
				context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

				break;

			case "redirect":
				context.Response.Redirect("http://127.0.0.1:1/elsewhere");

				break;

			default:
				context.Response.ContentType = "application/ipp";
				byte[] bytes = wrong switch
				{
					"garbage"   => Enumerable.Repeat((byte)0xFF, 2000).ToArray(),
					"ipp-error" => [2, 0, 5, 0, 0, 0, 0, 1, 1, 3],
					_           => [2, 0, 0, 0, 0, 0, 0, 1, 1, 0x47, 0, 18, (byte)'a']
				};

				await context.Response.Body.WriteAsync(bytes, context.RequestAborted);

				break;
		}
	}
}
