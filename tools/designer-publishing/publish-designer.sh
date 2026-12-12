#!/usr/bin/env bash
# Publishes Latiprimere Designer for one target with Native AOT, checks it, and packs it as that platform's download
# (ADR 0081, D13), as tools/demo-publishing/publish-demo.sh does the demo:
#
#   1. publishes apps/Latiprimere.Designer for the target, failing on any trimming or AOT warning;
#   2. checks that every native library in the output is named in THIRD-PARTY-NOTICES.txt, so one Avalonia or PDFium
#      adds later can't ship unnamed;
#   3. packs it: a zip on Windows; a .tar.gz on Linux, which keeps the executable bit; and on macOS
#      "Latiprimere Designer.app", signed ad hoc, in a zip made with ditto;
#   4. with --startup-check, starts what it packed with --startup-check, which opens, fills, exports and draws a
#      template and sets up printing, and exits with 0, or with 1 and the reason. On Linux without a display it runs under xvfb-run; an osx-x64 build on an arm64 Mac runs
#      under Rosetta, and is skipped, saying so, where Rosetta isn't installed.
#
# The download is out/designer/Latiprimere.Designer-<version>-<rid>.zip or .tar.gz.
#
# Usage: tools/designer-publishing/publish-designer.sh <rid> [--startup-check]
#   <rid> is one of win-x64, win-arm64, linux-x64, linux-arm64, osx-x64, osx-arm64.
# Needs the platform's native toolchain, as tools/aot-check/check-aot.sh does: Visual Studio's C++ tools on Windows,
# clang and zlib on Linux, Xcode on macOS. Run from the repository root.

set -euo pipefail

rid="${1:-}"
run_startup_check=false

if [[ "${2:-}" == "--startup-check" ]]; then
	run_startup_check=true
fi

case "$rid" in
	win-x64 | win-arm64 | linux-x64 | linux-arm64 | osx-x64 | osx-arm64) ;;
	*)
		echo "Usage: $0 <win-x64|win-arm64|linux-x64|linux-arm64|osx-x64|osx-arm64> [--startup-check]" >&2
		exit 2
		;;
esac

project=apps/Latiprimere.Designer
publishing="$project/Publishing"
framework=net10.0
output_root=out/designer

# The ILCompiler finds the Windows linker through vswhere, which Git Bash may not have on its path
if [[ "${OS:-}" == "Windows_NT" && -d "/c/Program Files (x86)/Microsoft Visual Studio/Installer" ]]; then
	PATH="/c/Program Files (x86)/Microsoft Visual Studio/Installer:$PATH"
fi

# The version, such as 11.0.13-preview, and its numbers alone for macOS
version="$(dotnet msbuild "$project" -getProperty:Version -p:TargetFramework="$framework" | tr -d '\r')"
short_version="${version%%-*}"
name="Latiprimere.Designer-$version-$rid"
publish_directory="$output_root/publish/$rid"
staging_directory="$output_root/staging/$name"

echo "== Publishing Latiprimere Designer $version for $rid with Native AOT"
rm -rf "$publish_directory" "$staging_directory"
mkdir -p "$output_root"
publish_log="$(mktemp)"

if ! dotnet publish "$project" --configuration Release --framework "$framework" --runtime "$rid" \
	--output "$publish_directory" -nologo | tee "$publish_log"; then
	echo "Latiprimere Designer's Native AOT publish for $rid failed." >&2
	exit 1
fi

# IL2xxx are trimming warnings, IL3xxx AOT ones; either means some code may not work once published
if grep -E "warning IL[23][0-9]{3}" "$publish_log"; then
	echo "Latiprimere Designer's Native AOT publish for $rid reported trimming or AOT warnings." >&2
	exit 1
fi

echo "== Checking the third-party notices name every native library"
unnamed=0

