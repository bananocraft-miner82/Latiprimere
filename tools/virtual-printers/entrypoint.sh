#!/bin/sh
# Starts the virtual IPP printer and CUPS, then creates the test queues.
set -e

mkdir -p /output/pdf /var/spool/ippeve /run/dbus
chmod 777 /output /output/pdf

# ippeveprinter runs as its own account, so it needs only its spool folder
chown ippeve:ippeve /var/spool/ippeve

# On the host's network (compose.host-network.yaml), CUPS listens on the host's loopback interface only, so the
# test server and its throwaway password aren't offered to the local network. Only ippeveprinter must be reachable
# there, for its mDNS announcement to be followed
if [ -n "$LATIPRIMERE_CUPS_LISTEN" ]; then
	sed -i -E "s|^Listen [^/][^ ]*:631\$|Listen $LATIPRIMERE_CUPS_LISTEN|" /etc/cups/cupsd.conf
fi

# The same for the KDC, which would otherwise take port 88 of every interface of the host
if [ -n "$LATIPRIMERE_KDC_LISTEN" ]; then
	sed -i -E "s|^(\s*kdc_(tcp_)?listen) = .*\$|\1 = $LATIPRIMERE_KDC_LISTEN|" /etc/krb5kdc/kdc.conf
fi

# Files left by the previous run when the container restarts, as it does after the host restarts: a stale CUPS
# socket would make the wait below pass before cupsd is listening, and lpadmin would then fail
rm -f /run/dbus/pid /run/avahi-daemon/pid /run/cups/cups.sock

# D-Bus and Avahi, which ippeveprinter needs for DNS-SD
dbus-daemon --system --fork
# Avahi drops to its own account once started; it isn't chrooted, as the container is its boundary
avahi-daemon --daemonize --no-chroot
until avahi-daemon --check; do sleep 0.5; done

# Virtual IPP Everywhere printer on port 8631. Keeps received documents in /var/spool/ippeve.
# "-c /bin/true" finishes each job at once: without a print command, ippeveprinter pretends to print for a random
# 5-15 s, and since it takes one job at a time, parallel test runs queued behind each other for most of a minute.
# It announces itself through Avahi as "Virtual IPP Printer", which the harness's mDNS scenario finds when the
# container runs on the host's network (compose.host-network.yaml). No "-r off": that turns the announcement off.
# It runs as the unprivileged ippeve account: its port is above 1024, and it writes only its spool folder.
setpriv --reuid=ippeve --regid=ippeve --init-groups env HOME=/var/spool/ippeve ippeveprinter -p 8631 -k -d /var/spool/ippeve -c /bin/true \
	-f application/pdf,image/pwg-raster,image/jpeg \
	-M Latiprimere -m "Virtual IPP Printer" \
	"Virtual IPP Printer" &

# The KDC for the Kerberos queue's realm, made when the image was built. It forks into the background itself
krb5kdc

# CUPS scheduler in the foreground of a background job, so this script can configure it and then wait
cupsd -f &

# Wait for both servers to answer
until lpstat -r 2>/dev/null | grep -q "is running"; do sleep 0.5; done
until ipptool -q ipp://localhost:8631/ipp/print get-printer-attributes.test; do sleep 0.5; done

# CUPS-PDF: renders jobs to PDF files in /output/pdf
CUPS_PDF_PPD=$(find /usr/share/ppd -name 'CUPS-PDF_opt.ppd' | head -n 1)
lpadmin -p CUPS-PDF -E -v cups-pdf:/ -P "$CUPS_PDF_PPD" -D "Writes PDF files" -L "Test container"

# Raw: saves job data unchanged to /output/Raw-<job-id>.prn (file: devices write nothing for unfiltered raw jobs)
lpadmin -p Raw -E -v capture:/ -D "Writes raw data to a file" -L "Test container"

# Paused: a raw queue that is disabled, so jobs stay pending until cancelled
lpadmin -p Paused -E -v capture:/ -D "Disabled queue for cancellation tests" -L "Test container"
cupsdisable -r "Paused for testing" Paused

# Secure: a raw queue that needs a user name and password over an encrypted connection to print (see cupsd.conf)
lpadmin -p Secure -E -v capture:/ -D "Needs a user name and password" -L "Test container" \
	-o printer-op-policy=authenticated

# Kerberos: a raw queue that needs a Kerberos ticket to print, sent with HTTP Negotiate (see cupsd.conf, ADR 0086)
lpadmin -p Kerberos -E -v capture:/ -D "Needs a Kerberos ticket" -L "Test container" \
	-o printer-op-policy=kerberos

# Virtual-IPP: driverless IPP Everywhere queue pointing at the virtual printer
lpadmin -p Virtual-IPP -E -v ipp://localhost:8631/ipp/print -m everywhere -D "Virtual IPP Everywhere printer" -L "Test container"

lpadmin -d CUPS-PDF
echo "Latiprimere virtual printers ready: $(lpstat -e | tr '\n' ' ')"

wait
