namespace Latiprimere.AppSocket;

/// <summary>
/// Configures the AppSocket print system: the printers reached on port 9100, or another raw port, and how jobs are
/// sent to them.
/// </summary>
/// <remarks>
/// <para>
/// AppSocket, also called raw port 9100 or, by some makers, JetDirect, is a TCP connection with no protocol: the
/// printer's own language is sent, such as ZPL or ESC/POS, and the connection closed. The printer says nothing back
/// about the job, so a job is <see cref="PrintJobState.Completed"/> once it has been sent, not once it has printed.
/// </para>
/// <para>
/// The print system takes a copy of these settings when it is created, so later changes have no effect.
/// </para>
/// </remarks>
public sealed class AppSocketOptions
{
	/// <summary>
	/// The port printers are reached on when an address gives none: 9100.
	/// </summary>
	public const int DefaultPort = 9100;

	/// <summary>
	/// The default longest wait for a connection to a printer to open: 10 seconds.
	/// </summary>
	public static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(10);

	/// <summary>
	/// The default time to keep trying a printer that refuses the connection, as one busy with another computer does:
	/// 2 minutes.
	/// </summary>
	public static readonly TimeSpan DefaultBusyRetryDuration = TimeSpan.FromMinutes(2);

	/// <summary>
	/// The default longest a printer may go without taking any more of a job: 5 minutes, as a printer out of paper or
	/// with its cover open stops taking data until someone sees to it.
	/// </summary>
	public static readonly TimeSpan DefaultUploadStallTimeout = TimeSpan.FromMinutes(5);

	/// <summary>
	/// The default longest wait, once a job has been sent, for the printer to close the connection: 10 seconds.
	/// </summary>
	public static readonly TimeSpan DefaultCloseTimeout = TimeSpan.FromSeconds(10);

	private TimeSpan connectTimeout = AppSocketOptions.DefaultConnectTimeout;         // Backs ConnectTimeout
	private TimeSpan busyRetryDuration = AppSocketOptions.DefaultBusyRetryDuration;   // Backs BusyRetryDuration
	private TimeSpan uploadStallTimeout = AppSocketOptions.DefaultUploadStallTimeout; // Backs UploadStallTimeout
	private TimeSpan closeTimeout = AppSocketOptions.DefaultCloseTimeout;             // Backs CloseTimeout

	/// <summary>
	/// Gets the printers to list and print to.
	/// </summary>
	/// <remarks>
	/// Each address may appear once. The print system checks them when it is created, and throws
	/// <see cref="ArgumentException"/> for one that isn't a <c>socket://host[:port]</c> URI.
	/// </remarks>
	public IList<AppSocketPrinterSettings> Printers { get; } = new List<AppSocketPrinterSettings>();

