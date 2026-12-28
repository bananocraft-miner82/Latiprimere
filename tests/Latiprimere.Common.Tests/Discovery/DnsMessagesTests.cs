using System.Net;
using Xunit;

namespace Latiprimere.Common.Tests.Discovery;

public sealed class DnsMessagesTests
{
	private const ushort Id = CapturedReplies.Id;

	[Fact]
	public void GivenQuestionsWhenWrittenThenAsTheStandardLaysThemOut()
	{
		// Arrange
		DnsQuestion question = new DnsQuestion(DnsName.OfServiceType("_ipp._tcp"), DnsRecordType.Ptr);

		// Act
		byte[] message = DnsMessages.WriteQuestions(DnsMessagesTests.Id, [question]);

		// Assert — the ID, no flags, one question; then its name, type (12) and class (1)
		Assert.Equal("123400000001000000000000" + "045F697070" + "045F746370" + "056C6F63616C" + "00" + "000C0001", Convert.ToHexString(message));
	}

	[Fact]
	public void GivenANameDnsCannotCarryWhenWrittenThenOnlyThatQuestionIsLeftOut()
	{
		// Arrange — a label may have 63 bytes, and this one has 64
		DnsQuestion tooLong = new DnsQuestion(new DnsName([new string('a', 64), "local"]), DnsRecordType.A);
		DnsQuestion whole = new DnsQuestion(new DnsName([.. Enumerable.Repeat(new string('a', 63), 4), "local"]), DnsRecordType.A);
		DnsQuestion fine = new DnsQuestion(new DnsName(["printer", "local"]), DnsRecordType.A);

		// Act
		byte[] message = DnsMessages.WriteQuestions(DnsMessagesTests.Id, [tooLong, whole, fine]);

		// Assert
		Assert.Equal(DnsMessages.WriteQuestions(DnsMessagesTests.Id, [fine]), message);
	}

	[Fact]
	public void GivenARealDevicesReplyWhenReadThenItsServicesAreThere()
	{
		// Act
		DnsReply? reply = DnsMessages.TryRead(CapturedReplies.CanonAskedForEverything, DnsMessagesTests.Id);

		// Assert — it leaves out the printer's details, though not where it is
		Assert.NotNull(reply);
		Assert.Equal
		(
			["_ipp._tcp.local", "_ipps._tcp.local", "_uscan._tcp.local", "_uscans._tcp.local"],
			reply.Pointers.Select(pointer => pointer.ServiceType.ToString()).Order(StringComparer.Ordinal)
		);

		DnsName scanner = new DnsName(["Canon TS7500i series", "_uscan", "_tcp", "local"]);
		DnsName printer = new DnsName(["Canon TS7500i series", "_ipp", "_tcp", "local"]);
		DnsName host = new DnsName(["canon-scanner01", "local"]);

		Assert.Equal((host, 80), reply.Locations[scanner]);
		Assert.Equal((host, 631), reply.Locations[printer]);
		Assert.Contains("rs=eSCL", reply.Texts[scanner]);
		Assert.DoesNotContain(printer, reply.Texts.Keys);
		Assert.Equal([IPAddress.Parse("192.168.1.20"), IPAddress.Parse("fe80::1")], reply.Addresses[host]);
	}

	[Fact]
	public void GivenAReplyCutShortAnywhereWhenReadThenRefused()
	{
		// Arrange
		byte[] whole = CapturedReplies.CanonAskedForEverything;

		// Act
		List<int> accepted = Enumerable.Range(0, whole.Length)
			.Where(length => DnsMessages.TryRead(whole.AsSpan(0, length), DnsMessagesTests.Id) is not null)
			.ToList();

		// Assert
		Assert.Empty(accepted);
	}

	[Fact]
	public void GivenDamagedRepliesWhenReadThenNeverThrows()
	{
		// Arrange — the same damage each run
		Random random = new Random(93);
		int read = 0;

		// Act
		for (int attempt = 0; attempt < 50_000; attempt++)
		{
			byte[] message = CapturedReplies.CanonAskedForEverything.ToArray();

			for (int change = random.Next(1, 6); change > 0; change--)
			{
				message[random.Next(2, message.Length)] = (byte)random.Next(256);
			}

			read += DnsMessages.TryRead(message, DnsMessagesTests.Id) is null ? 0 : 1;
		}

		// Assert — some damage is only to text, so not all are refused
		Assert.InRange(read, 1, 49_999);
	}

	[Theory]
	[InlineData(0x0000)] // A question
	[InlineData(0x8403)] // A reply that there is no such name
	[InlineData(0xA400)] // A reply to another kind of request
	public void GivenAMessageThatIsNotASuccessfulReplyWhenReadThenRefused(int flags)
	{
		// Arrange
		byte[] message = new ReplyBuilder(DnsMessagesTests.Id) { Flags = (ushort)flags }.Address("printer", "192.168.1.20").Build();

		// Act
		DnsReply? reply = DnsMessages.TryRead(message, DnsMessagesTests.Id);

		// Assert
		Assert.Null(reply);
	}

	[Fact]
	public void GivenAReplyToAnotherQuestionWhenReadThenRefused()
	{
		// Act
		DnsReply? reply = DnsMessages.TryRead(CapturedReplies.CanonAskedForEverything, DnsMessagesTests.Id + 1);

		// Assert
		Assert.Null(reply);
	}

