using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Designer.Resources;

namespace Latiprimere.Designer.Printing;

/// <summary>
/// The print dialog (ADR 0081, D11): the printer, its paper, the copies and the pages, and nothing more, as the demo
/// shows every other option.
/// </summary>
internal sealed partial class PrintDialogViewModel : ObservableObject
{
	/// <summary>The most copies asked for at once.</summary>
	public const int MaxCopies = 999;

	/// <summary>Printing.</summary>
	private readonly IPrinting printing;

	/// <summary>The document, as PDF.</summary>
	private readonly byte[] pdf;

	/// <summary>The paper the document is designed on, chosen when the printer has it.</summary>
	private readonly MediaSize designedOn;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintDialogViewModel"/> class.
	/// </summary>
	/// <param name="printing">Printing.</param>
	/// <param name="pdf">The document, as PDF.</param>
	/// <param name="designedOn">The paper the document is designed on.</param>
	/// <param name="jobName">The job's name, as the printer's queue shows it.</param>
	public PrintDialogViewModel(IPrinting printing, byte[] pdf, MediaSize designedOn, string jobName)
	{
		ArgumentNullException.ThrowIfNull(printing);
		ArgumentNullException.ThrowIfNull(pdf);
		ArgumentNullException.ThrowIfNull(designedOn);

		this.printing = printing;
		this.pdf = pdf;
		this.designedOn = designedOn;
		this.JobName = jobName;
	}

	/// <summary>Gets the job's name.</summary>
	public string JobName { get; }

	/// <summary>Gets the printers found.</summary>
	public ObservableCollection<PrinterInfo> Printers { get; } = new ObservableCollection<PrinterInfo>();

	/// <summary>Gets the chosen printer's paper.</summary>
	public ObservableCollection<MediaSize> Papers { get; } = new ObservableCollection<MediaSize>();

	/// <summary>Gets or sets the printer chosen.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(PrintCommand))]
	public partial PrinterInfo? SelectedPrinter { get; set; }

	/// <summary>Gets or sets the paper chosen, or <see langword="null"/> for the printer's own.</summary>
	[ObservableProperty]
	public partial MediaSize? SelectedPaper { get; set; }

	/// <summary>Gets or sets how many copies.</summary>
	[ObservableProperty]
	public partial decimal? Copies { get; set; } = 1;

	/// <summary>Gets or sets the pages, such as <c>1-3, 5</c>, or empty for all.</summary>
	[ObservableProperty]
	public partial string Pages { get; set; } = string.Empty;

	/// <summary>Gets or sets a value indicating whether printers or paper are being read, or the job sent.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(PrintCommand))]
	public partial bool IsBusy { get; set; }

	/// <summary>Gets or sets what went wrong, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial string? Error { get; set; }

	/// <summary>Gets the reading of the chosen printer's paper, started when a printer is chosen.</summary>
	public Task PaperTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets or sets a value indicating whether the job was sent, so the dialog closes.</summary>
	[ObservableProperty]
	public partial bool IsPrinted { get; set; }

