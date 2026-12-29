---
title: Printing to an office from the cloud
description: Print from a web app in the cloud on printers in an office it can't reach, without a VPN or an open port, with a server in your ASP.NET Core app and a service in the office.
sidebar:
  order: 17
---

A web app in the cloud can't reach a printer in an office: the office's firewall lets nothing in, and shouldn't. Two packages turn it around. The office connects to the app, over HTTPS, and collects its jobs:

- **`Latiprimere.CloudPrinting.Server`** goes in your ASP.NET Core app. It holds jobs, encrypted, until their office collects them, and gives your app a printer to print to like any other.
- **`Latiprimere.CloudPrinting.Proxy`** goes in a service in the office. It shares the printers you name, prints what it collects, and reports back.

You run both ends, so documents pass through nobody else's service. Between them they speak the printing industry's own standard for this, IPP Shared Infrastructure Extensions, over HTTPS.

If the cloud already has a VPN into the office, you don't need this: print straight to the [network printers](/docs/print-systems/network-printers/).

:::caution
The server faces the internet, and is new. It has been tested against attacks by its authors, but hasn't had an independent security review, and hasn't been tried across the internet yet.
:::

## The cloud end

```sh
dotnet add package Latiprimere --prerelease
dotnet add package Latiprimere.CloudPrinting.Server --prerelease
```

Add the server and the offices' sign-in, then map the address offices connect to:

```csharp
builder.Services.AddLatiprimere();
builder.Services.AddLatiprimereCloudPrintServer(options => options.Directory = folder);    // Where jobs wait
builder.Services.AddLatiprimereCloudPrintOfficeSignIn<OfficeDirectory>();

WebApplication app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapLatiprimereCloudPrintOffices();    // At /ipp/print, unless you give another address
```

The app refuses to start if offices have no way to sign in, so the address is never open to anyone.

### Let offices in

Each office signs in with its name and a secret of its own. Make one with `CloudPrintSecret.Create()`: give `Secret` to the office, and keep only `Hash`. Your `ICloudPrintOfficeDirectory` looks the office up:

```csharp
public Task<CloudPrintOffice?> FindOfficeAsync(string officeId, CancellationToken cancellationToken)
{
	IConfigurationSection? found = Settings.Find(configuration.GetSection("Offices"), officeId);

	return Task.FromResult(found is null ? null : new CloudPrintOffice { SecretHashes = Settings.ReadList(found, "SecretHashes") });
}
```

An office can have two hashes while you replace its secret. To shut an office out, stop returning it.

If your app already signs its callers in, with access tokens for example, use that instead: leave out the sign-in, and give `MapLatiprimereCloudPrintOffices` your own authorisation policy. The office's name is read from the claim that `OfficeClaimType` names. The office end sends tokens with `AccessTokenProvider`.

### Print

A shared printer has an ID made of the office's name and the printer's name there, `cloud:amsterdam/invoices`. `CloudPrintServer.GetPrinterId` makes it. Everything else is as with any other printer: its capabilities are the office printer's own, and you follow a job as you would any other.

```csharp
IPrinter found = await catalog.GetPrinterAsync(CloudPrintServer.GetPrinterId(office, printer), cancellationToken);
IPrintJob job = await found.SubmitAsync(PrintContent.FromPdf(request.Body), new PrintOptions { JobName = "From the web app" }, cancellationToken);
```

`SubmitAsync` returns once the job is on disk in the cloud. It prints at once if the office is connected, and otherwise waits, for 24 hours unless you set `ExpireAfter`.

- **Decide who may use which printer.** The catalog lists every office's printers. If your app serves several customers, check that a user may use the printer they name, and show them only theirs.
- **Encode what an office says before showing it on a web page,** such as a printer's name or a job's message, as you would any text from outside.
- **A job can end without anyone knowing how.** If the office loses power while a job is being printed, its state is `Unknown` with `IsEndUnknown` set. It isn't printed again, as it may have printed: have someone look.
- **Some settings are refused:** a PIN, a document's password, holding a job and account details, as they would be kept on disk.

