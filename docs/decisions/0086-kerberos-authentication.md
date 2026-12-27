# 0086: Kerberos authentication

- Status: Accepted (owner, 2026-12-24: "Accept all")
- Date: 2026-12-24

## Context

[plan.md](../plan.md)'s tier 2, item 8: Kerberos (Negotiate) authentication for CUPS and print servers that require it. Owner, 2026-12-24: "Put together a plan for Kerberos authentication (item 8) for us to review, asking any questions needed."

**What exists today:**
- **Only HTTP Basic.** `CupsOptions.Credentials` ([ADR 0020](0020-cups-authentication.md)), `IppNetworkOptions.Credentials` and `PrinterCredentials` ([ADR 0037](0037-ipps-and-authentication.md)), and `WindowsOptions.IppCredentials` ([ADR 0042](0042-ipps-for-windows-queues-and-uri-authentication.md)) are sent as Basic by `IppConnectionHandler`, the same code for all three.
- **Sent up front, never in answer to a challenge.** CUPS checks a job's permissions only after it has received the whole document. Answering a 401 would therefore mean uploading the document twice, and a stream that can't seek can't be sent twice at all. ADR 0020 left Kerberos out for this reason: `SocketsHttpHandler.Credentials` handles Negotiate, but only by answering a challenge.
- **Printers that say `negotiate`** in `uri-authentication-supported` are recognised but not served. The Windows route sends such a queue's jobs through its driver. Direct IPP lets the printer refuse, and the `PrintAuthenticationException` adds that Latiprimere sends only HTTP Basic ([ADR 0042](0042-ipps-for-windows-queues-and-uri-authentication.md)).
- **Errors:** a 401, 426 or IPP `client-error-not-authenticated` becomes `PrintAuthenticationException`.

