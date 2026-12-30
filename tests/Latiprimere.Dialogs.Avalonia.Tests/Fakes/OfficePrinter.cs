namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// A printer that says what it can do, and takes jobs.
/// </summary>
internal sealed class OfficePrinter : IPrinter, IPrinterSettingsWindow
{
	/// <inheritdoc/>
	public PrinterInfo Info { get; init; } = new PrinterInfo { Id = "test:office", Name = "Office" };

	/// <inheritdoc/>
	public PrintOptionKinds AppliedOptions { get; init; } = (PrintOptionKinds)~0L;

	/// <summary>Gets or sets what waits before it says what it can do, or <see langword="null"/>.</summary>
	public Task? Answering { get; set; }

	/// <summary>Gets or sets what becomes of a job sent, or <see langword="null"/> to take it.</summary>
	public Func<CancellationToken, Task<IPrintJob>>? Submitting { get; set; }

	/// <summary>Gets or sets what the user does in its driver's window, or <see langword="null"/> for a printer without
	/// one.</summary>
	public Func<PrintOptions, CancellationToken, Task<PrintOptions?>>? ChangingSettings { get; set; }

	/// <summary>Gets the jobs sent: the document's bytes and the options.</summary>
	public List<(byte[] Document, PrintOptions Options)> Submitted { get; } = [];

	/// <summary>Gets what it can do.</summary>
	public PrinterCapabilities Capabilities { get; init; } = new PrinterCapabilities { DefaultMediaSize = MediaSize.A4 };

	/// <summary>Gets the area it gives when asked, as a Windows queue does, or <see langword="null"/>.</summary>
	public PrintableArea? Area { get; init; }

	/// <summary>Gets the failure it answers with, or <see langword="null"/>.</summary>
	public PrintException? Failure { get; init; }

	/// <summary>Gets how many times it was asked what it can do.</summary>
	public int CapabilityReads { get; private set; }

	/// <summary>Gets how many times it was asked for an area.</summary>
	public int AreaReads { get; private set; }

	/// <inheritdoc/>
	public async Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		using MemoryStream document = new MemoryStream();
		await content.Content.CopyToAsync(document, cancellationToken);
		this.Submitted.Add((document.ToArray(), options));

		return this.Submitting is null ? new OfficeJob() : await this.Submitting(cancellationToken);
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		return typeof(T) == typeof(IPrinterSettingsWindow) && this.ChangingSettings is null ? null : this as T;
	}

	/// <inheritdoc/>
	public Task<PrintOptions?> ShowSettingsAsync(PrintOptions options, nint ownerWindow = 0, CancellationToken cancellationToken = default)
	{
		return this.ChangingSettings?.Invoke(options, cancellationToken) ?? throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public async Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		this.CapabilityReads++;

		if (this.Answering is not null)
		{
			await this.Answering;
		}

		return this.Failure is null ? this.Capabilities : throw this.Failure;
	}

	/// <inheritdoc/>
	public Task<PrintableArea?> GetPrintableAreaAsync(MediaSize size, CancellationToken cancellationToken = default)
	{
		this.AreaReads++;

		return Task.FromResult(this.Area);
	}
}
