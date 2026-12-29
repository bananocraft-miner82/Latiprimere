using System.Net;
using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Ipp;
using Latiprimere.Testing.Fixtures;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// Printers that need a password or an encrypted connection, played by the scripted printer.
/// </summary>
public static class IppSecurityScenarios
{
	/// <summary>
	/// A printer that asks for a password, when none is configured, is refused with an explanation.
	/// </summary>
	public static readonly Scenario PasswordRequired = new Scenario
	{
		Id = "ipp.security.password-required",
		Area = ScenarioArea.Security,
		Title = "A printer that asks for a user name and password is reported with a PrintAuthenticationException, HTTP 401",
		Needs = TargetNeeds.None,
		RunAsync = IppSecurityScenarios.PasswordRequiredAsync
	};

	/// <summary>
	/// A printer with a self-signed certificate is refused with an explanation of the certificate.
	/// </summary>
	public static readonly Scenario UntrustedCertificate = new Scenario
	{
		Id = "ipp.security.untrusted-certificate",
		Area = ScenarioArea.Security,
		Title = "An ipps printer with a self-signed certificate is refused with a PrintException giving the certificate's SHA-256 fingerprint to pin, before any request is sent",
		Needs = TargetNeeds.None,
		RunAsync = IppSecurityScenarios.UntrustedCertificateAsync
	};

	/// <summary>
	/// A printer whose self-signed certificate is pinned prints over IPPS (ADR 0037).
	/// </summary>
	public static readonly Scenario PinnedCertificate = new Scenario
	{
		Id = "ipp.security.pinned-certificate",
		Area = ScenarioArea.Security,
		Title = "An ipps printer whose self-signed certificate's fingerprint is in TrustedCertificateFingerprints prints a PDF over the encrypted connection, and the job completes",
		Needs = TargetNeeds.None,
		RunAsync = IppSecurityScenarios.PinnedCertificateAsync
	};

	/// <summary>
	/// A printer that asks for Kerberos, when it isn't on, is refused with the option to set (ADR 0086).
	/// </summary>
	public static readonly Scenario KerberosNotOn = new Scenario
	{
		Id = "ipp.security.kerberos-not-on",
		Area = ScenarioArea.Security,
		Title = "A printer that asks for Kerberos, when it isn't turned on, is reported with a PrintAuthenticationException, HTTP 401, naming IppNetworkOptions.Kerberos",
		Needs = TargetNeeds.None,
		RunAsync = IppSecurityScenarios.KerberosNotOnAsync
	};

	/// <summary>
	/// A printer Kerberos is on for, at its plain address, is sent no token (ADR 0086).
	/// </summary>
	public static readonly Scenario KerberosNotSentInClear = new Scenario
	{
		Id = "ipp.security.kerberos-not-sent-in-clear",
		Area = ScenarioArea.Security,
		Title = "A plain ipp printer that asks for Kerberos, with PrinterKerberos set for it, is sent no token and no password, and the PrintAuthenticationException says to use its ipps address",
		Needs = TargetNeeds.None,
		RunAsync = IppSecurityScenarios.KerberosNotSentInClearAsync
	};

	/// <summary>
	/// A printer that asks for Kerberos gets a token over IPPS with every request (ADR 0086).
	/// </summary>
	public static readonly Scenario KerberosOverIpps = new Scenario
	{
		Id = "ipp.security.kerberos-over-ipps",
		Area = ScenarioArea.Security,
		Title = "An ipps printer that asks for Kerberos, its certificate pinned and PrinterKerberos set for it, gets a Negotiate token from the test realm with every request, and the job completes",
		Needs = TargetNeeds.KerberosRealm,
		RunAsync = IppSecurityScenarios.KerberosOverIppsAsync
	};

	/// <summary>
	/// A printer that needs a password gets it over IPPS (ADR 0037).
	/// </summary>
	public static readonly Scenario PasswordOverIpps = new Scenario
	{
		Id = "ipp.security.password-over-ipps",
		Area = ScenarioArea.Security,
		Title = "An ipps printer that needs a user name and password, its certificate pinned, gets the configured credentials with every request, and the job completes",
		Needs = TargetNeeds.None,
		RunAsync = IppSecurityScenarios.PasswordOverIppsAsync
	};

	/// <summary>
	/// A password is never sent over plain IPP (ADR 0037).
	/// </summary>
	public static readonly Scenario PasswordNotSentInClear = new Scenario
	{
		Id = "ipp.security.password-not-sent-in-clear",
		Area = ScenarioArea.Security,
		Title = "A plain ipp printer that asks for a password doesn't get the configured one: the lookup fails with a PrintAuthenticationException saying to use its ipps address",
		Needs = TargetNeeds.None,
		RunAsync = IppSecurityScenarios.PasswordNotSentInClearAsync
	};