**Who needs it:**
- **CUPS servers in a Kerberos realm or an Active Directory domain,** set up with `DefaultAuthType Negotiate`, or `AuthType Negotiate` in a `<Location>` (KB-1 found that a policy alone isn't enough), where users print with their own logon and no password is stored anywhere.
- **Not CUPS queues with `AuthInfoRequired negotiate`,** though they seemed to be the reason for delegation: KB-1 found that CUPS 2.4 won't share them to the network, and that cupsd never takes delegated credentials.
- **Windows print servers reached over IPP** from Linux or macOS, through IIS's Internet Printing, which asks for Windows authentication. Windows clients already reach these through the spooler, which handles Kerberos itself.
- **Printers that ask for `negotiate`** themselves. They are rare: none of the captured printers do.

**What makes a way round possible:**
- **A Kerberos token can be made before the server asks for one.** `System.Net.Security.NegotiateAuthentication` gives the first token from `GetOutgoingBlob` with nothing from the server. With the Kerberos package, that one token is enough: no second leg is needed. So a token can go with every request, as Basic does now, and no document is sent twice.
- **NTLM can't work this way.** It needs a challenge from the server before the client can answer, so it can't go up front. Microsoft is also phasing NTLM out of Windows.
- **The service name:** CUPS's `GSSServiceName` defaults to `http`, so the server's principal is `HTTP/<server's host name>`, the same name IIS uses.
- **Platforms:** .NET uses SSPI on Windows, GSS.framework on macOS, and MIT's `libgssapi_krb5.so.2` on Linux, loaded when first used. A Linux image without that library, such as a minimal container, fails when a token is first made, not at start-up.

**Checked by KB-1, the spike:** cupsd 2.4 accepts a token it didn't ask for, with `Expect: 100-continue`, and a document is sent once. A password works on Linux, and so does Native AOT. See "What the spike found". **Still not checked:** IIS, and Windows and macOS clients.

## Decision

Accepted 2026-12-24, every decision as recommended, with delegation left out after KB-1 (owner: "Accept all"). The owner's answers are under "Decisions taken with the owner".

### What it does

- **One fresh Kerberos token with every request,** in `Authorization: Negotiate`, made by `NegotiateAuthentication` with the `Kerberos` package, without asking for mutual authentication. Each request gets a new authenticator, as servers keep a replay cache. Getting the service ticket once and caching it is left to the system's Kerberos. After that, making a token costs no round trip, for the process's own ticket. With a user name and password, it costs two with every request: see "What building found (KB-5)".
- **Kerberos only, never NTLM** (Q2). A server that refuses Kerberos gets a `PrintAuthenticationException` that says so. It is never answered with NTLM.
- **Whose identity** (Q3): by default, the process's own, as the system has it: the Windows logon, or the ticket cache from `kinit` or a keytab on Linux and macOS (`KRB5CCNAME`, `KRB5_CLIENT_KTNAME`). When `Credentials` are also set, their user name and password are used to get a ticket. The password itself is never sent.
- **The service principal:** `HTTP/<host>` from the server's or the printer's URI, unless an option names another. Kerberos needs the host's name, not its address: a URI with an IP address, or a `.local` name found by mDNS, is refused when the print system is created if no principal is given, with a message saying why.
- **No delegation** (Q4): CUPS 2.4 has no use for it (KB-1). It was first proposed as an option, off by default, for CUPS queues with `AuthInfoRequired negotiate`. It can be added later if a server is found that uses it.
- **Mutual authentication isn't required:** cupsd never sends a token back (KB-1). One a server does send is checked, and a bad one fails the request.

### Where it goes (Q1)

- **CUPS** (`CupsOptions`) and **direct IPP** (`IppNetworkOptions`), through the same `IppConnectionHandler`, as Basic does.
- **Not the Windows route.** A Windows queue whose printer asks for `negotiate` keeps printing through its driver, which authenticates as the user through the spooler.
- **Not over CUPS's local socket.** cupsd doesn't ask for authentication there.

### When it travels over TLS (Q5)

- **CUPS:** as for Basic. `Encryption.Automatic` turns TLS on whenever Kerberos is on, and `Never` sends tokens in the clear.
- **Direct IPP:** only over IPPS, as passwords are.
- **The reason:** a token doesn't give away a password, and a server's replay cache takes it only once. But it isn't tied to what the request carries. So anyone in the path could hold the request back and use the token once to print something else as the user, or read the document. cupsd itself lets Kerberos through without TLS, even where a policy says `Encryption Required` (KB-1), so this rule is Latiprimere's own.

### Public API (Q6)

A sketch, for the API review in KB-3:

```csharp
namespace Latiprimere.Ipp;

/// Kerberos authentication: a token with every request, for the process's identity or Credentials' (ADR 0086).
public sealed class KerberosOptions
{
	/// The server's principal, such as "HTTP/print.example.com"; null for HTTP/<host> from the URI.
	public string? ServicePrincipalName { get; set; }

}

// CupsOptions:          public KerberosOptions? Kerberos { get; set; }   // null: off, as today
// IppNetworkOptions:    public KerberosOptions? Kerberos { get; set; }
//                       public IDictionary<Uri, KerberosOptions> PrinterKerberos { get; }  // by printer, as PrinterCredentials
```

- **One switch per print system,** null meaning off, so nothing changes for applications that set nothing.
- **`KerberosOptions` in `Latiprimere.Ipp`,** which Cups already references.
- **The name `Kerberos`, not `Negotiate`:** NTLM isn't offered, and Kerberos is the word administrators use. The HTTP scheme is named only in the docs.
- **`Credentials` change meaning when `Kerberos` is set:** they get a ticket and are never sent as Basic. The documentation says so on both properties.

### Errors

- **`PrintAuthenticationException`,** as now, with a message for what went wrong:
  - no ticket: "run `kinit`, or sign in to the domain";
  - an unknown service principal, naming it;
  - a clock out by more than the realm allows;
  - an expired ticket;
  - no GSSAPI library on Linux, naming the package (`libgssapi-krb5-2` on Debian and Ubuntu, `krb5-libs` on Fedora and RHEL).
- **The hint about printers that say `negotiate`** (ADR 0042) changes from "sends only HTTP Basic" to naming `IppNetworkOptions.Kerberos` when it's off.
- **Logs:** a token is never logged, nor its length. The principal is logged at Debug.

### Testing

- **The virtual printers' container gets a realm:**
  - MIT's KDC, for the realm `LATIPRIMERE.TEST`, in the same container (KB-2 found a second service needless);
  - cupsd with a keytab for `HTTP/cups.latiprimere.test`;
  - a `Kerberos` queue, under a `<Location>` of its own with `AuthType Negotiate`, beside `Secure`, which keeps Basic (KB-1). Its name mustn't begin another queue's, as a `<Location>` matches by prefix;
  - a test principal with a throwaway password, as for `Secure`.

  Integration tests then run on Linux, in CI as the CUPS tests do.
- **Unit tests** go through an internal token source, so the handler's rules can be tested without a KDC: a fresh token for every request, TLS only, no Basic header beside it, the principal chosen, and errors mapped.
- **The scripted printer** asks for `negotiate` and checks that a header comes with every request, without checking the token itself.
- **Not covered by CI:** Windows and macOS against a real domain, and IIS. These need the owner's environment (Q7).

### Work packages

| # | What | Done when |
|---|---|---|
| KB-1 | Spike, in containers: a KDC, cupsd 2.4 with `AuthType Negotiate`, and a throwaway client using `NegotiateAuthentication`. It checks that the token is accepted with every request and with `Expect: 100-continue`, that a fresh token gets past the replay cache, mutual authentication, the delegation flag, a password on Linux, a missing `libgssapi_krb5`, and Native AOT | Done 2026-12-24: each point is answered in "What the spike found" |
| KB-2 | The test environment: the KDC service, the keytab, the `Kerberos` queue, the test principal and the README | Done 2026-12-24: `docker compose up` gives a realm a test can print through |
| KB-3 | The handler, `KerberosOptions` and `CupsOptions.Kerberos`, with the checks at creation, the errors, and the API review | Done 2026-12-24: CUPS integration tests print through the `Kerberos` queue, and are refused without a ticket and with the wrong principal |
| KB-4 | Direct IPP: `IppNetworkOptions.Kerberos` and `PrinterKerberos`, IPPS only, discovered printers' names, and the hint for printers that say `negotiate` | Done 2026-12-24: IPP unit tests and the scripted printer's scenarios pass, the token one on Linux against the test realm |
| KB-5 | The CLI's options, the demo's settings, the guides (the CUPS and secure printer pages, and errors and troubleshooting), harness scenarios and the changelog | Done 2026-12-24: the guides say how to print with a domain logon or `kinit`, and the scenarios pass on Linux against the test realm |

None of this breaks the API: every addition is new, and nothing changes until it's set.

## Options considered

- **Answering the challenge with `SocketsHttpHandler.Credentials`:** this is what .NET gives for free, and it would bring NTLM too. It sends every document twice to CUPS, and can't send a stream that doesn't seek. Rejected, for ADR 0020's reasons.
- **A request without the document first:** Validate-Job or Get-Printer-Attributes takes the challenge, then Print-Job goes on the same authenticated connection. This only works where authentication lasts for the whole connection, as with IIS's NTLM. CUPS authenticates each request, and a pooled connection can't be promised to the next request. This could be added later, for NTLM, if a user needs it.
- **A Kerberos client in managed code,** such as Kerberos.NET: it would work without the system's libraries. But it would add a dependency, would have to find and keep tickets itself, and wouldn't use the Windows logon or a ticket from `kinit`. Rejected.
- **Bringing in libcups:** this goes against the rule of no native print libraries in the core.

## Decisions taken with the owner

1. **Where:** CUPS and direct IPP, but not the Windows route or CUPS's local socket? *Recommended: yes.* The Windows route already falls back to the driver, which handles Kerberos.
   **Owner, 2026-12-24: "Accept all".**
2. **NTLM:** Kerberos only, with no NTLM fallback? *Recommended: Kerberos only.* NTLM needs a challenge, so the document would be sent twice, and it's being phased out.
   **Owner, 2026-12-24: "Add NTLM for IIS later".** Kerberos only for now. NTLM for Windows print servers behind IIS is noted in the plan as later work, through a request without the document first on a kept connection (see "Options considered").
3. **Identity:** the process's own by default, and `Credentials`' user name and password, if set, used to get a ticket? *Recommended: both.* A service with a keytab and a desktop user both need nothing set, and a service with only a password still works.
   **Owner, 2026-12-24: "Accept all".**
4. **Delegation:** offered, off by default? *Recommended: offered, off by default.* Without it, `AuthInfoRequired negotiate` queues can't print, but turning it on lets the server act as the user wherever the realm allows.
   **Owner, 2026-12-24: "Offer it, off by default".** **Reopened by KB-1:** CUPS 2.4 throws a delegated ticket away, and won't share an `AuthInfoRequired negotiate` queue to the network, so the option would do nothing for CUPS. *Recommended now: leave it out, and add it if a server is found that uses it.*
   **Owner, 2026-12-24: "Accept all".** Left out.
5. **TLS:** the same rules as passwords: automatic for CUPS, IPPS only for direct IPP? *Recommended: yes.* A token in the clear can be reused to print as the user.
   **Owner, 2026-12-24: "Accept all".**
6. **The API:** `KerberosOptions`, under the name `Kerberos`, on `CupsOptions` and `IppNetworkOptions`, with `PrinterKerberos` for direct IPP? *Recommended: yes, settled in KB-3's API review.*
   **Owner, 2026-12-24: "Accept all".**
7. **Trying it for real:** is there an Active Directory domain or a Kerberos realm, with a CUPS or Windows print server in it, to try against? Without one, CI covers only Linux against the container's realm, and Windows, macOS and IIS stay untried, as the HP and the Mac are for other features.
   **Owner, 2026-12-24: "Container realm only".** CI tries Linux against the container's realm. Windows, macOS and IIS are recorded as untried.
8. **Order:** start KB-1 now, on `feature/kerberos-authentication`, before the review of `feature/code-deduplication-and-tidy` is done? It needs Docker running, as ADR 0084's remaining checks do.
   **Owner, 2026-12-24: "Start KB-1 now".** The spike goes ahead while questions 1, 3, 5 and 6 are open, as its findings bear on them.

## Consequences

- **Printing with a domain logon,** with no password stored, works with CUPS servers and IPP print servers that ask for Kerberos, from Windows, Linux and macOS.
- **A new public type and three properties.** All are additive and do nothing until set.
- **A dependency on the system's Kerberos,** which isn't a package: Linux needs `libgssapi_krb5` installed, and the docs say so.
- **The test container grows a KDC.** CI's CUPS job takes longer to start.
- **Not covered:** NTLM; Kerberos for the Windows route; channel binding to TLS; and trust on first use for principals.

## What the spike found (KB-1, 2026-12-24)

**A token sent up front works, so the plan stands.** It was checked with a throwaway client against cupsd 2.4.2 (Debian's `2.4.2-3+deb12u10`) and MIT Kerberos, in two containers on their own network. The client built IPP requests by hand and made its tokens with `NegotiateAuthentication`. It ran on .NET 11.0.101 on Ubuntu 26.04, both as a normal build and published with Native AOT.

**What passed:**

| Check | Result |
|---|---|
| No token | 401 with `WWW-Authenticate: Negotiate`, as an HTML page |
| A fresh token with Print-Job, over TLS, with `Expect: 100-continue` | Printed, queued as `tester@LATIPRIMERE.TEST` |
| Three requests, a fresh token each | All three printed |
| The same token sent twice | The first printed; the second got 401, from the replay cache. So each request needs its own token |
| An 8 MiB document from a stream that can't seek | Printed, read exactly once: 8,388,836 bytes of 8,388,836 |
| No ticket cache, `NetworkCredential` with the realm as its domain | A ticket from the password, and printed |
| The wrong password | `UnknownCredentials` when the token is made, so nothing is sent |
| No ticket, default credentials | `UnknownCredentials` when the token is made |
| A principal the realm doesn't have | `TargetUnknown` when the token is made. .NET 10 answers another status (see "What CI found") |
| The `Negotiate` package (SPNEGO) in place of `Kerberos` | Printed as well. The token is 771 bytes, against 728 |
| Native AOT, `linux-x64` | No trimming or AOT warnings, and the same results as the normal build |

**What changes the decisions:**
- **cupsd checks a token against the `<Location>`'s AuthType, not the policy's.** It reads the `Authorization` header before the IPP operation, against the AuthType of the best-matching `<Location>`, or `DefaultAuthType`. With `DefaultAuthType Basic` and `AuthType Negotiate` only in a policy's `<Limit>`, every token was refused: "Kerberos authentication is not enabled.", then a 401 asking for Negotiate. This check is in CUPS 2.4.13 and later, and in Debian's 2.4.2 build. Two set-ups work, each tried:
  - `DefaultAuthType Negotiate`, as CUPS's Kerberos guide says;
  - a `<Location /printers/<queue>>` with `AuthType Negotiate`, beside a Basic default, so the `Secure` queue keeps Basic in the same cupsd.

  A `<Location>` matches by prefix: `/printers/Kerberos` also matched `/printers/Kerberos-Plain`. The guides and troubleshooting say all this. A 401 asking for Negotiate after a token was sent gets a message naming the server's set-up as a likely cause.
- **cupsd never sends a token back.** No response carried `WWW-Authenticate` with a token, so mutual authentication can't be required. Without asking for it, `GetOutgoingBlob` gives `Completed` at once, rather than `ContinueNeeded`.
- **Delegation has no use with CUPS 2.4.**
  - cupsd passes no handle for delegated credentials to `gss_accept_sec_context`, so a delegated ticket is thrown away.
  - A queue with `auth-info-required=negotiate` can't be shared: `lpadmin` refuses with "Cannot share a remote Kerberized printer.", and a job from another machine gets "The printer or class is not shared."
  - The delegated token did go, 1,505 bytes, and was authenticated.

  So question 4 is reopened, with leaving delegation out recommended.
- **cupsd lets Kerberos through without TLS** where a policy says `Encryption Required`: both plain-HTTP requests printed, as cupsd exempts Negotiate from that rule. Latiprimere's own rule, TLS whenever Kerberos is on unless `Encryption` is `Never`, is what keeps the document and the token private.
- **No GSSAPI library on Linux:** the first `NegotiateAuthentication` throws `TypeInitializationException`, wrapping `DllNotFoundException: libgssapi_krb5.so.2`. The type then stays broken until the process ends. So KB-3 makes a first token when the print system is created, and refuses then, naming the package.
- **The job's owner is the whole principal,** `tester@LATIPRIMERE.TEST`, whatever `requesting-user-name` says. KB-3 checks what that means for `UserName`'s default and for a printer's queue of jobs filtered to the user's own ([ADR 0070](0070-a-printers-queue-of-jobs.md)).

**The package:** `Kerberos` stays. cupsd takes both, and only `Kerberos` can't turn into NTLM without anyone noticing. Whether IIS takes a token without SPNEGO isn't known.

**Not tried:** a Windows or macOS client, IIS, a clock out of step, an expired ticket, a client keytab (`KRB5_CLIENT_KTNAME`) and a printer that asks for `negotiate`.

## What building found (KB-2, 2026-12-24)

**Built,** in `tools/virtual-printers`:
- **The realm in the same image,** not a second service: the KDC is one more daemon in the container, beside D-Bus and Avahi. cupsd's keytab must exist before it starts, and CI keeps one image to build and cache, so the change from "a second service" makes the start-up simpler. The realm is made when the image is built, so every container has the same one.
- **The test principal** is `latiprimere@LATIPRIMERE.TEST`, with the `Secure` queue's password, `test-password`. Its name matches the container's `latiprimere` account, so the `Kerberos` policy's `Require user @OWNER @SYSTEM` finds an account, and doesn't meet the crash the README describes for user names without one.
- **cupsd's service principal** is `HTTP/cups.latiprimere.test`, in `/etc/krb5.keytab`, readable by root only. `cupsd.conf` sets `ServerName cups.latiprimere.test`, as cupsd takes its credentials for `GSSServiceName@ServerName`.
- **The `Kerberos` queue,** with policy `kerberos`, as `authenticated` but with `AuthType Negotiate`. A `<Location /printers/Kerberos>` with `AuthType Negotiate` keeps Basic for everything else.
- **The KDC on `127.0.0.1:88`,** over TCP and UDP. On the host's network it listens on loopback only (`LATIPRIMERE_KDC_LISTEN`), as CUPS does.
- **`krb5.client.conf`,** for programs on Linux and macOS hosts, through `KRB5_CONFIG`. It finds the KDC on `127.0.0.1:88` over TCP, as Docker forwards TCP more reliably than UDP.
- **The health check** also waits for the KDC.
- **`.gitattributes`** keeps the container's `.conf` files LF, as a carriage return would end up in a value such as the realm's name.

**Checked** (Docker Desktop on Windows, with the throwaway KB-1 client in a container reaching the host's published ports, as a test on the host does):

| Check | Result |
|---|---|
| A ticket from `kinit`, over TCP to the published KDC | Issued |
| Print-Job over TLS to `127.0.0.1:631`, with `HTTP/cups.latiprimere.test` named | Printed, to `/output/Kerberos-<id>.prn` |
| A ticket from a password, with no ticket cache | Printed |
| No token | 401, asking for Negotiate |
| A token reused | 401 |
| 8 MiB from a stream that can't seek | Printed, read once |
| A held job cancelled by its owner, with a fresh token | Cancelled, and cupsd stayed up |
| The same, without a token | 401, asking for Negotiate. So job operations need a token too, as KB-3 sends one with every request |
| The CUPS integration tests, the `Secure` queue's among them | 214 of 214 passed, over .NET 10 and 11, against the new container |
| `LATIPRIMERE_KDC_LISTEN=127.0.0.1:88` | The KDC listens on loopback only. The host-network override parses; it runs only on Linux, so wasn't started |

**Found:**
- **CUPS's own `lp` can't try the queue from inside the container.** libcups doesn't use Kerberos over a connection to the same machine. It sent Print-Job without a token, got the 401, and closed the connection. The README says so, and suggests `kinit` there.
- **Cancel-Job goes to the printer's URI,** with the job's ID, as `IppPrintJob` sends it. So it falls under `/printers/Kerberos`'s `<Location>`, and Kerberos works for it.

**Left for KB-3:** CI's `KRB5_CONFIG` and a ticket cache of its own, the environment variable that tells the tests the realm is there, and `CONTRIBUTING.md`'s table of them, with the tests that use them.

## What building found (KB-3, 2026-12-24)

**Built:**
- **`KerberosOptions`,** in `Latiprimere.Ipp`, with `ServicePrincipalName`. **`CupsOptions.Kerberos`,** null meaning off.
- **The handler** sends `Authorization: Negotiate` with a fresh token on every request over TCP, and never Basic beside it. A token that can't be made stops the request before the document is read. The adapter turns that into a `PrintAuthenticationException` with the token's own message.
- **The token** comes from `NegotiateAuthentication`, with the `Kerberos` package and no mutual authentication. An internal `IKerberosTokenMaker` lets the unit tests stand in for the realm.
- **CUPS:** `Encryption.Automatic` turns TLS on with Kerberos. `Credentials` get the ticket, with their `Domain` as the realm, and are never sent. Requests through the local socket carry no token.
- **At creation:** an IP address or a `.local` name without a principal is refused with an `ArgumentException`, both when the print system is registered and when it is created.
- **The principal** is logged at Debug, and the token never is.
- **The messages:**
  - no ticket;
  - a password the realm refused;
  - an unknown principal, named;
  - an expired ticket;
  - any other failure, with its status and a hint about the KDC and the clock;
  - no GSSAPI library, naming the packages;
  - a 401 after a token was sent, naming CUPS's `<Location>` rule.
- **CI:** the Linux job installs `krb5-user`, runs `kinit` into a cache of its own, and sets `KRB5_CONFIG`, `KRB5CCNAME` and `LATIPRIMERE_TEST_KERBEROS_REALM` for the tests. `CONTRIBUTING.md` lists the variable and how to run the tests locally.

**The API review:** as sketched.
- `KerberosOptions` has one property, `ServicePrincipalName`. Its setter refuses a value without a service and a host either side of a `/`, as a mistake there would otherwise only show as `TargetUnknown` on every request.
- The principal is read when the print system is created, as the other options are.
- No other change: `IppNetworkOptions.Kerberos` and `PrinterKerberos` are KB-4's.

**Found:**
- **A job's owner is the whole principal,** `latiprimere@LATIPRIMERE.TEST`. A printer's queue of jobs filtered to the user's own ([ADR 0070](0070-a-printers-queue-of-jobs.md)) dropped every Kerberos job, as it compared the owner with `requesting-user-name`, `latiprimere`. With Kerberos on, an owner that is the user name followed by `@` and a realm now counts as the user's own too, ignoring case. `requesting-user-name` is unchanged: CUPS uses the authenticated user anyway.
- **Without the GSSAPI library,** only the first context in the process throws `TypeInitializationException`. Every later one answers `Unsupported`, with no exception. So on `Unsupported` the token maker checks whether `libgssapi_krb5.so.2` loads on Linux, and reports the library as missing if it doesn't. All five Kerberos tests then gave the message naming the packages, in an SDK container with the library removed.
- **The library is checked on each request, not when the print system is created,** as KB-1 proposed. A first token at creation would need a ticket and the KDC as the application starts. Failing each request, as an invalid `CUPS_SERVER` does, lets the catalog still offer other print systems' printers.
- **A token the server sends back isn't checked,** although the Decision said one would be. Mutual authentication isn't required, so anyone in the path could send no token at all. A check would add nothing, and would fail a job that had already printed.
- **The queue's `<Location>` covers every request to it,** not only printing. Without a token, even looking the queue up gets 401. That message still asks for a user name and password. KB-4 changes the hint for servers that ask for `negotiate`.
- **Making a token can't be cancelled.** `GetOutgoingBlob` is synchronous, and asks the KDC for a service ticket the first time for each server. After that the system's Kerberos keeps the ticket.

**Checked:**

| Check | Result |
|---|---|
| Unit tests: the principal and its checks, every status, the library missing, a fresh token each request, no Basic beside a token, none over plain HTTP where credentials are kept to TLS, the factory's TLS rules and checks, and the own-jobs filter | The IPP project's 3,064 and the CUPS project's 182 pass, over .NET 10 and 11 |
| The CUPS integration tests on Linux (.NET 11, Ubuntu in a container reaching the published ports, as an ordinary user) | 122 of 122 passed, none skipped. The six Kerberos tests print with a password and with the `kinit` ticket, list the user's own jobs, and are refused without a token, with an unknown principal, and with the wrong password |
| The same from Windows, over .NET 10 and 11 | 232 passed. The 12 Kerberos runs skipped, as Windows can't use a realm it hasn't joined |
| No `libgssapi_krb5` | The library's message, from the first token and from later ones |
| The workflow | `actionlint` passes |

**How the Linux tests were run, so the setup isn't mistaken for a fault:**
- **Through the published ports by IP address,** as CI does. In the container's own network, cupsd sees the tests as local, and asks local clients for no encryption, so the `Secure` tests failed. By a host name such as `host.docker.internal`, cupsd answered 400, as it accepts only an IP address, `localhost` or its own name in `Host`.
- **As an ordinary user.** As root, CUPS records a remote root's jobs as `remroot`, so the own-jobs filter found none.

**Not tried:** Windows and macOS against a real realm, an expired ticket, a clock out of step, and CI itself, until the branch is pushed.

**Left for KB-4 and KB-5:** direct IPP, the hint for servers that ask for `negotiate`, the CLI and demo options, the guides and the changelog.

## What building found (KB-4, 2026-12-24)

**Built:**
- **`IppNetworkOptions.Kerberos`,** shared, and **`PrinterKerberos`,** by printer URI and matched by host and port, as `PrinterCredentials` are.
- **Which printer gets what,** in this order:
  1. a printer in `PrinterKerberos` gets its own Kerberos, for its `PrinterCredentials` entry if it has one, otherwise for the shared `Credentials`, otherwise the process's identity. Neither password is ever sent to it as Basic;
  2. a printer in `PrinterCredentials` gets its password as Basic;
  3. any other printer gets the shared Kerberos, where a principal can be named for it;
  4. otherwise, the shared password as Basic, but only when shared Kerberos is off: with it on, the shared password is for tickets.

  Tokens, like passwords, go only over IPPS.
- **At creation,** a `PrinterKerberos` entry is refused with an `ArgumentException` when it isn't an absolute ipp or ipps URI, has a user name or password in it, or is an IP address or a `.local` name without a principal.
- **The hint for printers that say `negotiate`:**
  - With Kerberos off for the printer, it names `IppNetworkOptions.Kerberos`, or `PrinterKerberos`, in place of "HTTP Basic only".
  - With Kerberos on but kept from a plain address, it gives the printer's `ipps://` address.
  - The Windows route still says Latiprimere can't give it, and still falls back to the driver.
- **A server that asks only for Kerberos,** and isn't sent a token, is now told apart for CUPS over TCP too. The 401 from KB-3's queue lookup now says to set `CupsOptions.Kerberos`, not that a user name and password are needed. The handler reads the `WWW-Authenticate` header, which SharpIppNext throws away, and marks the refusal for the adapter. A challenge that offers Basic as well is left as it was.
- **A printer Kerberos is on for, refused over plain IPP,** gets a message of its own: Latiprimere sends a ticket only over an encrypted connection, so print to its `ipps://` address.
- **The scripted printer** can ask for `negotiate`. It answers 401 with `WWW-Authenticate: Negotiate` to a request without a token, and records each request's authentication scheme.
- **Three scenarios:**
  - `ipp.security.kerberos-not-on`: the option is named, and nothing is sent to authenticate;
  - `ipp.security.kerberos-not-sent-in-clear`: no token and no password over plain IPP, with a shared password set too;
  - `ipp.security.kerberos-over-ipps`: a token from the test realm with every request over IPPS, and the job completes. It needs the realm, so a new target need, `KerberosRealm`, keeps it to Linux and macOS with `LATIPRIMERE_TEST_KERBEROS_REALM` set.

  The first and last run in CI's Native AOT check, so the token is also made through GSSAPI from native code on Linux.
- **The API reference pages** are regenerated. KB-3 had left `CupsOptions.Kerberos` and `KerberosOptions` out of them, which CI's check would have caught.

**The API review:** as sketched, plus the docs.
- `PrinterKerberos` is a get-only dictionary, as `PrinterCredentials` is.
- `Credentials` say what happens to them with Kerberos on. `Kerberos` says which printers get a token, and why.

**Found:**
- **Shared Kerberos isn't refused at creation for printers it can't name,** although the Decision refused an IP address or a `.local` name without a principal. Direct IPP finds printers as it goes, and discovered ones are almost all at `.local` names or IP addresses. Refusing would make shared Kerberos unusable with discovery on, so it skips them instead, and they are refused as they would be without it. `PrinterKerberos` entries are still checked at creation, as the application named them.
- **A shared principal is kept to the printers in `PrinterUris`.** With `ServicePrincipalName` set, every token is for one server. A printer announced on the network could take one and use it once against that server. Without a fixed principal, each token is for the host the request goes to, and is no use to anyone else.
- **For the same reason, shared Kerberos doesn't narrow the system's trust in certificates,** as a shared password does ([ADR 0037](0037-ipps-and-authentication.md)). A printer at `evil.example.com` with a public certificate can take a password, but its token would be for `HTTP/evil.example.com`, which the realm doesn't have.
- **A printer in `PrinterKerberos` reports having no password,** wherever the code asks, so nothing can mistake it for a printer that wants one. This covers the adapter's messages and the Windows route's fallback.
- **`AsksForUnsupportedAuthentication` stays true for `negotiate`,** with a separate `AsksForKerberos` beside it. The Windows route uses the first to fall back to the driver, and it has no Kerberos to send.

**Checked:**

| Check | Result |
|---|---|
| IPP unit tests: which printer gets what, no password beside or in place of a token, none over plain IPP, the creation checks, the challenge told apart only when it asks for Kerberos alone, the adapter's messages and the printer's hints | 3,136 passed, over .NET 10 and 11; 38 skipped for the platform |
| CUPS unit tests, including the option named only over TCP | 186 passed |
| Windows and core unit tests, and the API reference tests | 1,324, 202 and 19 passed |
| The scripted printer's scenarios on Windows, .NET 11 | 93 passed, none failed. `kerberos-over-ipps` skipped for want of a realm, and the other 38 for want of printers |
| The three Kerberos scenarios and `password-over-ipps` on Linux, .NET 11, against the container's KDC, as an ordinary user | 4 of 4 passed. The token came from the realm with the configured password, without `kinit` |

**Not tried:**
- **Native AOT:** the two Kerberos scenarios in the AOT check, which needs clang. CI will run them.
- **A real printer that asks for Kerberos,** and Windows or macOS against a real realm.

**Left for KB-5:** the CLI and demo options, the guides, a CUPS harness scenario through the `Kerberos` queue, and the changelog.

## What building found (KB-5, 2026-12-24)

**Built:**
- **The CLI:** `LATIPRIMERE_KERBEROS`, as its other settings are environment variables. Set it to 1 for the process's ticket with principals named from each server's host, or to a principal for a server reached by IP address. It turns Kerberos on for CUPS and for network printers. A value that is neither is refused with the CLI's invalid-arguments exit code and a message saying what to set. The usage text explains it.
- **The demo:** **Sign in with Kerberos** and a principal, in both the CUPS and the network printer settings. The sign-in's user name and the session's password, if given, then get the ticket, as the library does. A principal that isn't one is shown beside its field, and a CUPS server at an address without one beside the section, as the demo shows other refusals. A principal per printer, `PrinterKerberos`, isn't offered in the demo.
- **The guides:**
  - "A server that asks for Kerberos" on the CUPS page, with the setup `cupsd` needs (KB-1);
  - "Kerberos" on the secure printers page;
  - three entries in errors and troubleshooting.

  Their code is in `Latiprimere.Examples`, which builds.
- **A CUPS scenario,** `cups.security.kerberos-queue`, through the container's `Kerberos` queue:
  - without Kerberos, the refusal names `CupsOptions.Kerberos`;
  - with it, the raw data arrives byte for byte;
  - the job is among the user's own.

  It joins the two direct IPP ones in CI's Native AOT check. On Linux, `tools/test-harness/run.sh` sets the realm up when it starts the container.
- **The changelog:** Kerberos under Added, with the samples. The `negotiate` hint and the Kerberos-only challenge are under Changed.

**Found:**
- **The CLI couldn't print to the container's CUPS with Kerberos.** The CLI had no way to trust a CUPS server's own certificate, and Kerberos turns TLS on. So against the container's self-signed certificate it stopped at the certificate. Fixed the same day (owner: "Add the setting"):
  - `LATIPRIMERE_CUPS_FINGERPRINTS` lists SHA-256 thumbprints, with or without colons, in either case. A listed certificate is trusted whatever name it carries, as `CUPS_SERVER` is often an IP address. The computer's own trust still holds without one.
  - A refused certificate's thumbprint is given with the variable to set, as `LATIPRIMERE_IPP_FINGERPRINTS` does for printers. A value that isn't a thumbprint exits with 64.
  - On Linux against the container, the thumbprint matched `openssl`'s and the job printed once it was listed. The scenario `samples.cli.cups-thumbprint` checks this. The CLI makes its token before the TLS handshake, so without a ticket it never reaches the certificate. The scenario therefore gets one with `kinit` into a cache of its own, and skips where `kinit` isn't installed.
- **A review of the branch** (owner: "Run a sweep…", then "Fix those findings") found four more, fixed the same day:
  - **Kerberos with `CUPS_SERVER` at an IP address or a `.local` name, and no principal, stopped the application.** The `ArgumentException` was thrown as the catalog was built, so the CLI crashed and listed no printers at all. Like an invalid `CUPS_SERVER`, it now fails each CUPS request, saying why, and the other print systems' printers are still listed. `CupsOptions.Server` is still refused when CUPS is registered.
  - **Kerberos and credentials together stopped the credentials going through the local socket,** where no token is sent. They go as Basic there again, as without Kerberos.
  - **A printer Kerberos was on for, but sent nothing, was told to set `IppNetworkOptions.Kerberos`.** That happened at an IP address or a `.local` name, or with a principal kept to `PrinterUris`. It's now told Kerberos is on, and to give the printer a `PrinterKerberos` entry with its principal, in the refusal and in the hint from `uri-authentication-supported`.
  - **The `ArgumentException` docs of `AddLatiprimereIpp` and `IppNetworkPrintSystemFactory.Create` left out `PrinterKerberos`.**
- **A password costs two round trips to the KDC with every request.** One run of `cups.security.kerberos-queue` made 6 AS and 6 TGS requests to the container's KDC, one pair for each IPP request; five CLI runs with a `kinit` ticket made one of each. .NET gets a new ticket from the password for each `NegotiateAuthentication`, and offers no way to keep it. On Active Directory each is also a sign-in event on the domain controller. The decision above is corrected, and `CupsOptions.Credentials`, `IppNetworkOptions.Credentials` and the guides recommend `kinit` or a keytab for services.
- **The smaller findings, fixed the same day** (owner: "Fix the smaller findings too"):
  - **The CLI's thumbprint hint** is given for a failure to open the encrypted connection only, and only once, so a later failure of another kind isn't given it. `list` gives it too, under "Skipped CUPS".
  - **Own jobs:** `name@REALM` counts as the user's only for that realm when the credentials' `Domain` names one. With the process's own ticket, the default realm can't be read, so any realm still counts. CUPS's own `my-jobs`, asked for first, keeps to the user's principal itself.
  - **The demo's two principal boxes** have an accessible name and help text. The page's other 30 boxes, which had none before Kerberos, are left for a change of their own.
  - **CI** retries each download of `krb5-user`, as the container's Dockerfile does.
  - **Direct IPP logs the shared principal** at Debug, as CUPS logs its server's.
  - **`IppPrintContext.AuthenticatesWithKerberos` is gone.** Own jobs go by `Security`, for the printer itself.
- **Left for the owner:** port 88 may not be free on a Mac, whose own KDC listens there, which would stop the test container starting. Not tried, as there's no Mac to hand.
- **A token that couldn't be made was reported at the request's address,** such as `https://…/printers/Kerberos`, where every other message names the `ipp://` address the caller gave. Fixed the same day (owner: "Fix the message"): `KerberosTokenException` keeps how to describe the failure, and `SharpIppClientAdapter` describes it at its own target. A unit test checks this, and on Linux the CLI's "no Kerberos ticket" message now gives `ipp://`. Without the variable, the CLI gets the new message, naming `CupsOptions.Kerberos`, which a CLI user can't set. The usage text says which variable sets it.

**Checked:**

| Check | Result |
|---|---|
| The whole solution, in Release | Builds, with no warnings |
| Demo unit tests, including Kerberos for CUPS and network printers, a bad principal, and a CUPS server by address without one | 370 passed |
| Examples, API reference | 28 and 19 passed; the reference pages are unchanged by KB-5 |
| The scripted printer's and CUPS scenarios on Windows, .NET 11 | 93 passed, none failed; the two that need the realm skipped |
| `cups.security.kerberos-queue` on Linux, .NET 11, against the container, as an ordinary user | Passed, its five checks |
| The CLI on Linux with `LATIPRIMERE_KERBEROS`, and with a bad value | Reads it, and refuses the bad value. Printing stopped at the container's certificate, as above |

**Not tried:**
- Native AOT for the three Kerberos scenarios, and CI, until the branch is pushed.
- The demo's new settings in its window. Only the view model and the setup were tested.
- Windows or macOS against a real domain, and a real printer that asks for Kerberos.

**Item 8 is built.** It waits only on the owner's review, on being merged, and on a check against a real domain whenever one is available.

## What CI found (2026-12-25)

**.NET 10 on Linux reports an unknown principal differently.** The first CI run on Ubuntu failed one test, `GivenUnknownPrincipalWhenPrintedToKerberosQueueThenThrowsPrintAuthenticationExceptionNamingIt`, on .NET 10 only. The spike and every Linux run before had been on .NET 11, which answers `TargetUnknown` for a principal the realm doesn't have. .NET 10 answers another status, most likely `GenericFailure`: CI's message is cut off before it. So the error is the general "No Kerberos token could be made" one, not "no service principal".

`NegotiateAuthentication` doesn't give the reason underneath, so an unknown principal can't be told apart from other failures on .NET 10. Instead:
- The general message names the principal, as it already did, and now asks first to check that the realm has it.
- The integration test checks that the principal is named, on either runtime, rather than for the `TargetUnknown` wording. A unit test checks the new hint.
- The errors and troubleshooting guide says so.
