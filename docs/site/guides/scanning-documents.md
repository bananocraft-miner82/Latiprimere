---
title: Scanning documents
description: Find scanners on the network, and scan from the glass or the feeder to one PDF or a file for each page, without a driver, on Windows, Linux and macOS.
sidebar:
  order: 16
---

Many printers scan too, and many of those speak eSCL over the network, so no driver is needed. `Latiprimere.Scanning` finds scanners and scans from them, and `Latiprimere.Scanning.Escl` speaks eSCL. They are apart from printing: an application that only scans needs neither the printer catalog nor a print system. For an Avalonia app, there is [a scan dialog](/docs/guides/scan-dialog-in-avalonia/) that does all of this.

```sh
dotnet add package Latiprimere.Scanning --prerelease
dotnet add package Latiprimere.Scanning.Escl --prerelease
```

## Set it up

Register the scanner catalog, then eSCL. Scanners on the network are found by themselves; give the address of one that isn't, such as one on another subnet:

```csharp
services.AddLatiprimereScanning();                                              // The scanner catalog
services.AddLatiprimereEscl(options => options.ScannerUris.Add(scannerUri));    // Scanners on the network
```

The address is often `http://<the scanner>/eSCL`. Some scanners use another port, such as 8080.

## Find a scanner

`IScannerCatalog` lists scanners as `IPrinterCatalog` lists printers:

```csharp
foreach (ScannerInfo info in await catalog.GetScannersAsync(cancellationToken))
{
	IScanner scanner = await catalog.GetScannerAsync(info.Id, cancellationToken);
	ScannerCapabilities capabilities = await scanner.GetCapabilitiesAsync(cancellationToken);

	Console.WriteLine($"{info.Id}  {info.Name}");
	Console.WriteLine(capabilities.Feeder is ScanSourceCapabilities feeder
		? $"  Feeder: {string.Join(", ", feeder.Resolutions)} dpi, both sides: {capabilities.SupportsDuplex}"
		: "  No feeder");
}
```

`Flatbed`, `Feeder` and `FeederDuplex` each say what the scanner does from there, as a feeder often has fewer resolutions than the glass. Each is `null` if the scanner hasn't got it. `GetStatusAsync` says whether the scanner is idle, busy or stopped, and whether there is paper in its feeder.

## Scan to one PDF

```csharp
ScanOptions options = new ScanOptions
{
	ColorMode  = ScanColorMode.Grayscale,
	Resolution = 300,
	MediaSize  = MediaSize.A4    // Without it, some scanners make every page as long as the longest sheet they take
};

await using IScanJob job = await scanner.StartScanAsync(options, cancellationToken);
await using FileStream output = File.Create(path);

try
{
	await job.SaveAsPdfAsync(output, cancellationToken);

	return true;
}
catch (ScanException exception) when (exception.Reason == ScanFailureReason.FeederJam && output.Length > 0)
{
	Console.WriteLine($"Paper jam: {path} has the pages before it. {exception.Message}");

	return false;
}
```

- **Every option has a default.** The scan is from the feeder if there is paper in it, or else from the glass, at 300 dpi or the nearest the scanner has.
- **Give the paper's size when you scan from a feeder.** A scanner may not measure the sheet: without `MediaSize`, some make every page as long as the longest sheet they take, blank below the paper.
- **What the scanner can't do is refused before anything moves,** with a `NotSupportedException` that says what it can.
- **If the scan fails partway, the PDF has the pages before it,** and is whole. Then the failure is thrown.
- **The PDF can go to any stream,** a web response included, and one page at a time is held in memory.
- **Dispose the job.** If the scan hasn't ended, that stops the scanner.

The pages are pictures: there is no text in the PDF to search or copy.

## Several scans in one PDF

A scan from the glass is one page. To put several sheets in one PDF, add each scan to a `ScanPdfWriter`:

```csharp
ScanOptions options = new ScanOptions { Source = ScanSource.Flatbed, MediaSize = MediaSize.A4 };

await using FileStream output = File.Create(path);
await using ScanPdfWriter pdf = new ScanPdfWriter(output);

do
{
	await using IScanJob job = await scanner.StartScanAsync(options, cancellationToken);
	await pdf.AddAsync(job, cancellationToken);
}
while (hasAnother());

await pdf.CompleteAsync(cancellationToken);    // Without this, it isn't a whole PDF
```

