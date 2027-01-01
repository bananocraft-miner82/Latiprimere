using System.Net.NetworkInformation;
using System.Net.Sockets;
using Tmds.MDns;

namespace Latiprimere;

/// <summary>
/// Browses for DNS-SD services over multicast DNS, asking in two ways at once: from multicast DNS's own port, which
/// devices answer to the whole network, and from ports of its own, which they answer to this machine only (ADR 0093).
/// </summary>
internal static class DnsSdBrowser
{
	/// <summary>
	/// How long after the first query the second is sent, in milliseconds: the least RFC 6762 (section 5.2) allows.
	/// The browser otherwise waits 5 seconds, so a search of 2 seconds asks once, and a device that
	/// misses that query, as one busy with a job may, isn't heard. Later queries keep the browser's own spacing.
	/// </summary>
	internal const int SecondQueryDelayMilliseconds = 1000;

	/// <summary>
	/// Browses until the duration passes or the collector finds the service it wants.
	/// </summary>
	/// <param name="serviceTypes">The service types to browse for, such as <c>_ipp._tcp</c>.</param>
	/// <param name="collector">Collects the announcements.</param>
	/// <param name="duration">How long to browse at most.</param>
	/// <param name="stopsWhenFound">Whether to stop once the collector finds the service it wants.</param>
	/// <param name="cancellationToken">A token to stop browsing early.</param>
	/// <returns>A task that completes when browsing has stopped.</returns>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	/// <exception cref="SocketException">Neither way of asking could start.</exception>
	internal static async Task BrowseAsync
	(
		IEnumerable<string>   serviceTypes,
		AnnouncementCollector collector,
		TimeSpan              duration,
		bool                  stopsWhenFound,
		CancellationToken     cancellationToken
	)
	{
		ArgumentNullException.ThrowIfNull(serviceTypes);
		ArgumentNullException.ThrowIfNull(collector);

		string[] types = serviceTypes.ToArray();
		cancellationToken.ThrowIfCancellationRequested();

		// First, as asking this way starts at once
		List<DirectSearch> directSearches = UdpDnsSdLink.OpenAll()
			.Select(links => new DirectSearch(types, collector, links, TimeSpan.FromMilliseconds(DnsSdBrowser.SecondQueryDelayMilliseconds)))
			.ToList();

		ServiceBrowser browser = DnsSdBrowser.CreateBrowser(collector);

		try
		{
			// Inside the try: a start that fails partway leaves the browser browsing, with the network's change events
			// subscribed, and StopBrowse releases them
			DnsSdBrowser.StartOrGoOnWithout(() => browser.StartBrowse(types, useSynchronizationContext: false), directSearches.Count > 0);

			// Cancelling the delay once the wanted service arrives releases its timer straight away
			using CancellationTokenSource delayCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

			Task delay = Task.Delay(duration, delayCancellation.Token);
			await (stopsWhenFound ? Task.WhenAny(delay, collector.WantedServiceFound) : Task.WhenAny(delay)).ConfigureAwait(false);
			delayCancellation.Cancel();
			cancellationToken.ThrowIfCancellationRequested();
		}
		finally
		{
			// The search is over: nothing that still arrives is collected
			browser.ServiceAdded -= collector.Browser_ServiceAdded;
			browser.ServiceChanged -= collector.Browser_ServiceAdded;

			foreach (DirectSearch directSearch in directSearches)
			{
				await directSearch.DisposeAsync().ConfigureAwait(false);
			}

			browser.StopBrowse();
		}
	}

	/// <summary>
	/// Makes a browser, not yet started, that tells a collector what it finds.
	/// </summary>
	/// <param name="collector">Collects the announcements.</param>
	/// <returns>The browser.</returns>
	/// <remarks>
	/// The browser's own collection isn't used: StopBrowse clears it, and it isn't safe to read while the browser's
	/// threads update it. Its removals aren't either. It reports a device as gone a second after a query it didn't
	/// answer, but a device that has just answered everyone waits a second before it does so again (RFC 6762, section
	/// 6), so one that is on can miss the second query. A search is short, so what answered it is there.
	/// </remarks>
	internal static ServiceBrowser CreateBrowser(AnnouncementCollector collector)
	{
		ArgumentNullException.ThrowIfNull(collector);

		ServiceBrowser browser = new ServiceBrowser();
		browser.ServiceAdded += collector.Browser_ServiceAdded;
		browser.ServiceChanged += collector.Browser_ServiceAdded;

		// Read by the browser each time it queries, so set before it starts
		DnsSdBrowser.ConfigureQueries(browser.QueryParameters);

		return browser;
	}

	/// <summary>
	/// Starts the search on multicast DNS's own port. If it can't start, such as when another program keeps that port
	/// to itself, that only matters when there is no other search.
	/// </summary>
	/// <param name="start">Starts it.</param>
	/// <param name="hasOtherSearch">Whether another search is running.</param>
	/// <exception cref="SocketException">It couldn't start, and there is no other.</exception>
	/// <exception cref="NetworkInformationException">The network's interfaces couldn't be read, and there is no
	/// other.</exception>
	internal static void StartOrGoOnWithout(Action start, bool hasOtherSearch)
	{
		ArgumentNullException.ThrowIfNull(start);

		try
		{
			start();
		}
		catch (Exception exception) when (hasOtherSearch && exception is (SocketException or NetworkInformationException))
		{
			// The other search finds what it can
		}
	}

	/// <summary>
	/// Sets when a browser sends its queries: the second after <see cref="SecondQueryDelayMilliseconds"/> rather
	/// than the browser's 5 seconds, so even a short search asks twice.
	/// </summary>
	/// <param name="parameters">The browser's query parameters, changed in place.</param>
	internal static void ConfigureQueries(QueryParameters parameters)
	{
		ArgumentNullException.ThrowIfNull(parameters);

		// Two queries this close, then the browser's own interval: RFC 6762 wants at least a second between the
		// first two, and longer gaps after
		parameters.StartQueryCount = 2;
		parameters.StartQueryInterval = DnsSdBrowser.SecondQueryDelayMilliseconds;
	}
}
