LATIPRIMERE DEMO

A desktop app that shows what Latiprimere does: finding printers, their details, status and capabilities, printing
documents and images, and following the jobs. It is a sample, built from Latiprimere's main branch, not a product.

More, and the source: https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Demo

STARTING IT

Windows   Run Latiprimere.Demo.exe. The build isn't signed, so SmartScreen may stop it: choose "More info", then
          "Run anyway".

macOS     Open "Latiprimere Demo.app". The build isn't notarised, so macOS stops it the first time: open System
          Settings, Privacy & Security, and choose "Open Anyway" beside its name; or, in Terminal, run
          xattr -dr com.apple.quarantine "Latiprimere Demo.app"

Linux     Run ./Latiprimere.Demo from this folder. It needs an X11 or XWayland display, fontconfig and ICU, which most
          desktops have; on Debian and Ubuntu: libfontconfig1, libice6, libsm6, libx11-6 and libicu (any version).
          CUPS lists the printers it manages.

Nothing to install: each build carries the .NET runtime, built in with Native AOT.

WHERE IT KEEPS ITS SETTINGS

Windows   %APPDATA%\Latiprimere.Demo
macOS     ~/Library/Application Support/Latiprimere.Demo
Linux     ~/.config/Latiprimere.Demo

Passwords are never saved: the demo asks for them when they're needed and forgets them when it closes.

LICENCES

Latiprimere's licence is in LICENSE.txt. The components the demo is built with, and their licences, are in
THIRD-PARTY-NOTICES.txt.