## The office end

```sh
dotnet add package Latiprimere --prerelease
dotnet add package Latiprimere.CloudPrinting.Proxy --prerelease
```

Add the print systems the office's printers are on, as in any app that prints, then share the printers:

```csharp
builder.Services.AddLatiprimere();
builder.Services.AddLatiprimereIpp();         // Network printers
builder.Services.AddLatiprimereWindows();     // Windows queues
builder.Services.AddLatiprimerePdfium();      // PDFs, for printers that can't take them

builder.Services.AddLatiprimereCloudPrintProxy(options =>
{
	options.Server    = new Uri("https://print.example.com/ipp/print");
	options.OfficeId  = "amsterdam";
	options.Secret    = secret;                                         // From where you keep secrets, not from code
	options.Directory = folder;                                         // Keep it between restarts
	options.Printers["invoices"] = "ipp:ipp://192.168.1.20/ipp/print";  // Its name in the cloud, and its ID here
});
```

The host starts and stops it. It only connects outwards, so nothing needs opening in the firewall. `CloudPrintProxy.GetPrinters()` tells whether each printer is connected, and why not.

- **Only the printers you name are shared.** The cloud isn't told their addresses or IDs.
- **Label and receipt printers need one more setting.** A document in a printer's own language, such as ZPL, can hold any command, including ones that change the printer's settings. So raw documents are taken only for printers whose names are in `RawPrinters`:

  ```csharp
  options.Printers["labels"] = labelPrinterId;
  options.RawPrinters.Add("labels");
  ```

  A CUPS queue without a driver, a raw queue, passes on anything it gets unread. So it takes nothing from the cloud, not even a PDF, unless you add it to `RawPrinters`.

- **A printer that is off** gets its jobs when it is back, for 24 hours unless you set `RetryFor`.
- **A certificate of your own** can be trusted by its SHA-256 fingerprint, with `TrustedCertificateFingerprints`.

## Print from other programs

The app can also take jobs from other programs: a separate print service, CUPS, or anything else that prints with IPP. It is off until you turn it on:

```csharp
builder.Services.AddLatiprimereCloudPrintClientSignIn<ClientDirectory>();

app.MapLatiprimereCloudPrintClients();    // At /ipp/cloud, unless you give another address
```

Your `ICloudPrintClientDirectory` returns each client's secret hashes and the printers it may use: `amsterdam/invoices` for one, or `amsterdam` for all of an office's. A printer that isn't among them doesn't exist for that client, and it sees only its own jobs.

A printer's address is then `ipps://print.example.com:443/ipp/cloud/amsterdam/invoices`. Another Latiprimere app prints there like this:

```csharp
services.AddLatiprimereIpp(options =>
{
	options.PrinterUris.Add(new Uri("ipps://print.example.com:443/ipp/cloud/amsterdam/invoices"));
	options.Credentials = new NetworkCredential("shop", secret);
});
```

- **A client that sends a job again prints it twice.** If its connection drops just before the answer, it can't know that the job arrived. Latiprimere never sends a job again by itself.
- **CUPS** can't make a driver for these printers with `-m everywhere`, as it asks for their details without signing in. A queue without a driver prints PDFs. A self-signed certificate that changes stops such a queue.

## Before you go live

**In the cloud**

