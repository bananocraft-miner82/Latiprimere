# 0075: The MIT No Attribution licence for the samples

- Status: Accepted
- Date: 2026-12-08

## Context

Everything in the repository is under the split licence ([ADR 0015](0015-split-licence.md)), the samples included, as nothing says otherwise. So a developer who copies the Examples sample's invoice printer into their application, or starts from the demo app, takes code under the Community Licence, with its conditions, when all they wanted was a starting point.

Owner, 2026-12-08: "Can the demo and examples folders be given an MIT licence so that these can be used more freely, while keeping the current split licence applying to the rest?"

What exists:
- **`samples/` holds five projects:** `Latiprimere.Cli`, `Latiprimere.Demo`, `Latiprimere.Demo.Tests`, `Latiprimere.Examples` and `Latiprimere.Examples.Tests`, with a `Directory.Build.props` setting `IsPackable` to false. None is published as a package.
- **The samples reference Latiprimere's projects,** not its packages; copied out, they reference the packages instead. They are of no use without Latiprimere, which stays under the split licence.
- **The website's guides show the Examples sample's code,** copied into the pages by hand ([docs/README.md](../README.md)). They link to the sample's files on GitHub.
- **The demo's builds** are one Native AOT executable each, the demo's code and Latiprimere's compiled together, with native libraries beside it ([ADR 0068](0068-demo-app.md)). Each carries `LICENSE.txt` (Latiprimere's licence), `THIRD-PARTY-NOTICES.txt` and `README.txt`. They are CI artifacts only, not attached to releases, until a question on the owner's private list is answered.
- **The demo's logo,** `Assets/latiprimere.ico` and `latiprimere.png`, is Latiprimere's: the PNG is the same file as the packages' icon, `src/icon.png`.
- **The root `LICENSE`** calls Latiprimere "the Software" and says nothing about samples. Every package carries it, and published versions keep their text ([ADR 0021](0021-licence-text-before-first-package.md)).
- **The owner can relicense the samples.** The git history has no author but the owner and bots, and the CLA lets the owner license contributions "under any terms the Owner chooses", naming "any open-source or commercial licence in the future" ([CLA.md](../../CLA.md), section 2).

## Decision

Owner, 2026-12-08: "Accept, use MIT-0": D1 to D7 as recommended in the draft, with the MIT No Attribution licence (MIT-0, SPDX `MIT-0`) in place of MIT throughout. The draft had MIT, with MIT-0 as the alternative for D6.

**D1. The whole `samples/` folder is under MIT-0.** All five projects and `Directory.Build.props`, not only the demo and the Examples sample.
- **One rule is easier to state and to keep:** "everything in `samples/` is MIT-0, apart from the logo", with nothing to check file by file.
- **The CLI sample is example code as much as the others,** a command-line tool built on the public API. It isn't packed as a tool, so nothing published changes.
- **The two test projects show how to test code that prints,** with Latiprimere's fakes. Under the split licence, a developer copying `InvoicePrinter` from the Examples could use it freely but not its tests.
- *Alternative not taken:* the demo and the Examples only, leaving the CLI sample and the test projects under the split licence.

**D2. Latiprimere itself is unchanged.** MIT-0 covers the samples' own code only, and every file that says so says that Latiprimere's packages, which the samples need, stay under Latiprimere's licence. The wording, in the README, the demo's README (the only sample with one) and the licence files of D3:

> The code in this folder is under the MIT No Attribution licence (LICENSE). It uses Latiprimere's packages, which are under Latiprimere's own licence, not this one: see https://github.com/bananocraft-miner82/Latiprimere/blob/main/LICENSE

- **No implied licence:** a sample free to copy that can't run without Latiprimere mustn't read as a free Latiprimere. Copying the invoice printer into a commercial application is free; running it still needs a condition of the Community Licence, or a Commercial Licence.
- **`tests/Latiprimere.Testing`,** the fakes the sample tests use, stays under the split licence. It is part of the repository's own tests, not a sample.

**D3. Where the licence goes.** The MIT-0 text, "Copyright 2026 Jonathan Price", in `samples/LICENSE`, and the same file in each project's folder, so a folder copied alone still says what its terms are. A build step checks the copies are the same as `samples/LICENSE`.
- **No header in each source file.** The repository's files carry none, and MIT-0 asks for no notice in copies, so a header would serve only to inform.
- **The root `LICENSE` is unchanged.** Its text is in every published package, and a change to it needs the care ADR 0021 asks for. It covers "Latiprimere", which the samples' own licence files then clearly sit apart from.
- **The README's Licence section** gains a paragraph: the samples are under MIT-0, everything else under the split licence. **CONTRIBUTING.md** says the same, and that a contribution to the samples is published under MIT-0, which the CLA already allows.
- *Alternatives not taken:* one file, `samples/LICENSE`, only, which a copied folder loses; or SPDX headers (`// SPDX-License-Identifier: MIT-0`) in every sample file, which no other file in the repository has.

