# The self-hosted macOS runner

The macOS jobs of [build.yml](../.github/workflows/build.yml), [demo.yml](../.github/workflows/demo.yml) and [designer.yml](../.github/workflows/designer.yml) run on a self-hosted runner, a macOS VM on an Apple silicon Mac, when it's online, and on GitHub's `macos-latest` when it isn't.

## How a run chooses

GitHub has no fallback of its own: a job sent to an offline runner waits for it, for up to a day. So each workflow first calls [choose-macos-runner.yml](../.github/workflows/choose-macos-runner.yml), which asks GitHub whether the runner is online. The job's summary says what it chose and why.

| Situation | macOS jobs run on |
|---|---|
| The runner is online, even if busy | The self-hosted runner, one job at a time |
| The runner is offline | `macos-latest` |
| `RUNNER_STATUS_TOKEN` isn't set, or has expired | `macos-latest`, with a warning if it was refused |
| A pull request from a fork or from Dependabot, which GitHub gives no secrets | `macos-latest` |

The choice is made once, at the start of a run. If the runner goes offline after that, its jobs wait: cancel the run and use **Re-run all jobs**, which chooses again. **Re-run failed jobs** keeps the earlier choice.

## One-time setup (owner)

1. **Require approval for pull requests from forks,** before anything else. This repository is public, and a fork's pull request runs its own copy of the workflows, which can name the self-hosted runner whatever these files say. In **Settings → Actions → General**, under the approval setting for fork pull requests, choose **Require approval for all external contributors**. Before approving a run, read what the pull request changes, `.github/workflows` and `tools` above all.
2. **The token.** The workflow's own token can't list runners.
   1. In your account's **Settings → Developer settings → Fine-grained tokens**, create one for this repository only, with the single repository permission **Administration: Read-only**.
   2. Add it here as the repository secret `RUNNER_STATUS_TOKEN`, under **Settings → Secrets and variables → Actions**. Don't add it as a Dependabot secret.
   3. Note when it expires. After that, runs go to `macos-latest` with a warning until it's replaced.
3. **The runner's labels** must include `self-hosted`, `macOS` and `ARM64`, which an Apple silicon runner gets by default.
4. **The VM** needs:
   - **Xcode or its command-line tools,** for Native AOT, `git` and `python3`;
   - **Homebrew,** from which the test printers' script installs `cups` the first time. `brew` must be on the runner's `PATH`, which it keeps in the `.path` file in its folder: run `./env.sh` there after installing Homebrew, then restart the runner;
   - **`sudo` without a password** for the runner's account, as the test printers' scripts change the Mac's CUPS and nobody is there to type one;
   - **a logged-in desktop session,** as the demo's and designer's start-up checks open windows. Turn on automatic login, and install the runner as a service with `./svc.sh install`, which starts it in that session;
   - **Rosetta,** to start the `osx-x64` builds: `softwareupdate --install-rosetta`. Without it that check is skipped, not failed.

   The .NET SDKs are installed by the workflows.
5. **Keep the VM separate:** no personal accounts, keys or shared folders in it, as everything a job runs can reach what its account can.

## What differs from GitHub's runner

The VM isn't thrown away after each job, so:

- **NuGet packages** stay in `~/.nuget/packages`, and GitHub's cache is skipped. Release builds use that folder too; the published packages are packed on Ubuntu, so nothing in it reaches them.
- **The test printers** and their output are removed at the end of each build.
- **The checkout** is cleaned at the start of each job by `actions/checkout`.