	/// <summary>
	/// A printer that asks for OAuth gets the application's access token over IPPS, and a new one when it expires
	/// (ADR 0094).
	/// </summary>
	public static readonly Scenario AccessTokenOverIpps = new Scenario
	{
		Id = "ipp.security.access-token-over-ipps",
		Area = ScenarioArea.Security,
		Title = "An ipps printer that asks for OAuth, its certificate pinned, gets the application's access token with every request; when the token expires, the application is asked for a new one before the document is sent, and the job completes",
		Needs = TargetNeeds.None,
		RunAsync = IppSecurityScenarios.AccessTokenOverIppsAsync
	};

	/// <summary>
	/// An access token is never sent over plain IPP (ADR 0094).
	/// </summary>
	public static readonly Scenario AccessTokenNotSentInClear = new Scenario
	{
		Id = "ipp.security.access-token-not-sent-in-clear",
		Area = ScenarioArea.Security,
		Title = "A plain ipp printer that asks for OAuth is sent no access token: the application isn't asked for one, and the PrintAuthenticationException says to use its ipps address",
		Needs = TargetNeeds.None,
		RunAsync = IppSecurityScenarios.AccessTokenNotSentInClearAsync
	};

	/// <summary>
	/// Runs <see cref="PasswordRequired"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PasswordRequiredAsync(ScenarioContext context)
	{
		FakePrinterOptions options = new FakePrinterOptions { RequiredCredentials = new NetworkCredential("latiprimere", "test-password") };
		await using FakePrinter fake = await FakePrinters.StartAsync(context, options);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);

		PrintException? exception = null;

		try
		{
			await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		}
		catch (PrintException caught)
		{
			exception = caught;
		}

