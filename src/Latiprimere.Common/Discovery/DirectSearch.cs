using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Latiprimere;

/// <summary>
/// Searches one network interface by asking from a port of its own, which devices must answer directly
/// (RFC 6762, section 6.7), so it finds them where their replies to the whole network don't arrive (ADR 0093).
/// </summary>
internal sealed class DirectSearch : IAsyncDisposable
{
	/// <summary>
	/// The most services asked about again because a reply left something out: more than one network's devices need. Each
	/// costs a question to the whole network, which made-up services would otherwise have this machine send without end.
	/// </summary>
	internal const int MaxAskedAgain = 100;

	/// <summary>The most addresses kept for one host.</summary>
	internal const int MaxAddresses = 16;

	/// <summary>How many questions go in one message when asking again, so that it fits in one packet.</summary>
	private const int QuestionsPerMessage = 4;

	private readonly IReadOnlyList<(string Text, DnsName Name)> serviceTypes; // As the caller writes them, and in DNS
	private readonly AnnouncementCollector collector;
	private readonly IReadOnlyList<IDnsSdLink> links; // IPv4, IPv6 or both
	private readonly TimeSpan repeatAfter;
	private readonly ushort id = (ushort)RandomNumberGenerator.GetInt32(1, ushort.MaxValue + 1); // Replies repeat it
	private readonly CancellationTokenSource stopping = new CancellationTokenSource();
	private readonly Lock gate = new Lock(); // Guards what is known, as the links' replies are read at the same time
	private readonly Dictionary<DnsName, KnownService> services = []; // What replies so far said of each service
	private readonly Dictionary<DnsName, List<IPAddress>> addresses = []; // And of each host
	private readonly HashSet<DnsName> askedAgain = []; // The services asked about again
	private readonly Task running;

	/// <summary>
	/// Initialises a new instance of the <see cref="DirectSearch"/> class, and starts it.
	/// </summary>
	/// <param name="serviceTypes">The service types, such as <c>_ipp._tcp</c>.</param>
	/// <param name="collector">Collects what is found.</param>
	/// <param name="links">The interface's links, which this then owns.</param>
	/// <param name="repeatAfter">How long after the first question to ask a second time.</param>
	internal DirectSearch
	(
		IEnumerable<string>       serviceTypes,
		AnnouncementCollector     collector,
		IReadOnlyList<IDnsSdLink> links,
		TimeSpan                  repeatAfter
	)
	{
		ArgumentNullException.ThrowIfNull(serviceTypes);
		ArgumentNullException.ThrowIfNull(collector);
		ArgumentNullException.ThrowIfNull(links);

		this.serviceTypes = serviceTypes.Select(type => (type, DnsName.OfServiceType(type))).ToList();
		this.collector = collector;
		this.links = links;
		this.repeatAfter = repeatAfter;

		CancellationToken token = this.stopping.Token;
		this.running = Task.WhenAll(links.SelectMany(link => new[] { this.AskAsync(link, token), this.ListenAsync(link, token) }));
	}

	/// <summary>
	/// Stops the search and closes its links.
	/// </summary>
	/// <returns>A task that completes when nothing more will be collected.</returns>
	public async ValueTask DisposeAsync()
	{
		await this.stopping.CancelAsync().ConfigureAwait(false);
		await this.running.ConfigureAwait(false);

		foreach (IDnsSdLink link in this.links)
		{
			link.Dispose();
		}

		this.stopping.Dispose();
	}

	/// <summary>
	/// Asks for the service types, twice.
	/// </summary>
	/// <param name="link">Where to ask.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when both are sent, or can't be.</returns>
	private async Task AskAsync(IDnsSdLink link, CancellationToken cancellationToken)
	{
		byte[] message = DnsMessages.WriteQuestions(this.id, this.serviceTypes.Select(type => new DnsQuestion(type.Name, DnsRecordType.Ptr)));

		try
		{
			await Task.Delay(link.Delay, cancellationToken).ConfigureAwait(false);
			await DirectSearch.TrySendAsync(link, message, cancellationToken).ConfigureAwait(false);
			await Task.Delay(this.repeatAfter, cancellationToken).ConfigureAwait(false);
			await DirectSearch.TrySendAsync(link, message, cancellationToken).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			// The search is over
		}
	}

	/// <summary>
	/// Collects what replies say, until the search is over.
	/// </summary>
	/// <param name="link">Where to listen.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when the search is over or nothing more can be received.</returns>
	private async Task ListenAsync(IDnsSdLink link, CancellationToken cancellationToken)
	{
		// One byte more than a message may have, so one that is too long can be told from one that just fits
		byte[] buffer = new byte[DnsMessages.MaxLength + 1];

		try
		{
			while (true)
			{
				(int Length, IPEndPoint Sender) received;

				try
				{
					received = await link.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
				}
				catch (SocketException exception) when (exception.SocketErrorCode is SocketError.MessageSize or SocketError.ConnectionReset)
				{
					// One message too long, or word that one of ours wasn't taken. Others can still come
					continue;
				}

				DnsReply? reply = link.IsResponder(received.Sender)
					? DnsMessages.TryRead(buffer.AsSpan(0, received.Length), this.id)
					: null;

				if (reply is not null)
				{
					foreach (DnsQuestion[] questions in this.Collect(reply).Chunk(DirectSearch.QuestionsPerMessage))
					{
						await DirectSearch.TrySendAsync(link, DnsMessages.WriteQuestions(this.id, questions), cancellationToken).ConfigureAwait(false);
					}
				}
			}
		}
		catch (Exception exception) when (exception is OperationCanceledException or SocketException)
		{
			// The search is over, or the interface went away
		}
	}