	[Fact]
	public void GivenAReplyLongerThanAllowedWhenReadThenRefused()
	{
		// Arrange — well formed, but for its length
		ReplyBuilder builder = new ReplyBuilder(DnsMessagesTests.Id);
		builder.Record(ReplyBuilder.Name("a"), 999, new byte[DnsMessages.MaxLength]);

		// Act
		DnsReply? reply = DnsMessages.TryRead(builder.Build(), DnsMessagesTests.Id);

		// Assert
		Assert.Null(reply);
	}

	[Theory]
	[InlineData("C00C")]           // Points at itself
	[InlineData("C0FF")]           // Points past the end
	[InlineData("C010")]           // Points forwards
	[InlineData("C000")]           // Points into the header
	[InlineData("0161C00C")]       // Points back to where it started, which would never end
	[InlineData("8161")]           // A use of the top bits the standard doesn't have
	[InlineData("C0")]             // Half a pointer
	public void GivenANameThatPointsNowhereGoodWhenReadThenRefused(string name)
	{
		// Arrange — the name is right after the header, at 12
		byte[] message = new ReplyBuilder(DnsMessagesTests.Id).Record(Convert.FromHexString(name), 1, [192, 168, 1, 20]).Build();

		// Act
		DnsReply? reply = DnsMessages.TryRead(message, DnsMessagesTests.Id);

		// Assert
		Assert.Null(reply);
	}

	[Fact]
	public void GivenANameLongerThanAllowedWhenReadThenRefused()
	{
		// Arrange — five labels of 63
		byte[] name = ReplyBuilder.Name(Enumerable.Repeat(new string('a', 63), 5).ToArray());
		byte[] message = new ReplyBuilder(DnsMessagesTests.Id).Record(name, 1, [192, 168, 1, 20]).Build();

		// Act
		DnsReply? reply = DnsMessages.TryRead(message, DnsMessagesTests.Id);

		// Assert
		Assert.Null(reply);
	}

	[Theory]
	[InlineData(1, "C0A801")]             // Three bytes of an IPv4 address
	[InlineData(28, "C0A80114")]          // An IPv4 address as an IPv6 one
	[InlineData(12, "016100FF")]          // A pointer with something after it
	[InlineData(12, "0561")]              // A pointer whose name runs on past the record
	[InlineData(33, "000000000050")]      // A host and port without the host
	[InlineData(33, "0000000000500161")]  // A host without an end
	[InlineData(33, "00000000005000FF")]  // A host with something after it
	[InlineData(16, "05616263")]          // Details that run on past the record
	public void GivenARecordWithBadDataWhenReadThenTheWholeReplyIsRefused(int type, string data)
	{
		// Arrange — after a good one
		byte[] message = new ReplyBuilder(DnsMessagesTests.Id)
			.Address("printer", "192.168.1.20")
			.Record(ReplyBuilder.Name("a"), type, Convert.FromHexString(data))
			.Address("other", "192.168.1.21")
			.Build();

		// Act
		DnsReply? reply = DnsMessages.TryRead(message, DnsMessagesTests.Id);

		// Assert
		Assert.Null(reply);
	}

	[Fact]
	public void GivenRecordsNotNeededWhenReadThenLeftOutAndTheRestRead()
	{
		// Arrange — one going away, one of another class, one of another type; and one that replaces earlier ones
		byte[] message = new ReplyBuilder(DnsMessagesTests.Id)
			.Record(ReplyBuilder.Name("gone", "local"), 1, [192, 168, 1, 21], timeToLive: 0)
			.Record(ReplyBuilder.Name("other", "local"), 1, [192, 168, 1, 22], recordClass: 3)
			.Record(ReplyBuilder.Name("printer", "local"), 47, [1, 2, 3])
			.Record(ReplyBuilder.Name("printer", "local"), 1, [192, 168, 1, 20], recordClass: 0x8001)
			.Build();

		// Act
		DnsReply? reply = DnsMessages.TryRead(message, DnsMessagesTests.Id);

		// Assert
		KeyValuePair<DnsName, List<IPAddress>> host = Assert.Single(reply!.Addresses);
		Assert.Equal("printer.local", host.Key.ToString());
		Assert.Equal([IPAddress.Parse("192.168.1.20")], host.Value);
	}

	[Fact]
	public void GivenNamesThatDifferInCaseWhenComparedThenTheSame()
	{
		// Arrange
		DnsName name = new DnsName(["Office", "_IPP", "_tcp", "local"]);

		// Assert — and a dot in a label isn't one between labels
		Assert.Equal(new DnsName(["OFFICE", "_ipp", "_tcp", "LOCAL"]), name);
		Assert.Equal(new DnsName(["OFFICE", "_ipp", "_tcp", "LOCAL"]).GetHashCode(), name.GetHashCode());
		Assert.True(name.IsServiceOf(DnsName.OfServiceType("_ipp._tcp")));
		Assert.False(name.IsServiceOf(DnsName.OfServiceType("_ipps._tcp")));
		Assert.NotEqual(new DnsName(["Office._IPP", "_tcp", "local"]), name);
	}
}
