using System.Globalization;

namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// Decides what a fake scanner does: it keeps its scans, and takes paper from its feeder. The caller makes sure only
/// one request is decided at a time.
/// </summary>
internal sealed class ScanResponder
{
	private readonly FakeScannerProfile profile;                  // What the scanner is
	private readonly FakeScannerBehaviour behaviour;              // What it does
	private readonly List<FakeScanJob> jobs = new List<FakeScanJob>(); // Every scan, the latest last

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanResponder"/> class.
	/// </summary>
	/// <param name="profile">What the scanner is.</param>
	/// <param name="behaviour">What it does.</param>
	internal ScanResponder(FakeScannerProfile profile, FakeScannerBehaviour behaviour)
	{
		this.profile = profile;
		this.behaviour = behaviour;
	}

	/// <summary>Gets a value indicating whether paper has jammed.</summary>
	private bool IsJammed
	{
		get
		{
			return this.behaviour.JamsAfterPages is not null && this.jobs.Exists(job => job.State == "Aborted");
		}
	}

	/// <summary>
	/// Writes the scanner's status.
	/// </summary>
	/// <param name="path">The scanner's path.</param>
	/// <param name="now">The time.</param>
	/// <returns>The XML.</returns>
	internal string GetStatus(string path, DateTimeOffset now)
	{
		FakeScanJob? active = this.jobs.Find(job => job.IsActive);
		string state = this.IsJammed || this.behaviour.IsStopped ? "Stopped" : active is not null ? "Processing" : "Idle";
		string? feederState = null;

		if (this.profile.FeederSimplex is not null)
		{
			feederState = this.behaviour.IsStopped ? "ScannerAdfJam"
				: this.IsJammed && this.behaviour.Guesses.StoppedFeederState is string stopped ? stopped
				: active?.Settings.InputSource == "Feeder" ? "ScannerAdfProcessing"
				: this.behaviour.SheetsInFeeder > 0 ? "ScannerAdfLoaded"
				: "ScannerAdfEmpty";
		}

		return EsclAnswers.WriteStatus(this.profile, state, feederState, this.jobs.AsEnumerable().Reverse(), path, now);
	}

	/// <summary>
	/// Starts a scan.
	/// </summary>
	/// <param name="settings">How it is asked for, or <see langword="null"/> if it can't be read.</param>
	/// <param name="now">The time.</param>
	/// <returns>The HTTP status, with the scan if it started.</returns>
	internal (int Status, FakeScanJob? Job) Start(FakeScanSettings? settings, DateTimeOffset now)
	{
		if (settings is null)
		{
			return (400, null);
		}

		if (this.behaviour.BusyScans > 0)
		{
			this.behaviour.BusyScans--;

			return (this.behaviour.Guesses.BusyStatus, null);
		}

		bool isBusy = this.jobs.Exists(active => active.IsActive);

		if (isBusy && !this.behaviour.LosesScansWhenBusy)
		{
			return (this.behaviour.Guesses.BusyStatus, null);
		}

		if (this.behaviour is { IsStopped: true, SaysBusyWhenStopped: true })
		{
			return (503, null);
		}

		if (!settings.IsOfferedBy(this.profile))
		{
			return (this.behaviour.Guesses.RefusedSettingsStatus, null);
		}

		if (settings.InputSource == "Feeder" && this.behaviour.SheetsInFeeder == 0 && this.behaviour.Guesses.EmptyFeederStatus is int emptyStatus)
		{
			return (emptyStatus, null);
		}

		int number = this.jobs.Count + 1;

		// Said to have started, but listed as given up: the status is all that tells
		bool isLost = this.behaviour.IsStopped || isBusy;
		FakeScanJob job = new FakeScanJob
		{
			Id        = this.profile.HasUuidJobs
				? "urn:uuid:4509a320-00a0-008f-00b6-" + number.ToString("x12", CultureInfo.InvariantCulture)
				: (1000 + number).ToString(CultureInfo.InvariantCulture),
			Settings  = settings,
			StartedAt = now,
			State     = isLost ? "Aborted" : "Processing",
			EndReason = isLost ? "JobCanceledAtDevice" : null
		};

		this.jobs.Add(job);

		return (201, job);
	}

