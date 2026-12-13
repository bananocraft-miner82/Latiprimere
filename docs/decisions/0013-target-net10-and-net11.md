# 0013: Target .NET 10 and .NET 11

- Status: Accepted
- Date: 2026-11-12
- Supersedes: the target-framework part of [ADR 0002](0002-target-framework-and-interop.md). Its interop decisions (`LibraryImport`, AOT and trim compatibility, platform guards) still stand.

## Context

ADR 0002 chose `net8.0;net10.0`, so applications on .NET 8 could use Latiprimere. On 2026-11-10, .NET 8 and .NET 9 reached end of support, and .NET 11 has been released. A library tested on a runtime that gets no security fixes helps few applications that matter. Options were to keep `net8.0;net10.0`, to target `net10.0` only, or to target `net10.0;net11.0`.

## Decision

Owner decision 2026-11-12:

- **Every project multi-targets `net10.0;net11.0`**, the two supported runtimes.
- **`global.json` pins the .NET 11 SDK** (`11.0.101` since the amendment below, rolling forward to the latest feature band), which builds both targets.
- **CI installs the .NET 10 runtime as well**, to run the `net10.0` tests.
- **The API floor is .NET 10.** Code may use anything .NET 10 has, such as `System.Threading.Lock`, which ADR 0002 had to avoid. Use a .NET 11-only API only where it is clearly better, behind `#if NET11_0_OR_GREATER` with a .NET 10 fallback, and test both builds.
- **`LangVersion` stays at 14.0**, the C# version both targets fully support.

## Consequences

- Applications on .NET 8 or 9 can't use Latiprimere. Both runtimes are out of support.
- **Testing on both runtimes catches real differences.** The first run on .NET 11 found one: `Math.Round(104.77499999999999, 2)` gives 104.78 on .NET 10 and 104.77 on .NET 11. Converting an envelope size from inches therefore gave different millimetres on each. Paper sizes are now converted in `decimal`, which gives exactly 104.775 and rounds the same everywhere.
- Contributors need the .NET 11 SDK, and the .NET 10 runtime to run the `net10.0` tests.
- **Review when .NET 12, the next LTS, ships:** probably moving to `net10.0;net12.0`.

## Amendment, 2026-12-13: the SDK's patch version

Decided (owner: "Yes, I've installed it so proceed"), from a security report that System.Text.Json 11.0.0 in the samples is affected by CVE-2026-128145 and CVE-2026-136570, both denials of service. No project references the System.Text.Json package: on `net10.0` and `net11.0` it is part of the runtime, and NuGet prunes it from the package graph, so updating the package changes nothing. Where the affected code really ships is in the Demo and Designer builds, compiled ahead of time for `net10.0`: they embed the runtime the SDK bundles, which for SDK 11.0.100 is 10.0.15 (and 11.0.0 for `net11.0`).

- **`global.json` pins SDK `11.0.101`,** which bundles runtimes 10.0.16 and 11.0.1, so those builds include the fixed System.Text.Json. CI installs exactly the pinned version, so this is also how a future runtime fix reaches them: move the pin to the SDK patch that bundles it.
- Contributors need SDK 11.0.101 or a later 11.0 SDK.
- Framework-dependent applications use the runtime installed where they run, so keeping it patched is theirs to do (SECURITY.md).
