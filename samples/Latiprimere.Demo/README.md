# Latiprimere Demo

A desktop app that shows what Latiprimere does, on Windows, Linux and macOS: finding printers, their details, status and capabilities, printing documents and images, and following the jobs. It is built with [Avalonia](https://avaloniaui.net/) and uses Latiprimere's projects directly, so it always shows `main`. The design is in [ADR 0068](../../docs/decisions/0068-demo-app.md).

> **Status:** all seven work packages built. The Printers page: the printers by print system, with each one's details, status and capabilities, and a Print tab that prints documents, images, text and raw data with every option, and previews them, or prints them with the print dialog of `Latiprimere.Dialogs.Avalonia`; its raw samples, a ZPL label and an ESC/POS receipt, are built with `Latiprimere.Documents.Commands` and shown as text; and its documents, a packing slip from a template, an invoice, a shipping label, a receipt on a roll and a thank-you note in Greek, Russian and Chinese in embedded fonts, are laid out with `Latiprimere.Documents`, as is any `.lpdt` template opened, filled from the sample order or a JSON file, with its placeholders listed. Each can be sent as PDF, or as ZPL labels or an ESC/POS receipt, with `Latiprimere.Documents.Rendering`. The Jobs page: the jobs printed, followed as they print and cancelled, jobs found by their IDs, a printer's whole queue listed, and the last 20 found again when the demo restarts. The Settings page: every option of every print system, checked by the library and applied by building the print systems again; a printer's self-signed certificate can be trusted, and a password given, from the error that asks for it. The Designer page: Latiprimere's visual designer, opening the sample documents or a template file, and handing what's designed to a printer's Print tab to preview and print. The Scan page: scanners on the network or added by address, scanning from the glass or the feeder to one PDF, shown page by page, to save or hand to a printer's Print tab ([ADR 0091](../../docs/decisions/0091-scanning-fax-and-cloud-printing.md)); or with the scan dialog of `Latiprimere.Scanning.Dialogs.Avalonia`, which puts several scans in one PDF, and crops, straightens and brightens their pages. The Diagnostics page: Latiprimere's logs, traces and metrics, and a health check for each printer. And ready-built copies for Windows, Linux and macOS, from CI.

## Run it

```bash
dotnet run --project samples/Latiprimere.Demo
```

It needs the .NET 10 SDK or later. On Linux it needs an X11 or XWayland display, and CUPS for the printers it manages.

## Ready-built copies

CI builds the demo for six targets with Native AOT, so each carries the .NET runtime and needs nothing installed: `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64` and `osx-arm64`. They are built from `main` by the [Demo app workflow](../../.github/workflows/demo.yml), and kept for 7 days as each run's artifacts, which need a GitHub sign-in to download: open the latest run on `main` in the repository's Actions tab, and choose the one for your platform under Artifacts. A maintainer can start the workflow by hand to build them again. They aren't attached to releases.

GitHub gives each as a zip holding the build's own archive:

| Platform | The archive | To start it |
|---|---|---|
| Windows | `Latiprimere.Demo-<version>-win-<arch>.zip` | Unzip it and run `Latiprimere.Demo.exe`. The build isn't signed, so SmartScreen may stop it: choose "More info", then "Run anyway". |
| macOS | `Latiprimere.Demo-<version>-osx-<arch>.zip`, holding `Latiprimere Demo.app` | Unzip it and open the app. It is signed ad hoc but not notarised, so macOS stops it the first time: open System Settings, Privacy & Security, and choose "Open Anyway" beside its name; or run `xattr -dr com.apple.quarantine "Latiprimere Demo.app"`. |
| Linux | `Latiprimere.Demo-<version>-linux-<arch>.tar.gz` | Unpack it with `tar -xzf` and run `./Latiprimere.Demo`. It needs an X11 or XWayland display, fontconfig and ICU, which most desktops have; on Debian and Ubuntu, `libfontconfig1`, `libice6`, `libsm6`, `libx11-6` and `libicu`. |

Each carries a short readme, Latiprimere's licence, the demo's own licence as `LICENSE-DEMO.txt`, and `THIRD-PARTY-NOTICES.txt`, with the licences of the components it is built with ([Publishing/THIRD-PARTY-NOTICES.txt](Publishing/THIRD-PARTY-NOTICES.txt)).

### Publish one yourself

```bash
bash tools/demo-publishing/publish-demo.sh linux-x64 --startup-check
```

It publishes with Native AOT for the target given, fails on any trimming or AOT warning, checks that every native library in the build is named in the third-party notices, and packs the archive into `out/demo`, as CI does. Native AOT builds for the operating system it runs on, so each operating system publishes its own targets, and needs its native toolchain: Visual Studio's C++ tools on Windows, clang and zlib on Linux, Xcode on macOS. A plain `dotnet publish samples/Latiprimere.Demo -f net10.0 -r <rid>` gives the same files, unpacked.

`--startup-check` then starts the build with `--startup-check`, which runs the demo with its settings in a temporary folder, opens each page in turn, and exits with 0, or with 1 and the reason. It checks what only a published build can get wrong, such as a native library that doesn't load.

## Without a printer

Start the virtual printers ([tools/virtual-printers](../../tools/virtual-printers/README.md)):

```bash
docker compose -f tools/virtual-printers/compose.yaml up -d --build --wait
```

On Linux and macOS, their CUPS queues appear through CUPS. On Windows, name the container's CUPS server, `localhost:631`, on the Settings page. On any platform, their `ippeveprinter` can be added with "Add a printer…" on the Printers page, as `ipp://localhost:8631/ipp/print`.

## Where it keeps its settings

| Platform | Folder |
|---|---|
| Windows | `%APPDATA%\Latiprimere.Demo` |
| Linux | `~/.config/Latiprimere.Demo` |
| macOS | `~/Library/Application Support/Latiprimere.Demo` |

The settings are in `settings.json`, with the user names, printer and scanner addresses and certificate fingerprints given on the Settings and Scan pages and in the prompts; what was scanned last is beside it, in `scanned.pdf`, until the demo closes; network printers' remembered addresses are beside it, in `ipp-addresses.json`, and the blocks saved on the Designer page, in a `Blocks` folder. A file the demo can't read is renamed `settings.json.bad`, and the defaults are used. Passwords are never saved: the demo asks for them when they're needed and forgets them when it closes. The Jobs page keeps the last 20 jobs' printer and job IDs there, with what was printed and when, to look them up again; never the documents. "Clear finished" forgets the jobs it clears.

## Avalonia's telemetry

Every Avalonia package brings Avalonia's build-time telemetry, which sends Avalonia details of each build. The demo's projects keep it out of the build ([samples/Directory.Build.props](../Directory.Build.props)), so building the demo sends nothing. The demo itself, as it runs, sends nothing either.

## Licence

The demo's code is under the [MIT No Attribution licence](LICENSE), as are all the samples: copy any of it into your own application, without conditions. It uses Latiprimere's packages, which are under [Latiprimere's own licence](../../LICENSE), not this one. A ready-built copy holds both. The logo in `Assets` is Latiprimere's, and isn't covered. The fonts the demo carries, from [samples/Fonts](../Fonts/README.md), are under the SIL Open Font License, in the ready-built copy's third-party notices.
