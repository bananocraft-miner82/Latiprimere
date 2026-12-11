using System.Globalization;
using System.Text;
using Latiprimere.Demo.Resources;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// What a printer's health check gave, as the Diagnostics page shows it.
/// </summary>
/// <param name="CheckName">The check's name, as registered, such as <c>latiprimere:ipp:…</c>.</param>
/// <param name="Status">Healthy, degraded or unhealthy.</param>
/// <param name="Description">The check's description.</param>
/// <param name="Duration">How long it took.</param>
/// <param name="Data">The result's data, by its keys.</param>
/// <param name="ExceptionType">The type of the exception it gave, where the printer couldn't be found or read, or null.</param>
/// <param name="ExceptionMessage">That exception's message, or null.</param>
internal sealed record HealthCheckOutcome(
	string CheckName,
	HealthStatus Status,
	string? Description,
	TimeSpan Duration,
	IReadOnlyList<TelemetryTag> Data,
	string? ExceptionType,
	string? ExceptionMessage)
{
	/// <summary>Gets the status in words.</summary>
	public string StatusText
	{
		get
		{
			return this.Status switch
			{
				HealthStatus.Healthy => DemoStrings.HealthHealthy,
				HealthStatus.Degraded => DemoStrings.HealthDegraded,
				_ => DemoStrings.HealthUnhealthy,
			};
		}
	}

	/// <summary>Gets how long it took, as the page shows it.</summary>
	public string DurationText
	{
		get
		{
			return DiagnosticsText.FormatDuration(this.Duration);
		}
	}

	/// <summary>Gets the exception's type and message, or null when there was none.</summary>
	public string? ExceptionText
	{
		get
		{
			return this.ExceptionType == null ? null : $"{this.ExceptionType}: {this.ExceptionMessage}";
		}
	}

	/// <summary>
	/// Gives the result as text, to copy.
	/// </summary>
	/// <returns>The text.</returns>
	public string ToText()
	{
		StringBuilder text = new StringBuilder();

		text.Append(CultureInfo.CurrentCulture, $"{this.CheckName}: {this.StatusText}, {this.DurationText}");

		if (this.Description != null)
		{
			text.AppendLine().Append(CultureInfo.CurrentCulture, $"    {this.Description}");
		}

		foreach (TelemetryTag item in this.Data)
		{
			text.AppendLine().Append(CultureInfo.CurrentCulture, $"    {item.Key}={item.Value}");
		}

		if (this.ExceptionText != null)
		{
			text.AppendLine().Append(CultureInfo.CurrentCulture, $"    {this.ExceptionText}");
		}

		return text.ToString();
	}
}
