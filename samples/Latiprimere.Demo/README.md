# Latiprimere Demo

A desktop app that shows what Latiprimere does, on Windows, Linux and macOS: finding printers, their details, status and capabilities, printing documents and images, and following the jobs. It is built with [Avalonia](https://avaloniaui.net/) and uses Latiprimere's projects directly, so it always shows `main`. The design is in [ADR 0068](../../docs/decisions/0068-demo-app.md).

> **Status:** DA-5 of seven work packages. The Printers page is built: the printers by print system, with each one's details, status and capabilities, and a Print tab that prints documents, images, text and raw data with every option, and previews them. So is the Jobs page: the jobs printed, followed as they print and cancelled, jobs found by their IDs, and the last 20 found again when the demo restarts. So is the Settings page: every option of every print system, checked by the library and applied by building the print systems again. A printer's self-signed certificate can be trusted, and a password given, from the error that asks for it. Diagnostics come in DA-6.

## Run it

```bash
dotnet run --project samples/Latiprimere.Demo
```

It needs the .NET 10 SDK or later. On Linux it needs an X11 or XWayland display, and CUPS for the printers it manages.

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

The settings are in `settings.json`, with the user names, printer URIs and certificate fingerprints given on the Settings page and in the prompts; network printers' remembered addresses are beside it, in `ipp-addresses.json`. A file the demo can't read is renamed `settings.json.bad`, and the defaults are used. Passwords are never saved: the demo asks for them when they're needed and forgets them when it closes. The Jobs page keeps the last 20 jobs' printer and job IDs there, with what was printed and when, to look them up again; never the documents. "Clear finished" forgets the jobs it clears.

## Avalonia's telemetry

Every Avalonia package brings Avalonia's build-time telemetry, which sends Avalonia details of each build. The demo's projects keep it out of the build ([samples/Directory.Build.props](../Directory.Build.props)), so building the demo sends nothing. The demo itself, as it runs, sends nothing either.
