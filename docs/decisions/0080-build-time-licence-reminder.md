# 0080: A licence reminder at build time, with NuSeal

- Status: Accepted
- Date: 2026-12-12

## Context

Owner, 2026-12-12: "I'd also like to consider looking at a little more improvement around licensing and enforcement. I saw the project below which looked interesting. It also has a facility that could help with defaulting the community licences in part." The project is [NuSeal](https://github.com/fiseni/NuSeal). After reviewing it, the owner asked for this ADR ("Yes, write the ADR").

**Today, licensing is honour-based.** The website's proposal decided it ("Honour-based to start. The signed key is proof of purchase only; the package doesn't check it", question 2 of `docs/proposal.md` in the website repository). Its README says the same. The Commercial Licence's key, `LATIPRIMERE1.<payload>.<signature>`, is signed with Ed25519 and emailed at each purchase and renewal, and nothing reads it. Nothing in a build tells a developer that Latiprimere has a licence at all.

**The licences now in force** (signed off by ICT Recht, 2026-12-11):
- **Community Licence 1.1, section 1:** anyone who meets one of conditions 1a to 1e uses Latiprimere free. For 1a and 1e, "using the Software confirms that you meet it", and the copyright holder may ask for confirmation, then evidence or a check by an accountant.
- **1e no longer covers wrappers, libraries and SDKs.** People who build on a library or SDK that includes Latiprimere need a condition of their own, or a Commercial Licence. COMMERCIAL.md and change 2 of the terms say the same for buyers who ship Latiprimere in an SDK.
- **Change 12 of COMMERCIAL-TERMS.md:** after a Commercial Licence ends, the buyer may still build and ship security updates to the copies it shipped while licensed, until the end of that line's support period.
- **Both licences let users modify Latiprimere,** and its source is public.

**What NuSeal is** (version 0.8.0, released 2026-12-11; MIT, "Copyright (c) 2026 Fati Iseni"; started August 2025; two contributors):
- **A package's author adds NuSeal** with `PrivateAssets="all"`, and names an RSA public key and a product name. When the package is packed, NuSeal generates a validator assembly with a name unique to the package, packs it into the package's `tools` folder, and adds `.props` and `.targets` files that run it. The published package doesn't depend on NuSeal.
- **When a consumer's project builds,** before anything compiles, the validator looks for a licence: an environment variable named after the product (`LatiprimereLicense`), then a file `Latiprimere.lic` in the project's folder or any folder above it, or in the build output's.
- **A licence is an RS256 JSON Web Token** with `product`, `sub`, `client`, `edition`, `nbf`, `exp` and an optional `grace_period_days`. It's checked offline against the public key. Expiry is checked against today's date, not against when a version was released.
- **No valid licence** gives NUSEAL101 (none found), NUSEAL102 (not valid) or NUSEAL103 (expired): errors by default, or warnings in `Warning` mode. An expired licence within its grace period gives warning NUSEAL104. The author can add a "banner", text shown under the message.
- **"Allowed licences"** is the facility the owner saw: the author lists licence names, and a consumer that sets a property named after the product to one of them, such as `<LatiprimereLicense>Community</LatiprimereLicense>`, skips the check.
- **Scope:** `Direct` checks projects that reference the package itself. `Transitive` packs the files to `buildTransitive` too, and checks only executable projects (`Exe`, `WinExe`) and `packages.config` projects, however deep the package is in their dependencies.

**Every Latiprimere package depends on `Latiprimere.Abstractions`,** directly or through another. `Latiprimere.Documents.Generators` isn't a package of its own; `Latiprimere.Documents` carries it.

**None of this can stop someone determined not to pay.** A user can declare `Community`, remove the targets, or build from source, all of which the licences allow technically. The licence and its checks by request stay the enforcement. What a build-time check can do is make the licence visible, at the moment of use, to the many who never read it.

## Decision

Owner, 2026-12-12, with ICT Recht's answers (D7): "Proceed with recommendations": D1 to D10 as proposed.

**D1. Latiprimere reminds, it doesn't block.** Packages check for a licence when an application that uses them builds, and report a warning when none is found. They never fail a build. This replaces "the package doesn't check it" from the website's proposal. Honour stays the basis: a warning anyone can silence is a reminder, not protection.
- *Alternative not taken:* errors (`Error` mode), the stricter choice. It would break every preview user's build on upgrading, fail the first build after `dotnet add package` for people evaluating Latiprimere (1d), and fail the security-update builds change 12 allows. Most users are free, and an error would cost goodwill for little gain.
- *Alternative not taken:* staying honour-based, with no check. Nothing would tell the organisations that need a licence that they do.

**D2. One check, in `Latiprimere.Abstractions`, for every executable.** NuSeal is added to `Latiprimere.Abstractions` only, with the product name `Latiprimere` and `Transitive` scope.
- **Every package depends on it,** so every application using any part of Latiprimere is checked, once, whichever packages it uses.
- **Only executables are checked.** A class library built on Latiprimere isn't checked, but each application built on it is: the company's own, or another company's built on its SDK. That's where 1e's change and change 2 put the need for a licence.
- *Alternative not taken:* `Direct` scope on each package. It would check class libraries as well, give one warning per package, and miss applications built on someone else's SDK.

**D3. Community users declare it.** `Community` is the one allowed licence. A project covered by the Community Licence adds:

```xml
<PropertyGroup>
  <LatiprimereLicense>Community</LatiprimereLicense>
</PropertyGroup>
```

It can go in the project or in a `Directory.Build.props`, so one line covers a solution.
- **It makes the confirmation in section 1 explicit:** the project says, in its own files, which licence it uses Latiprimere under. For open-source projects (1c), it's public.
- **One name, not one per condition.** The licence doesn't ask users to say which condition they meet, and a choice between `Community-1a` and `Community-1e` would invite questions the check can't answer.

**D4. The message.** The banner, under NuSeal's own message, says:

> Latiprimere is free under its Community Licence for individuals, smaller organisations, non-profits, education, open-source projects, evaluation and development. If that covers you, add `<LatiprimereLicense>Community</LatiprimereLicense>` to your project.
> Otherwise you need a Commercial Licence: https://latiprimere.com/licensing/

NuSeal reports each line of the banner as a warning of its own, so it's kept to two lines.

For an expired licence, NuSeal's message says it expired. A lapsed buyer building security updates under change 12 sees the warning and may carry on; the docs say so (D9).

**D5. Commercial Licences come with a licence file.** The website issues `Latiprimere.lic` with each licence and each renewal, beside the existing key. It's emailed, and shown on the page after paying and in `/account/`.
- **An RS256 token,** signed with a new RSA key pair (3072 bits). The private key is a Worker secret. The public key is in this repository, as `src/Latiprimere.Abstractions/Licensing/latiprimere-licence.pem`, and goes into each package as NuSeal requires. The Worker signs with WebCrypto (RSASSA-PKCS1-v1_5, SHA-256), so it needs no NuSeal code.
- **Claims:** `product` `Latiprimere`, `edition` `Commercial`, `sub` the Paddle subscription ID, `client` the licence ID, `licensee` the business's name, `iss` `Prodigy Software Solutions`, `aud` `NuSeal`, `nbf` the start of the paid year, `exp` its end, and `grace_period_days` 30, matching the 30 days to pay a failed renewal (change 7).
- **The Ed25519 key stays** as proof of purchase, as now. Whether the licence file replaces it later is left open.
- **The sandbox uses its own RSA key pair,** as for the Ed25519 keys, so sandbox licences never pass against the published packages.
- *Alternative not taken:* checking the existing Ed25519 key with our own validator. That would mean writing and maintaining the MSBuild task, the search for the file and the CI variable that NuSeal already has, for one key format.

**D6. Our own builds.** The repository's projects use project references, so NuSeal's files don't reach them. Builds that use the packed packages (packaged mode in the test harness, with or without Native AOT) set `LatiprimereLicense` to `Community`, as the copyright holder's own use. The Native AOT check (`tools/aot-check`) and the demo use project references, so they need nothing.
- **Builds that treat warnings as errors:** building checks whether NuSeal's warnings become errors under `TreatWarningsAsErrors`, `MSBuildTreatWarningsAsErrors` or `-warnaserror`. If they do, the guide tells users to declare their licence or to add the codes to `MSBuildWarningsNotAsErrors`, and the changelog says so.

**D7. After a Commercial Licence ends.** Warnings only (D1) means a lapsed buyer's security-update builds still succeed, as change 12 allows. ICT Recht's answers (owner, 2026-12-12):
- **A warning in those builds is fine,** as the buyer is then licensed only for security updates. Lapsed buyers get no licence file for them.
- **The Commercial terms mention the check,** in a short new change for the owner to review: the licence file, the warning, and that the warning changes no one's rights.
- **NuSeal's notice goes in `THIRD-PARTY-NOTICES.txt`,** as D8 has it.

**D8. Notices, pinning and the supply chain.**
- **`THIRD-PARTY-NOTICES.txt`** in every package gains NuSeal, under MIT, as the generated validator is NuSeal's code.
- **NuSeal is pinned** to an exact version in `Directory.Packages.props`. It's before 1.0, so each upgrade is reviewed as a change of its own.
- **The validator runs on users' build machines,** so it's in the packages' SBOM as a component. Its source is NuSeal's tagged release, which building records.

**D9. Docs and pages.**
- **Installation guide:** a "Your licence" section, with the declaration, where the licence file goes, the CI variable, and what the warning means.
- **`src/PACKAGE-README.md`, the README and the website's licensing page:** the declaration, in a sentence each.
- **COMMERCIAL.md:** "What it gives you" mentions the licence file.
- **The website:** issues and shows the licence file (D5), and its README's "Licensing is honour-based, so the package never checks them" changes to describe the reminder.

**D10. When.** On `feature/build-time-licence-reminder`, which the owner created, in a preview release first, so it's seen on real projects before 1.0. Commercial Licences go on sale from 1.0, so licence files are issued from the start of sales.

### What it touches

- **New:** the public key; NuSeal's package reference and settings in `Latiprimere.Abstractions`; the installation guide's section; the website's licence file signing, and its keys.
- **Changed:** COMMERCIAL-TERMS.md, with a new change (D7); `THIRD-PARTY-NOTICES.txt`; `Directory.Packages.props`; the packaged-mode and Native AOT checks; `src/PACKAGE-README.md`; the README; COMMERCIAL.md; the changelog; progress.md; the website's `/buy/success/`, `/account/`, emails, licensing page, README and proposal.
- **Unchanged:** the Community Licence; the packages' public API; anything at run time.

## Consequences

- **Every application built with Latiprimere shows a warning** until its project declares `Community` or finds a licence file. For most users, that's one line, once.
- **Organisations that need a Commercial Licence see so in their build,** with where to get one, including those building on someone else's SDK.
- **Nothing is enforced.** The warning can be silenced by declaring `Community` whether or not it applies, or by removing the targets. A false declaration is the same breach of the licence as using it unlicensed is today, and the checks in section 1 of the Community Licence and change 2 still apply.
- **Buyers manage a file:** they keep it out of source control, put it in CI as a secret, and replace it each year, with 30 days' grace.
- **Nothing runs at run time and nothing is sent anywhere.** The check is offline and at build time only, so "Nothing sent to us" in COMMERCIAL.md stays true.
- **A new build-time component from a young project.** NuSeal's generated validator is in our packages, so a released version keeps working whatever happens to NuSeal; upgrades are reviewed one at a time.
- **The website signs two things per licence,** the Ed25519 key and the RSA licence file, with four private keys across production and the sandbox.

## What building found

Built on 2026-12-12, on `feature/build-time-licence-reminder`. Each point was tried against packages packed from the branch, in a console application outside the repository.

- **The package:** `Latiprimere.Abstractions` gains `tools/NuSeal_<id>.dll` (25 KB) and `.props` and `.targets` in `build/` and `buildTransitive/`. Its `.nuspec` gains no dependency, and package validation passes. The `.props` holds the public key and the banner; the `.targets` runs before `BeforeBuild`, only for `Exe`, `WinExe` and `packages.config` projects, and skips the check when `LatiprimereLicense` is `Community`. CI's pack step now fails if the validator or the targets are missing.
- **The results, for an application that references only `Latiprimere`:**

  | The application has                                   | The build gives                                 |
  | ----------------------------------------------------- | ----------------------------------------------- |
  | Nothing                                               | NUSEAL101, with the banner                      |
  | `<LatiprimereLicense>Community</LatiprimereLicense>`  | Nothing, also from `Directory.Build.props`      |
  | The environment variable `LatiprimereLicense=Community` | Nothing: MSBuild reads it as the property      |
  | A valid `Latiprimere.lic`, or its text in the variable | Nothing                                         |
  | A licence file that ended 10 days ago                 | NUSEAL104, within the grace period              |
  | A licence file that ended 40 days ago                 | NUSEAL103, with the banner                      |

  A class library that references `Latiprimere` gives nothing, as D2 intends. The licence files were signed by the website's `signLicenceFile` with the production key, and checked by the packed validator, so the two agree on the format.
- **Warnings as errors (D6):** the compiler's `TreatWarningsAsErrors` leaves NuSeal's warnings as warnings. `MSBuildTreatWarningsAsErrors` and `-warnaserror` turn them into errors and fail the build. `MSBuildWarningsNotAsErrors` with the three codes, or declaring a licence, lets it pass. The installation guide and the changelog say so.
- **The banner:** NuSeal reports each line of it as a warning of its own, so the first version, wrapped over four lines, gave four. It's now two (D4), so a missing licence gives three warnings: NuSeal's message and the banner's two lines.
- **Our own builds:** `dotnet build` of the solution in Release gives no warnings. The test harness's packaged mode, on Windows, passes with `Community` declared in `tests/Directory.Build.props`, and gives no NuSeal warning.
- **The SBOM:** CycloneDX lists NuSeal with scope `excluded`, as it does every build-time package. `tools/releasing/generate-sboms.sh` now marks it `required`, as its validator ships in every package's dependency closure (D8). NuSeal's source is its `v0.8.0` release on GitHub.
- **The website (D5):** `src/lib/licence-file.ts` signs the file, a new D1 migration (`0004_licence_files.sql`) stores it with the licence, and each purchase and renewal replaces it. The email carries it, and `/buy/success/` and `/account/` download it. Previews and production share one Worker and its secrets, so the sandbox's key has a name of its own, `LICENCE_FILE_SANDBOX_KEY`, as the Paddle secrets do: a sandbox purchase never gets a file signed with production's key. The Ed25519 licence key had the same gap, so, at the owner's request ("Yes, split it"), its sandbox key moved to `LICENCE_SIGNING_SANDBOX_KEY` too. The key pairs were generated into the repository's git-ignored `private/licence-keys/`.
