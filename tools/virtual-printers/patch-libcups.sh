#!/bin/sh
# Patches Debian bookworm's libcups 2.4.2 so cupsd can't spin forever on a TLS connection. Run once, at image build.
#
# The bug: _httpTLSRead and _httpTLSWrite turn a GnuTLS error into errno only when errno is still 0
# ("if (result < 0 && !errno)"). When a signal, usually SIGCHLD from a finished job's filters, interrupts cupsd
# while it reads from a TLS client, errno is left at EINTR. The GnuTLS error then comes back unmapped with EINTR
# in place, httpGets retries, and every retry fails the same way while GnuTLS reports data waiting, so cupsd never
# polls again: 100% CPU, no new connections. CUPS 2.4.17 removes "&& !errno" from both functions; Debian bookworm
# (2.4.2) and trixie (2.4.10) still have it.
#
# Each check compiles to "test edx,edx; jne <return the raw error>". Replacing the jne (75 ed) with two NOPs (90 90)
# makes both functions always map the error, as 2.4.17 does. The checksums before and after make sure exactly this
# build of the library is patched; a Debian update to libcups2 stops the image build here, and the offsets need
# finding again (or the patch can go, once the package has the fix).
set -eu

library=/usr/lib/x86_64-linux-gnu/libcups.so.2
unpatched=34fddc72eec1a52f98f14ab24e112786201a4cb44915eccbee34b7d4c53ef4e8
patched=4ba11a43ff8d5c8706cf16160af62236da7f6f5d2d1d448090b713c1e7d07488
read_check=0x4e5d9
write_check=0x4f0f9

architecture=$(dpkg --print-architecture)
if [ "$architecture" != amd64 ]; then
	echo "patch-libcups: not patching libcups on $architecture; cupsd may still hang on TLS connections" >&2
	exit 0
fi

library=$(readlink -f "$library")
actual=$(sha256sum "$library" | cut -d ' ' -f 1)
if [ "$actual" != "$unpatched" ]; then
	echo "patch-libcups: $library is not the build this patch was made for" >&2
	echo "  package:  $(dpkg-query -W -f '${Version}' libcups2)  (patch made for 2.4.2-3+deb12u10)" >&2
	echo "  sha256:   $actual" >&2
	echo "  expected: $unpatched" >&2
	echo "See patch-libcups.sh and README.md (cupsd hang on TLS connections)." >&2
	exit 1
fi

for offset in "$read_check" "$write_check"; do
	printf '\220\220' | dd of="$library" bs=1 seek=$((offset)) conv=notrunc status=none
done

actual=$(sha256sum "$library" | cut -d ' ' -f 1)
if [ "$actual" != "$patched" ]; then
	echo "patch-libcups: $library has checksum $actual after patching, expected $patched" >&2
	exit 1
fi
echo "patch-libcups: patched $library"