	/// <summary>
	/// Reads the pages a range of text names, such as <c>1-3, 5</c>.
	/// </summary>
	/// <param name="text">The text; empty for every page.</param>
	/// <returns>The ranges, or <see langword="null"/> if the text isn't pages in order.</returns>
	public static IReadOnlyList<PageRange>? ParsePages(string? text)
	{
		List<PageRange> ranges = [];

		foreach (string part in (text ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			string[] ends = part.Split('-', StringSplitOptions.TrimEntries);

			if (ends.Length > 2
				|| !int.TryParse(ends[0], NumberStyles.None, CultureInfo.CurrentCulture, out int first)
				|| !int.TryParse(ends[^1], NumberStyles.None, CultureInfo.CurrentCulture, out int last)
				|| first < 1 || last < first || (ranges.Count > 0 && first <= ranges[^1].Last))
			{
				return null;
			}

			ranges.Add(new PageRange(first, last));
		}

		return ranges;
	}

	/// <summary>
	/// Finds the printers, choosing the default.
	/// </summary>
	/// <param name="cancellationToken">Stops it.</param>
	/// <returns>A task that completes when they're found.</returns>
	public async Task LoadAsync(CancellationToken cancellationToken)
	{
		this.IsBusy = true;
		this.Error = null;

		try
		{
			IReadOnlyList<PrinterInfo> printers = await this.printing.GetPrintersAsync(cancellationToken);
			this.Printers.Clear();

			foreach (PrinterInfo printer in printers)
			{
				this.Printers.Add(printer);
			}

			this.Error = printers.Count == 0 ? AppStrings.PrintNoPrinters : null;
			this.SelectedPrinter = printers.Count > 0 ? printers[0] : null;
		}
		catch (PrintException exception)
		{
			this.Error = string.Format(CultureInfo.CurrentCulture, AppStrings.PrintFailed, exception.Message);
		}
		finally
		{
			this.IsBusy = false;
		}

		await this.PaperTask;
	}

	/// <summary>
	/// Reads the chosen printer's paper, choosing the size the document is designed on when it has it.
	/// </summary>
	/// <param name="cancellationToken">Stops it.</param>
	/// <returns>A task that completes when it's read.</returns>
	public async Task LoadPaperAsync(CancellationToken cancellationToken)
	{
		this.Papers.Clear();
		this.SelectedPaper = null;

		if (this.SelectedPrinter is not PrinterInfo printer)
		{
			return;
		}

		this.IsBusy = true;

		try
		{
			foreach (MediaSize size in await this.printing.GetPaperAsync(printer.Id, this.designedOn, cancellationToken))
			{
				this.Papers.Add(size);
			}

			this.SelectedPaper = this.Papers.FirstOrDefault(size => size.Name == this.designedOn.Name) ?? this.Papers.FirstOrDefault();
		}
		finally
		{
			this.IsBusy = false;
		}
	}

	/// <summary>
	/// Sends the document to the chosen printer, as set.
	/// </summary>
	/// <param name="cancellationToken">Stops it.</param>
	/// <returns>A task that completes once it's sent, or refused.</returns>
	[RelayCommand(CanExecute = nameof(CanPrint))]
	private async Task PrintAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<PageRange>? pages = PrintDialogViewModel.ParsePages(this.Pages);

		if (pages is null)
		{
			this.Error = AppStrings.PrintPagesInvalid;

			return;
		}

		if (this.Copies is not decimal copies || copies < 1 || copies > PrintDialogViewModel.MaxCopies || copies != decimal.Truncate(copies))
		{
			this.Error = string.Format(CultureInfo.CurrentCulture, AppStrings.PrintCopiesInvalid, PrintDialogViewModel.MaxCopies);

			return;
		}

		PrintOptions options = new PrintOptions
		{
			JobName = this.JobName,
			Copies = (int)copies,
			PageRanges = pages,
			MediaSize = this.SelectedPaper,
		};

		this.IsBusy = true;
		this.Error = null;

		try
		{
			await this.printing.PrintAsync(this.SelectedPrinter!.Id, this.pdf, options, cancellationToken);
			this.IsPrinted = true;
		}
		catch (Exception exception) when (exception is PrintException or NotSupportedException)
		{
			this.Error = string.Format(CultureInfo.CurrentCulture, AppStrings.PrintFailed, exception.Message);
		}
		finally
		{
			this.IsBusy = false;
		}
	}

	/// <summary>
	/// Gets a value indicating whether a printer is chosen and nothing is under way.
	/// </summary>
	/// <returns>Whether it can print.</returns>
	private bool CanPrint()
	{
		return this.SelectedPrinter is not null && !this.IsBusy;
	}

	/// <summary>
	/// Reads the paper of another printer chosen.
	/// </summary>
	/// <param name="value">The printer.</param>
	partial void OnSelectedPrinterChanged(PrinterInfo? value)
	{
		this.PaperTask = this.LoadPaperAsync(CancellationToken.None);
	}
}
