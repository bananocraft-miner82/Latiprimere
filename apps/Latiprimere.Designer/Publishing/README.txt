LATIPRIMERE DESIGNER

A desktop app to design documents and templates for Latiprimere: lay out the pages, place a model's values where they
go, see them filled with sample data, save the template as .lpdt, export it as PDF and print it. It is built from
Latiprimere's main branch, and is a preview.

More, and the source: https://github.com/bananocraft-miner82/Latiprimere/tree/main/apps/Latiprimere.Designer

STARTING IT

Windows   Run Latiprimere.Designer.exe. The build isn't signed, so SmartScreen may stop it: choose "More info", then
          "Run anyway".

macOS     Open "Latiprimere Designer.app". The build isn't notarised, so macOS stops it the first time: open System
          Settings, Privacy & Security, and choose "Open Anyway" beside its name; or, in Terminal, run
          xattr -dr com.apple.quarantine "Latiprimere Designer.app"

Linux     Run ./Latiprimere.Designer from this folder. It needs an X11 or XWayland display, fontconfig and ICU, which
          most desktops have; on Debian and Ubuntu: libfontconfig1, libice6, libsm6, libx11-6 and libicu (any version).
          CUPS lists the printers it manages.

Nothing to install: each build carries the .NET runtime, built in with Native AOT. A template file given on the command
line opens at start.

PRINTING

Print... lists the printers Latiprimere finds: on Windows those Windows knows, on Linux and macOS those CUPS manages,
and printers on the network that announce themselves. It shows a preview, and the settings each printer has. Export as
PDF... writes the document as it is shown: filled with the sample data, or with its placeholders.

LICENCES

Latiprimere Designer is under Latiprimere's licence, in LICENSE.txt. Its icon is Latiprimere's logo, which may be used
only to refer to Latiprimere. The components it is built with, and their licences, are in THIRD-PARTY-NOTICES.txt.