	/// <summary>
	/// Sends a message if it can be.
	/// </summary>
	/// <param name="link">Where to send it.</param>
	/// <param name="message">The message.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it has been sent or couldn't be.</returns>
	private static async Task TrySendAsync(IDnsSdLink link, byte[] message, CancellationToken cancellationToken)
	{
		try
		{
			await link.SendAsync(message, cancellationToken).ConfigureAwait(false);
		}
		catch (SocketException)
		{
			// Such as an interface without a route yet. The next question may get through
		}
	}

	/// <summary>
	/// Collects the services a reply tells enough about, together, so a search that stops at one of them has them all.
	/// </summary>
	/// <param name="reply">The reply.</param>
	/// <returns>What to ask about the services it left something out of, and that weren't asked about before.</returns>
	private List<DnsQuestion> Collect(DnsReply reply)
	{
		List<DnsSdService> found = [];
		List<DnsQuestion> missing = [];

		lock (this.gate)
		{
			foreach (DnsName name in this.GetServicesIn(reply))
			{
				KnownService known = this.services.GetValueOrDefault(name) ?? new KnownService(null, null);

				// What this reply says comes first: another may have been anyone's
				known = new KnownService
				(
					reply.Locations.TryGetValue(name, out (DnsName Host, int Port) location) ? location : known.Location,
					reply.Texts.GetValueOrDefault(name) ?? known.Text
				);

				if (this.services.Count < AnnouncementCollector.MaxServices || this.services.ContainsKey(name))
				{
					this.services[name] = known;
				}

				List<IPAddress> hostAddresses = known.Location is null ? [] : this.GetAddresses(known.Location.Value.Host, reply);

				if (known.Location is not null && known.Text is not null && hostAddresses.Count > 0)
				{
					found.Add(new DnsSdService
					{
						Instance    = name.Labels[0],
						ServiceType = this.serviceTypes.First(type => name.IsServiceOf(type.Name)).Text,
						Hostname    = known.Location.Value.Host.ToString(),
						Port        = known.Location.Value.Port,
						Addresses   = hostAddresses,
						Txt         = known.Text
					});
				}
				else if (this.askedAgain.Count < DirectSearch.MaxAskedAgain && this.askedAgain.Add(name))
				{
					missing.AddRange(DirectSearch.GetMissing(name, known, hostAddresses.Count > 0));
				}
			}

			foreach (DnsName host in reply.Addresses.Keys)
			{
				if (this.addresses.Count < AnnouncementCollector.MaxServices || this.addresses.ContainsKey(host))
				{
					this.addresses[host] = this.GetAddresses(host, reply);
				}
			}
		}

		this.collector.AddRange(found);

		return missing.Distinct().ToList();
	}

	/// <summary>
	/// Lists the services of the types searched for that a reply says anything about, its host's address included.
	/// </summary>
	/// <param name="reply">The reply.</param>
	/// <returns>Their names, each once.</returns>
	private List<DnsName> GetServicesIn(DnsReply reply)
	{
		return reply.Pointers
			.Where(pointer => pointer.Service.IsServiceOf(pointer.ServiceType))
			.Select(pointer => pointer.Service)
			.Concat(reply.Locations.Keys)
			.Concat(reply.Texts.Keys)
			.Where(name => this.serviceTypes.Any(type => name.IsServiceOf(type.Name)))
			.Concat(this.services.Where(service => service.Value.Location is not null && reply.Addresses.ContainsKey(service.Value.Location.Value.Host)).Select(service => service.Key))
			.Distinct()
			.ToList();
	}

	/// <summary>
	/// Lists a host's addresses: those a reply gives, then those known from earlier ones.
	/// </summary>
	/// <param name="host">The host.</param>
	/// <param name="reply">The reply.</param>
	/// <returns>The addresses, up to <see cref="MaxAddresses"/>.</returns>
	private List<IPAddress> GetAddresses(DnsName host, DnsReply reply)
	{
		return (reply.Addresses.GetValueOrDefault(host) ?? [])
			.Concat(this.addresses.GetValueOrDefault(host) ?? [])
			.Distinct()
			.Take(DirectSearch.MaxAddresses)
			.ToList();
	}

	/// <summary>
	/// Makes the questions for what isn't known of a service.
	/// </summary>
	/// <param name="name">The service.</param>
	/// <param name="known">What is known of it.</param>
	/// <param name="hasAddress">Whether its host has an address.</param>
	/// <returns>The questions.</returns>
	private static IEnumerable<DnsQuestion> GetMissing(DnsName name, KnownService known, bool hasAddress)
	{
		if (known.Text is null)
		{
			yield return new DnsQuestion(name, DnsRecordType.Txt);
		}

		if (known.Location is null)
		{
			// The answer usually brings the host's addresses with it
			yield return new DnsQuestion(name, DnsRecordType.Srv);
		}
		else if (!hasAddress)
		{
			yield return new DnsQuestion(known.Location.Value.Host, DnsRecordType.A);
			yield return new DnsQuestion(known.Location.Value.Host, DnsRecordType.Aaaa);
		}
	}

	/// <summary>
	/// What replies have said of a service so far.
	/// </summary>
	/// <param name="Location">Its host and port, if known.</param>
	/// <param name="Text">Its details, if known.</param>
	private sealed record KnownService((DnsName Host, int Port)? Location, IReadOnlyList<string>? Text);
}
