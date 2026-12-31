---
title: Installation
description: Choose the packages for your platforms, then set Latiprimere up with or without dependency injection.
sidebar:
  order: 1
---

Latiprimere is split into small packages: one that finds printers, and one for each print system. Every package targets .NET 10 and .NET 11, and works with trimming and Native AOT.

## Choose your packages

| Package                        | What it does                                                                        |
| ------------------------------ | ----------------------------------------------------------------------------------- |
| `Latiprimere`                  | The printer catalog, which finds printers across every print system. Always install it. |
| `Latiprimere.Cups`             | Prints through CUPS: on Linux and macOS, or with a CUPS server from any platform.   |
| `Latiprimere.Windows`          | Prints through the Windows print spooler.                                           |
| `Latiprimere.Rendering.Pdfium` | Lets the Windows spooler print PDFs, and renders PDFs for network printers that can't take them. |
| `Latiprimere.Ipp`              | Prints straight to network printers, without CUPS or the spooler, on any platform.  |
| `Latiprimere.HealthChecks`     | Optional: a health check that a printer is ready, for ASP.NET Core and worker services. See [Tracing, metrics and health checks](/docs/guides/tracing-metrics-and-health-checks/#health-checks). |
| `Latiprimere.Outbox` | Optional: jobs for a network printer that is off wait on disk and are sent when it is back, for hours if need be, in order and never printed twice. See [Jobs for printers that are off](/docs/guides/jobs-for-printers-that-are-off/). |
| `Latiprimere.Documents` | Optional: lays out documents such as packing slips, invoices and labels in code, with text, tables, images and barcodes, as PDF; and saves them as templates to fill from your data or JSON. See [Making documents](/docs/guides/making-documents/) and [Document templates](/docs/guides/document-templates/). |
| `Latiprimere.Documents.Designer` | Optional: the visual designer for document templates, as an Avalonia control to host in your own app. See [Designing documents](/docs/guides/designing-documents/). |
| `Latiprimere.Documents.Commands` | Optional: builds labels in ZPL and receipts in ESC/POS, with text, barcodes, QR codes and images, to print as raw data. See [Labels and receipts](/docs/guides/labels-and-receipts/). |
| `Latiprimere.Documents.Rendering` | Optional: makes the pages of a `Latiprimere.Documents` document into ZPL labels or an ESC/POS receipt, rendered in the printer's own dots, for label and receipt printers. Needs a renderer, such as `Latiprimere.Rendering.Pdfium`. See [Print a document on a label or receipt printer](/docs/guides/labels-and-receipts/#print-a-document-on-a-label-or-receipt-printer). |
| `Latiprimere.AppSocket` | Optional: prints raw data, such as ZPL or ESC/POS, to label and receipt printers on port 9100, with no print queue set up. See [Printers on port 9100](/docs/guides/printers-on-port-9100/). |
| `Latiprimere.Preview` | Optional: shows each page of a PDF, image or text as it would print, as pixels or PNG, for a web app, a service or a UI control, with no UI framework. Needs a renderer, such as `Latiprimere.Rendering.Pdfium`. See [Previewing a print](/docs/guides/previewing-a-print/). |
| `Latiprimere.Dialogs.Avalonia` | Optional: a print dialog for Avalonia apps, with a preview and each printer's settings, in English and Dutch. See [A print dialog in Avalonia](/docs/guides/print-dialog-in-avalonia/). |
| `Latiprimere.Scanning` | Optional: scans from the glass or the feeder of a scanner, to one PDF or a file for each page. Needs an adapter, such as `Latiprimere.Scanning.Escl`, but not the `Latiprimere` package. See [Scanning documents](/docs/guides/scanning-documents/). |
| `Latiprimere.Scanning.Escl` | Optional: finds network scanners that speak eSCL, as many printers that scan do, and scans from them without a driver, on any platform. |
| `Latiprimere.Scanning.Dialogs.Avalonia` | Optional: a scan dialog for Avalonia apps, in English and Dutch. The user scans as often as needed, turns, crops, straightens, deletes and reorders the pages, and your app gets them as JPEGs or one PDF. Needs an adapter, such as `Latiprimere.Scanning.Escl`. See [A scan dialog in Avalonia](/docs/guides/scan-dialog-in-avalonia/). |
| `Latiprimere.CloudPrinting.Server` | Optional: the cloud end of printing to an office a web app can't reach. Your ASP.NET Core app holds jobs, encrypted, until the office collects them. See [Printing to an office from the cloud](/docs/guides/cloud-printing/). |
| `Latiprimere.CloudPrinting.Proxy` | Optional: the office end. A service in the office collects jobs from the cloud end over HTTPS, prints them on the printers you share, and reports back. |

`Latiprimere.Abstractions`, with the interfaces and types, comes with them. Reference it on its own only from a library that should depend on the interfaces and nothing else.

Only previews are published so far, so add `--prerelease`:

```bash
dotnet add package Latiprimere --prerelease
dotnet add package Latiprimere.Cups --prerelease
dotnet add package Latiprimere.Windows --prerelease
dotnet add package Latiprimere.Rendering.Pdfium --prerelease
dotnet add package Latiprimere.Ipp --prerelease
```

You can install every print system, even for an app that runs on one platform. A print system that can't work on the machine, such as the Windows spooler on Linux, reports itself as unsupported, and the catalog leaves it out. So one build runs everywhere.

## Set up with dependency injection

Register the catalog with `AddLatiprimere()`, then each print system:

```csharp
ServiceCollection services = new ServiceCollection();

services.AddLatiprimere();         // The printer catalog
services.AddLatiprimereCups();     // Linux and macOS
services.AddLatiprimereWindows();  // Windows
services.AddLatiprimerePdfium();   // PDFs on Windows and for printers without PDF
services.AddLatiprimereIpp();      // Network printers, on every platform

using ServiceProvider provider = services.BuildServiceProvider();
IPrinterCatalog catalog = provider.GetRequiredService<IPrinterCatalog>();
```

In a console app, `ServiceCollection` comes from the `Microsoft.Extensions.DependencyInjection` package. ASP.NET Core and the .NET Generic Host already include it: call the same methods on `builder.Services`.

The catalog is registered once, as a singleton, so you can inject `IPrinterCatalog` wherever you need it.

Each print system's method takes optional settings, such as `AddLatiprimereCups(options => options.Server = "printserver:631")`. They are covered in [Network printers over IPP](/docs/print-systems/network-printers/) and [CUPS servers and the Windows spooler](/docs/print-systems/cups-and-windows/).

## Set up without dependency injection

Each print system has a factory, and you can create the catalog yourself:

```csharp
using IPrintSystem cups = CupsPrintSystemFactory.Create();
using IPrintSystem windows = WindowsPrintSystemFactory.Create(new PdfiumRasterizer());
using IPrintSystem network = IppNetworkPrintSystemFactory.Create();

PrinterCatalog catalog = new PrinterCatalog([cups, windows, network]);

IReadOnlyList<PrinterInfo> printers = await catalog.GetPrintersAsync();

foreach (PrinterInfo printer in printers)
{
	Console.WriteLine($"{printer.Name}  ({printer.Id})");
}
```

- **Dispose the print systems** when you've finished with them, as the `using` statements do. They hold connections. The catalog never disposes them.
- **Pass a PDF rasteriser to the Windows factory** to print PDFs. Without one, the Windows spooler can print raw data only. `IppNetworkPrintSystemFactory.Create(new PdfiumRasterizer(), options, loggerFactory)` takes one too, for network printers that can't take PDF. CUPS renders for itself, but `CupsPrintSystemFactory.Create(options, new PdfiumRasterizer(), loggerFactory)` uses it to print [several documents in one job](/docs/guides/print-options-and-jobs/#several-documents-in-one-job).
- **Each factory takes the same settings** as its `Add…` method, for example `CupsPrintSystemFactory.Create(new CupsOptions { Server = "printserver:631" })`. To log, pass an `ILoggerFactory` to the overload that takes one: see [Logging](/docs/guides/logging/#without-dependency-injection).

The code on this page is in [Installation.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.Examples/Installation.cs).

## Your licence

When you build an application that uses Latiprimere, the build looks for your licence. If it finds none, it shows a warning, `NUSEAL101`, saying which licence you need. The warning is a reminder only. It doesn't change what either licence allows, the build carries on, and nothing is sent anywhere: the check runs on the machine that builds.

- **If the [Community Licence](https://latiprimere.com/licensing/) covers you,** say so in your project file, or once for every project in `Directory.Build.props`:

  ```xml
  <PropertyGroup>
    <LatiprimereLicense>Community</LatiprimereLicense>
  </PropertyGroup>
  ```

  Setting the environment variable `LatiprimereLicense` to `Community` does the same, for example in CI.
- **With a Commercial Licence,** you get a licence file, `Latiprimere.lic`, for each year. Put it in your project's folder or any folder above it, such as your repository's root. In CI, set the environment variable `LatiprimereLicense` to the file's text, as a secret. Keep the file out of public source code: add `Latiprimere.lic` to your `.gitignore`. You can download it again from [your account](https://latiprimere.com/account/).
- **When the licence file's year ends,** the build warns with `NUSEAL104` for 30 days, then with `NUSEAL103`. Each renewal comes with a new file: put it in place of the old one.

Only applications are checked: executables, and old-style projects that use `packages.config`. A class library that uses Latiprimere isn't, so it passes no warning to its own users, but an application built on it is checked, as it uses Latiprimere too.

If your build treats MSBuild's warnings as errors, with `-warnaserror` or `MSBuildTreatWarningsAsErrors`, the warning fails it. Declare your licence or add the licence file, as above, or exempt the warnings with `<MSBuildWarningsNotAsErrors>NUSEAL101;NUSEAL103;NUSEAL104</MSBuildWarningsNotAsErrors>`. The compiler's `TreatWarningsAsErrors` doesn't change them.

## Next

[Your first print job](/docs/getting-started/first-print-job/) puts this together into a complete program.
