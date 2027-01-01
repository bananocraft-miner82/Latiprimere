#!/bin/sh
# Copies the licence texts that PDFium's builds ship with into THIRD-PARTY-NOTICES.txt, which every package carries,
# and into the demo app's and the Designer's notices. The bblanchon.PDFium packages carry no licence text of their
# own. So the texts come from the pdfium-binaries release those packages are built from, chromium/<build>, whose
# archives hold them in licenses/. It reads the archives for Windows, Linux and macOS and stops if their licences
# differ.
#
# Run it after updating PDFium in Directory.Packages.props, then check the list of libraries in each notices file
# against the texts it wrote. With --check, as CI runs it, it downloads nothing and fails if a notices file doesn't
# have the texts of the release Directory.Packages.props uses.
#
# Usage: sh tools/releasing/update-pdfium-notices.sh [--check], from the repository root.
set -eu

NOTICES="THIRD-PARTY-NOTICES.txt samples/Latiprimere.Demo/Publishing/THIRD-PARTY-NOTICES.txt
	apps/Latiprimere.Designer/Publishing/THIRD-PARTY-NOTICES.txt"
PLATFORMS="win-x64 linux-x64 mac-x64"
RULE="===================================================================================================================="
BEGIN="PDFIUM: the licence texts in pdfium-binaries' release"
END="END OF PDFIUM"
PLACEHOLDER="<<PDFIUM-LICENCES>>"

if [ ! -f Directory.Packages.props ]; then
	echo "Run this from the repository root: Directory.Packages.props isn't here." >&2
	exit 1
fi

# The three platforms' packages are one PDFium build, so they share a version (.github/dependabot.yml groups them)
VERSIONS=$(tr -d '\r' < Directory.Packages.props | sed -n -E 's/.*Include="bblanchon\.PDFium\.[A-Za-z0-9]+" Version="([^"]+)".*/\1/p' | sort -u)
if [ -z "$VERSIONS" ] || [ "$(echo "$VERSIONS" | wc -l)" -ne 1 ]; then
	echo "Directory.Packages.props should give the bblanchon.PDFium packages one version, but gives: $VERSIONS" >&2
	exit 1
fi

# Version 160.0.8193 is built from Chromium's branch 8193, released as chromium/8193
TAG="chromium/$(echo "$VERSIONS" | cut -d. -f3)"
HEADING="$BEGIN $TAG"

if [ "${1:-}" = "--check" ]; then
	status=0
	for file in $NOTICES; do
		if ! tr -d '\r' < "$file" | grep -qxF "$HEADING"; then
			echo "::error::$file doesn't have PDFium's licence texts for $TAG. Run sh tools/releasing/update-pdfium-notices.sh." >&2
			status=1
		fi
	done
	if [ "$status" -eq 0 ]; then
		echo "The notices have PDFium's licence texts for $TAG."
	fi
	exit "$status"
fi

WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

# A licence file as text to compare and copy: UTF-8, without carriage returns. FreeType's is Latin-1.
normalise()
{
	if iconv -f UTF-8 -t UTF-8 "$1" > /dev/null 2>&1; then
		tr -d '\r' < "$1"
	else
		iconv -f ISO-8859-1 -t UTF-8 "$1" | tr -d '\r'
	fi
}

# The licence files must be plain files. A link in the archive would have this script copy whatever it points at,
# such as a key in the home folder, into notices that every package ships. On Linux and macOS tar makes it a link,
# which the check after extracting finds; Git Bash's tar copies the file it points at instead, which then looks like
# any other, so the archive's own listing is checked first. Its first column is the type: - for a file, d for a
# directory, anything else is refused. tar already refuses member names with .. in them.
check_listing()
{
	tar -tvzf "$1" LICENSE licenses | while IFS= read -r entry; do
		case "$entry" in
			-* | d*) ;;
			*)
				echo "The $2 archive holds something other than a file or directory among its licences, so nothing is copied from it: $entry" >&2
				exit 1
				;;
		esac
	done
}

for platform in $PLATFORMS; do
	url="https://github.com/bblanchon/pdfium-binaries/releases/download/$(echo "$TAG" | sed 's|/|%2F|')/pdfium-$platform.tgz"
	echo "Reading the licences in $url"
	mkdir -p "$WORK/$platform"
	curl -fsSL "$url" -o "$WORK/$platform.tgz"
	check_listing "$WORK/$platform.tgz" "$platform"
	tar -xzf "$WORK/$platform.tgz" -C "$WORK/$platform" LICENSE licenses
	unexpected=$(find "$WORK/$platform" ! -type f ! -type d)
	if [ -n "$unexpected" ]; then
		echo "The $platform archive extracted something other than a file or directory, so nothing is copied from it: $unexpected" >&2
		exit 1
	fi
