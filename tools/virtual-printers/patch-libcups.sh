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
# In both functions the check and the mapping after it compile to the same instructions:
#
#   e8 xx xx xx xx        call  __errno_location
#   8b 10                 mov   edx, [rax]
#   85 d2                 test  edx, edx
#   75 xx                 jne   <return the GnuTLS error as it is>     <- this jump becomes two NOPs (90 90)
#   ba 04 00 00 00        mov   edx, EINTR
#   48 83 fb cc           cmp   rbx, GNUTLS_E_INTERRUPTED (-52)
#   74 xx                 je    <set errno>
#   48 83 fb e4           cmp   rbx, GNUTLS_E_AGAIN (-28)
#   ba 20 00 00 00        mov   edx, EPIPE
#   b9 0b 00 00 00        mov   ecx, EAGAIN
#   0f 44 d1              cmove edx, ecx
#
# Without the jump, both functions always map the error, as 2.4.17 does. The script finds the sequence by its
# instructions rather than at fixed offsets, so a rebuild of the same code (a Debian security update) is patched
# too, wherever the linker put it. Only the call's and jumps' distances may differ. It patches only when it finds
# the sequence exactly twice, and otherwise stops the image build: the code has changed, so look at it again, or
# drop this script if the package has the fix.
set -eu

library=/usr/lib/x86_64-linux-gnu/libcups.so.2

architecture=$(dpkg --print-architecture)
if [ "$architecture" != amd64 ]; then
	echo "patch-libcups: not patching libcups on $architecture; cupsd may still hang on TLS connections" >&2
	exit 0
fi

library=$(readlink -f "$library")
version=$(dpkg-query -W -f '${Version}' libcups2)

perl -e '
	use strict; use warnings;
	my ($library, $version) = @ARGV;
	open(my $in, "<:raw", $library) or die "patch-libcups: cannot read $library: $!\n";
	my $code = do { local $/; <$in> };
	close($in);

	# The sequence above; "." stands for a byte that may differ between builds (a call or jump distance)
	my $tail = qr/\xba\x04\x00\x00\x00\x48\x83\xfb\xcc\x74.\x48\x83\xfb\xe4\xba\x20\x00\x00\x00\xb9\x0b\x00\x00\x00\x0f\x44\xd1/s;
	my $unpatched = qr/\xe8.{4}\x8b\x10\x85\xd2(?=\x75.$tail)/s;
	my $patched = qr/\xe8.{4}\x8b\x10\x85\xd2(?=\x90\x90$tail)/s;

	my @jumps;
	push @jumps, $+[0] while $code =~ /$unpatched/g;
	my $already = () = $code =~ /$patched/g;

	if (@jumps == 0 && $already == 2) {
		print "patch-libcups: $library ($version) is already patched\n";
		exit 0;
	}
	if (@jumps != 2 || $already != 0) {
		print STDERR "patch-libcups: expected the errno check in _httpTLSRead and _httpTLSWrite twice in $library,\n",
			"  found it unpatched ", scalar(@jumps), " times and patched $already times (libcups2 $version).\n",
			"The code has changed: see patch-libcups.sh and README.md (cupsd hang on TLS connections).\n";
		exit 1;
	}

	substr($code, $_, 2) = "\x90\x90" for @jumps;
	open(my $out, "+<:raw", $library) or die "patch-libcups: cannot write $library: $!\n";
	print $out $code or die "patch-libcups: cannot write $library: $!\n";
	close($out) or die "patch-libcups: cannot write $library: $!\n";

	printf "patch-libcups: patched %s (%s) at 0x%x and 0x%x\n", $library, $version, @jumps;
' "$library" "$version"
