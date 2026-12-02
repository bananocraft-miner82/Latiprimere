using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.ViewModels.Prompts;

/// <summary>
/// Offers to trust a certificate the print system refused, as a printer's own self-signed one, by its fingerprint:
/// at the printer's address only, or at any address. The fingerprint is saved and the print systems built again
/// (ADR 0068, "DA-5 in detail", decisions 1 and 3).
/// </summary>
internal sealed partial class TrustCertificatePromptViewModel : PromptViewModel
{
	private readonly SettingsChanges changes; // Saves the fingerprint and builds the print systems again

	/// <summary>
	/// Initialises a new instance of the <see cref="TrustCertificatePromptViewModel"/> class.
	/// </summary>
	/// <param name="fix">The error's fix: the print system, and the certificate's fingerprint and address if known.</param>
	/// <param name="cupsTrust">The demo's check of a CUPS server's certificate, which knows the one it refused last.</param>
	/// <param name="changes">Saves the fingerprint and builds the print systems again.</param>
	/// <param name="close">Closes the prompt.</param>
	public TrustCertificatePromptViewModel(ErrorFix fix, CupsCertificateTrust cupsTrust, SettingsChanges changes, Action close)
		: base(DemoStrings.TrustPromptTitle, DemoStrings.TrustConfirm, close)
	{
		ArgumentNullException.ThrowIfNull(fix);
		ArgumentNullException.ThrowIfNull(cupsTrust);
		ArgumentNullException.ThrowIfNull(changes);

		this.changes = changes;

		// CUPS gives no fingerprint with its error: the demo's own check remembers the certificate it refused
		PrintSystemChoice? known = fix.Kind == ErrorFixKind.TrustCupsCertificate
			? PrintSystemChoice.For(ErrorPresenter.CupsPrintSystemName)
			: PrintSystemChoice.For(fix.PrintSystemName);

		this.Fingerprint = fix.Kind == ErrorFixKind.TrustCupsCertificate ? cupsTrust.LastRefused : fix.Fingerprint;
		this.PrinterUri = fix.PrinterUri;
		this.CanChooseTarget = known == null;
		this.Target = known ?? PrintSystemChoice.All[0];
		this.TrustAtAddress = this.CanTrustAtAddress;
	}

	/// <summary>Gets the certificate's fingerprint, or null when it isn't known, so it can't be trusted from here.</summary>
	public string? Fingerprint { get; }

	/// <summary>Gets a value indicating whether the certificate's fingerprint is known, so it can be trusted.</summary>
	public bool HasFingerprint
	{
		get
		{
			return this.Fingerprint != null;
		}
	}

	/// <summary>Gets the printer's address, or null when it isn't known.</summary>
	public Uri? PrinterUri { get; }

	/// <summary>Gets a value indicating whether the user chooses where the fingerprint goes, as the print system isn't known.</summary>
	public bool CanChooseTarget { get; }

	/// <summary>Gets or sets where the fingerprint goes.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanTrustAtAddress))]
	public partial PrintSystemChoice Target { get; set; }

	/// <summary>
	/// Gets a value indicating whether the certificate can be trusted at the printer's address only: when the address
	/// is known, and not for CUPS, whose server has one certificate.
	/// </summary>
	public bool CanTrustAtAddress
	{
		get
		{
			return this.PrinterUri != null && this.Target.Scope != PrintSystemScope.CupsServer;
		}
	}

	/// <summary>Gets what the choice to trust it at the printer's address only says.</summary>
	public string TrustAtAddressLabel
	{
		get
		{
			return DemoStrings.FormatTrustAtAddress(this.PrinterUri?.AbsoluteUri ?? string.Empty);
		}
	}

	/// <summary>Gets or sets a value indicating whether the certificate is trusted at the printer's address only.</summary>
	[ObservableProperty]
	public partial bool TrustAtAddress { get; set; }

	/// <inheritdoc/>
	protected override bool CanConfirm
	{
		get
		{
			return base.CanConfirm && this.HasFingerprint;
		}
	}

