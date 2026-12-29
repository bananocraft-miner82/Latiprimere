using Latiprimere.CloudPrinting.Server.Protocol;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// The operations that offices and the application both have. Each reads and writes only the printer that the request
/// was addressed to, in the office it was signed in as.
/// </summary>
internal abstract class PrinterOperations
{
	private const int MaxJobsListed = 2000; // The most jobs told an office or client at once: the first to print, or the last that did

	private readonly bool isForOffice;      // Whether offices ask, rather than the application

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterOperations"/> class.
	/// </summary>
	/// <param name="queue">The printers and jobs.</param>
	/// <param name="isForOffice">Whether offices ask, rather than the application.</param>
	protected PrinterOperations(CloudPrintQueue queue, bool isForOffice)
	{
		this.Queue = queue;
		this.isForOffice = isForOffice;
	}

	/// <summary>
	/// Gets the printers and jobs.
	/// </summary>
	protected CloudPrintQueue Queue { get; }

	/// <summary>
	/// Answers a request.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token that is cancelled when nobody waits for the answer any more.</param>
	/// <returns>The answer.</returns>
	internal async Task<CloudAnswer> AnswerAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		if (!request.HasKnownVersion)
		{
			return new CloudAnswer(IppStatusCode.ServerErrorVersionNotSupported);
		}

		if (request.RequestId <= 0)
		{
			return new CloudAnswer(IppStatusCode.ClientErrorBadRequest, "The request's number isn't above zero.");
		}

		// These two come first, in this order, as the rest can't be read without them (RFC 8011, 4.1.4)
		if (request.OperationAttributes.Names is not ["attributes-charset", "attributes-natural-language", ..])
		{
			return new CloudAnswer(IppStatusCode.ClientErrorBadRequest, "The request doesn't begin with its character set and language.");
		}

		return await this.DispatchAsync(request, cancellationToken).ConfigureAwait(false)
			?? new CloudAnswer(IppStatusCode.ServerErrorOperationNotSupported);
	}

	/// <summary>
	/// Answers a request that says what every request must.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer, or <see langword="null"/> if the operation isn't one of these.</returns>
	protected abstract Task<CloudAnswer?> DispatchAsync(CloudRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Answers with an error if the job isn't there. Another office's job, another printer's, or
	/// another client's isn't.
	/// </summary>
	/// <returns>The answer.</returns>
	protected static CloudAnswer JobNotFound()
	{
		return new CloudAnswer(IppStatusCode.ClientErrorNotFound, "There is no such job.");
	}

	/// <summary>
	/// Finds the job a request is about.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The job, or <see langword="null"/> if its printer has none with that number that whoever asks may
	/// see.</returns>
	protected async Task<CloudJob?> FindJobAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		CloudJob? job = await this.Queue.FindJobAsync(request.OfficeId, request.PrinterName, request.JobId, cancellationToken).ConfigureAwait(false);

		return job is not null && PrinterOperations.IsVisible(job, request) ? job : null;
	}

	/// <summary>
	/// Changes the job a request is about.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="change">Gives the job as it becomes, or <see langword="null"/> if it can't.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The job as it became, or <see langword="null"/> if it can't or isn't there.</returns>
	protected Task<CloudJob?> ChangeJobAsync(CloudRequest request, Func<CloudJob, CloudJob?> change, CancellationToken cancellationToken)
	{
		return this.Queue.ChangeJobAsync(request.OfficeId, request.PrinterName, request.JobId, change, cancellationToken);
	}

	/// <summary>
	/// Describes a job, with its settings.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="request">The request that asks.</param>
	/// <returns>The attributes.</returns>
	protected async Task<IppAttributeSet> DescribeAsync(CloudJob job, CloudRequest request)
	{
		IppAttributeSet set = JobDescription.Describe(job, request.PrinterUri, this.isForOffice, this.Queue.Now);
		IppAttributeSet ticket = job.Ticket.Length == 0 ? new IppAttributeSet() : await IppRawProtocol.FromBytesAsync(job.Ticket).ConfigureAwait(false);

		foreach (string name in ticket.Names.Where(name => !set.Has(name)))
		{
			set.Copy(ticket, name);
		}

		return set;
	}

	/// <summary>
	/// Answers Get-Job-Attributes.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	protected async Task<CloudAnswer> GetJobAttributesAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		CloudJob? job = await this.FindJobAsync(request, cancellationToken).ConfigureAwait(false);

		if (job is null)
		{
			return PrinterOperations.JobNotFound();
		}

		CloudAnswer answer = new CloudAnswer();
		answer.JobAttributes.Add(await this.SelectAsync(job, request, defaults: null).ConfigureAwait(false));

		return answer;
	}

	/// <summary>
	/// Answers Get-Jobs.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The answer.</returns>
	protected async Task<CloudAnswer> GetJobsAsync(CloudRequest request, CancellationToken cancellationToken)
	{
		string which = request.OperationAttributes.GetText("which-jobs") ?? "not-completed";

		Func<CloudJob, bool>? isListed = which switch
		{
			"not-completed" => job => !job.IsFinished,
			"completed"     => job => job.IsFinished,
			"fetchable"     => job => job.IsFetchable,
			"all"           => _ => true,
			_               => null
		};

		if (isListed is null)
		{
			CloudAnswer refusal = new CloudAnswer(IppStatusCode.ClientErrorAttributesOrValuesNotSupported);
			refusal.UnsupportedAttributes.Add(new IppAttributeSet().Copy(request.OperationAttributes, "which-jobs"));

			return refusal;
		}

		int limit = request.OperationAttributes.GetInteger("limit") is int asked and > 0 ? asked : int.MaxValue;
		limit = this.isForOffice || request.ClientId is not null ? Math.Min(limit, PrinterOperations.MaxJobsListed) : limit;

		IReadOnlyList<CloudJob> jobs = await this.Queue
			.GetJobsAsync(request.OfficeId, request.PrinterName, includeFinished: which is "completed" or "all", cancellationToken)
			.ConfigureAwait(false);

		// Unfinished ones as they will print; finished ones, the latest first (RFC 8011, 4.2.6)
		IEnumerable<CloudJob> listed = jobs.Where(job => isListed(job) && PrinterOperations.IsVisible(job, request));
		CloudAnswer answer = new CloudAnswer();

		foreach (CloudJob job in (which == "completed" ? listed.Reverse() : listed).Take(limit))
		{
			answer.JobAttributes.Add(await this.SelectAsync(job, request, defaults: ["job-id", "job-uri"]).ConfigureAwait(false));
		}

		return answer;
	}

	/// <summary>
	/// Checks whether whoever asks may see a job: a client only its own, and the application and the office all.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="request">The request.</param>
	/// <returns>Whether they may.</returns>
	private static bool IsVisible(CloudJob job, CloudRequest request)
	{
		return request.ClientId is null || job.ClientId == request.ClientId;
	}

	/// <summary>
	/// Describes a job as far as a request asks.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="request">The request.</param>
	/// <param name="defaults">What is given if the request doesn't say; <see langword="null"/> for everything.</param>
	/// <returns>The attributes.</returns>
	private async Task<IppAttributeSet> SelectAsync(CloudJob job, CloudRequest request, IReadOnlyList<string>? defaults)
	{
		IppAttributeSet all = await this.DescribeAsync(job, request).ConfigureAwait(false);
		IppAttributeSet own = JobDescription.Describe(job, request.PrinterUri, this.isForOffice, this.Queue.Now);

		return RequestedAttributes.Select(all, request, name => !own.Has(name), defaults);
	}
}
