using System.Diagnostics;
using Latiprimere.Ipp;

namespace Latiprimere.Windows;

/// <summary>
/// What the Windows spooler adds to the catalog's span for a submission (ADR 0065): whether the job went to the
/// queue's printer over IPP or through its driver, and a fall back from one to the other.
/// </summary>
internal static class WindowsTelemetry
{
	/// <summary>The route a job took: <see cref="IppRoute"/> or <see cref="DriverRoute"/>.</summary>
	internal const string RouteTag = "latiprimere.windows.route";

	/// <summary>The job went straight to the queue's printer over IPP.</summary>
	internal const string IppRoute = "ipp";

	/// <summary>The job went through the queue's driver.</summary>
	internal const string DriverRoute = "driver";

	/// <summary>The event for a job meant for the queue's printer over IPP that went through the driver instead.</summary>
	internal const string IppFallbackEvent = "latiprimere.windows.ipp_fallback";

	/// <summary>
	/// Records the route a job took, on the catalog's span.
	/// </summary>
	/// <param name="route"><see cref="IppRoute"/> or <see cref="DriverRoute"/>.</param>
	internal static void RecordRoute(string route)
	{
		IppTelemetry.CurrentSpan?.SetTag(WindowsTelemetry.RouteTag, route);
	}

	/// <summary>
	/// Records a job meant for the queue's printer over IPP that goes through the driver instead, on the catalog's span.
	/// </summary>
	/// <param name="reason">Why: the exception that stopped it going over IPP.</param>
	internal static void RecordIppFallback(Exception reason)
	{
		ActivityTagsCollection tags = new ActivityTagsCollection { { "error.type", reason.GetType().FullName } };
		IppTelemetry.CurrentSpan?.AddEvent(new ActivityEvent(WindowsTelemetry.IppFallbackEvent, tags: tags));
	}
}
