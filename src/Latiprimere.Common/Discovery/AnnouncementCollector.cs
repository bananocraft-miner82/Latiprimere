using Tmds.MDns;

namespace Latiprimere;

/// <summary>
/// Keeps the current DNS-SD services reported by a service browser's events, safely across threads.
/// </summary>
/// <remarks>
/// Announcements are copied when their event arrives, because the browser later changes the same objects: stopping
/// it marks every announcement as removed.
/// </remarks>
internal sealed class AnnouncementCollector
{
	/// <summary>
	/// The most services kept from one browse: 1,000, far more than one network's devices. Each is copied and may be
	/// asked for its attributes, so a flood of announcements would otherwise cost memory and connections.
	/// </summary>
	internal const int MaxServices = 1_000;

	/// <summary>
	/// The most announcements of the wanted service kept as they arrived, changes included: far more than one device
	/// makes in a search, on every interface, with and without TLS.
	/// </summary>
	internal const int MaxWantedAnnouncements = 64;

	private readonly Lock gate = new Lock(); // Guards the dictionary and the list, which browser threads update
	private readonly Dictionary<(string Instance, string Type), DnsSdService> services =
		new Dictionary<(string Instance, string Type), DnsSdService>(); // Current services, copied, by identity
	private readonly List<DnsSdService> wantedAnnouncements = new List<DnsSdService>(); // Each wanted one, as it came
	private readonly Func<DnsSdService, bool>? isWanted; // Recognises the service being looked for, if any
	private readonly TaskCompletionSource wantedServiceFound =
		new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); // Completes when it appears

	/// <summary>
	/// Initialises a new instance of the <see cref="AnnouncementCollector"/> class.
	/// </summary>
	/// <param name="isWanted">
	/// Recognises a service being looked for, to complete <see cref="WantedServiceFound"/> when it is announced; or
	/// <see langword="null"/> to collect everything for as long as the browser runs.
	/// </param>
	public AnnouncementCollector(Func<DnsSdService, bool>? isWanted = null)
	{
		this.isWanted = isWanted;
	}

	/// <summary>
	/// Gets a task that completes when a wanted service is announced. Never completes without a wanted-service test.
	/// </summary>
	public Task WantedServiceFound
	{
		get
		{
			return this.wantedServiceFound.Task;
		}
	}

	/// <summary>
	/// Records a new or changed announcement.
	/// </summary>
	/// <param name="sender">The service browser.</param>
	/// <param name="e">The announcement.</param>
	public void Browser_ServiceAdded(object? sender, ServiceAnnouncementEventArgs e)
	{
		this.Add(AnnouncementCollector.ToService(e.Announcement));
	}

	/// <summary>
	/// Forgets a service that has gone.
	/// </summary>
	/// <param name="sender">The service browser.</param>
	/// <param name="e">The announcement.</param>
	public void Browser_ServiceRemoved(object? sender, ServiceAnnouncementEventArgs e)
	{
		this.Remove(AnnouncementCollector.ToService(e.Announcement));
	}

	/// <summary>
	/// Records a new or changed service, and completes <see cref="WantedServiceFound"/> if it is the one wanted.
	/// </summary>
	/// <param name="service">The service.</param>
	public void Add(DnsSdService service)
	{
		this.AddRange([service]);
	}

	/// <summary>
	/// Records services that came in one reply, and only then completes <see cref="WantedServiceFound"/> if one is
	/// wanted: a search that stops there has the others too, such as the same printer's encrypted address.
	/// </summary>
	/// <param name="found">The services.</param>
	public void AddRange(IReadOnlyList<DnsSdService> found)
	{
		ArgumentNullException.ThrowIfNull(found);

		bool anyWanted = false;

		foreach (DnsSdService service in found)
		{
			anyWanted |= this.Record(service);
		}

		if (anyWanted)
		{
			this.wantedServiceFound.TrySetResult();
		}
	}

	/// <summary>
	/// Forgets a service that has gone.
	/// </summary>
	/// <param name="service">The service.</param>
	public void Remove(DnsSdService service)
	{
		lock (this.gate)
		{
			this.services.Remove(AnnouncementCollector.KeyOf(service));
		}
	}

	/// <summary>
	/// Returns a snapshot of the current services.
	/// </summary>
	/// <returns>The services.</returns>
	public IReadOnlyList<DnsSdService> GetServices()
	{
		lock (this.gate)
		{
			return this.services.Values.ToList();
		}
	}

	/// <summary>
	/// Returns every announcement of a wanted service, in the order they came, up to
	/// <see cref="MaxWantedAnnouncements"/>: one that was since changed, replaced or removed among the services too.
	/// </summary>
	/// <returns>The announcements.</returns>
	public IReadOnlyList<DnsSdService> GetWantedAnnouncements()
	{
		lock (this.gate)
		{
			return this.wantedAnnouncements.ToList();
		}
	}

	/// <summary>
	/// Records one service.
	/// </summary>
	/// <param name="service">The service.</param>
	/// <returns>Whether it is a wanted one.</returns>
	private bool Record(DnsSdService service)
	{
		bool wanted = this.isWanted is not null && this.isWanted(service);

		lock (this.gate)
		{
			(string Instance, string Type) key = AnnouncementCollector.KeyOf(service);

			// Anyone on the network can announce, so a flood of made-up names stops at the most kept. A service already
			// kept is still updated, and the one looked for is kept whatever else has been announced
			if (this.services.Count >= AnnouncementCollector.MaxServices && !wanted && !this.services.ContainsKey(key))
			{
				return false;
			}

			this.services[key] = service;

			// Kept apart as well, as a later announcement under the same name replaces an earlier one among the services
			if (wanted && this.wantedAnnouncements.Count < AnnouncementCollector.MaxWantedAnnouncements)
			{
				this.wantedAnnouncements.Add(service);
			}
		}

		return wanted;
	}

	/// <summary>
	/// Copies a Tmds.MDns announcement into the library-independent, immutable form.
	/// </summary>
	/// <param name="announcement">The announcement.</param>
	/// <returns>The service.</returns>
	private static DnsSdService ToService(ServiceAnnouncement announcement)
	{
		return new DnsSdService
		{
			Instance    = announcement.Instance,
			ServiceType = announcement.Type,
			Hostname    = AnnouncementCollector.JoinHostname(announcement.Hostname, announcement.Domain),
			Port        = announcement.Port,
			Addresses   = announcement.Addresses?.ToList() ?? [],
			Txt         = announcement.Txt?.ToList() ?? []
		};
	}

	/// <summary>
	/// Puts the SRV record's host name back together: Tmds.MDns gives its first label as the host name and the rest
	/// as the domain, so <c>printer.local.</c> arrives as <c>printer</c> and <c>local</c>.
	/// </summary>
	/// <param name="hostname">The host name's first label.</param>
	/// <param name="domain">The rest of the name, such as <c>local</c>, with or without a trailing dot.</param>
	/// <returns>The full host name, such as <c>printer.local</c>; or <see langword="null"/> without a host name.</returns>
	/// <remarks>
	/// Without its domain, a name such as <c>printer</c> rarely resolves, and devices that guard against DNS
	/// rebinding refuse it in the HTTP <c>Host</c> header: ippeveprinter answers 400 for any name not ending in
	/// <c>.local</c>.
	/// </remarks>
	internal static string? JoinHostname(string? hostname, string? domain)
	{
		if (string.IsNullOrWhiteSpace(hostname))
		{
			return null;
		}

		string trimmedDomain = domain?.Trim().Trim('.') ?? string.Empty;
		string trimmedHostname = hostname.Trim().TrimEnd('.');

		return trimmedDomain.Length == 0 ? trimmedHostname : $"{trimmedHostname}.{trimmedDomain}";
	}

	/// <summary>
	/// Identifies a service by instance name and type, ignoring case as DNS does.
	/// </summary>
	/// <param name="service">The service.</param>
	/// <returns>The key.</returns>
	private static (string Instance, string Type) KeyOf(DnsSdService service)
	{
		return (service.Instance.ToUpperInvariant(), service.ServiceType.ToUpperInvariant());
	}
}