- **Always call `CompleteAsync`.** Disposing the writer doesn't finish the PDF.
- **If a scan fails, the pages before it stay.** After a paper jam, scan the rest and add that, or complete the PDF as it is.
- **For a page you kept from before,** use `AddPageAsync`. It takes a JPEG, the resolution it was scanned at and how far to turn it. The image itself isn't changed, so it loses no quality.
- **Scan as JPEG,** which is the default. A PDF the scanner made itself can't be added.

## A file for each page

Pages come one at a time, as the scanner makes them. Read each one before asking for the next:

```csharp
await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, cancellationToken);

await foreach (ScannedDocument page in job.GetDocumentsAsync(cancellationToken))
{
	string path = Path.Combine(folder, $"page-{page.Number}.jpg");

	await using FileStream output = File.Create(path);
	await page.Content.CopyToAsync(output, cancellationToken);    // Before asking for the next page
	files.Add(path);
}
```

With `Format = ScanFormat.Pdf`, a scanner that can make a PDF itself sends that instead.

## Make a copier

Scan a page and print it. Nothing more is needed than [printing an image](/docs/guides/print-options-and-jobs/):

```csharp
ScanOptions options = new ScanOptions { Source = ScanSource.Flatbed, MediaSize = MediaSize.A4 };

await using IScanJob job = await scanner.StartScanAsync(options, cancellationToken);

await foreach (ScannedDocument page in job.GetDocumentsAsync(cancellationToken))
{
	// Whole before it is printed, so a scan that breaks off prints nothing
	using MemoryStream image = new MemoryStream();
	await page.Content.CopyToAsync(image, cancellationToken);
	image.Position = 0;

	return await printer.SubmitAsync(PrintContent.FromJpeg(image), new PrintOptions { JobName = "Copy", MediaSize = MediaSize.A4 }, cancellationToken);
}
```

For a stack of paper, save it as one PDF and print that with `PrintContent.FromPdf`.

## When a scan fails

Scanning has exceptions of its own, all of them a `ScanException`:

| Exception | What happened |
| --------- | ------------- |
| `ScannerUnreachableException` | The scanner is off, or can't be reached |
| `ScannerNotFoundException` | No scanner has that ID |
| `ScanCertificateException` | The scanner's certificate isn't trusted. `CertificateFingerprint` has the one to check and trust |
| `ScanAuthenticationException` | The scanner asks for a password, or refused the one given |
| `ScanSystemUnavailableException` | No scan system is registered, or none works here |
| `ScanException` | Anything else, with a `Reason` |

`Reason` tells apart what a person has to do something about:

| `ScanFailureReason` | What to do |
| ------------------- | ---------- |
| `ScannerBusy` | Wait, and try again. Some scanners stay busy for a few seconds after a page |
| `FeederEmpty` | Put paper in the feeder. Nothing was asked of the scanner |
| `FeederJam` | Clear the paper, and scan what is left |
| `ScannerStopped` | Look at the scanner's own screen: its cover may be open, or it may have a fault |
| `Canceled` | The scan was cancelled, here or at the scanner |
| `Unknown` | The message has what the scanner answered |

## Keep scans private

A scan is often confidential, and most scanners are reached over plain HTTP unless you say otherwise, where anyone on the network can read it. To prevent that, set `RequireEncryption`, and trust each scanner's own certificate by its SHA-256 fingerprint, with `ScannerCertificateFingerprints` for one scanner or `TrustedCertificateFingerprints` for any. Check the fingerprint against the one on the scanner's own web page first. Passwords are sent only over HTTPS.

`ScanOptions.MaxDocumentBytes`, 256 MiB unless you set it, limits what a scanner can send for one page.

## What isn't supported

- **Scanners without eSCL,** such as those connected by USB that need their maker's driver, TWAIN, WIA or SANE.
- **Scans started at the scanner's own panel.**
- **Reading the text in a scan** (OCR).
- **Part of a page away from the corner,** and resolutions that differ across and down.

The code on this page is in [ScanningDocuments.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.Examples/ScanningDocuments.cs).