	/// <summary>
	/// Gets or sets the address of the printer to give as the print system's default, such as
	/// <c>socket://192.168.1.30</c>; one of <see cref="Printers"/>. Defaults to <see langword="null"/>, for no default
	/// printer.
	/// </summary>
	public Uri? DefaultPrinterAddress { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether a printer identifier may name any address (<c>socket://host:port</c>),
	/// not only one in <see cref="Printers"/>. Defaults to <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// A job to such a printer sends its bytes, unchanged, to whatever host and port the identifier names. When
	/// identifiers can come from outside the application, such as from a web request, that would let others send data
	/// of their choosing to internal services (server-side request forgery). Turn this on only when every identifier
	/// the application looks up is trusted. Otherwise a lookup of an unlisted address finds no printer, without
	/// connecting.
	/// </remarks>
	public bool AllowAnyPrinterAddress { get; set; }

	/// <summary>
	/// Gets or sets the longest wait for a connection to a printer to open. Defaults to
	/// <see cref="DefaultConnectTimeout"/>, 10 seconds.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is zero or negative, or longer than about 24 days.</exception>
	public TimeSpan ConnectTimeout
	{
		get
		{
			return this.connectTimeout;
		}
		set
		{
			AppSocketOptions.CheckPositive(value);

			this.connectTimeout = value;
		}
	}

	/// <summary>
	/// Gets or sets how long to keep trying a printer that refuses the connection, or closes it before taking
	/// anything, as many do while they are busy with another computer. Defaults to
	/// <see cref="DefaultBusyRetryDuration"/>, 2 minutes; <see cref="TimeSpan.Zero"/> tries once.
	/// </summary>
	/// <remarks>
	/// Nothing is sent again once the printer has taken any of the job, as that could print it twice.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is negative, or longer than about 24 days.</exception>
	public TimeSpan BusyRetryDuration
	{
		get
		{
			return this.busyRetryDuration;
		}
		set
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
			ArgumentOutOfRangeException.ThrowIfGreaterThan(value, TimeSpan.FromMilliseconds(int.MaxValue));

			this.busyRetryDuration = value;
		}
	}

	/// <summary>
	/// Gets or sets the longest a printer may go without taking any more of a job before the job fails. Defaults to
	/// <see cref="DefaultUploadStallTimeout"/>, 5 minutes; <see cref="Timeout.InfiniteTimeSpan"/> waits as long as
	/// the printer takes.
	/// </summary>
	/// <remarks>
	/// A job is written 64 KiB at a time, and each part must be taken within this time, so it limits a lack of
	/// progress, not the whole job: a printer that reads a large job only as fast as it prints takes as long as it
	/// needs.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is zero or negative, other than
	/// <see cref="Timeout.InfiniteTimeSpan"/>, or longer than about 24 days.</exception>
	public TimeSpan UploadStallTimeout
	{
		get
		{
			return this.uploadStallTimeout;
		}
		set
		{
			if (value != Timeout.InfiniteTimeSpan)
			{
				AppSocketOptions.CheckPositive(value);
			}

			this.uploadStallTimeout = value;
		}
	}

	/// <summary>
	/// Gets or sets the longest wait, once a job has been sent, for the printer to close the connection. Defaults to
	/// <see cref="DefaultCloseTimeout"/>, 10 seconds.
	/// </summary>
	/// <remarks>
	/// Many printers never close the connection, so the wait running out ends the job well, as the printer closing it
	/// does. Waiting, rather than closing at once, lets the printer read the end of the job: closing a connection
	/// that has data still unread resets it on some systems, and the printer can then lose the end of the job.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is negative, or longer than about 24 days.</exception>
	public TimeSpan CloseTimeout
	{
		get
		{
			return this.closeTimeout;
		}
		set
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
			ArgumentOutOfRangeException.ThrowIfGreaterThan(value, TimeSpan.FromMilliseconds(int.MaxValue));

			this.closeTimeout = value;
		}
	}

	/// <summary>
	/// Gets or sets a value indicating whether reading a printer's status opens a connection to it, and closes it
	/// without sending anything, to see whether it answers. Defaults to <see langword="true"/>.
	/// </summary>
	/// <remarks>
	/// A printer that answers is <see cref="PrinterState.Idle"/>, or <see cref="PrinterState.Processing"/> while this
	/// print system is sending it a job; one that doesn't answer, or refuses, gives a <see cref="PrintException"/>.
	/// A printer that serves one connection at a time may refuse another computer's job while the connection is open.
	/// Turned off, the printer's status is always <see cref="PrinterState.Unknown"/>, unless a job is being sent.
	/// </remarks>
	public bool CheckConnectionForStatus { get; set; } = true;

	/// <summary>
	/// Throws if a time is zero, negative, or longer than <see cref="CancellationTokenSource.CancelAfter(TimeSpan)"/>
	/// takes.
	/// </summary>
	/// <param name="value">The time.</param>
	/// <exception cref="ArgumentOutOfRangeException">The time is out of range.</exception>
	private static void CheckPositive(TimeSpan value)
	{
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(value, TimeSpan.FromMilliseconds(int.MaxValue));
	}
}