**D4. The logo and the name are not under MIT-0.** `samples/LICENSE` and the demo's copy say that the files in `Latiprimere.Demo/Assets` are Latiprimere's logo, not covered by the licence, and may be used only to refer to Latiprimere.
- **The logo is the packages' icon.** Under MIT-0, anyone could put it on their own application, which then looks like Latiprimere's.
- **The name** isn't granted by MIT-0 in any case, as it gives no trade mark rights; the same paragraph says so in a sentence.
- *Alternative not taken:* moving the logo out of `samples/`, which the demo's project would then reference from elsewhere, and which still leaves the name.

**D5. The demo's builds carry both licences.** Each download carries `LICENSE.txt`, Latiprimere's licence, as now, and `LICENSE-DEMO.txt`, MIT-0 for the demo's own code. `README.txt`'s LICENCES section says which covers what: the executable holds both, and Latiprimere's part is used under its own licence.
- **The executable can't be split:** Native AOT compiles the demo and Latiprimere into one file. Someone who has the build has the MIT-0 demo code and Community-licensed Latiprimere together, and needs to see both licences.
- **The builds stay CI artifacts** until the private question about them is answered, as ADR 0068 says. This decision doesn't change that.

**D6. The website's code.** The guides' code is from the Examples sample, so it is under MIT-0 too. The website's start page, and the guides' introduction, say so in a sentence, with the same caveat as D2.
- **MIT-0 asks for no notice in copies,** so a snippet pasted from a guide needs nothing kept with it. Under MIT, whether a three-line snippet needed the notice was an open question; MIT-0 settles it.
- **Latiprimere gets no credit in copied code,** which matters little: the copied code calls Latiprimere's packages, which carry their own licence.

**D7. When.** Now, on a branch the owner creates, before the next preview release. The lawyer's answers on D2 and D5 are taken if they come first; otherwise these defaults stand, adjusted later if the lawyer asks. Relicensing the samples can't be undone for copies already taken.

### What it touches

- **New:** `samples/LICENSE` and a copy in each of the five project folders; `LICENSE-DEMO.txt` in the demo's published builds.
- **Changed:** the README's Licence section; CONTRIBUTING.md; the demo's README and its `Publishing/README.txt`; the demo's project, to copy the MIT-0 file to its builds; the website's start page and the guides' introduction; the build, to check the copies of `samples/LICENSE`; the changelog; progress.md; ADR 0015, with a consequence line pointing here.
- **Unchanged:** the root `LICENSE`, the CLA, COMMERCIAL.md, the packages and their contents.

## Consequences

- **Developers can copy the samples into any application,** paid or free, open or closed, with nothing to keep or credit.
- **Latiprimere's income is unaffected:** the value is in the packages, which the samples need and which stay under the split licence.
- **The repository has two licences,** so its root says plainly which covers what, and GitHub shows the root `LICENSE` as the repository's licence.
- **A sample's code, once published under MIT-0, stays under MIT-0** for the copies taken. A later change would affect only later versions.
- **MIT-0 is OSI-approved,** so a sample's code can go into an open-source project under any licence.
- **The questions for the lawyer** (how to mark the folder, the implied licence, the combined builds, the logo and name) are on the owner's private list.

## What building found (2026-12-08)

Built (owner: "Branch created, build") on `feature/samples-licence`, as decided, with these differences:

- **The check is in the build, not a CI step:** `samples/Directory.Build.props` fails a sample project's build when its `LICENSE` is missing or differs from `samples/LICENSE`. It runs on every machine, and in CI with the build. Checked both ways on the CLI sample.
- **The licence file starts with what it covers,** above the MIT-0 text, which follows unchanged: the samples and the guides' code, Latiprimere's packages under their own licence, and the logo and name excluded. The same file is the demo's `LICENSE-DEMO.txt`, so it names the samples folder by its repository's address rather than "this folder", and says a demo build holds both licences.
- **The website has no guides' introduction,** so only its start page says so, in a section after "Run the examples". It covers the getting-started pages and the guides, not the API reference, which is generated from Latiprimere's own code.
- **`src/PACKAGE-README.md` is unchanged:** it doesn't mention the samples.
