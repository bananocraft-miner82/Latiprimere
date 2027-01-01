# Latiprimere Designer

A desktop app for designing Latiprimere's document templates by eye, on Windows, Linux and macOS. It shows the pages as they print, places a model's properties on them as placeholders, and shows them filled with sample data. It saves templates as `.lpdt` files, exports them as PDF, and prints them to any printer Latiprimere finds. It's the `Latiprimere.Documents.Designer` control in a window of its own, built with [Avalonia](https://avaloniaui.net/). The design is in [ADR 0081](../../docs/decisions/0081-visual-document-designer.md), and how to use it in the [Designing documents](../../docs/site/guides/designing-documents.md) guide.

Unlike the samples, the app is under Latiprimere's licence, [LICENSE](../../LICENSE), not MIT No Attribution.

## Run it

```bash
dotnet run --project apps/Latiprimere.Designer
```

It needs the .NET 10 SDK or later. On Linux it needs an X11 or XWayland display, and CUPS for the printers it manages. A template's path given after `--` opens at start.

## Ready-built copies

CI builds the app for six targets with Native AOT, so each carries the .NET runtime and needs nothing installed: `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64` and `osx-arm64`. They are built from `main` by the [Designer app workflow](../../.github/workflows/designer.yml), and kept for 7 days as each run's artifacts, which need a GitHub sign-in to download: open the latest run on `main` in the repository's Actions tab, and choose the one for your platform under Artifacts. A maintainer can start the workflow by hand to build them again. They aren't attached to releases.

GitHub gives each as a zip holding the build's own archive:

| Platform | The archive | To start it |
|---|---|---|
| Windows | `Latiprimere.Designer-<version>-win-<arch>.zip` | Unzip it and run `Latiprimere.Designer.exe`. The build isn't signed, so SmartScreen may stop it: choose "More info", then "Run anyway". |
| macOS | `Latiprimere.Designer-<version>-osx-<arch>.zip`, holding `Latiprimere Designer.app` | Unzip it and open the app. It is signed ad hoc but not notarised, so macOS stops it the first time: open System Settings, Privacy & Security, and choose "Open Anyway" beside its name; or run `xattr -dr com.apple.quarantine "Latiprimere Designer.app"`. |
| Linux | `Latiprimere.Designer-<version>-linux-<arch>.tar.gz` | Unpack it with `tar -xzf` and run `./Latiprimere.Designer`. It needs an X11 or XWayland display, fontconfig and ICU, which most desktops have; on Debian and Ubuntu, `libfontconfig1`, `libice6`, `libsm6`, `libx11-6` and `libicu`. |

Each carries a short readme, Latiprimere's licence, and `THIRD-PARTY-NOTICES.txt`, with the licences of the components it is built with ([Publishing/THIRD-PARTY-NOTICES.txt](Publishing/THIRD-PARTY-NOTICES.txt)).

### Publish one yourself

```bash
bash tools/designer-publishing/publish-designer.sh linux-x64 --startup-check
```

It publishes with Native AOT for the target given, fails on any trimming or AOT warning, checks that every native library in the build is named in the third-party notices, and packs the archive into `out/designer`, as CI does. Native AOT builds for the operating system it runs on, so each operating system publishes its own targets, and needs its native toolchain: Visual Studio's C++ tools on Windows, clang and zlib on Linux, Xcode on macOS.

`--startup-check` then starts the build with `--startup-check`. The app opens a template with placeholders and a repeated table, shows it filled, opens each example that New offers, writes the first as PDF filled and designed, draws a page with PDFium, and opens the print dialog and closes it. It exits with 0, or with 1 and the reason. It checks what only a published build can get wrong, such as a native library that doesn't load.

## The examples New offers

New offers a blank page, an invoice, a packing slip and a shipping label. The examples are made in C#, in [StarterTemplates.cs](../../samples/Latiprimere.Examples/StarterTemplates.cs), and the app carries what that writes to [Templates](../../samples/Latiprimere.Examples/Templates): each one's template, its model's description, sample data and a picture. After changing one, write them again:

```bash
dotnet run --project samples/Latiprimere.Examples -- save-starters samples/Latiprimere.Examples/Templates
```

The samples' tests fail when the files kept aren't what the code makes.

## Models and sample data

The app runs without your code, so it learns your model from a description your build writes. Set `<LatiprimereWriteDocumentModels>true</LatiprimereWriteDocumentModels>` in the project with your `DocumentModelContext`, and open the `.lpdm` file it writes with File, Open model description…. Open a JSON object shaped like your model with File, Open sample data…, to see the pages filled with it. [Designing documents](../../docs/site/guides/designing-documents.md#describe-your-model-for-the-designer) says more.

## Printing

File, Print… lists every printer Latiprimere finds: on Windows those Windows knows, on Linux and macOS those CUPS manages, and network printers that announce themselves over IPP. It opens [Latiprimere's print dialog](../../docs/decisions/0096-print-dialog-for-avalonia.md), with a preview and the settings the printer has, and chooses the size the template was designed on where the printer has it. Without a printer, the [virtual printers](../../tools/virtual-printers/README.md) appear through CUPS on Linux and macOS.

The dialog remembers the printer and what was chosen until the app closes. The app saves no print settings, and no passwords.

## Settings

The app remembers whether the toolbox shows icons only, in `settings.txt` in a `Latiprimere Designer` folder: in `%APPDATA%` on Windows, `~/.config` on Linux and `~/Library/Application Support` on macOS. Delete the file to go back to the defaults. The start-up check neither reads nor writes it.

The blocks you save are beside it, in a `Blocks` folder, each as an `.lpdt` file. [Your own blocks](../../docs/site/guides/designing-documents.md#your-own-blocks) says how to share them.

## Avalonia's telemetry

Avalonia's packages include a build task, Avalonia.BuildServices, that sends telemetry about each build to Avalonia. The app's projects reference it without its build assets, in [apps/Directory.Build.props](../Directory.Build.props), so no build of the app sends it.