- **Keep the Data Protection keys.** Jobs on disk are encrypted with [ASP.NET Core's Data Protection](https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview). If the keys are lost, waiting jobs can't be read. A container loses them when it is replaced, unless you keep them somewhere lasting:

  ```csharp
  builder.Services.AddDataProtection().SetApplicationName("latiprimere-cloudprinting-web").PersistKeysToFileSystem(new DirectoryInfo(keys));
  ```

- **Behind a reverse proxy,** turn on [forwarded headers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer), or requests are refused as unencrypted. Allow large documents: nginx refuses anything over 1 MB until you raise `client_max_body_size`. The proxy must wait longer for an answer than `NotificationWait`, 30 seconds by default; nginx waits 60.
- **On several servers,** the folder of jobs isn't enough, as only one app can use it at a time. Implement `ICloudPrintStore` over your database or blob storage, add it with `AddLatiprimereCloudPrintServer<TStore>`, and share the Data Protection keys. A store must refuse a job for a printer that was just removed, or the job could print later on another printer of that name. The file store's [tests](https://github.com/bananocraft-miner82/Latiprimere/tree/main/tests/Latiprimere.CloudPrinting.Server.Tests/Storage) show what a store has to do.
- **After restoring a backup,** waiting jobs can take up to 5 minutes to be collected.

**In the office**

- **Run it under an account that can do little else.** It opens PDFs and pictures that come from outside.
- **Its folder holds documents unencrypted,** readable by the account it runs under and by administrators, until they have printed. Keep the folder between restarts, and never copy it to a second office end.
- **If someone takes over your cloud app,** they can print as much as they like on the shared printers, and read jobs as they come in. They can't reach other printers, files or addresses in the office. Share only what the app needs.

**Limits,** all of them options:

| What | Option | Default |
| ---- | ------ | ------- |
| Largest document | `MaxDocumentBytes`, at each end | 512 MB |
| An uncollected job expires after | `ExpireAfter` | 24 hours |
| A finished job can be asked about for | `KeepFinishedFor` | 7 days |
| Finished jobs kept for each printer, the latest ones | `MaxFinishedJobsPerPrinter` | 1,000 |
| An office's printers show as offline after | `OfflineAfter` | 2 minutes |
| Unfinished jobs and printers for each office | `MaxJobsPerOffice`, `MaxPrintersPerOffice` | 1,000 and 100 |
| Unfinished jobs, and documents being sent, for each client | `MaxJobsPerClient`, `MaxUploadsPerClient` | 500 and 20 |

A job's settings can take 64 KB in all, and one setting 1,023 bytes, which is IPP's own limit. A job over that is refused.

## Try it

Both ends are samples you can run on one computer, from a clone of the repository. Make a secret for the office and one for a client:

```sh
dotnet run --project samples/Latiprimere.CloudPrinting.Web -f net10.0 -- new-secret
dotnet run --project samples/Latiprimere.CloudPrinting.Web -f net10.0 -- new-secret
```

Put the two hashes in `samples/Latiprimere.CloudPrinting.Web/appsettings.json`, under the office `amsterdam` and the client `shop`. Then start the web app, unencrypted as it is only for this computer:

```sh
dotnet run --project samples/Latiprimere.CloudPrinting.Web -f net10.0 -- --urls http://localhost:5000 --CloudPrinting:AllowHttp true
```

In another terminal, find a printer's ID, keep the office's secret outside the settings file, and share the printer:

```sh
dotnet run --project samples/Latiprimere.CloudPrinting.Office -f net10.0 -- list
dotnet user-secrets --project samples/Latiprimere.CloudPrinting.Office set CloudPrinting:Secret <the office's secret>
dotnet run --project samples/Latiprimere.CloudPrinting.Office -f net10.0 -- --environment Development --CloudPrinting:Server http://localhost:5000/ipp/print --CloudPrinting:Printers:invoices "<printer-id>"
```

Then print a PDF through the web app:

```sh
curl -u "shop:<the client's secret>" -H "Content-Type: application/pdf" --data-binary @invoice.pdf http://localhost:5000/print/amsterdam/invoices
```

The office sample can also run as a Windows service, under systemd or in a container. For a container:

- `dotnet publish samples/Latiprimere.CloudPrinting.Office -f net10.0 -r linux-x64 -t:PublishContainer` makes the image, and the same command makes one of the web app.
- Keep its folder on a volume that the image's user can write to. A volume mounted at `/home/app` is one, with `CloudPrinting__Directory` set to `/home/app/jobs`. For the web app, put `DataProtectionKeys` there as well.
- Give printers' addresses in `NetworkPrinters`, as a container on its own network can't search the office's.

The code on this page is in [Latiprimere.CloudPrinting.Web](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.CloudPrinting.Web) and [Latiprimere.CloudPrinting.Office](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.CloudPrinting.Office).
