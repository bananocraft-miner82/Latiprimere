using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace Latiprimere;

/// <summary>
/// Writes DNS questions, and reads the replies to them (RFC 1035), as far as a search for devices needs (ADR 0093).
/// </summary>
/// <remarks>
/// Anyone on the network can send a reply, so nothing in one is trusted: a reply that breaks the rules anywhere is
/// refused whole, and reading one takes no more than its size allows.
/// </remarks>
internal static class DnsMessages
{
	/// <summary>The largest message multicast DNS allows, in bytes (RFC 6762, section 17).</summary>
	internal const int MaxLength = 9_000;

	/// <summary>The length of the header every message starts with, in bytes.</summary>
	private const int HeaderLength = 12;

	/// <summary>The most bytes in one label.</summary>
	private const int MaxLabelLength = 63;

	/// <summary>The most bytes in a name, with the length before each label and the zero that ends it.</summary>
	private const int MaxNameLength = 255;

	/// <summary>The most times one name may jump back to an earlier one: more than any name has labels.</summary>
	private const int MaxJumps = 128;

	/// <summary>The class of the Internet's records.</summary>
	private const int InternetClass = 1;

	/// <summary>The class without the bit multicast DNS uses to say that a record replaces earlier ones.</summary>
	private const int ClassMask = 0x7FFF;

	/// <summary>The flags that must be as in a successful reply: that it is one, the kind of query, and the error.</summary>
	private const int ReplyMask = 0xF80F;

	/// <summary>Those flags in a successful reply to an ordinary query.</summary>
	private const int SuccessfulReply = 0x8000;

	/// <summary>
	/// Writes a message that asks questions.
	/// </summary>
	/// <param name="id">The message's ID, which a reply repeats.</param>
	/// <param name="questions">The questions. One whose name DNS can't carry is left out.</param>
	/// <returns>The message.</returns>
	internal static byte[] WriteQuestions(ushort id, IEnumerable<DnsQuestion> questions)
	{
		ArgumentNullException.ThrowIfNull(questions);

		List<byte> message = [.. new byte[DnsMessages.HeaderLength]];
		ushort count = 0;

		foreach (DnsQuestion question in questions)
		{
			byte[]? name = DnsMessages.TryWriteName(question.Name);

			if (name is not null)
			{
				message.AddRange(name);
				message.AddRange([(byte)((int)question.Type >> 8), (byte)question.Type, 0, DnsMessages.InternetClass]);
				count++;
			}
		}

		byte[] bytes = message.ToArray();
		BinaryPrimitives.WriteUInt16BigEndian(bytes, id);
		BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(4), count);

