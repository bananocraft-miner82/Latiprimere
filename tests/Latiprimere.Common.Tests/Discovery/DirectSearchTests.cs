using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace Latiprimere.Common.Tests.Discovery;

public sealed class DirectSearchTests
{
	private static readonly TimeSpan Never = TimeSpan.FromHours(1); // Longer than a test takes
	private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20); // Only reached by a test that fails

	[Fact]
	public async Task GivenADeviceThatAnswersWhenSearchedThenItsServiceIsCollected()
	{
		// Arrange
		ScriptedLink link = DirectSearchTests.Answering(id => new ReplyBuilder(id).Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20"));
		AnnouncementCollector collector = new AnnouncementCollector(_ => true);

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], DirectSearchTests.Never);
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		DnsSdService service = Assert.Single(collector.GetServices());
		Assert.Equal("Office", service.Instance);
		Assert.Equal("_ipp._tcp", service.ServiceType);
		Assert.Equal("printer.local", service.Hostname);
		Assert.Equal(631, service.Port);
		Assert.Equal([IPAddress.Parse("192.168.1.20")], service.Addresses);
		Assert.Equal(["txtvers=1", "ty=Office"], service.Txt);
	}

	[Fact]
	public async Task GivenAReplyWithThePrintersEncryptedAddressAfterItsPlainOneWhenThePlainOneEndsTheSearchThenBothAreThere()
	{
		// Arrange — a lookup by name ends at the plain one
		ScriptedLink link = DirectSearchTests.Answering(id => new ReplyBuilder(id)
			.Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20")
			.Service("Office", "_ipps._tcp", "printer", 443));

		AnnouncementCollector collector = new AnnouncementCollector(service => service.ServiceType == "_ipp._tcp");
		Task<int> countWhenFound = collector.WantedServiceFound.ContinueWith(_ => collector.GetServices().Count, TaskContinuationOptions.ExecuteSynchronously);

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp", "_ipps._tcp"], collector, [link], DirectSearchTests.Never);

		// Assert
		Assert.Equal(2, await countWhenFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenTheCanonLeavesOutThePrintersDetailsWhenSearchedThenTheyAreAskedForOnce()
	{
		// Arrange — its recorded reply, twice, to the first question; then the details, when asked for
		ScriptedLink link = new ScriptedLink((link, question) =>
		{
			if (!DirectSearchTests.Asks(question, DnsRecordType.Txt))
			{
				link.Reply(DirectSearchTests.WithId(CapturedReplies.CanonAskedForEverything, question));
				link.Reply(DirectSearchTests.WithId(CapturedReplies.CanonAskedForEverything, question));
			}
			else
			{
				link.Reply(new ReplyBuilder(ScriptedLink.IdOf(question))
					.Text("Canon TS7500i series", "_ipp._tcp", "rp=ipp/print")
					.Text("Canon TS7500i series", "_ipps._tcp", "rp=ipp/print")
					.Build());
			}

			return Task.CompletedTask;
		});

		AnnouncementCollector collector = new AnnouncementCollector(service => service.ServiceType == "_ipps._tcp");

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp", "_ipps._tcp", "_uscan._tcp", "_uscans._tcp"], collector, [link], DirectSearchTests.Never);
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		IReadOnlyList<DnsSdService> services = collector.GetServices();
		Assert.Equal(4, services.Count);
		Assert.All(services, service => Assert.Contains(IPAddress.Parse("192.168.1.20"), service.Addresses));
		Assert.Equal(["rp=ipp/print"], services.Single(service => service.ServiceType == "_ipp._tcp").Txt);
		Assert.Equal(2, link.Sent.Count);
	}

	[Fact]
	public async Task GivenAReplyWithoutAnAddressWhenSearchedThenTheAddressIsAskedFor()
	{
		// Arrange
		ScriptedLink link = new ScriptedLink((link, question) =>
		{
			ReplyBuilder reply = new ReplyBuilder(ScriptedLink.IdOf(question));

			link.Reply(DirectSearchTests.Asks(question, DnsRecordType.A)
				? reply.Address("printer", "192.168.1.20").Build()
				: reply.Service("Office", "_ipp._tcp", "printer", 631).Build());

			return Task.CompletedTask;
		});

		AnnouncementCollector collector = new AnnouncementCollector(_ => true);

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], DirectSearchTests.Never);
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([IPAddress.Parse("192.168.1.20")], Assert.Single(collector.GetServices()).Addresses);
	}

	[Fact]
	public async Task GivenOnlyAPointerWhenSearchedThenTheRestIsAskedFor()
	{
		// Arrange
		ScriptedLink link = new ScriptedLink((link, question) =>
		{
			ReplyBuilder reply = new ReplyBuilder(ScriptedLink.IdOf(question));

			link.Reply(DirectSearchTests.Asks(question, DnsRecordType.Srv) && DirectSearchTests.Asks(question, DnsRecordType.Txt)
				? reply.Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20").Build()
				: reply.Pointer("Office", "_ipp._tcp").Build());

			return Task.CompletedTask;
		});

		AnnouncementCollector collector = new AnnouncementCollector(_ => true);

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], DirectSearchTests.Never);
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		Assert.Single(collector.GetServices());
	}

	[Fact]
	public async Task GivenRepliesNotToTrustWhenSearchedThenOnlyTheGoodOneCounts()
	{
		// Arrange — from another network, from another port, to another question, malformed; then a good one
		ScriptedLink link = new ScriptedLink((link, question) =>
		{
			ushort id = ScriptedLink.IdOf(question);
			byte[] fake = new ReplyBuilder(id).Service("Fake", "_ipp._tcp", "fake", 631, "192.168.1.66").Build();

			link.Reply(fake, new IPEndPoint(IPAddress.Parse("203.0.113.9"), 5353));
			link.Reply(fake, new IPEndPoint(ScriptedLink.Device.Address, 40000));
			link.Reply(new ReplyBuilder((ushort)(id + 1)).Service("Fake", "_ipp._tcp", "fake", 631, "192.168.1.66").Build());
			link.Reply(fake[..^1]);
			link.Reply([]);
			link.Reply(new ReplyBuilder(id).Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20").Build());

			return Task.CompletedTask;
		});

		AnnouncementCollector collector = new AnnouncementCollector(service => service.Instance == "Office");

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], DirectSearchTests.Never);
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("Office", Assert.Single(collector.GetServices()).Instance);
	}

	[Fact]
	public async Task GivenServicesOfOtherTypesWhenSearchedThenLeftOut()
	{
		// Arrange — a type not asked for, and a pointer from one type to a service of another
		ScriptedLink link = DirectSearchTests.Answering(id => new ReplyBuilder(id)
			.Service("Web", "_http._tcp", "printer", 80, "192.168.1.20")
			.Record(ReplyBuilder.Name("_ipp", "_tcp", "local"), 12, ReplyBuilder.Name("Files", "_smb", "_tcp", "local"))
			.Service("Office", "_ipp._tcp", "printer", 631));

		AnnouncementCollector collector = new AnnouncementCollector(service => service.Instance == "Office");

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], DirectSearchTests.Never);
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		Assert.Single(collector.GetServices());
		Assert.Single(link.Sent);
	}

	[Fact]
	public async Task GivenAFloodOfMadeUpServicesWhenSearchedThenTheQuestionsAndServicesHaveALimit()
	{
		// Arrange — 1,500 services that each leave something out, 1,500 whole ones, then the one looked for
		ScriptedLink link = new ScriptedLink((link, question) =>
		{
			if (!DirectSearchTests.Asks(question, DnsRecordType.Ptr))
			{
				return Task.CompletedTask;
			}

			ushort id = ScriptedLink.IdOf(question);

			for (int index = 0; index < 1_500; index++)
			{
				link.Reply(new ReplyBuilder(id).Pointer($"Half {index}", "_ipp._tcp").Build());
				link.Reply(new ReplyBuilder(id).Service($"Fake {index}", "_ipp._tcp", $"fake{index}", 631, "192.168.1.66").Build());
			}

			link.Reply(new ReplyBuilder(id).Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20").Build());

			return Task.CompletedTask;
		});

		AnnouncementCollector collector = new AnnouncementCollector(service => service.Instance == "Office");

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], DirectSearchTests.Never);
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(AnnouncementCollector.MaxServices + 1, collector.GetServices().Count);
		Assert.Equal(DirectSearch.MaxAskedAgain + 1, link.Sent.Count);
	}

	[Fact]
	public async Task GivenAReplyOverIpv6WithoutTheIpv4AddressWhenItsKnownThenTheDeviceKeepsIt()
	{
		// Arrange — as Avahi does: IPv4 addresses only in replies over IPv4
		ScriptedLink ipv4 = DirectSearchTests.Answering(id => new ReplyBuilder(id).Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20"));
		ScriptedLink ipv6 = DirectSearchTests.Answering(id => new ReplyBuilder(id).Service("Office", "_ipp._tcp", "printer", 631, "2001:db8::20"), TimeSpan.FromMilliseconds(300));
		AnnouncementCollector collector = new AnnouncementCollector(service => service.Addresses.Contains(IPAddress.Parse("2001:db8::20")));

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [ipv4, ipv6], DirectSearchTests.Never);
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(new Uri("http://192.168.1.20:631/"), DnsSdAddress.TryCreateUri(Assert.Single(collector.GetServices()), "http", string.Empty));
	}

	[Fact]
	public async Task GivenTwoDevicesClaimingOneNameAndHostWhenSearchedThenEachReplyGivesItsOwnAddress()
	{
		// Arrange — a search by UUID refuses one that two hosts claim, so the second mustn't pass for the first
		ScriptedLink link = new ScriptedLink((link, question) =>
		{
			ushort id = ScriptedLink.IdOf(question);
			link.Reply(new ReplyBuilder(id).Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.66").Build());
			link.Reply(new ReplyBuilder(id).Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20").Build());

			return Task.CompletedTask;
		});

		AnnouncementCollector collector = new AnnouncementCollector(_ => true);

		// Act
		await using (DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], DirectSearchTests.Never))
		{
			await DirectSearchTests.UntilAsync(() => collector.GetWantedAnnouncements().Count == 2);
		}

		// Assert
		Assert.Equal
		(
			["192.168.1.66", "192.168.1.20"],
			collector.GetWantedAnnouncements().Select(service => DnsSdAddress.TryCreateUri(service, "http", string.Empty)!.Host)
		);
	}

	[Fact]
	public async Task GivenAFirstQuestionThatIsLostWhenSearchedThenTheSecondIsAnswered()
	{
		// Arrange
		ScriptedLink link = new ScriptedLink((link, question) =>
		{
			if (link.Sent.Count == 1)
			{
				throw new SocketException((int)SocketError.NetworkUnreachable);
			}

			link.Reply(new ReplyBuilder(ScriptedLink.IdOf(question)).Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20").Build());

			return Task.CompletedTask;
		});

		AnnouncementCollector collector = new AnnouncementCollector(_ => true);

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], TimeSpan.FromMilliseconds(50));
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, link.Sent.Count);
	}

	[Theory]
	[InlineData(SocketError.MessageSize)]
	[InlineData(SocketError.ConnectionReset)]
	public async Task GivenAMessageThatCannotBeReceivedWhenSearchedThenTheNextStillIs(SocketError error)
	{
		// Arrange
		ScriptedLink link = new ScriptedLink((link, question) =>
		{
			link.Fail(new SocketException((int)error));
			link.Reply(new ReplyBuilder(ScriptedLink.IdOf(question)).Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20").Build());

			return Task.CompletedTask;
		});

		AnnouncementCollector collector = new AnnouncementCollector(_ => true);

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], DirectSearchTests.Never);

		// Assert
		await collector.WantedServiceFound.WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenAnInterfaceThatGoesAwayWhenStoppedThenNothingIsThrownAndLinksAreClosed()
	{
		// Arrange
		ScriptedLink gone = new ScriptedLink((link, _) =>
		{
			link.Fail(new SocketException((int)SocketError.NetworkDown));

			return Task.CompletedTask;
		});

		ScriptedLink silent = new ScriptedLink((_, _) => Task.CompletedTask);

		// Act
		DirectSearch search = new DirectSearch(["_ipp._tcp"], new AnnouncementCollector(), [gone, silent], DirectSearchTests.Never);
		await search.DisposeAsync().AsTask().WaitAsync(DirectSearchTests.Limit, TestContext.Current.CancellationToken);

		// Assert
		Assert.True(gone.IsDisposed);
		Assert.True(silent.IsDisposed);
	}

	/// <summary>
	/// Makes a link whose device gives the same reply to every question.
	/// </summary>
	/// <param name="reply">Makes the reply from the question's ID.</param>
	/// <param name="delay">How long to wait before asking.</param>
	/// <returns>The link.</returns>
	private static ScriptedLink Answering(Func<ushort, ReplyBuilder> reply, TimeSpan delay = default)
	{
		return new ScriptedLink((link, question) =>
		{
			link.Reply(reply(ScriptedLink.IdOf(question)).Build());

			return Task.CompletedTask;
		})
		{
			Delay = delay
		};
	}

	/// <summary>
	/// Tells whether a question asks for a type of record.
	/// </summary>
	/// <param name="question">The question.</param>
	/// <param name="type">The type.</param>
	/// <returns>Whether it does.</returns>
	private static bool Asks(byte[] question, DnsRecordType type)
	{
		// The end of a name, the type and the class
		return Encoding.Latin1.GetString(question).Contains($"\0\0{(char)type}\0\u0001", StringComparison.Ordinal);
	}

	/// <summary>
	/// Copies a reply, giving it a question's ID.
	/// </summary>
	/// <param name="reply">The reply.</param>
	/// <param name="question">The question.</param>
	/// <returns>The copy.</returns>
	private static byte[] WithId(byte[] reply, byte[] question)
	{
		return [question[0], question[1], .. reply[2..]];
	}

	/// <summary>
	/// Waits until something is so.
	/// </summary>
	/// <param name="condition">What.</param>
	/// <returns>A task that completes when it is.</returns>
	private static async Task UntilAsync(Func<bool> condition)
	{
		using CancellationTokenSource limit = new CancellationTokenSource(DirectSearchTests.Limit);

		while (!condition())
		{
			await Task.Delay(10, limit.Token);
		}
	}
}