	/// <summary>
	/// Adds a fingerprint to a list, unless it is there already.
	/// </summary>
	/// <param name="fingerprints">The list.</param>
	/// <param name="fingerprint">The fingerprint.</param>
	/// <returns>The list with it.</returns>
	internal static IReadOnlyList<string> WithFingerprint(IReadOnlyList<string> fingerprints, string fingerprint)
	{
		string normalized = CupsCertificateTrust.Normalize(fingerprint);

		return fingerprints.Any(existing => CupsCertificateTrust.Normalize(existing) == normalized)
			? fingerprints
			: [.. fingerprints, fingerprint];
	}

	/// <summary>
	/// Sets the fingerprint trusted at one printer's address, in place of any trusted there before.
	/// </summary>
	/// <param name="fingerprints">The fingerprints, by printer.</param>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="fingerprint">The fingerprint.</param>
	/// <returns>The list with it.</returns>
	internal static IReadOnlyList<PrinterFingerprint> WithPrinterFingerprint(IReadOnlyList<PrinterFingerprint> fingerprints, Uri printerUri, string fingerprint)
	{
		return
		[
			.. fingerprints.Where(existing => !TrustCertificatePromptViewModel.SameAddress(existing.PrinterUri, printerUri)),
			new PrinterFingerprint { PrinterUri = printerUri.AbsoluteUri, Fingerprint = fingerprint },
		];
	}

	/// <inheritdoc/>
	protected override async Task<string?> ConfirmCoreAsync(CancellationToken cancellationToken)
	{
		if (this.Fingerprint is not string fingerprint)
		{
			return DemoStrings.TrustNoFingerprint;
		}

		DemoSettings current = this.changes.Current;
		Uri? address = this.TrustAtAddress && this.CanTrustAtAddress ? this.PrinterUri : null;

		DemoSettings next = (this.Target.Scope, address) switch
		{
			(PrintSystemScope.CupsServer, _) => current with
			{
				Cups = current.Cups with
				{
					TrustedCertificateFingerprints = TrustCertificatePromptViewModel.WithFingerprint(current.Cups.TrustedCertificateFingerprints, fingerprint),
				},
			},
			(PrintSystemScope.WindowsIpp, Uri uri) => current with
			{
				Windows = current.Windows with
				{
					IppPrinterCertificateFingerprints = TrustCertificatePromptViewModel.WithPrinterFingerprint(current.Windows.IppPrinterCertificateFingerprints, uri, fingerprint),
				},
			},
			(PrintSystemScope.WindowsIpp, null) => current with
			{
				Windows = current.Windows with
				{
					IppTrustedCertificateFingerprints = TrustCertificatePromptViewModel.WithFingerprint(current.Windows.IppTrustedCertificateFingerprints, fingerprint),
				},
			},
			(_, Uri uri) => current with
			{
				Ipp = current.Ipp with
				{
					PrinterCertificateFingerprints = TrustCertificatePromptViewModel.WithPrinterFingerprint(current.Ipp.PrinterCertificateFingerprints, uri, fingerprint),
				},
			},
			(_, null) => current with
			{
				Ipp = current.Ipp with
				{
					TrustedCertificateFingerprints = TrustCertificatePromptViewModel.WithFingerprint(current.Ipp.TrustedCertificateFingerprints, fingerprint),
				},
			},
		};

		return PromptViewModel.FirstError(await this.changes.ApplyAsync(next, cancellationToken));
	}

	/// <summary>
	/// Says whether a saved address is a printer's.
	/// </summary>
	/// <param name="saved">The saved address, as typed.</param>
	/// <param name="printerUri">The printer's address.</param>
	/// <returns>Whether it is.</returns>
	private static bool SameAddress(string saved, Uri printerUri)
	{
		return Uri.TryCreate(saved.Trim(), UriKind.Absolute, out Uri? uri) && uri == printerUri;
	}

	/// <summary>
	/// Trusts at the printer's address only by default, when it can.
	/// </summary>
	/// <param name="value">Where the fingerprint goes.</param>
	partial void OnTargetChanged(PrintSystemChoice value)
	{
		this.TrustAtAddress = this.CanTrustAtAddress;
	}
}