		return bytes;
	}

	/// <summary>
	/// Reads a reply.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="id">The ID of the question, which it must repeat.</param>
	/// <returns>What it said; or <see langword="null"/> if it isn't a successful reply to that question, or is
	/// malformed.</returns>
	internal static DnsReply? TryRead(ReadOnlySpan<byte> message, ushort id)
	{
		if (message.Length is < DnsMessages.HeaderLength or > DnsMessages.MaxLength
			|| BinaryPrimitives.ReadUInt16BigEndian(message) != id
			|| (BinaryPrimitives.ReadUInt16BigEndian(message[2..]) & DnsMessages.ReplyMask) != DnsMessages.SuccessfulReply)
		{
			return null;
		}

		int questions = BinaryPrimitives.ReadUInt16BigEndian(message[4..]);

		// Answers, authorities and additional records are read alike: devices differ in where they put which
		int records = BinaryPrimitives.ReadUInt16BigEndian(message[6..])
					  + BinaryPrimitives.ReadUInt16BigEndian(message[8..])
					  + BinaryPrimitives.ReadUInt16BigEndian(message[10..]);

		int position = DnsMessages.HeaderLength;

		for (int index = 0; index < questions; index++)
		{
			if (DnsMessages.TryReadName(message, ref position) is null || message.Length - position < 4)
			{
				return null;
			}

			position += 4; // Its type and class
		}

		DnsReply reply = new DnsReply();

		for (int index = 0; index < records; index++)
		{
			if (!DnsMessages.TryReadRecord(message, ref position, reply))
			{
				return null;
			}
		}

		return reply;
	}

	/// <summary>
	/// Reads one record into a reply, if it is of a kind a search needs.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="position">Where the record starts; then, where the next does.</param>
	/// <param name="reply">The reply to add it to.</param>
	/// <returns>Whether it is well formed.</returns>
	private static bool TryReadRecord(ReadOnlySpan<byte> message, ref int position, DnsReply reply)
	{
		DnsName? name = DnsMessages.TryReadName(message, ref position);

		if (name is null || message.Length - position < 10)
		{
			return false;
		}

		DnsRecordType type = (DnsRecordType)BinaryPrimitives.ReadUInt16BigEndian(message[position..]);
		int recordClass = BinaryPrimitives.ReadUInt16BigEndian(message[(position + 2)..]) & DnsMessages.ClassMask;
		uint timeToLive = BinaryPrimitives.ReadUInt32BigEndian(message[(position + 4)..]);
		int length = BinaryPrimitives.ReadUInt16BigEndian(message[(position + 8)..]);
		position += 10;

		if (message.Length - position < length)
		{
			return false;
		}

		int start = position;
		position += length;

		// A record that lives for no time says that what it names is going away
		if (recordClass != DnsMessages.InternetClass || timeToLive == 0)
		{
			return true;
		}

		// Cut off at the record's end, so a name can't run on into the next, but may still point back to earlier ones
		ReadOnlySpan<byte> upToEnd = message[..position];

		switch (type)
		{
			case DnsRecordType.A when length == 4:
			case DnsRecordType.Aaaa when length == 16:
				if (!reply.Addresses.TryGetValue(name, out List<IPAddress>? addresses))
				{
					addresses = [];
					reply.Addresses.Add(name, addresses);
				}

				addresses.Add(new IPAddress(upToEnd[start..]));

				return true;

			case DnsRecordType.A or DnsRecordType.Aaaa:
				return false;

			case DnsRecordType.Ptr:
				DnsName? target = DnsMessages.TryReadName(upToEnd, ref start);

				if (target is null || start != position)
				{
					return false;
				}

				reply.Pointers.Add((name, target));

				return true;

			case DnsRecordType.Srv:
				if (length < 7)
				{
					return false;
				}

				int port = BinaryPrimitives.ReadUInt16BigEndian(upToEnd[(start + 4)..]); // After its priority and weight
				start += 6;
				DnsName? host = DnsMessages.TryReadName(upToEnd, ref start);

				if (host is null || start != position)
				{
					return false;
				}

				reply.Locations.TryAdd(name, (host, port));

				return true;

			case DnsRecordType.Txt:
				List<string>? entries = DnsMessages.TryReadEntries(upToEnd[start..]);

				if (entries is null)
				{
					return false;
				}

				reply.Texts.TryAdd(name, entries);

				return true;

			default:
				return true;
		}
	}

	/// <summary>
	/// Reads a TXT record's entries, each a length and that many bytes.
	/// </summary>
	/// <param name="data">The record's data.</param>
	/// <returns>The entries, without empty ones; or <see langword="null"/> if one runs past the end.</returns>
	private static List<string>? TryReadEntries(ReadOnlySpan<byte> data)
	{
		List<string> entries = [];

		while (!data.IsEmpty)
		{
			int length = data[0];

			if (data.Length <= length)
			{
				return null;
			}

			if (length > 0)
			{
				entries.Add(Encoding.UTF8.GetString(data.Slice(1, length)));
			}

			data = data[(length + 1)..];
		}

		return entries;
	}

	/// <summary>
	/// Reads a name, which may end by pointing back to an earlier one.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="position">Where the name starts; then, where what follows it does.</param>
	/// <returns>The name; or <see langword="null"/> if it is malformed.</returns>
	private static DnsName? TryReadName(ReadOnlySpan<byte> message, ref int position)
	{
		List<string> labels = [];
		int next = position;
		int start = position; // Of the part being read: a jump must go to before it, so names can't loop
		int length = 1;       // The zero that ends it
		int jumps = 0;

		while (next < message.Length)
		{
			int value = message[next];

			if (value == 0)
			{
				if (jumps == 0)
				{
					position = next + 1;
				}

				return new DnsName(labels);
			}

			if (value > DnsMessages.MaxLabelLength)
			{
				// The top two bits set: the rest is a place in the message. No other use of them is in the standard
				if (value < 0xC0 || next + 1 >= message.Length)
				{
					return null;
				}

				int target = ((value & 0x3F) << 8) | message[next + 1];

				if (target < DnsMessages.HeaderLength || target >= start || jumps == DnsMessages.MaxJumps)
				{
					return null;
				}

				if (jumps == 0)
				{
					position = next + 2;
				}

				jumps++;
				start = target;
				next = target;

				continue;
			}

			length += value + 1;

			if (length > DnsMessages.MaxNameLength || message.Length - next <= value)
			{
				return null;
			}

			labels.Add(Encoding.UTF8.GetString(message.Slice(next + 1, value)));
			next += value + 1;
		}

		return null;
	}

	/// <summary>
	/// Writes a name.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>Its bytes; or <see langword="null"/> if a label is empty, or it or the name is too long.</returns>
	private static byte[]? TryWriteName(DnsName name)
	{
		List<byte> bytes = [];

		foreach (string label in name.Labels)
		{
			byte[] encoded = Encoding.UTF8.GetBytes(label);

			if (encoded.Length is 0 or > DnsMessages.MaxLabelLength)
			{
				return null;
			}

			bytes.Add((byte)encoded.Length);
			bytes.AddRange(encoded);
		}

		bytes.Add(0);

		return bytes.Count > DnsMessages.MaxNameLength ? null : bytes.ToArray();
	}
}
