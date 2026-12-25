using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Latiprimere.Ipp;
using Latiprimere.Testing.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Latiprimere.Cups.Tests.Integration;

/// <summary>
/// End-to-end checks of Kerberos against the test container's Kerberos queue, whose <c>&lt;Location&gt;</c> takes
/// only Kerberos, from the container's realm (tools/virtual-printers/cupsd.conf, ADR 0086).
/// </summary>
/// <remarks>
/// Run only when <see cref="IntegrationEnvironment.CupsServerVariable"/> names the container's server and
/// <see cref="IntegrationEnvironment.KerberosRealmVariable"/> says <c>KRB5_CONFIG</c> points at its KDC. The checks
/// with the process's own ticket also need <c>KRB5CCNAME</c>, filled by <c>kinit</c> before the tests start. Skipped
/// on Windows, which can't use a realm it hasn't joined, and on a Mac's own CUPS.
/// </remarks>
[Trait("Category", "Integration")]
[Trait("OS", "Linux")]
public sealed class CupsKerberosIntegrationTests
{
	private const string KerberosId = "cups:Kerberos"; // Saves job data to /output/Kerberos-<job-id>.prn, for users with a ticket

	private const string ServicePrincipalName = "HTTP/cups.latiprimere.test"; // cupsd's principal, in its keytab
	private const string TestUserName = "latiprimere";                         // The test principal's name (Dockerfile)
	private const string TestPassword = "test-password";                       // Its password

	[Fact]
	public async Task GivenPasswordWhenPrintedToKerberosQueueThenQueueReceivesTheSameBytes()
	{
		// Arrange
		string outputDirectory = CupsKerberosIntegrationTests.GetOutputDirectory();
		await using CatalogFixture fixture = CupsKerberosIntegrationTests.CreateCatalog(CupsKerberosIntegrationTests.CreateTestCredentials());
		IPrinter printer = await CupsKerberosIntegrationTests.GetKerberosPrinterAsync(fixture);
		byte[] expected = CupsKerberosIntegrationTests.CreateRawData();
		using MemoryStream data = new MemoryStream(expected);

		// Act
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromRaw(data), PrintOptions.Default, TestContext.Current.CancellationToken);
		PrintJobStatus status = await PrintJobWaiter.WaitUntilFinishedAsync(job, TestContext.Current.CancellationToken);
		string outputFile = Path.Combine(outputDirectory, $"Kerberos-{job.Id}.prn");
		byte[]? received = await OutputFileWaiter.WaitForContentAsync(outputFile, expected, TestContext.Current.CancellationToken);

