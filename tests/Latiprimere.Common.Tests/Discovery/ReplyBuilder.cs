using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace Latiprimere.Common.Tests.Discovery;

/// <summary>
/// Builds DNS replies, well formed or not, as a device would send them.
/// </summary>
internal sealed class ReplyBuilder
{
	private readonly List<byte> records = [];
	private readonly ushort id;
	private int count;

	/// <summary>
	/// Initialises a new instance of the <see cref="ReplyBuilder"/> class.
	/// </summary>
	/// <param name="id">The ID of the question it answers.</param>
	public ReplyBuilder(ushort id)
	{
		this.id = id;
	}

	/// <summary>Gets or sets the header's flags: a successful, authoritative reply by default.</summary>
	public ushort Flags { get; set; } = 0x8400;

	/// <summary>
	/// Writes a name, without pointing back to earlier ones.
	/// </summary>
	/// <param name="labels">The labels.</param>
	/// <returns>Its bytes.</returns>
	public static byte[] Name(params string[] labels)
	{
		return [.. labels.SelectMany(label => Encoding.UTF8.GetBytes(label).Prepend((byte)Encoding.UTF8.GetByteCount(label))), 0];
	}

	/// <summary>
	/// Adds everything about a service in one go: its pointer, host, port, details and address.
	/// </summary>
	/// <param name="instance">The device's name.</param>
	/// <param name="type">The service type, such as <c>_ipp._tcp</c>.</param>
	/// <param name="host">The host's first label.</param>
	/// <param name="port">The port.</param>
	/// <param name="addresses">The host's addresses.</param>
	/// <returns>This builder.</returns>
	public ReplyBuilder Service(string instance, string type, string host, int port, params string[] addresses)
	{
		this.Pointer(instance, type).Location(instance, type, host, port).Text(instance, type, "txtvers=1", $"ty={instance}");

		return this.Address(host, addresses);
	}

	/// <summary>
	/// Adds a pointer to a service.
	/// </summary>
	/// <param name="instance">The device's name.</param>
	/// <param name="type">The service type.</param>
	/// <returns>This builder.</returns>
	public ReplyBuilder Pointer(string instance, string type)
	{
		return this.Record(ReplyBuilder.TypeName(type), 12, ReplyBuilder.ServiceName(instance, type));
	}

	/// <summary>
	/// Adds a service's host and port.
	/// </summary>
	/// <param name="instance">The device's name.</param>
	/// <param name="type">The service type.</param>
	/// <param name="host">The host's first label.</param>
	/// <param name="port">The port.</param>
	/// <returns>This builder.</returns>
	public ReplyBuilder Location(string instance, string type, string host, int port)
	{
		return this.Record(ReplyBuilder.ServiceName(instance, type), 33, [0, 0, 0, 0, (byte)(port >> 8), (byte)port, .. ReplyBuilder.Name(host, "local")]);
	}

	/// <summary>
	/// Adds a service's details.
	/// </summary>
	/// <param name="instance">The device's name.</param>
	/// <param name="type">The service type.</param>
	/// <param name="entries">The entries.</param>
	/// <returns>This builder.</returns>
	public ReplyBuilder Text(string instance, string type, params string[] entries)
	{
		return this.Record(ReplyBuilder.ServiceName(instance, type), 16, ReplyBuilder.Name(entries)[..^1]);
	}

	/// <summary>
	/// Adds a host's addresses.
	/// </summary>
	/// <param name="host">The host's first label.</param>
	/// <param name="addresses">The addresses.</param>
	/// <returns>This builder.</returns>
	public ReplyBuilder Address(string host, params string[] addresses)
	{
		foreach (string address in addresses)
		{
			byte[] bytes = IPAddress.Parse(address).GetAddressBytes();
			this.Record(ReplyBuilder.Name(host, "local"), bytes.Length == 4 ? 1 : 28, bytes);
		}

		return this;
	}

	/// <summary>
	/// Adds any record.
	/// </summary>
	/// <param name="name">Its name's bytes.</param>
	/// <param name="type">Its type's number.</param>
	/// <param name="data">Its data.</param>
	/// <param name="recordClass">Its class.</param>
	/// <param name="timeToLive">How long it lives, in seconds.</param>
	/// <returns>This builder.</returns>
	public ReplyBuilder Record(byte[] name, int type, byte[] data, int recordClass = 1, byte timeToLive = 10)
	{
		this.records.AddRange([.. name, (byte)(type >> 8), (byte)type, (byte)(recordClass >> 8), (byte)recordClass, 0, 0, 0, timeToLive, (byte)(data.Length >> 8), (byte)data.Length, .. data]);
		this.count++;

		return this;
	}

	/// <summary>
	/// Builds the reply.
	/// </summary>
	/// <returns>Its bytes.</returns>
	public byte[] Build()
	{
		byte[] header = new byte[12];

		BinaryPrimitives.WriteUInt16BigEndian(header, this.id);
		BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(2), this.Flags);
		BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(6), (ushort)this.count);

		return [.. header, .. this.records];
	}

	/// <summary>
	/// Writes a service type's name.
	/// </summary>
	/// <param name="type">The type.</param>
	/// <returns>Its bytes.</returns>
	private static byte[] TypeName(string type)
	{
		return ReplyBuilder.Name([.. type.Split('.'), "local"]);
	}

	/// <summary>
	/// Writes a service's name.
	/// </summary>
	/// <param name="instance">The device's name.</param>
	/// <param name="type">The service type.</param>
	/// <returns>Its bytes.</returns>
	private static byte[] ServiceName(string instance, string type)
	{
		return ReplyBuilder.Name([instance, .. type.Split('.'), "local"]);
	}
}