		await FakePrinters.SaveRequestsAsync(context, fake);
		context.Require("looking it up throws", exception is not null);
		context.Note($"{exception!.GetType().Name}: {exception.Message}");
		context.Check("it is a PrintAuthenticationException", exception is PrintAuthenticationException, exception.GetType().Name);
		context.CheckEqual("its error code is HTTP 401", (int?)401, exception.NativeErrorCode);
		context.Check("the printer was asked without credentials", fake.Requests.Count > 0 && fake.Requests.All(request => !request.HasAuthorization));
	}

	/// <summary>
	/// Runs <see cref="UntrustedCertificate"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task UntrustedCertificateAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { UseTls = true });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		context.CheckEqual("the printer's URI is ipps", "ipps", fake.PrinterUri.Scheme);

		PrintException? exception = null;

		try
		{
			await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		}
		catch (PrintException caught)
		{
			exception = caught;
		}

		context.Require("looking it up throws a PrintException", exception is not null);
		context.Note($"{exception!.GetType().Name}: {exception.Message}");
		context.Check("it is a PrintCertificateException", exception is PrintCertificateException, exception.GetType().Name);
		context.CheckEqual("it gives the certificate's fingerprint to pin", fake.CertificateFingerprint, (exception as PrintCertificateException)?.CertificateFingerprint);
		context.Check("and the message gives it too", exception.Message.Contains(fake.CertificateFingerprint!, StringComparison.Ordinal), exception.Message);
		context.Check("and says where to pin it", exception.Message.Contains("TrustedCertificateFingerprints", StringComparison.Ordinal), exception.Message);
		context.Check("it isn't mistaken for an authentication problem", exception is not PrintAuthenticationException);
		context.CheckEqual("no request reached the printer", 0, fake.Requests.Count);
	}

	/// <summary>
	/// Runs <see cref="PinnedCertificate"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PinnedCertificateAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { UseTls = true });
		context.Note($"Its certificate's fingerprint: {fake.CertificateFingerprint}");

		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri, options => options.TrustedCertificateFingerprints.Add(fake.CertificateFingerprint!));
		await IppSecurityScenarios.PrintAndCheckAsync(context, fake, fixture);
	}

	/// <summary>
	/// Runs <see cref="PasswordOverIpps"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PasswordOverIppsAsync(ScenarioContext context)
	{
		NetworkCredential credentials = new NetworkCredential("latiprimere", "test-password");
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { UseTls = true, RequiredCredentials = credentials });

		await using CatalogFixture fixture = FakePrinters.CreateCatalog
		(
			fake.PrinterUri,
			options =>
			{
				options.TrustedCertificateFingerprints.Add(fake.CertificateFingerprint!);
				options.Credentials = credentials;
			}
		);

		await IppSecurityScenarios.PrintAndCheckAsync(context, fake, fixture);
		context.Check("every request carried the credentials", fake.Requests.Count > 0 && fake.Requests.All(request => request.HasAuthorization));
	}

	/// <summary>
	/// Runs <see cref="KerberosNotOn"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task KerberosNotOnAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { RequiresKerberos = true });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);

		PrintException? exception = await IppSecurityScenarios.LookUpExpectingFailureAsync(context, fake, fixture);

		context.Require("looking it up throws", exception is not null);
		context.Note($"{exception!.GetType().Name}: {exception.Message}");
		context.Check("it is a PrintAuthenticationException", exception is PrintAuthenticationException, exception.GetType().Name);
		context.CheckEqual("its status is HTTP 401", 401, exception.NativeErrorCode);
		context.Check("it names the option to set", exception.Message.Contains("IppNetworkOptions.Kerberos", StringComparison.Ordinal), exception.Message);
		context.Check("it doesn't ask for a password", !exception.Message.Contains("user name and password", StringComparison.Ordinal), exception.Message);
		context.Check("nothing was sent to authenticate", fake.Requests.Count > 0 && fake.Requests.All(request => !request.HasAuthorization));
	}

	/// <summary>
	/// Runs <see cref="KerberosNotSentInClear"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task KerberosNotSentInClearAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { RequiresKerberos = true });

		// With a shared password too, which must not go in the token's place
		await using CatalogFixture fixture = FakePrinters.CreateCatalog
		(
			fake.PrinterUri,
			options =>
			{
				options.Credentials = new NetworkCredential("latiprimere", "test-password");
				options.PrinterKerberos[fake.PrinterUri] = new KerberosOptions { ServicePrincipalName = "HTTP/printer.example.com" };
			}
		);

		context.CheckEqual("the printer's URI is plain ipp", "ipp", fake.PrinterUri.Scheme);

		PrintException? exception = await IppSecurityScenarios.LookUpExpectingFailureAsync(context, fake, fixture);

		context.Require("looking it up throws", exception is not null);
		context.Note($"{exception!.GetType().Name}: {exception.Message}");
		context.Check("it is a PrintAuthenticationException", exception is PrintAuthenticationException, exception.GetType().Name);
		context.Check("it says to use the ipps address", exception.Message.Contains("ipps://", StringComparison.Ordinal), exception.Message);
		context.Check("no token or password left in clear text", fake.Requests.Count > 0 && fake.Requests.All(request => !request.HasAuthorization));
	}

	/// <summary>
	/// Runs <see cref="KerberosOverIpps"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task KerberosOverIppsAsync(ScenarioContext context)
	{
		// The container's realm and CUPS's principal: the fake can't check a token, but the realm must issue one
		string realm = IntegrationEnvironment.KerberosRealm!;
		NetworkCredential credentials = new NetworkCredential("latiprimere", "test-password", realm);
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { UseTls = true, RequiresKerberos = true });

		await using CatalogFixture fixture = FakePrinters.CreateCatalog
		(
			fake.PrinterUri,
			options =>
			{
				options.TrustedCertificateFingerprints.Add(fake.CertificateFingerprint!);
				options.PrinterCredentials[fake.PrinterUri] = credentials;
				options.PrinterKerberos[fake.PrinterUri] = new KerberosOptions { ServicePrincipalName = "HTTP/cups.latiprimere.test" };
			}
		);

		await IppSecurityScenarios.PrintAndCheckAsync(context, fake, fixture);
		context.Check
		(
			"every request carried a Kerberos token, and never a password",
			fake.Requests.Count > 0 && fake.Requests.All(request => request.AuthorizationScheme == "Negotiate"),
			string.Join(", ", fake.Requests.Select(request => request.AuthorizationScheme ?? "none").Distinct())
		);
	}

	/// <summary>
	/// Runs <see cref="AccessTokenOverIpps"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task AccessTokenOverIppsAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { UseTls = true });
		fake.Behaviour.AcceptedAccessToken = "first-token";
		string cached = "first-token";
		int refusals = 0;

		await using CatalogFixture fixture = FakePrinters.CreateCatalog
		(
			fake.PrinterUri,
			options =>
			{
				options.TrustedCertificateFingerprints.Add(fake.CertificateFingerprint!);
				options.AccessTokenProvider = (request, _) =>
				{
					// As a sign-in library's cache does: the same token until it's told the printer refused it
					if (request.IsPreviousTokenRefused)
					{
						refusals++;
						cached = "second-token";
					}

					return ValueTask.FromResult<string?>(cached);
				};
			}
		);

		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		context.CheckEqual("the first token was taken", 0, refusals);

		// The first token expires while the application still holds the printer
		fake.Behaviour.AcceptedAccessToken = "second-token";
		using FileStream document = TestDocuments.Open(TestDocuments.ThreePages);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);

		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);
		context.CheckEqual("the application was told once that its token was refused", 1, refusals);
		context.CheckEqual("the document was sent once", 1, fake.GetRequests(SharpIpp.Protocol.Models.IppOperation.PrintJob).Count);
		context.Check
		(
			"every request carried an access token",
			fake.Requests.Count > 0 && fake.Requests.All(request => request.AuthorizationScheme == "Bearer"),
			string.Join(", ", fake.Requests.Select(request => request.AuthorizationScheme ?? "none").Distinct())
		);
	}

	/// <summary>
	/// Runs <see cref="AccessTokenNotSentInClear"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task AccessTokenNotSentInClearAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions());
		fake.Behaviour.AcceptedAccessToken = "test-token";
		int asked = 0;

		await using CatalogFixture fixture = FakePrinters.CreateCatalog
		(
			fake.PrinterUri,
			options => options.AccessTokenProvider = (_, _) =>
			{
				asked++;

				return ValueTask.FromResult<string?>("test-token");
			}
		);

		PrintException? exception = await IppSecurityScenarios.LookUpExpectingFailureAsync(context, fake, fixture);

		context.Require("looking it up throws", exception is not null);
		context.Note($"{exception!.GetType().Name}: {exception.Message}");
		context.Check("it is a PrintAuthenticationException", exception is PrintAuthenticationException, exception.GetType().Name);
		context.Check("it says to use the ipps address", exception.Message.Contains("ipps://", StringComparison.Ordinal), exception.Message);
		context.CheckEqual("the application wasn't asked for a token", 0, asked);
		context.Check("nothing was sent to authenticate", fake.Requests.Count > 0 && fake.Requests.All(request => !request.HasAuthorization));
	}

	/// <summary>
	/// Looks the fake printer up, expecting it to fail, and saves its requests.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <param name="fake">The fake printer.</param>
	/// <param name="fixture">The catalog.</param>
	/// <returns>The failure, or <see langword="null"/> if it was found.</returns>
	private static async Task<PrintException?> LookUpExpectingFailureAsync(ScenarioContext context, FakePrinter fake, CatalogFixture fixture)
	{
		PrintException? exception = null;

		try
		{
			await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		}
		catch (PrintException caught)
		{
			exception = caught;
		}

		await FakePrinters.SaveRequestsAsync(context, fake);

		return exception;
	}

	/// <summary>
	/// Runs <see cref="PasswordNotSentInClear"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PasswordNotSentInClearAsync(ScenarioContext context)
	{
		NetworkCredential credentials = new NetworkCredential("latiprimere", "test-password");
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { RequiredCredentials = credentials });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri, options => options.Credentials = credentials);
		context.CheckEqual("the printer's URI is plain ipp", "ipp", fake.PrinterUri.Scheme);

		PrintException? exception = null;

		try
		{
			await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		}
		catch (PrintException caught)
		{
			exception = caught;
		}

		await FakePrinters.SaveRequestsAsync(context, fake);
		context.Require("looking it up throws", exception is not null);
		context.Note($"{exception!.GetType().Name}: {exception.Message}");
		context.Check("it is a PrintAuthenticationException", exception is PrintAuthenticationException, exception.GetType().Name);
		context.Check("it says to use the ipps address", exception.Message.Contains("ipps://", StringComparison.Ordinal), exception.Message);
		context.Check("the password never left in clear text", fake.Requests.Count > 0 && fake.Requests.All(request => !request.HasAuthorization));
	}

	/// <summary>
	/// Looks the scripted printer up and prints a three-page PDF to it, checking the job completes over IPPS.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <param name="fake">The scripted printer.</param>
	/// <param name="fixture">The catalog.</param>
	/// <returns>A task that completes when the job has ended and been checked.</returns>
	private static async Task PrintAndCheckAsync(ScenarioContext context, FakePrinter fake, CatalogFixture fixture)
	{
		context.CheckEqual("the printer's URI is ipps", "ipps", fake.PrinterUri.Scheme);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		using FileStream document = TestDocuments.Open(TestDocuments.ThreePages);

		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);

		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);
		context.CheckEqual("the printer received one Print-Job", 1, fake.GetRequests(SharpIpp.Protocol.Models.IppOperation.PrintJob).Count);
	}
}