done

# The names of the files in an archive's licenses/
licence_names()
{
	find "$WORK/$1/licenses" -type f | sed 's|.*/||' | LC_ALL=C sort
}

# A licence file as text to compare, without two differences between the builds that aren't in the licences' wording:
# the macOS build leaves the "// " of the source comment at the start of each line of pdfium.txt, and in
# libjpeg_turbo.md it keeps the link to README.ijg, which the others point at the name that file has in licenses/.
comparable()
{
	normalise "$1" | sed -E -e 's|^// ?||' -e 's|\[README\.ijg\]\(README\.ijg\)|[libjpeg_turbo.ijg](libjpeg_turbo.ijg)|'
}

# Windows' archive is the one copied. The others must hold the same licences.
first=$(echo "$PLATFORMS" | cut -d' ' -f1)
names=$(licence_names "$first")
for platform in $PLATFORMS; do
	if [ "$(licence_names "$platform")" != "$names" ]; then
		echo "The $platform archive has other licence files than the $first one. Name each platform's in the notices." >&2
		exit 1
	fi
	for name in ../LICENSE $names; do
		comparable "$WORK/$first/licenses/$name" > "$WORK/a"
		comparable "$WORK/$platform/licenses/$name" > "$WORK/b"
		if ! cmp -s "$WORK/a" "$WORK/b"; then
			echo "${name#../} differs between the $first and $platform archives. Give each platform's in the notices." >&2
			exit 1
		fi
	done
done

section()
{
	echo "--------------------------------------------------------------------------------------------------------------------"
	echo "$1"
	echo "--------------------------------------------------------------------------------------------------------------------"
	echo
	normalise "$2"
	echo
}

block="$WORK/block"
{
	echo "$RULE"
	echo "$HEADING"
	echo "$RULE"
	echo
	echo "The licence of the pdfium-binaries build, then those of PDFium and of the libraries built into it, copied from"
	echo "the licenses/ folder of the release's archives for Windows, Linux and macOS, which hold the same texts."
	echo "https://github.com/bblanchon/pdfium-binaries/releases/tag/$(echo "$TAG" | sed 's|/|%2F|')"
	echo
	section "pdfium-binaries (LICENSE)" "$WORK/$first/LICENSE"
	section "PDFium (licenses/pdfium.txt)" "$WORK/$first/licenses/pdfium.txt"
	for name in $names; do
		[ "$name" = pdfium.txt ] && continue
		section "Built into PDFium: licenses/$name" "$WORK/$first/licenses/$name"
	done
	echo "$RULE"
	echo "$END"
	echo "$RULE"
} > "$block"

# Each notices file gets the block in place of the one it has, or of the placeholder, keeping its line endings
for file in $NOTICES; do
	tr -d '\r' < "$file" | awk -v block="$block" -v begin="$BEGIN" -v end="$END" -v placeholder="$PLACEHOLDER" '
		function insert(  line) { while ((getline line < block) > 0) print line; close(block) }
		$0 == placeholder { insert(); next }
		skipping { if ($0 == end) { skipping = 2; next } if (skipping == 2) { skipping = 0; next } next }
		index($0, begin) == 1 { skipping = 1; pending = ""; insert(); next }
		pending != "" { print pending; pending = "" }
		/^=+$/ { pending = $0; next }
		{ print }
		END { if (pending != "") print pending }
	' > "$WORK/notices"
	# Checked before the line endings go back: grep -x on Linux doesn't match a line that ends in a carriage return
	if ! grep -qxF "$HEADING" "$WORK/notices"; then
		echo "$file has neither PDFium's licence texts nor the line $PLACEHOLDER to put them in place of." >&2
		exit 1
	fi
	if [ "$(tr -cd '\r' < "$file" | wc -c)" -gt 0 ]; then
		sed 's/$/\r/' "$WORK/notices" > "$WORK/notices.crlf"
		mv "$WORK/notices.crlf" "$WORK/notices"
	fi
	cp "$WORK/notices" "$file"
	echo "Wrote PDFium's licence texts for $TAG into $file."
done
