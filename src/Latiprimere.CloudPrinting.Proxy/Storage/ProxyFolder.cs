extern alias outbox;

using System.Security.Cryptography;
using System.Text;
using Latiprimere.Ipp.Raw;
using OutboxFiles = outbox::Latiprimere.PrivateFiles;

namespace Latiprimere.CloudPrinting.Proxy.Storage;

/// <summary>
/// What a proxy keeps in its folder besides its jobs, which its outbox keeps: which device it is, the job each printer
/// is collecting, and what the cloud end was told of each printer.
/// </summary>
internal sealed class ProxyFolder
{
	private const string DeviceFile = "device-id";         // Which device this is
	private const string CollectingSuffix = ".collecting"; // The job a printer is collecting
	private const string ToldSuffix = ".attributes";       // What the cloud end was told of a printer

	private readonly string folder;                        // The folder, in full

	/// <summary>
	/// Initialises a new instance of the <see cref="ProxyFolder"/> class, creating the folder if it isn't there.
	/// </summary>
	/// <param name="folder">The folder, in full.</param>
	internal ProxyFolder(string folder)
	{
		this.folder = folder;
		OutboxFiles.CreateFolder(folder);
	}

	/// <summary>
	/// Gets the identifier a printer has as a device: always the same for this folder and name, and for no other.
	/// </summary>
	/// <param name="device">Which device this is.</param>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <returns>The identifier, a UUID as a URN.</returns>
	internal static string ToDeviceUuid(Guid device, string name)
	{
		byte[] hash = SHA256.HashData([.. device.ToByteArray(bigEndian: true), .. Encoding.UTF8.GetBytes(name)]);
		byte[] uuid = hash[..16];

		// A version of its own making, and the usual variant (RFC 9562, section 5.8)
		uuid[6] = (byte)((uuid[6] & 0x0F) | 0x80);
		uuid[8] = (byte)((uuid[8] & 0x3F) | 0x80);

		return $"urn:uuid:{new Guid(uuid, bigEndian: true):D}";
	}

	/// <summary>
	/// Gets which device this is, deciding it the first time.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The device.</returns>
	/// <exception cref="IOException">The file can't be read or written, or isn't one of these.</exception>
	internal async Task<Guid> GetDeviceAsync(CancellationToken cancellationToken)
	{
		string path = Path.Combine(this.folder, ProxyFolder.DeviceFile);

		if (File.Exists(path))
		{
			string text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);

			// Never replaced: another identity would have the cloud end give up on the jobs collected
			return Guid.TryParseExact(text.Trim(), "D", out Guid known) ? known : throw new IOException(Resources.ExceptionMessages.FormatDeviceFileNotReadable(path));
		}

		Guid device = Guid.NewGuid();
		await ProxyFolder.ReplaceAsync(path, Encoding.UTF8.GetBytes(device.ToString("D")), cancellationToken).ConfigureAwait(false);

		return device;
	}

	/// <summary>
	/// Gets the job a printer was collecting when it last stopped.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job's attributes, or <see langword="null"/> if there is none that can be read.</returns>
	internal async Task<IppAttributeSet?> ReadCollectingAsync(string name, CancellationToken cancellationToken)
	{
		string path = this.GetPath(name, ProxyFolder.CollectingSuffix);

		if (!File.Exists(path))
		{
			return null;
		}

		try
		{
			return await IppRawProtocol.FromBytesAsync(await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
		}
		catch (FormatException)
		{
			// Then the cloud end is told nothing of it, and says that how it ended isn't known: never printed twice
			this.DeleteCollecting(name);

			return null;
		}
	}

	/// <summary>
	/// Keeps the job a printer is collecting, from before its document is asked for until it is in the outbox. So after
	/// a restart it is known that a job that isn't in the outbox hasn't been printed, and can be collected again.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <param name="job">The job's attributes.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is on disk.</returns>
	internal async Task WriteCollectingAsync(string name, IppAttributeSet job, CancellationToken cancellationToken)
	{
		await ProxyFolder.ReplaceAsync(this.GetPath(name, ProxyFolder.CollectingSuffix), await IppRawProtocol.ToBytesAsync(job).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Forgets the job a printer was collecting.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	internal void DeleteCollecting(string name)
	{
		File.Delete(this.GetPath(name, ProxyFolder.CollectingSuffix));
	}

	/// <summary>
	/// Gets the names of the attributes the cloud end was given for a printer.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The names.</returns>
	internal async Task<IReadOnlyList<string>> ReadToldAsync(string name, CancellationToken cancellationToken)
	{
		string path = this.GetPath(name, ProxyFolder.ToldSuffix);

		return File.Exists(path) ? await File.ReadAllLinesAsync(path, cancellationToken).ConfigureAwait(false) : [];
	}

	/// <summary>
	/// Keeps the names of the attributes the cloud end is given for a printer, so one the printer no longer has can be
	/// removed there.
	/// </summary>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <param name="attributes">The attributes' names.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once they are on disk.</returns>
	internal Task WriteToldAsync(string name, IEnumerable<string> attributes, CancellationToken cancellationToken)
	{
		return ProxyFolder.ReplaceAsync(this.GetPath(name, ProxyFolder.ToldSuffix), Encoding.UTF8.GetBytes(string.Join('\n', attributes)), cancellationToken);
	}

	/// <summary>
	/// Writes a file, replacing the one there at once, so a crash leaves the old or the new.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <param name="bytes">What to write.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is on disk.</returns>
	private static async Task ReplaceAsync(string path, byte[] bytes, CancellationToken cancellationToken)
	{
		string partial = path + ".new";
		File.Delete(partial);
		await OutboxFiles.WriteAsync(partial, bytes, cancellationToken).ConfigureAwait(false);
		File.Move(partial, path, overwrite: true);
	}

	/// <summary>
	/// Gets a printer's file.
	/// </summary>
	/// <param name="name">The printer's name in the cloud, which has no characters a file's can't.</param>
	/// <param name="suffix">Which file.</param>
	/// <returns>The file's path.</returns>
	private string GetPath(string name, string suffix)
	{
		return Path.Combine(this.folder, "printer-" + name + suffix);
	}
}