for file in "$publish_directory"/*; do
	file_name="$(basename "$file")"

	case "$file_name" in
		Latiprimere.Designer | Latiprimere.Designer.exe | README.txt | LICENSE.txt | THIRD-PARTY-NOTICES.txt) continue ;;
	esac

	if ! grep -qF "$file_name" "$publishing/THIRD-PARTY-NOTICES.txt"; then
		echo "::error::$file_name is in the $rid build but not named in $publishing/THIRD-PARTY-NOTICES.txt." >&2
		unnamed=1
	fi
done

if [[ "$unnamed" -ne 0 ]]; then
	exit 1
fi

echo "== Packing $name"
mkdir -p "$staging_directory"

case "$rid" in
	win-*)
		cp -R "$publish_directory"/. "$staging_directory"
		executable="$staging_directory/Latiprimere.Designer.exe"
		archive="$output_root/$name.zip"
		rm -f "$archive"
		# Windows' own tar makes zips, and every Windows machine has it; Git Bash's tar doesn't
		windows_tar="$(cygpath "$SYSTEMROOT")/System32/tar.exe"
		(cd "$output_root/staging" && "$windows_tar" -a -c -f "../$name.zip" "$name")
		;;
	linux-*)
		cp -R "$publish_directory"/. "$staging_directory"
		executable="$staging_directory/Latiprimere.Designer"
		archive="$output_root/$name.tar.gz"
		tar -C "$output_root/staging" -czf "$archive" "$name"
		;;
	osx-*)
		# The app and its native libraries in the bundle; the readme and licences beside it
		bundle="$staging_directory/Latiprimere Designer.app"
		mkdir -p "$bundle/Contents/MacOS" "$bundle/Contents/Resources"

		for file in "$publish_directory"/*; do
			case "$(basename "$file")" in
				README.txt | LICENSE.txt | THIRD-PARTY-NOTICES.txt) cp "$file" "$staging_directory/" ;;
				*) cp -R "$file" "$bundle/Contents/MacOS/" ;;
			esac
		done

		sed -e "s/@VERSION@/$version/" -e "s/@SHORT_VERSION@/$short_version/" "$publishing/Info.plist" > "$bundle/Contents/Info.plist"

		# The icon, from the app's own, at the sizes macOS asks for
		iconset="$(mktemp -d)/latiprimere.iconset"
		mkdir -p "$iconset"
		for size in 16 32 64 128; do
			sips -z "$size" "$size" "$project/Assets/latiprimere.png" --out "$iconset/icon_${size}x${size}.png" > /dev/null
		done
		cp "$iconset/icon_32x32.png" "$iconset/icon_16x16@2x.png"
		cp "$iconset/icon_64x64.png" "$iconset/icon_32x32@2x.png"
		rm "$iconset/icon_64x64.png"
		iconutil --convert icns --output "$bundle/Contents/Resources/latiprimere.icns" "$iconset"

		# Signed ad hoc, with no identity behind it: an arm64 Mac runs no code without a signature. Each native library
		# first, as signing the bundle doesn't sign loose libraries in it, then the bundle, which seals them
		for library in "$bundle/Contents/MacOS/"*.dylib; do
			codesign --force --sign - "$library"
		done
		codesign --force --sign - "$bundle"
		codesign --verify --deep --strict --verbose=2 "$bundle"

		executable="$bundle/Contents/MacOS/Latiprimere.Designer"
		archive="$output_root/$name.zip"
		rm -f "$archive"
		ditto -c -k --keepParent "$staging_directory" "$archive"
		;;
esac

ls -l "$archive"

if [[ "$run_startup_check" != true ]]; then
	exit 0
fi

echo "== Starting the $rid build with --startup-check"
command=("$executable" --startup-check)

case "$rid" in
	linux-*)
		if [[ -z "${DISPLAY:-}" && -z "${WAYLAND_DISPLAY:-}" ]]; then
			command=(xvfb-run --auto-servernum "${command[@]}")
		fi
		;;
	osx-x64)
		if [[ "$(uname -m)" == "arm64" ]]; then
			if ! arch -x86_64 /usr/bin/true 2> /dev/null; then
				echo "Skipped: this arm64 Mac has no Rosetta to run the osx-x64 build."
				exit 0
			fi
			command=(arch -x86_64 "${command[@]}")
		fi
		;;
esac

# The check exits by itself within two minutes; the limit here is for a build that hangs before it starts. macOS has
# no timeout command, so the limit is kept by hand
"${command[@]}" &
check_process=$!
(sleep 300 && kill "$check_process") > /dev/null 2>&1 &
watchdog=$!

if wait "$check_process"; then
	check_status=0
else
	check_status=$?
fi

kill "$watchdog" 2> /dev/null || true

if [[ "$check_status" -ne 0 ]]; then
	echo "The $rid build's start-up check failed with exit code $check_status." >&2
	exit 1
fi
