# Virtual printers

A Docker container running CUPS 2.4 (Debian Bookworm) with virtual printers, for developing and testing Latiprimere without paper. Everything is published on `127.0.0.1` only, except `ippeveprinter` when it runs [on the host network](#on-the-host-network). See [Security](#security).

## Start and stop

```bash
docker compose -f tools/virtual-printers/compose.yaml up -d --build --wait
docker compose -f tools/virtual-printers/compose.yaml down
```

`--wait` returns once the health check passes: the queues exist, CUPS-PDF is the default, and `ippeveprinter` answers. `docker logs latiprimere-cups` also shows `Latiprimere virtual printers ready: …` at that point.

Job output goes to `/output`, which is a Docker volume of its own (`latiprimere-output`, removed by `down -v`). To read it from the host, set `LATIPRIMERE_TEST_CUPS_OUTPUT` to a host directory before `up`, and it is mounted there instead.

### On the host network

On Linux, `compose.host-network.yaml` runs the container on the host's network instead of publishing ports, so the mDNS announcement of its `ippeveprinter` ("Virtual IPP Printer") reaches the host:

```bash
docker compose -f tools/virtual-printers/compose.yaml -f tools/virtual-printers/compose.host-network.yaml up -d --build --wait
```

CUPS then takes the host's port 631, so a host running its own CUPS can't use it, and the KDC takes port 88. Docker Desktop doesn't pass multicast through to Windows or macOS. The end-to-end harness's mDNS scenario uses it, in CI's `mdns` job and through `tools/test-harness/run.sh --host-network`.

In this mode CUPS and the KDC listen on the host's loopback interface only (`LATIPRIMERE_CUPS_LISTEN` and `LATIPRIMERE_KDC_LISTEN` in `compose.host-network.yaml`), but `ippeveprinter` listens on port 8631 of every interface, as the mDNS scenario must reach it at the address it announces. Anyone on your local network can then send it jobs, which it keeps in the container and never prints. Run it this way only on a network you trust, and stop it when the scenario is done.

## Security

This is a test fixture for development and CI, never deployed, and it isn't built to be exposed. Its `latiprimere` / `test-password` account is public, and so are its Kerberos realm's principal of the same name and password, its master password and its keytab, which every image has. CUPS allows anyone who reaches it to print and manage their own jobs. So:

- **Ports are published on `127.0.0.1` only,** the KDC's included, and on the host network CUPS and the KDC listen on loopback only (see above). CUPS also answers only requests naming `localhost`, an IP address or a `.local` name, so a web page can't reach it from your browser by pointing its own name at `127.0.0.1` (DNS rebinding).
- **The entrypoint starts as root,** as a print server's does, so the Dockerfile has no `USER`. `cupsd` needs root to bind port 631, to check the Secure queue's password against `/etc/shadow` through PAM, to read its keytab, and to run its filters and backends as `lp`, which it does itself; the system D-Bus needs it to start; and the KDC, MIT's `krb5kdc`, needs it to bind port 88 and read its database, and keeps it, as it has no account to drop to. Everything else drops it: D-Bus runs as `messagebus`, Avahi as `avahi` and `ippeveprinter` as its own `ippeve` account.
- **`compose.yaml` limits what root can do:** `no-new-privileges` stops any process gaining privileges, and every capability is dropped except `CHOWN`, `DAC_OVERRIDE`, `FOWNER`, `SETGID`, `SETUID`, `KILL` and `NET_BIND_SERVICE`, which cupsd and the daemons need to start and drop to their accounts.

Security scanners report "Docker container runs as default root user" for the Dockerfile. That is expected, for the reasons above.

## Integration tests

The integration tests in `tests/` run against this container when environment variables say where it is; see "Integration Tests and Real Printers" in [CONTRIBUTING.md](../../CONTRIBUTING.md). CI starts it on the Ubuntu runner. The macOS runner has no Docker, so it gets the same queues, except CUPS-PDF, Secure and Kerberos, on its own CUPS instead: see [macos-test-printers](../macos-test-printers/README.md).

## What's inside

| Queue | Device | Behaviour | Output |
|---|---|---|---|
| `CUPS-PDF` (default) | `cups-pdf:/` | Renders jobs to PDF | `/output/pdf/` |
| `Raw` | `capture:/` | Saves job data unchanged | `/output/Raw-<job-id>.prn` |
| `Paused` | `capture:/` | Disabled, so jobs stay pending until cancelled | — |
| `Secure` | `capture:/` | Printing needs user `latiprimere`, password `test-password`, over TLS (policy `authenticated`) | `/output/Secure-<job-id>.prn` |
| `Kerberos` | `capture:/` | Printing needs a Kerberos ticket for `latiprimere@LATIPRIMERE.TEST`, password `test-password`, sent with HTTP Negotiate (policy `kerberos`; see [Kerberos](#kerberos)) | `/output/Kerberos-<job-id>.prn` |
| `Virtual-IPP` | `ipp://localhost:8631/ipp/print` | Driverless IPP Everywhere queue in front of `ippeveprinter` (one-sided only) | `/var/spool/ippeve/` |

| Port | Service |
|---|---|
| 631 | CUPS scheduler |
| 8631 | `ippeveprinter`, for direct IPP testing: set `LATIPRIMERE_IPP_PRINTERS=ipp://localhost:8631/ipp/print` and print to `ipp:ipp://localhost:8631/ipp/print` |
| 88 | The KDC of the realm `LATIPRIMERE.TEST`, over TCP and UDP, for the Kerberos queue |

## Kerberos

The `Kerberos` queue is for Latiprimere's Kerberos authentication ([ADR 0086](../../docs/decisions/0086-kerberos-authentication.md)). The container is its own realm, `LATIPRIMERE.TEST`, made when the image is built:

- **The KDC** runs in the container, published on `127.0.0.1:88`.
- **The test principal** is `latiprimere@LATIPRIMERE.TEST`, with the password `test-password`, as the `Secure` queue's account.
- **cupsd's service principal** is `HTTP/cups.latiprimere.test`, in `/etc/krb5.keytab`. `cupsd.conf` names the server `cups.latiprimere.test` to match.

Kerberos needs the server's name, not its address, but CUPS is reached at `127.0.0.1:631`. So a client names the principal `HTTP/cups.latiprimere.test` itself, as Latiprimere's `KerberosOptions.ServicePrincipalName` does.

On Linux and macOS, point `KRB5_CONFIG` at [`krb5.client.conf`](krb5.client.conf), which finds the realm's KDC on `127.0.0.1:88`. A ticket cache of its own keeps your own tickets apart:

```bash
export KRB5_CONFIG=$PWD/tools/virtual-printers/krb5.client.conf KRB5CCNAME=FILE:/tmp/latiprimere-test-krb5cc
echo test-password | kinit latiprimere
klist
```

Windows uses its own Kerberos, which doesn't read that file and can't reach this realm without changing the machine's settings, so the Kerberos tests skip there.

If a ticket is refused with "Clock skew too great", the clock of Docker's virtual machine has fallen behind the host's, as it can after the host sleeps. Restart Docker.

## Using it with Latiprimere

From Windows (or any host), point the CUPS adapter at the container over TCP:

```bash
CUPS_SERVER=localhost:631 dotnet run --project samples/Latiprimere.Cli -f net10.0 -- list
CUPS_SERVER=localhost:631 dotnet run --project samples/Latiprimere.Cli -f net10.0 -- print cups:Raw some-file.txt --raw
```

To test the Unix-socket transport, publish the CLI for Linux and run it inside the container, where it finds `/run/cups/cups.sock` by itself:

```bash
dotnet publish samples/Latiprimere.Cli -f net10.0 -r linux-x64 --self-contained -c Release -o out/cli-linux
docker cp out/cli-linux latiprimere-cups:/opt/latiprimere
docker exec latiprimere-cups /opt/latiprimere/Latiprimere.Cli list
```

On Windows with Git Bash, set `MSYS_NO_PATHCONV=1` before `docker exec`/`docker cp` so container paths aren't rewritten.

Inspect results with, for example, `docker exec latiprimere-cups ls /output` or `docker exec latiprimere-cups ipptool -tv ipp://localhost/jobs/3 get-job-attributes.test`.

## Configuration notes

- `cupsd.conf` keeps the stock CUPS job policy, so authentication behaves like a default installation: only a job's owner, or a system user, may cancel, hold, release, restart or reprioritise it, or send it documents (`Require user @OWNER @SYSTEM`).
- Debian's `cups-daemon` 2.4.2-3+deb12u10, a security update for Bookworm, crashed when it checked that rule for a `requesting-user-name` with no account in the container. Latiprimere sends the host's user name, which never has one there, so cancelling a job took cupsd down, and every CUPS test after it failed. Until 2026-12-24 the default policy let anyone cancel, hold, release, restart or reprioritise a job, to work round it (ADR 0077). 2.4.2-3+deb12u11 doesn't crash, so the stock rule is back, and the Dockerfile stops the build for an older `cups-daemon` (ADR 0087). To check a version, in a container built from it, as a user who can't read CUPS's local root certificate (root signs in with it, which bypasses the rule):

  ```bash
  su -s /bin/sh nobody -c 'lp -h 127.0.0.1 -U nosuchuser -d Paused /etc/hostname'   # a job owned by a user with no account
  su -s /bin/sh nobody -c 'cancel -h 127.0.0.1 -U otheruser Paused-1'                # another such user: "Unauthorized"
  su -s /bin/sh nobody -c 'cancel -h 127.0.0.1 -U nosuchuser Paused-1'               # the owner: cancelled
  pidof cupsd                                                                        # prints nothing if cupsd crashed
  ```
- `patch-libcups.sh` patches two bytes of Debian's `libcups.so.2` (2.4.2-3+deb12u10, amd64) at build time. Without it cupsd occasionally (about once in eight runs of the CUPS integration tests) got stuck at 100% CPU, stopped accepting connections and left the tests to time out. The cause is a bug in libcups's GnuTLS code: it turns a TLS error into `errno` only if `errno` is still 0. When a signal interrupts cupsd during a TLS read (in practice `SIGCHLD`, as a CUPS-PDF job's filters exit while a TLS test is mid-request), `errno` stays at `EINTR`, cupsd retries, and every retry fails the same way without waiting. CUPS 2.4.17 fixed it by dropping that condition from `_httpTLSRead` and `_httpTLSWrite`; Bookworm's 2.4.2 and Trixie's 2.4.10 still have it, so the script removes the jump that skips the mapping in both, which has the same effect. It finds the two checks by their instructions, not at fixed offsets, so a Debian security update that rebuilds the same code is patched too: CI's cached layers can hold an older build than a fresh one. It patches only if it finds the sequence exactly twice. Otherwise the image build stops with a message saying how many it found. Then look at the new build's code (the script's comment shows the instructions), or drop the script if the update has the fix. On other architectures it does nothing but warn.
- The `Secure` queue uses an extra `authenticated` policy: printing needs a valid user (`AuthType Basic`, checked by PAM against the container's accounts) and `Encryption Required`, which stock CUPS applies to authenticated requests from other machines. Over plain HTTP, CUPS answers 426 before it asks for the password. TLS works on port 631 itself, with a self-signed certificate that CUPS creates when it first needs one, so it changes with every container. `latiprimere` / `test-password` is a throwaway account in a container published on `127.0.0.1` only. See [ADR 0020](../../docs/decisions/0020-cups-authentication.md).
- The `Kerberos` queue has a `<Location /printers/Kerberos>` with `AuthType Negotiate`, not only its policy. cupsd checks an `Authorization` header against the AuthType of the best-matching `<Location>`, or `DefaultAuthType`, before it reads the IPP request. With `AuthType Negotiate` only in a policy, every token is refused, with "Kerberos authentication is not enabled" in the log. A `<Location>` of its own keeps Basic for the rest, the `Secure` queue's included. It matches by prefix, so no other queue's name may begin with `Kerberos`. cupsd lets Kerberos through without TLS, despite the policy's `Encryption Required`. See ADR 0086's "What the spike found".
- CUPS's own `lp` can't be used to try the `Kerberos` queue from inside the container. libcups doesn't use Kerberos over a connection to the same machine, and so sends no ticket. Use `kinit` there to check the realm, and print from the host as the integration tests do.
- `ServerAlias localhost` is needed because requests arrive through Docker's network from a non-local address while naming `localhost`; CUPS otherwise rejects them with HTTP 400 (DNS-rebinding protection). It isn't `*`, which turns that check off for every name, so a web page could point its own name at `127.0.0.1` and use CUPS from your browser. IP addresses and `.local` names are accepted anyway.
- The `capture` backend exists because CUPS writes nothing for raw jobs on a `file:` device: with no filters to run, the output file is never opened. Its device URI names the output folder: `capture:/` means `/output`. It reads its standard input as it is, never by the name `/dev/stdin`: for a job of several documents cupsd gives the backend a pipe that `lp` can't open again by name, and the job was held when it tried (ADR 0087).
- The backend sets umask 022, so its files are readable by everyone. CUPS runs backends as `lp` with umask 077, and on a Linux host, where permissions on the bind mount are real, the tests (running as the host user) couldn't read the files. Docker Desktop on Windows ignores those permissions, which hid this until the first Ubuntu CI run.
- D-Bus and Avahi are included because `ippeveprinter` in CUPS 2.4 refuses to start without DNS-SD. It announces itself through Avahi as `Virtual IPP Printer`, which is visible from the host only when the container runs on the host's network (`compose.host-network.yaml`, Linux only), as the end-to-end harness's mDNS scenario does in CI. Don't pass it `-r off`: that turns the announcement off entirely, not just its subtype.
- `ippeveprinter` runs with `-c /bin/true`, so each job completes as soon as it arrives. Without a print command it pretends to print for a random 5–15 s per job, and it takes one job at a time, answering others with `server-error-busy`. With the test processes for both target frameworks printing to it, plus the Virtual-IPP queue, jobs queued for most of a minute.
- Ports are published on IPv4 only. `localhost` resolves to IPv6 first, so each new connection to it waits 250 ms before Latiprimere tries IPv4 (Happy Eyeballs; it was about 2 s on Windows before that), and tests use `127.0.0.1`.
- `tools/test-documents/` holds the test PDFs (see its README); `three-pages.pdf` was generated in this container with `cupsfilter`.