	/// <summary>
	/// Scans the next document.
	/// </summary>
	/// <param name="id">The scan's ID.</param>
	/// <returns>The HTTP status, with the document if there is one.</returns>
	internal (int Status, byte[]? Document, string? ContentType) GetNextDocument(string id)
	{
		FakeScanJob? job = this.jobs.Find(candidate => candidate.Id == id);

		if (job is null || !job.IsActive)
		{
			// A scan that jammed goes on saying so; one that ended any other way has no more pages
			return (job is { State: "Aborted", EndReason: null } ? this.behaviour.Guesses.JamStatus : 404, null, null);
		}

		if (job.NotReadyAnswers < this.behaviour.NotReadyAnswersPerPage)
		{
			job.NotReadyAnswers++;

			return (503, null, null);
		}

		job.NotReadyAnswers = 0;

		if (this.behaviour.StopsOnEmptyFeeder && job.Settings.InputSource == "Feeder" && job.Images == 0 && this.behaviour.SheetsInFeeder == 0)
		{
			job.State = "Aborted";
			job.EndReason = "JobCanceledAtDevice";
			this.behaviour.IsStopped = true;

			return (200, [], "image/jpeg");
		}

		bool isPdf = job.Settings.DocumentFormat == "application/pdf";
		List<byte[]> images = new List<byte[]>();
		int width = ScanResponder.ToPixels(job.Settings.Width, job.Settings.XResolution);
		int height = ScanResponder.ToPixels(job.Settings.Height, job.Settings.YResolution);

		// A PDF has every page in one document; as JPEG, each is a document of its own
		while ((isPdf || images.Count == 0) && this.TryFeed(job))
		{
			images.Add(FakePages.CreateJpeg(job.Images, width, height, job.Settings.XResolution, job.Settings.YResolution, job.Settings.ColorMode == "RGB24"));
		}

		if (!job.IsActive)
		{
			return (this.behaviour.Guesses.JamStatus, null, null);
		}

		if (images.Count == 0)
		{
			job.State = "Completed";

			return (404, null, null);
		}

		job.Documents++;

		return isPdf
			? (200, FakePages.CreatePdf(images, width, height, job.Settings), "application/pdf")
			: (200, images[0], "image/jpeg");
	}

	/// <summary>
	/// Ends a scan.
	/// </summary>
	/// <param name="id">The scan's ID.</param>
	/// <returns>The HTTP status: 200 if it was going on, 404 if it had finished, as the client in source A expects.</returns>
	internal int End(string id)
	{
		FakeScanJob? job = this.jobs.Find(candidate => candidate.Id == id);

		if (job is null || !job.IsActive)
		{
			return 404;
		}

		job.State = "Canceled";
		job.EndReason = "JobCanceledByUser";

		return 200;
	}

	/// <summary>
	/// Scans the next side of paper, if there is one.
	/// </summary>
	/// <param name="job">The scan, aborted if the paper jams.</param>
	/// <returns>Whether there was one.</returns>
	private bool TryFeed(FakeScanJob job)
	{
		bool isFromFeeder = job.Settings.InputSource == "Feeder";
		bool hasNext = isFromFeeder ? job.HasOtherSide || this.behaviour.SheetsInFeeder > 0 : job.Images == 0;

		if (!hasNext)
		{
			return false;
		}

		if (isFromFeeder && job.Images == this.behaviour.JamsAfterPages)
		{
			job.State = "Aborted";

			return false;
		}

		if (isFromFeeder && !job.HasOtherSide)
		{
			this.behaviour.SheetsInFeeder--;
			job.HasOtherSide = job.Settings.Duplex;
		}
		else
		{
			job.HasOtherSide = false;
		}

		job.Images++;

		return true;
	}

	/// <summary>
	/// Turns a length into pixels.
	/// </summary>
	/// <param name="units">The length, in 300ths of an inch.</param>
	/// <param name="resolution">The dots per inch.</param>
	/// <returns>The pixels, at least 1.</returns>
	private static int ToPixels(int units, int resolution)
	{
		return Math.Max(1, (int)((long)units * resolution / FakeScanSettings.UnitsPerInch));
	}
}
