# Latiprimere

A cross-platform printing library for .NET: discover printers, read their capabilities, submit jobs and track them to completion, with the same code on Windows, Linux and macOS.

> **Status:** preview. Version 11.0.16-preview is on [NuGet](https://www.nuget.org/packages/Latiprimere) for evaluation. The API may still change before 1.0, so it isn't ready for production use yet.
 
## Goals

- One API for printer discovery, capabilities, job submission, status and cancellation.
- Headless first: works in console apps, services, containers and web backends.
- No UI framework dependency in the core.
- Scanning too, from network scanners, in packages of its own.
- Printing from the cloud to an office's printers, without a VPN, in packages of its own.
- An optional print dialog for Avalonia apps, in a package of its own.
- IPP-first, using native platform APIs rather than command-line tools.
- Trimming and Native AOT compatible.

## Quick start

Install the catalog and the print systems for your platforms:

```bash
dotnet add package Latiprimere --prerelease
dotnet add package Latiprimere.Cups --prerelease               # Linux and macOS
dotnet add package Latiprimere.Windows --prerelease            # Windows
dotnet add package Latiprimere.Rendering.Pdfium --prerelease   # PDFs on Windows
dotnet add package Microsoft.Extensions.DependencyInjection
```

Then print a PDF on the default printer and follow the job:

```csharp
using Latiprimere;
using Microsoft.Extensions.DependencyInjection;

ServiceCollection services = new ServiceCollection();

services.AddLatiprimere();
services.AddLatiprimereCups();     // Linux and macOS
services.AddLatiprimereWindows();  // Windows
services.AddLatiprimerePdfium();   // PDFs on Windows

using ServiceProvider provider = services.BuildServiceProvider();
IPrinterCatalog catalog = provider.GetRequiredService<IPrinterCatalog>();

IPrinter printer = await catalog.GetDefaultPrinterAsync() ?? throw new InvalidOperationException("No default printer.");

using FileStream document = File.OpenRead("invoice.pdf");
IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default);

await foreach (PrintJobStatus status in job.WatchStatusAsync())
{
	Console.WriteLine($"Job {job.Id}: {status.State}");
}
```

A print system that can't work on the machine, such as the Windows spooler on Linux, is left out, so the same code runs everywhere.

## More examples

**A label in ZPL**, sent unchanged to a Zebra label printer:

```csharp
string zpl = $"""
	^XA
	^CF0,40
	^FO50,50^FDOrder {orderNumber}^FS
	^FO50,110^BY3^BCN,100,Y,N,N^FD{orderNumber}^FS
	^XZ
	""";

using MemoryStream data = new MemoryStream(Encoding.ASCII.GetBytes(zpl));
IPrintJob job = await printer.SubmitAsync(PrintContent.FromRaw(data), PrintOptions.Default);
```

**A network printer by address**, printed to directly over IPP, with the `Latiprimere.Ipp` package:

```csharp
services.AddLatiprimereIpp(options => options.PrinterUris.Add(new Uri("ipp://192.168.20.15/ipp/print")));

// Later, through the catalog
IPrinter printer = await catalog.GetPrinterAsync("ipp:ipp://192.168.20.15/ipp/print");
```

**Two double-sided copies, cancelled if not finished within a minute:**

```csharp
PrintOptions options = new PrintOptions { Copies = 2, Duplex = DuplexMode.LongEdge };
IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));

try
{
	await foreach (PrintJobStatus status in job.WatchStatusAsync(timeout.Token))
	{
		Console.WriteLine(status.State);
	}
}
catch (OperationCanceledException) when (timeout.IsCancellationRequested)
{
	await job.CancelAsync();
}
```

## Documentation

- **[Developer documentation](https://latiprimere.com/docs/)**: installation, guides and the print systems, from easy to advanced. The pages are in [docs/site/](docs/site/).
- **[Examples](samples/Latiprimere.Examples/)**: every example from the documentation, as a program built with every change. Run one with `dotnet run --project samples/Latiprimere.Examples -f net10.0 -- list`.
- **[Demo app](samples/Latiprimere.Demo/)**: every feature in one desktop app, on Windows, Linux and macOS. Run it with `dotnet run --project samples/Latiprimere.Demo`, or take a ready-built copy from CI, as its README says.
- **[Latiprimere Designer](apps/Latiprimere.Designer/)**: design document templates by eye, on Windows, Linux and macOS, and print them. Run it with `dotnet run --project apps/Latiprimere.Designer`, or take a ready-built copy from CI, as its README says.
- **[Project documents](docs/README.md)**: the feasibility research, project plan, decision records and progress log.

## Security

Report a vulnerability privately, as the [security policy](SECURITY.md) describes, not in a public issue. The policy also says which versions get security updates, and for how long. Each package carries a software bill of materials. How Latiprimere meets the EU Cyber Resilience Act is in [docs/cyber-resilience-act.md](docs/cyber-resilience-act.md).

## Licence

Latiprimere is free under the [Community Licence](LICENSE) for:
- individuals and organisations with annual revenue under US$1 million;
- non-profits and education;
- open-source projects;
- evaluation and development;
- use through someone else's product.

Larger organisations using it in production need a [Commercial Licence](COMMERCIAL.md).

When an application that uses Latiprimere is built without a licence file or a declaration that the Community Licence covers it, the build shows a warning as a reminder. If you're covered, add `<LatiprimereLicense>Community</LatiprimereLicense>` to your project. See [Your licence](https://latiprimere.com/docs/getting-started/installation/#your-licence) and [ADR 0080](docs/decisions/0080-build-time-licence-reminder.md).

The samples in [samples/](samples/), the examples, the CLI sample and the demo app, are under the [MIT No Attribution licence](samples/LICENSE), so their code can be copied into any application without conditions, as can the code in the website's guides. They use Latiprimere's packages, which stay under Latiprimere's licence. The demo's logo, Latiprimere's, isn't covered.

The licences of the packages Latiprimere depends on, such as PDFium and SharpIppNext, are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt), which each package carries too.

Contributors sign the [Contributor Licence Agreement](CLA.md).
