using System.Diagnostics;

namespace Latiprimere;

/// <summary>
/// What a catalog, of printers or of scanners, takes for a failure of one of its systems, and how a failure is
/// recorded on a span (ADR 0008, ADR 0065).
/// </summary>
/// <remarks>
/// A failure is recorded by its exception's type alone, never its message, as some messages repeat a value the
/// application gave.
/// </remarks>
internal static class CatalogFailures
{
	/// <summary>OpenTelemetry's event for an exception, which carries only its type here.</summary>
	internal const string ExceptionEvent = "exception";

	/// <summary>OpenTelemetry's attribute for an exception's type, on its event.</summary>
	internal const string ExceptionTypeTag = "exception.type";

	/// <summary>OpenTelemetry's attribute for the kind of failure: the exception's full type name.</summary>
	internal const string ErrorTypeTag = "error.type";

	/// <summary>Set on a span the caller cancelled, which isn't a failure.</summary>
	internal const string CallerCanceledTag = "latiprimere.caller_canceled";

	/// <summary>
	/// Checks whether an exception that isn't one of Latiprimere's own is a failure of a system's surroundings, as
	/// Latiprimere's are: the network, a file, the operating system, or a timeout. A bug, such as
	/// <see cref="InvalidOperationException"/>, passes through to be seen, as does the caller's cancellation.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	/// <returns>Whether it is such a failure.</returns>
	internal static bool IsFailureOfSurroundings(Exception exception, CancellationToken cancellationToken)
	{
		return exception switch
		{
			OperationCanceledException => !cancellationToken.IsCancellationRequested,
			System.Net.Sockets.SocketException or IOException or HttpRequestException or TimeoutException => true,
			UnauthorizedAccessException or System.ComponentModel.Win32Exception => true,
			_ => false
		};
	}

	/// <summary>
	/// Checks whether an exception is the caller's own cancellation, which isn't a failure.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	/// <returns>Whether the caller cancelled.</returns>
	internal static bool IsCanceledByCaller(Exception exception, CancellationToken cancellationToken)
	{
		return exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
	}

	/// <summary>
	/// Gives the kind of failure, as OpenTelemetry's <c>error.type</c> asks: the exception's full type name.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>The type name.</returns>
	internal static string GetErrorType(Exception exception)
	{
		return exception.GetType().FullName ?? exception.GetType().Name;
	}

	/// <summary>
	/// Records how an operation ended in an exception: as a failure, with its status, the kind of failure and an
	/// exception event carrying only the type; or, when the caller cancelled, as that.
	/// </summary>
	/// <param name="activity">The span, or <see langword="null"/> if nothing listens.</param>
	/// <param name="exception">The exception.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	internal static void RecordException(Activity? activity, Exception exception, CancellationToken cancellationToken)
	{
		if (activity is null)
		{
			return;
		}

		if (CatalogFailures.IsCanceledByCaller(exception, cancellationToken))
		{
			activity.SetTag(CatalogFailures.CallerCanceledTag, true);

			return;
		}

		// The type alone: a message may repeat a value the application gave
		string errorType = CatalogFailures.GetErrorType(exception);
		activity.SetStatus(ActivityStatusCode.Error);
		activity.SetTag(CatalogFailures.ErrorTypeTag, errorType);
		activity.AddEvent(new ActivityEvent(CatalogFailures.ExceptionEvent, tags: new ActivityTagsCollection { { CatalogFailures.ExceptionTypeTag, errorType } }));
	}
}
