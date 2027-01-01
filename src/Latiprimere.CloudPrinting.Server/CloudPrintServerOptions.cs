using Latiprimere.CloudPrinting.Server.Resources;

namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// Settings for holding offices' print jobs until each office collects them.
/// </summary>
public sealed class CloudPrintServerOptions
{
	/// <summary>
	/// The longest any of the times can be.
	/// </summary>
	public static readonly TimeSpan MaximumTime = TimeSpan.FromDays(365);

	/// <summary>
	/// The longest <see cref="NotificationWait"/> can be.
	/// </summary>
	public static readonly TimeSpan MaximumNotificationWait = TimeSpan.FromMinutes(5);

	/// <summary>
	/// Gets or sets the folder that printers, jobs and documents are kept in. Everything in it is encrypted. It is
	/// created, for the current user only, if it doesn't exist, and one application at a time can use it. Needed unless
	/// the application has an <see cref="ICloudPrintStore"/> of its own.
	/// </summary>
	public string Directory { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets how long a job waits for its office to collect it. It is then aborted, and its document deleted.
	/// A job that was collected, and then not heard of for as long, ends as unknown and isn't printed again. The
	/// default is 24 hours.
	/// </summary>
	public TimeSpan ExpireAfter { get; set; } = TimeSpan.FromHours(24);

	/// <summary>
	/// Gets or sets how long a finished job can still be asked about, though a printer keeps no more of them than
	/// <see cref="MaxFinishedJobsPerPrinter"/>. Its document and settings are deleted as soon as it finishes. The default
	/// is 7 days.
	/// </summary>
	public TimeSpan KeepFinishedFor { get; set; } = TimeSpan.FromDays(7);

	/// <summary>
	/// Gets or sets how many finished jobs each printer keeps. The ones that finished first are forgotten first, within a
	/// minute or so of going over it. The default is 1,000.
	/// </summary>
	public int MaxFinishedJobsPerPrinter { get; set; } = 1000;

	/// <summary>
	/// Gets or sets how long after an office was last heard from its printers are shown as offline. They take jobs all
	/// the same. It must be longer than <see cref="NotificationWait"/>. The default is 2 minutes.
	/// </summary>
	public TimeSpan OfflineAfter { get; set; } = TimeSpan.FromMinutes(2);

	/// <summary>
	/// Gets or sets how long an office that asks to be told of jobs is kept waiting before it is told there are none, and
	/// asks again. It must be shorter than a reverse proxy in front of the application waits for an answer, which is 60
	/// seconds for nginx. The default is 30 seconds.
	/// </summary>
	public TimeSpan NotificationWait { get; set; } = TimeSpan.FromSeconds(30);

	/// <summary>
	/// Gets or sets the largest document taken, in bytes. The default is 512 MB.
	/// </summary>
	public long MaxDocumentBytes { get; set; } = 512L * 1024 * 1024;

	/// <summary>
	/// Gets or sets how many unfinished jobs an office can have, over all of its printers. The default is 1,000.
	/// </summary>
	public int MaxJobsPerOffice { get; set; } = 1000;

	/// <summary>
	/// Gets or sets how many printers an office can share. The default is 100.
	/// </summary>
	public int MaxPrintersPerOffice { get; set; } = 100;

	/// <summary>
	/// Gets or sets how many requests of an office can be kept waiting for jobs at once. One over the limit is answered at
	/// once, and told to ask again later. An office needs one for each of its printers. The default is 200.
	/// </summary>
	public int MaxWaitsPerOffice { get; set; } = 200;

	/// <summary>
	/// Gets or sets how many unfinished jobs one client can have at an office, so that one can't fill
	/// <see cref="MaxJobsPerOffice"/> alone. It doesn't count for the application's own jobs. The default is 500.
	/// </summary>
	public int MaxJobsPerClient { get; set; } = 500;

	/// <summary>
	/// Gets or sets how many documents one client can be sending at once. One over the limit is told to try again later.
	/// The default is 20.
	/// </summary>
	public int MaxUploadsPerClient { get; set; } = 20;

	/// <summary>
	/// Gets or sets a value indicating whether offices and clients may connect without encryption, for trying things out on one
	/// machine. Documents and credentials can then be read on the way. The default is <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// Behind a reverse proxy that ends the encryption, leave this off and use ASP.NET Core's forwarded headers, which
	/// tell the application that the connection was encrypted.
	/// </remarks>
	public bool AllowHttp { get; set; }

	/// <summary>
	/// Gets or sets the claim that names the office a request comes from. Change it when offices sign in with the
	/// application's own authentication, which gives their name in another claim. The default is
	/// <see cref="CloudPrintOfficeSignInDefaults.OfficeClaimType"/>.
	/// </summary>
	public string OfficeClaimType { get; set; } = CloudPrintOfficeSignInDefaults.OfficeClaimType;

	/// <summary>
	/// Gets or sets the claim that names the client a request comes from. Change it when clients sign in with the
	/// application's own authentication, which gives their name in another claim. The default is
	/// <see cref="CloudPrintClientSignInDefaults.ClientClaimType"/>.
	/// </summary>
	public string ClientClaimType { get; set; } = CloudPrintClientSignInDefaults.ClientClaimType;

	/// <summary>
	/// Gets or sets the claim that names a printer the client can use, such as <c>amsterdam/labels</c>, or an office for
	/// all of its printers, such as <c>amsterdam</c>. A printer's ID does as well. A client can have several, and without any it can use no printer. The
	/// default is <see cref="CloudPrintClientSignInDefaults.PrinterClaimType"/>.
	/// </summary>
	public string PrinterClaimType { get; set; } = CloudPrintClientSignInDefaults.PrinterClaimType;

	/// <summary>
	/// Gets or sets the user name the application's own jobs are submitted under, which the office sees. The default is the name of the user
	/// the application runs as.
	/// </summary>
	public string? UserName { get; set; }

	/// <summary>
	/// Checks the settings.
	/// </summary>
	/// <param name="needsDirectory">Whether <see cref="Directory"/> is needed.</param>
	/// <exception cref="ArgumentException">One isn't valid.</exception>
	internal void Validate(bool needsDirectory)
	{
		if (needsDirectory && string.IsNullOrWhiteSpace(this.Directory))
		{
			throw new ArgumentException(ExceptionMessages.DirectoryMissing);
		}

		if (string.IsNullOrWhiteSpace(this.OfficeClaimType))
		{
			throw new ArgumentException(ExceptionMessages.OfficeClaimTypeMissing);
		}

		if (string.IsNullOrWhiteSpace(this.ClientClaimType) || string.IsNullOrWhiteSpace(this.PrinterClaimType))
		{
			throw new ArgumentException(ExceptionMessages.ClientClaimTypeMissing);
		}

		CloudPrintServerOptions.CheckTime(this.ExpireAfter, CloudPrintServerOptions.MaximumTime, nameof(this.ExpireAfter));
		CloudPrintServerOptions.CheckTime(this.KeepFinishedFor, CloudPrintServerOptions.MaximumTime, nameof(this.KeepFinishedFor));
		CloudPrintServerOptions.CheckTime(this.OfflineAfter, CloudPrintServerOptions.MaximumTime, nameof(this.OfflineAfter));
		CloudPrintServerOptions.CheckTime(this.NotificationWait, CloudPrintServerOptions.MaximumNotificationWait, nameof(this.NotificationWait));

		if (this.OfflineAfter <= this.NotificationWait)
		{
			throw new ArgumentException(ExceptionMessages.OfflineAfterTooShort);
		}

		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.MaxFinishedJobsPerPrinter);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.MaxDocumentBytes);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.MaxJobsPerOffice);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.MaxPrintersPerOffice);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.MaxWaitsPerOffice);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.MaxJobsPerClient);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.MaxUploadsPerClient);
	}

	/// <summary>
	/// Checks a time.
	/// </summary>
	/// <param name="time">The time.</param>
	/// <param name="maximum">The longest it can be.</param>
	/// <param name="name">The setting.</param>
	/// <exception cref="ArgumentOutOfRangeException">It isn't more than nothing, or is longer.</exception>
	private static void CheckTime(TimeSpan time, TimeSpan maximum, string name)
	{
		if (time <= TimeSpan.Zero || time > maximum)
		{
			throw new ArgumentOutOfRangeException(name, time, ExceptionMessages.FormatTimeOutOfRange(name, maximum));
		}
	}
}
