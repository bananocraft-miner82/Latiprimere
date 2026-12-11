using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Rendering.Pdfium;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// PDFium's options on the Settings page: every property of <see cref="PdfiumOptions"/>.
/// </summary>
internal sealed class PdfiumSectionViewModel : SectionViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PdfiumSectionViewModel"/> class.
	/// </summary>
	/// <param name="edited">Tells the page it was edited.</param>
	public PdfiumSectionViewModel(Action edited)
		: base(DemoStrings.PdfiumSectionTitle, SettingsField.Pdfium, edited)
	{
		this.MaxDocumentBytes = new NumberSettingViewModel(SettingsField.PdfiumMaxDocumentBytes, edited);
		this.MaxOpenDocumentBytes = new NumberSettingViewModel(SettingsField.PdfiumMaxOpenDocumentBytes, edited, optional: true);
		this.RenderTimeout = new NumberSettingViewModel(SettingsField.PdfiumRenderTimeout, edited, optional: true);
		this.Load(new PdfiumSettings());
	}

	/// <summary>Gets the largest PDF opened, in bytes.</summary>
	public NumberSettingViewModel MaxDocumentBytes { get; }

	/// <summary>Gets the most the open PDFs may hold together, in bytes: empty for no limit.</summary>
	public NumberSettingViewModel MaxOpenDocumentBytes { get; }

	/// <summary>Gets the longest a band of a page may take to render, in seconds: empty for no limit.</summary>
	public NumberSettingViewModel RenderTimeout { get; }

	/// <summary>
	/// Shows saved settings.
	/// </summary>
	/// <param name="settings">The settings.</param>
	public void Load(PdfiumSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		this.MaxDocumentBytes.Load(settings.MaxDocumentBytes);
		this.MaxOpenDocumentBytes.Load(settings.MaxOpenDocumentBytes);
		this.RenderTimeout.LoadSeconds(settings.RenderTimeout);
	}

	/// <summary>
	/// Reads the settings as edited.
	/// </summary>
	/// <param name="check">Where to record what can't be read.</param>
	/// <returns>The settings.</returns>
	public PdfiumSettings Read(OptionsCheck check)
	{
		PdfiumSettings defaults = new PdfiumSettings();

		return new PdfiumSettings
		{
			MaxDocumentBytes = (int?)this.MaxDocumentBytes.ReadWhole(check, int.MaxValue) ?? defaults.MaxDocumentBytes,
			MaxOpenDocumentBytes = this.MaxOpenDocumentBytes.ReadWhole(check, long.MaxValue),
			RenderTimeout = this.RenderTimeout.ReadSeconds(check, defaults.RenderTimeout),
		};
	}

	/// <inheritdoc/>
	public override void ShowErrors(IReadOnlyDictionary<string, string> errors, ISet<string> shown)
	{
		base.ShowErrors(errors, shown);
		SectionViewModel.Show(errors, shown, this.MaxDocumentBytes);
		SectionViewModel.Show(errors, shown, this.MaxOpenDocumentBytes);
		SectionViewModel.Show(errors, shown, this.RenderTimeout);
	}

	/// <inheritdoc/>
	protected override void LoadDefaults()
	{
		this.Load(new PdfiumSettings());
	}
}
