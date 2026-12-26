#!/usr/bin/env bash
# The Linux half of run.ps1, which builds the tests on Windows, then starts this in WSL. Runs each test project that
# is already built in Release, once for each of its target frameworks, several at a time, and fails if any fails.
#
# Usage: bash tools/wsl-tests/run.sh [<project>...], from the repository root. A project is given by its name or part
# of it, such as AppSocket; none runs them all. Each run's whole output is kept in out/wsl-tests.
set -uo pipefail

export OUTPUT=out/wsl-tests
export RUN_TIMEOUT=600                                                       # Seconds, so a hung test can't hold it up

if [ ! -f Latiprimere.slnx ]; then
	echo "Run this from the repository root: Latiprimere.slnx isn't here." >&2
	exit 1
fi

# dotnet-install.sh puts .NET in ~/.dotnet, which isn't on the PATH of a shell that isn't a login shell
DOTNET=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
if [ ! -x "$DOTNET" ]; then
	echo ".NET isn't installed in WSL. The tests need the .NET 10 and .NET 11 runtimes, with ASP.NET Core:" >&2
	echo "https://learn.microsoft.com/dotnet/core/install/linux" >&2
	exit 1
fi
export DOTNET

# Settings folders of the tests' own. Without a ~/.config, which a new WSL user doesn't have, .NET gives an empty path
# for it, and the tests shouldn't touch the user's own in any case.
SETTINGS=$(mktemp -d)
trap 'rm -rf "$SETTINGS"' EXIT
mkdir "$SETTINGS/config" "$SETTINGS/data"
export XDG_CONFIG_HOME="$SETTINGS/config" XDG_DATA_HOME="$SETTINGS/data"

# Lists the runs as <project folder>/bin/Release/<framework>. The projects and their frameworks come from the project
# files and their restore, not from the bin folders, which keep the output of projects and frameworks since removed.
list_runs() {
	local project folder name framework wanted

	for project in apps/*/*.Tests.csproj samples/*/*.Tests.csproj tests/*/*.Tests.csproj; do
		folder=$(dirname "$project")
		name=$(basename "$project" .csproj)
		wanted=$([ $# -eq 0 ] && echo yes)

		for part in "$@"; do
			case "$name" in *"$part"*) wanted=yes ;; esac
		done

		[ -n "$wanted" ] || continue

		for framework in $(sed -n '/"originalTargetFrameworks"/,/\]/p' "$folder/obj/project.assets.json" | grep -o 'net[0-9.]*'); do
			echo "$folder/bin/Release/$framework"
		done
	done
}

# Runs one project on one framework, and says how it went in a line, with the failures below it
run_one() {
	local name framework log started result

	framework=$(basename "$1")
	name=$(basename "${1%/bin/Release/*}")
	log="$OUTPUT/$name-$framework.txt"
	started=$SECONDS

	timeout "$RUN_TIMEOUT" "$DOTNET" "$1/$name.dll" -noColor > "$log" 2>&1 < /dev/null
	result=$?

	if [ "$result" -eq 0 ]; then
		echo "PASS $name ($framework), $((SECONDS - started)) s:$(sed -n 's/.*\(Total: [0-9]*\),.*\(Skipped: [0-9]*\),.*/ \1, \2/p' "$log")"
		return 0
	fi

	# In one write, so runs that end together don't mix their lines. No [FAIL] means it didn't get as far as a test
	{
		echo "FAIL $name ($framework), exit code $result$([ "$result" -eq 124 ] && echo ", stopped after $RUN_TIMEOUT s"). All of it: $log"
		if grep -q '\[FAIL\]' "$log"; then
			awk '/\[FAIL\]/ { show = 1 } /\[SKIP\]|^  Finished:/ { show = 0 } show' "$log"
		else
			tail -n 40 "$log"
		fi
	} | { report=$(cat); echo "$report"; }

	return 1
}
export -f run_one

mkdir -p "$OUTPUT"
rm -f "$OUTPUT"/*.txt

# The designer's tests take most of the time, so they start first and the rest run beside them
runs=$(list_runs "$@" | awk '/Documents\.Designer/ { print; next } { rest = rest $0 "\n" } END { printf "%s", rest }')
if [ -z "$runs" ]; then
	echo "No test project's name has: $*" >&2
	exit 1
fi

# Half the processors, up to six: more at once makes tests that measure time unreliable
at_once=$(($(nproc) / 2))
at_once=$((at_once < 1 ? 1 : at_once > 6 ? 6 : at_once))

if echo "$runs" | xargs -P "$at_once" -I{} bash -c 'run_one "$1"' _ {}; then
	echo "Every run passed on Linux ($(echo "$runs" | wc -l) runs)."
else
	echo "Some tests failed on Linux: see FAIL above." >&2
	exit 1
fi