		// Assert — the status was read with tokens of its own, as the server takes each token only once
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Equal(expected, received);
	}

	[Fact]
	public async Task GivenProcessTicketWhenPrintedToKerberosQueueThenQueueReceivesTheSameBytes()
	{
		// Arrange — the ticket kinit put in KRB5CCNAME's cache, with no password given
		string outputDirectory = CupsKerberosIntegrationTests.GetOutputDirectory();

		Assert.SkipWhen
		(
			string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("KRB5CCNAME")),
			"Set KRB5CCNAME, and run kinit latiprimere into it, to print with the process's own ticket (see CONTRIBUTING.md)."
		);

		await using CatalogFixture fixture = CupsKerberosIntegrationTests.CreateCatalog(credentials: null);
		IPrinter printer = await CupsKerberosIntegrationTests.GetKerberosPrinterAsync(fixture);
		byte[] expected = CupsKerberosIntegrationTests.CreateRawData();
		using MemoryStream data = new MemoryStream(expected);

		// Act
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromRaw(data), PrintOptions.Default, TestContext.Current.CancellationToken);
		PrintJobStatus status = await PrintJobWaiter.WaitUntilFinishedAsync(job, TestContext.Current.CancellationToken);
		string outputFile = Path.Combine(outputDirectory, $"Kerberos-{job.Id}.prn");
		byte[]? received = await OutputFileWaiter.WaitForContentAsync(outputFile, expected, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Equal(expected, received);
	}

	[Fact]
	public async Task GivenPasswordWhenOwnJobsListedThenListsTheJobPrintedWithIt()
	{
		// Arrange — CUPS records the job's owner as the whole principal, latiprimere@LATIPRIMERE.TEST (KB-1)
		await using CatalogFixture fixture = CupsKerberosIntegrationTests.CreateCatalog(CupsKerberosIntegrationTests.CreateTestCredentials());
		IPrinter printer = await CupsKerberosIntegrationTests.GetKerberosPrinterAsync(fixture);
		using MemoryStream data = new MemoryStream(CupsKerberosIntegrationTests.CreateRawData());
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromRaw(data), PrintOptions.Default, TestContext.Current.CancellationToken);
		_ = await PrintJobWaiter.WaitUntilFinishedAsync(job, TestContext.Current.CancellationToken);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { OnlyOwnJobs = true, IncludeFinished = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Contains(jobs, listed => listed.JobId == job.Id);
	}

	[Fact]
	public async Task GivenNoKerberosWhenKerberosQueueLookedUpThenThrowsPrintAuthenticationException()
	{
		// Arrange — no token, as for a client without a ticket. The queue's <Location> covers every request to it,
		// not only printing, so the lookup is refused already
		await using CatalogFixture fixture = CupsKerberosIntegrationTests.CreateCatalog(credentials: null, kerberos: null);

		// Act
		Func<Task> lookUp = () => CupsKerberosIntegrationTests.GetKerberosPrinterAsync(fixture);

		// Assert
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(lookUp);
		Assert.Equal(401, exception.NativeErrorCode);
	}

	[Fact]
	public async Task GivenUnknownPrincipalWhenPrintedToKerberosQueueThenThrowsPrintAuthenticationExceptionNamingIt()
	{
		// Arrange
		KerberosOptions kerberos = new KerberosOptions { ServicePrincipalName = "HTTP/unknown.latiprimere.test" };
		await using CatalogFixture fixture = CupsKerberosIntegrationTests.CreateCatalog(CupsKerberosIntegrationTests.CreateTestCredentials(), kerberos);

		// Act — even the lookup needs a token, and none can be made
		Func<Task> lookUp = () => CupsKerberosIntegrationTests.GetKerberosPrinterAsync(fixture);

		// Assert — .NET 11 answers TargetUnknown, and the message says the realm has no such principal. .NET 10 on
		// Linux answers another status, so the message is the general one, which names the principal and says to
		// check the realm has it. Either way the principal is named
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(lookUp);
		Assert.Contains("'HTTP/unknown.latiprimere.test'", exception.Message, StringComparison.Ordinal);
		Assert.Contains("principal", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenWrongPasswordWhenPrintersListedThenThrowsPrintAuthenticationException()
	{
		// Arrange
		NetworkCredential credentials = new NetworkCredential(CupsKerberosIntegrationTests.TestUserName, "wrong-password", CupsKerberosIntegrationTests.GetRealm());
		await using CatalogFixture fixture = CupsKerberosIntegrationTests.CreateCatalog(credentials);

		// Act
		Func<Task> list = () => fixture.Catalog.GetPrintersAsync(TestContext.Current.CancellationToken);

		// Assert — the realm refused the password, so nothing was sent
		PrintAuthenticationException exception = await Assert.ThrowsAsync<PrintAuthenticationException>(list);
		Assert.Contains("didn't accept the password", exception.Message, StringComparison.Ordinal);
	}

	/// <summary>
	/// Creates a catalog over the container's CUPS server with Kerberos, or skips the test when it can't reach the
	/// realm.
	/// </summary>
	/// <param name="credentials">The user name and password to get a ticket with, or <see langword="null"/> for the
	/// process's own.</param>
	/// <returns>The catalog fixture. The caller disposes it.</returns>
	private static CatalogFixture CreateCatalog(NetworkCredential? credentials)
	{
		return CupsKerberosIntegrationTests.CreateCatalog
		(
			credentials,
			new KerberosOptions { ServicePrincipalName = CupsKerberosIntegrationTests.ServicePrincipalName }
		);
	}

	/// <summary>
	/// Creates a catalog over the container's CUPS server, or skips the test when it can't reach the realm.
	/// </summary>
	/// <param name="credentials">The credentials.</param>
	/// <param name="kerberos">Kerberos, or <see langword="null"/> for none.</param>
	/// <returns>The catalog fixture. The caller disposes it.</returns>
	private static CatalogFixture CreateCatalog(NetworkCredential? credentials, KerberosOptions? kerberos)
	{
		string? server = IntegrationEnvironment.CupsServer;
		Assert.SkipWhen(server is null, IntegrationEnvironment.GetSkipReason(IntegrationEnvironment.CupsServerVariable));
		_ = CupsKerberosIntegrationTests.GetRealm();

		return new CatalogFixture
		(
			services => services.AddLatiprimereCups
			(
				options =>
				{
					options.Server                              = server;
					options.Credentials                         = credentials;
					options.Kerberos                            = kerberos;
					options.ServerCertificateValidationCallback = CupsKerberosIntegrationTests.TrustTestContainerCertificate;
				}
			)
		);
	}

	/// <summary>
	/// Gets the container's realm, or skips the test when the tests can't use it: on Windows, on a Mac's own CUPS,
	/// or without <see cref="IntegrationEnvironment.KerberosRealmVariable"/>.
	/// </summary>
	/// <returns>The realm.</returns>
	private static string GetRealm()
	{
		Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows uses only the realm of a domain it has joined, so it can't reach the test container's.");
		Assert.SkipWhen
		(
			IntegrationEnvironment.CupsSetup != CupsTestSetup.Container,
			IntegrationEnvironment.GetContainerOnlySkipReason(CupsKerberosIntegrationTests.KerberosId)
		);

		string? realm = IntegrationEnvironment.KerberosRealm;
		Assert.SkipWhen(realm is null, IntegrationEnvironment.GetSkipReason(IntegrationEnvironment.KerberosRealmVariable));

		return realm!; // Not null: skipped above otherwise
	}

	/// <summary>
	/// Gets the directory the container's queues save jobs to, or skips the test without one.
	/// </summary>
	/// <returns>The directory.</returns>
	private static string GetOutputDirectory()
	{
		string? outputDirectory = IntegrationEnvironment.CupsOutputDirectory;
		Assert.SkipWhen(outputDirectory is null, IntegrationEnvironment.GetSkipReason(IntegrationEnvironment.CupsOutputVariable));

		return outputDirectory!; // Not null: skipped above otherwise
	}

	/// <summary>
	/// Creates the credentials of the realm's test principal.
	/// </summary>
	/// <returns>The credentials, with the realm as their domain.</returns>
	private static NetworkCredential CreateTestCredentials()
	{
		return new NetworkCredential
		(
			CupsKerberosIntegrationTests.TestUserName,
			CupsKerberosIntegrationTests.TestPassword,
			CupsKerberosIntegrationTests.GetRealm()
		);
	}

	/// <summary>
	/// Trusts the test container's certificate.
	/// </summary>
	/// <param name="sender">Not used.</param>
	/// <param name="certificate">The server's certificate.</param>
	/// <param name="chain">Not used.</param>
	/// <param name="sslPolicyErrors">Not used.</param>
	/// <returns><see langword="true"/> whenever the server presented a certificate.</returns>
	/// <remarks>
	/// CUPS creates a new self-signed certificate each time the container is built, so there is nothing to pin it
	/// to.
	/// </remarks>
	private static bool TrustTestContainerCertificate
	(
		object sender,
		X509Certificate? certificate,
		X509Chain? chain,
		SslPolicyErrors sslPolicyErrors
	)
	{
		return certificate is not null;
	}

	/// <summary>
	/// Looks up the Kerberos queue through the catalog.
	/// </summary>
	/// <param name="fixture">The catalog fixture.</param>
	/// <returns>The printer.</returns>
	private static Task<IPrinter> GetKerberosPrinterAsync(CatalogFixture fixture)
	{
		return fixture.Catalog.GetPrinterAsync(CupsKerberosIntegrationTests.KerberosId, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Creates raw job data that is different every time.
	/// </summary>
	/// <returns>The data.</returns>
	private static byte[] CreateRawData()
	{
		return Encoding.ASCII.GetBytes($"Latiprimere Kerberos integration test {Guid.NewGuid():N}\r\n");
	}
}
