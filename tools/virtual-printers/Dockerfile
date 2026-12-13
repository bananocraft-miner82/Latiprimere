# CUPS print server with virtual printers, for Latiprimere development and integration testing.
# See README.md in this folder.
FROM debian:bookworm-slim

# CUPS 2.4, the IPP tools (ippeveprinter, ipptool), CUPS-PDF, and ICU so self-contained .NET apps can run inside.
# ippeveprinter in CUPS 2.4 will not start without DNS-SD, and announces itself through it, so D-Bus and Avahi are
# included too. Each download is retried, as a slow or failing Debian mirror otherwise fails the whole build.
RUN apt-get -o Acquire::Retries=5 update \
	&& DEBIAN_FRONTEND=noninteractive apt-get -o Acquire::Retries=5 install -y --no-install-recommends \
		cups \
		cups-ipp-utils \
		printer-driver-cups-pdf \
		avahi-daemon \
		dbus \
		libicu72 \
	&& rm -rf /var/lib/apt/lists/*

# Fix for a libcups bug that can leave cupsd spinning at 100% CPU on a TLS connection; see the script
COPY patch-libcups.sh /tmp/patch-libcups.sh
RUN sh /tmp/patch-libcups.sh && rm /tmp/patch-libcups.sh

# Server configuration: listen on all interfaces, allow file: devices for the raw queues, write PDFs to /output
COPY cupsd.conf /etc/cups/cupsd.conf
RUN echo "FileDevice Yes" >> /etc/cups/cups-files.conf \
	&& sed -i -E 's|^#?Out .*|Out /output/pdf|; s|^#?AnonDirName .*|AnonDirName /output/pdf|' /etc/cups/cups-pdf.conf

# Test user for the Secure queue, which needs a user name and password. CUPS checks it through PAM against the
# container's own accounts. A throwaway account in a container published on 127.0.0.1 only; the integration tests
# use the same name and password (CupsAuthenticationIntegrationTests).
RUN useradd --no-create-home --shell /usr/sbin/nologin latiprimere \
	&& echo "latiprimere:test-password" | chpasswd

# The account ippeveprinter runs as, as it needs no privilege
RUN useradd --system --no-create-home --home-dir /var/spool/ippeve --shell /usr/sbin/nologin ippeve

# "capture" backend: saves raw job data to /output/<queue>-<job-id>.prn
COPY capture-backend.sh /usr/lib/cups/backend/capture
RUN chmod 0755 /usr/lib/cups/backend/capture

COPY entrypoint.sh /usr/local/bin/entrypoint.sh
RUN chmod +x /usr/local/bin/entrypoint.sh

# 631: CUPS. 8631: the virtual IPP Everywhere printer, for direct IPP testing.
EXPOSE 631 8631

# No USER: the entrypoint starts as root, as a print server's does. cupsd needs root to bind port 631, to check the
# Secure queue's password against /etc/shadow through PAM, and to run its filters and backends as lp, which it does
# itself; the system D-Bus needs it to start. Each then drops what it can: D-Bus runs as messagebus, Avahi as avahi
# and ippeveprinter as ippeve. compose.yaml also drops every capability cupsd doesn't need and forbids gaining
# privileges, and publishes the ports on 127.0.0.1 only. This is a test fixture, never deployed (README.md, Security).
ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
