using Avalonia.Controls;

namespace Latiprimere.Demo.Views;

/// <summary>
/// The prompt that offers to trust a certificate by its fingerprint.
/// </summary>
public sealed partial class TrustCertificatePromptView : UserControl
{
	/// <summary>
	/// Initialises a new instance of the <see cref="TrustCertificatePromptView"/> class.
	/// </summary>
	public TrustCertificatePromptView()
	{
		this.InitializeComponent();
	}
}
