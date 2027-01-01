# Architecture Decision Records

Short records of significant decisions: the context, the choice, and its consequences. Once a record is **Accepted**, don't edit its decision; supersede it with a new record instead.

Statuses: **Proposed** → **Accepted** / **Rejected**, or later **Superseded by NNNN**.

| # | Title | Status |
|---|---|---|
| [0001](0001-headless-ipp-first-scope.md) | Headless, IPP-first scope for v1 | Accepted |
| [0002](0002-target-framework-and-interop.md) | Multi-target .NET 8 and .NET 10 with source-generated interop | Accepted; target frameworks superseded by 0013 |
| [0003](0003-coding-standards.md) | Adopt an adapted coding standard | Accepted |
| [0004](0004-naming-and-poc-approach.md) | Naming, and building the proof of concept as the real packages | Accepted; name superseded by 0016 |
| [0005](0005-build-and-test-tooling.md) | Build and test tooling | Accepted; resources line superseded by 0014 |
| [0006](0006-ipp-and-cups-adapter-design.md) | IPP layer and CUPS adapter design | Accepted |
| [0007](0007-windows-spooler-adapter-design.md) | Windows spooler adapter design | Accepted |
| [0008](0008-print-system-failure-isolation.md) | Isolate print system failures in the printer catalog | Accepted |
| [0009](0009-windows-pdf-printing.md) | PDF printing on Windows through PDFium and GDI | Accepted |
| [0010](0010-direct-ipp-adapter-design.md) | Direct IPP to network printers | Accepted |
| [0011](0011-capability-model.md) | Capability model | Accepted |
| [0012](0012-vendor-option-escape-hatch.md) | Vendor-specific option escape hatch | Accepted |
| [0013](0013-target-net10-and-net11.md) | Target .NET 10 and .NET 11 | Accepted |
| [0014](0014-resx-source-generator.md) | Resource classes from the ResX source generator | Accepted |
| [0015](0015-split-licence.md) | Split licence: free Community Licence, paid Commercial Licence | Accepted; licence text revised by 0021 |
| [0016](0016-rename-to-latiprimere.md) | Rename CrossPrint to Latiprimere | Accepted |
| [0017](0017-retry-busy-ipp-printers.md) | Resend jobs that a busy IPP printer turns away | Accepted |
| [0018](0018-api-review-0-1.md) | Public API for 0.1.0-preview | Accepted |
| [0019](0019-windows-error-mapping.md) | Windows error mapping | Accepted |
| [0020](0020-cups-authentication.md) | CUPS authentication | Accepted |
| [0021](0021-licence-text-before-first-package.md) | Licence text revised before the first package | Accepted |
| [0022](0022-release-process.md) | Release process and package contents | Accepted; partly superseded by 0028 |
| [0023](0023-commercial-licence-price.md) | Commercial Licence price and terms | Accepted |
| [0024](0024-known-ipp-printer-uris.md) | Look up only known IPP printer URIs and Windows printer names | Accepted |
| [0025](0025-choose-paper-colour-and-tray.md) | Choose paper size, colour mode and tray | Accepted |
| [0026](0026-vendor-options-in-detail.md) | Vendor options in detail | Accepted; print tickets in 0031 |
| [0027](0027-direct-ipp-for-windows-queues.md) | Direct IPP for Windows queues | Accepted |
| [0028](0028-automated-releases.md) | Automated releases from the release branch | Accepted; build number superseded by 0030 |
| [0029](0029-end-to-end-test-harness.md) | End-to-end test harness | Accepted |
| [0030](0030-release-numbering.md) | Number releases after the latest one | Accepted |
| [0031](0031-windows-print-tickets.md) | Print Tickets on Windows | Accepted; Print Capabilities in 0032 |
| [0032](0032-vendor-options-in-capabilities.md) | Vendor options in the capabilities, and Windows Print Capabilities | Accepted |
| [0033](0033-validate-job.md) | Validate-Job before Print-Job | Accepted |
| [0034](0034-raster-encoders.md) | Raster encoders for printers without PDF | Accepted |
| [0035](0035-printing-pdfs-as-raster.md) | Printing PDFs as raster over IPP | Accepted |
| [0036](0036-wsd-queues-over-ipp.md) | Windows WSD queues over IPP, matched by UUID | Accepted |
| [0037](0037-ipps-and-authentication.md) | IPPS and authentication for direct IPP | Accepted |
| [0038](0038-remembered-addresses.md) | Remembered printer addresses that survive a restart | Accepted |
| [0039](0039-api-reference.md) | API reference generated into committed pages | Accepted |
| [0040](0040-api-review-1-0.md) | Public API for 1.0 | Accepted |
| [0041](0041-upload-stall-timeout.md) | A time limit on a printer that stops taking a job | Accepted |
| [0042](0042-ipps-for-windows-queues-and-uri-authentication.md) | IPPS for Windows queues, and what printers say they ask for | Accepted |
| [0043](0043-job-state-reasons.md) | Why a job is in its state | Accepted |
| [0044](0044-room-to-grow-after-1-0.md) | Room to grow after 1.0 | Accepted |
| [0045](0045-pdf-writer.md) | A small PDF writer | Accepted |
| [0046](0046-pclm-and-raster-format-order.md) | PCLm, and the order of raster formats | Accepted |
| [0047](0047-printing-images.md) | Printing JPEG and PNG images | Accepted |
| [0048](0048-printing-plain-text.md) | Printing plain text | Accepted |
| [0049](0049-following-printers-and-jobs.md) | Following printers and jobs | Accepted |
| [0050](0050-commercial-licence-agreement.md) | Commercial Licence agreement, from Common Paper's Software License Agreement | Proposed |
| [0051](0051-security-policy-sbom-and-cra.md) | Security policy, SBOMs and groundwork for the Cyber Resilience Act | Proposed |
| [0052](0052-support-branches.md) | Support branches for older .NET lines | Proposed |
| [0053](0053-document-generation-companion.md) | Document generation as a companion product | Accepted |
| [0054](0054-rasteriser-options.md) | Options for the PDF rasteriser: pixel format, smoothing and passwords | Accepted |
| [0055](0055-catalog-printers.md) | The catalog's own printers, and the options they apply | Accepted |
| [0056](0056-typed-options-before-1-0.md) | Typed options before 1.0: page ranges, collation, quality, finishings, output bins, media types and custom sizes | Accepted |
| [0057](0057-api-review-phase-4.md) | Public API review of Phase 4's additions | Accepted |
| [0058](0058-hardening-after-security-review.md) | Hardening after an outside security review: IPPS without forced fallback, announced addresses, PDFium limits, pinned actions | Accepted |
| [0059](0059-identify-test-page-and-printer-details.md) | Identifying a printer, a test page, and the printer's details | Accepted |
| [0060](0060-announced-names-and-pdf-memory.md) | Announced host names, and the memory PDFs may hold | Accepted |
| [0061](0061-printable-area-and-borderless-printing.md) | Printable area and borderless printing | Accepted |
| [0062](0062-api-review-printable-area.md) | Public API review of printable area and borderless printing | Accepted |
| [0063](0063-audit-follow-ups.md) | The audit's remaining observations: image size, bounded memory, discovery failures | Accepted |
| [0064](0064-common-paper-sizes-and-skipped-print-systems.md) | Common paper sizes, and the print systems a listing skipped | Accepted |
| [0065](0065-tracing-and-metrics.md) | Tracing and metrics | Accepted |
| [0066](0066-supplies-and-alerts.md) | Supplies and alerts | Accepted |
| [0067](0067-reverse-orientations-and-more-colour-modes.md) | Reverse orientations and more colour modes | Accepted |
| [0068](0068-demo-app.md) | A cross-platform demo app | Accepted |
| [0069](0069-print-system-name-on-printer-info.md) | Which print system a printer belongs to | Accepted |
| [0070](0070-a-printers-queue-of-jobs.md) | A printer's queue of jobs | Accepted |
| [0071](0071-vector-pdf-printing-on-windows.md) | Vector PDF printing on Windows | Accepted |
| [0072](0072-zpl-and-esc-pos-builders.md) | ZPL and ESC/POS builders | Accepted |
| [0073](0073-appsocket-print-system.md) | A print system for printers on port 9100 (AppSocket) | Accepted |
| [0074](0074-preview-without-a-ui-framework.md) | Preview without a UI framework | Accepted |
| [0075](0075-mit-0-licence-for-the-samples.md) | The MIT No Attribution licence for the samples | Accepted |
| [0076](0076-second-audit-fixes.md) | The second audit's fixes: text pages, shared address files, others' jobs, paper size digits, receipt columns, and four suspected weaknesses | Accepted |
| [0077](0077-holding-releasing-and-restarting-jobs.md) | Holding, releasing and restarting jobs, and job priority | Accepted |
| [0078](0078-documents-page-model-and-pdf.md) | Documents stage 2: the page model and PDF output | Accepted |
| [0079](0079-document-templates.md) | Document templates, saved as .lpdt files | Accepted |
| [0080](0080-build-time-licence-reminder.md) | A licence reminder at build time, with NuSeal | Accepted |
| [0081](0081-visual-document-designer.md) | A visual designer for documents and templates | Accepted |
| [0082](0082-api-review-designer-models.md) | Public API review of the designer's models | Accepted |
| [0083](0083-resolution-and-pages-per-sheet.md) | Resolution and pages per sheet as typed options | Accepted |
| [0084](0084-office-and-label-settings-and-job-accounting.md) | Office and label settings, and job accounting | Accepted |
| [0085](0085-shared-source-in-latiprimere-common.md) | Shared source in Latiprimere.Common | Accepted; partly amended by 0091 |
| [0086](0086-kerberos-authentication.md) | Kerberos authentication | Accepted |
| [0087](0087-several-documents-in-one-job.md) | Several documents in one job | Accepted |
| [0088](0088-durable-outbox.md) | A durable outbox | Accepted |
| [0089](0089-embedded-truetype-and-opentype-fonts.md) | Documents stage 2b: embedded TrueType and OpenType fonts | Accepted |
| [0090](0090-documents-as-zpl-and-esc-pos.md) | Documents stage 3: documents as ZPL and ESC/POS | Accepted |
| [0091](0091-scanning-fax-and-cloud-printing.md) | Scanning, fax and cloud printing | Scanning accepted; fax and cloud printing proposed |
| [0092](0092-api-review-scanning.md) | Public API review of scanning | Accepted |
| [0093](0093-searching-without-multicast-replies.md) | Searching the network where multicast replies don't arrive | Accepted |
| [0094](0094-cloud-printing.md) | Cloud printing | Accepted; Universal Print waits for a tenant |
| [0095](0095-api-review-cloud-printing.md) | Public API review of cloud printing | Accepted |
| [0096](0096-print-dialog-for-avalonia.md) | A print dialog for Avalonia | Accepted |
| [0097](0097-api-review-print-dialog.md) | Public API review of the print dialog | Accepted |
| [0098](0098-save-as-pdf-in-the-print-dialog.md) | Save as PDF in the print dialog | Accepted |
| [0099](0099-scan-dialog-for-avalonia.md) | A scan dialog for Avalonia | Accepted |
| [0100](0100-api-review-save-as-pdf.md) | Public API review of Save as PDF | Accepted |
| [0101](0101-api-review-scan-dialog.md) | Public API review of the scan dialog | Accepted |
| [0102](0102-both-sides-on-a-one-sided-feeder.md) | Both sides on a one-sided feeder, in the scan dialog | Accepted |
| [0103](0103-page-tools-in-the-scan-dialog.md) | Page tools in the scan dialog: crop, straighten, brightness and contrast | Accepted |
| [0104](0104-turning-odd-or-even-pages.md) | Turning the odd or the even pages in the scan dialog | Accepted |

## Template

```markdown
# NNNN: Title

- Status: Proposed
- Date: YYYY-MM-DD

## Context

## Decision

## Consequences
```
