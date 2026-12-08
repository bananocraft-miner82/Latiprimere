using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Ipp.Discovery;

/// <summary>
/// Keeps where each printer found on the network was last seen, in a JSON file, so a printer that sleeps through
/// the next start-up's search is still found at its last address (ADR 0038).
/// </summary>
/// <remarks>
/// Reading never fails: a missing file means starting empty, and an unreadable one is logged and ignored, as are
/// entries that don't make sense. Writing goes to a temporary file first, which then replaces the store, so a
/// reader never sees half a file. A failed write is logged, and the next change tries again.
/// </remarks>
internal sealed class IppAddressStore
{
	/// <summary>The version of the file's format, written into it.</summary>
	internal const int FormatVersion = 1;

	/// <summary>How long a printer only another writer remembers is kept when merging: as long as it is remembered.</summary>
	internal static readonly TimeSpan RememberedFor = IppNetworkPrintSystem.RememberedFor;

	/// <summary>The most printers written: as many as are remembered.</summary>
	internal const int MaxPrinters = IppNetworkPrintSystem.MaxRememberedPrinters;

	/// <summary>The longest a write waits for another process's to finish before going ahead.</summary>
	internal static readonly TimeSpan LockWait = TimeSpan.FromSeconds(2);

	private static readonly TimeSpan LockRetryInterval = TimeSpan.FromMilliseconds(20); // Between tries for the lock

	private readonly string path;              // The file
	private readonly ILogger logger;           // Where to log what goes wrong
	private readonly TimeProvider timeProvider; // Clock for what other writers' printers are still remembered
	private readonly Lock gate = new Lock();   // One write at a time
	private volatile bool keepsNewerFile;      // Whether the file is a later format's, left as it is

	/// <summary>
	/// Initialises a new instance of the <see cref="IppAddressStore"/> class.
	/// </summary>
	/// <param name="path">The file, which needn't exist yet.</param>
	/// <param name="logger">Where to log a file that can't be read or written.</param>
	/// <param name="timeProvider">The clock; <see langword="null"/> for the system's.</param>
	public IppAddressStore(string path, ILogger logger, TimeProvider? timeProvider = null)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(path);
		ArgumentNullException.ThrowIfNull(logger);

		this.path = Path.GetFullPath(path);
		this.logger = logger;
		this.timeProvider = timeProvider ?? TimeProvider.System;
	}

	/// <summary>
	/// Reads the printers remembered.
	/// </summary>
	/// <returns>The printers; empty when there is no file, it can't be read, or a later format wrote it.</returns>
	/// <remarks>
	/// A file in a later format, from a later version of Latiprimere sharing it, is neither read nor written, so this
	/// version doesn't replace it with what it understands. A file without a version is read as the current format.
	/// </remarks>
	public IReadOnlyList<DiscoveredIppPrinter> Load()
	{
		StoredAddresses? stored;

		try
		{
			using FileStream file = File.OpenRead(this.path);
			stored = JsonSerializer.Deserialize(file, IppAddressStoreJsonContext.Default.StoredAddresses);
		}
		catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
		{
			IppLog.AddressStoreMissing(this.logger, this.path);

			return [];
		}
		catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
		{
			IppLog.AddressStoreUnreadable(this.logger, this.path, exception);

			return [];
		}

		if (stored is { Version: > IppAddressStore.FormatVersion })
		{
			this.keepsNewerFile = true;
			IppLog.AddressStoreNewerFormat(this.logger, this.path, stored.Version, IppAddressStore.FormatVersion);

			return [];
		}

		// JSON's null where an entry belongs, as in "printers": [null], arrives as a null entry
		List<DiscoveredIppPrinter> printers = (stored?.Printers ?? [])
			.OfType<StoredPrinter>()
			.Select(IppAddressStore.ToPrinter)
			.OfType<DiscoveredIppPrinter>()
			.ToList();

		IppLog.AddressStoreLoaded(this.logger, this.path, printers.Count);

		return printers;
	}

	/// <summary>
	/// Writes the printers remembered, merged with what the file holds now, replacing it; unless the file is a later
	/// format's, which is left as it is.
	/// </summary>
	/// <param name="printers">
	/// Every printer to remember, read only once this write's turn comes: pass a live view, such as a query over the
	/// remembered printers, so that of two writes at once the later one has the later changes.
	/// </param>
	/// <remarks>
	/// Other processes, or other print systems in this one, may share the file. So the write holds a lock file beside
	/// it, <c>&lt;file&gt;.lock</c>, and keeps what they wrote: a name reached over IPPS stays so, as it does in memory
	/// (ADR 0058), and a printer only they remember is kept while it is within <see cref="RememberedFor"/> and
	/// <see cref="MaxPrinters"/>. Without the merge the last writer would win, and could forget that a printer must
	/// only be reached over IPPS.
	/// </remarks>
	public void Save(IEnumerable<DiscoveredIppPrinter> printers)
	{
		ArgumentNullException.ThrowIfNull(printers);

		if (this.keepsNewerFile)
		{
			return;
		}

		lock (this.gate)
		{
			string temporary = this.path + "." + Guid.NewGuid().ToString("N") + ".tmp";

			try
			{
				string? directory = Path.GetDirectoryName(this.path);

				if (!string.IsNullOrEmpty(directory))
				{
					Directory.CreateDirectory(directory);
				}

				using FileStream? fileLock = this.TryLockFile();

				// Read inside the lock: a copy taken before it could be older than the one a waiting write has just saved
				List<DiscoveredIppPrinter>? merged = this.MergeWithFile(printers.ToList());

				if (merged is null)
				{
					return;
				}

				StoredAddresses stored = new StoredAddresses
				{
					Version  = IppAddressStore.FormatVersion,
					Printers = merged.OrderBy(printer => printer.InstanceName, StringComparer.OrdinalIgnoreCase).Select(IppAddressStore.ToStored).ToList()
				};

				using (FileStream file = File.Create(temporary))
				{
					JsonSerializer.Serialize(file, stored, IppAddressStoreJsonContext.Default.StoredAddresses);
				}

				File.Move(temporary, this.path, overwrite: true);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
			{
				IppLog.AddressStoreNotSaved(this.logger, this.path, exception);
				IppAddressStore.TryDelete(temporary);
			}
		}
	}

	/// <summary>
	/// Merges the printers to save with those the file holds now, which another process or print system may have
	/// written since this one read it.
	/// </summary>
	/// <param name="printers">The printers this print system remembers.</param>
	/// <returns>The printers to write; or <see langword="null"/> if the file is now a later format's, which is left as
	/// it is.</returns>
	private List<DiscoveredIppPrinter>? MergeWithFile(List<DiscoveredIppPrinter> printers)
	{
		StoredAddresses? stored;

		try
		{
			using FileStream file = File.OpenRead(this.path);
			stored = JsonSerializer.Deserialize(file, IppAddressStoreJsonContext.Default.StoredAddresses);
		}
		catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
		{
			// Missing or unreadable: nothing to keep, and this write replaces it
			return printers;
		}

		if (stored is { Version: > IppAddressStore.FormatVersion })
		{
			this.keepsNewerFile = true;
			IppLog.AddressStoreNewerFormat(this.logger, this.path, stored.Version, IppAddressStore.FormatVersion);

			return null;
		}

		Dictionary<string, DiscoveredIppPrinter> byName = new Dictionary<string, DiscoveredIppPrinter>(StringComparer.OrdinalIgnoreCase);

		foreach (DiscoveredIppPrinter printer in printers)
		{
			byName[printer.InstanceName] = printer;
		}

		DateTimeOffset now = this.timeProvider.GetUtcNow();
		List<DiscoveredIppPrinter> onlyInFile = [];

		foreach (DiscoveredIppPrinter onFile in (stored?.Printers ?? []).OfType<StoredPrinter>().Select(IppAddressStore.ToPrinter).OfType<DiscoveredIppPrinter>())
		{
			if (byName.TryGetValue(onFile.InstanceName, out DiscoveredIppPrinter? ours))
			{
				// Once over IPPS, always over IPPS, whichever writer saw it (ADR 0058)
				if (onFile.ReachedOverIpps && !ours.ReachedOverIpps)
				{
					byName[onFile.InstanceName] = ours with { ReachedOverIpps = true };
				}
			}
			else if (onFile.LastSeen is not DateTimeOffset seen || now - seen <= IppAddressStore.RememberedFor)
			{
				onlyInFile.Add(onFile);
			}
		}

		List<DiscoveredIppPrinter> merged = [.. byName.Values];

		// Another writer's printers fill what room is left, the most recently seen first
		merged.AddRange
		(
			onlyInFile
				.OrderByDescending(printer => printer.LastSeen ?? now)
				.ThenBy(printer => printer.InstanceName, StringComparer.OrdinalIgnoreCase)
				.Take(Math.Max(0, IppAddressStore.MaxPrinters - merged.Count))
		);

		return merged;
	}

	/// <summary>
	/// Takes the lock file beside the store, so writers in other processes take turns, waiting up to
	/// <see cref="LockWait"/>.
	/// </summary>
	/// <returns>The lock, released when disposed; or <see langword="null"/> if it couldn't be taken in time, when the
	/// write goes ahead, still merged.</returns>
	private FileStream? TryLockFile()
	{
		string lockPath = this.path + ".lock";
		long started = Stopwatch.GetTimestamp();

		while (true)
		{
			try
			{
				return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
			}
			catch (IOException) when (Stopwatch.GetElapsedTime(started) < IppAddressStore.LockWait)
			{
				// Held by another writer, which is quick
				Thread.Sleep(IppAddressStore.LockRetryInterval);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				return null;
			}
		}
	}

	/// <summary>
	/// Turns a stored entry back into a printer, if it makes sense: a name, and absolute <c>ipp</c> or <c>ipps</c>
	/// URIs. Their hosts aren't held to the address rules for announcements (ADR 0058): the file is the application's
	/// own, as one it seeds with a printer on this machine shows.
	/// </summary>
	/// <param name="stored">The entry.</param>
	/// <returns>The printer, or <see langword="null"/> to leave the entry out.</returns>
	private static DiscoveredIppPrinter? ToPrinter(StoredPrinter stored)
	{
		Uri? printerUri = IppAddressStore.ToIppUri(stored.PrinterUri);
		Uri? secureUri = IppAddressStore.ToIppUri(stored.SecureUri);

		if (string.IsNullOrWhiteSpace(stored.Name) || printerUri is null || (stored.SecureUri is not null && secureUri is null))
		{
			return null;
		}

		return new DiscoveredIppPrinter
		{
			InstanceName    = stored.Name,
			PrinterUri      = printerUri,
			SecureUri       = secureUri,
			Uuid            = DnsSdServiceMapper.NormalizeUuid(stored.Uuid),
			MakeAndModel    = stored.MakeAndModel,
			Location        = stored.Location,
			LastSeen        = stored.LastSeen,
			ReachedOverIpps = stored.ReachedOverIpps == true
		};
	}

	/// <summary>
	/// Makes the stored entry for a printer.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <returns>The entry.</returns>
	private static StoredPrinter ToStored(DiscoveredIppPrinter printer)
	{
		return new StoredPrinter
		{
			Name            = printer.InstanceName,
			PrinterUri      = printer.PrinterUri.AbsoluteUri,
			SecureUri       = printer.SecureUri?.AbsoluteUri,
			Uuid            = printer.Uuid,
			MakeAndModel    = printer.MakeAndModel,
			Location        = printer.Location,
			LastSeen        = printer.LastSeen,
			ReachedOverIpps = printer.ReachedOverIpps ? true : null
		};
	}

	/// <summary>
	/// Reads a stored URI, if it's an absolute <c>ipp</c> or <c>ipps</c> one.
	/// </summary>
	/// <param name="value">The stored text, or <see langword="null"/>.</param>
	/// <returns>The URI, or <see langword="null"/>.</returns>
	private static Uri? ToIppUri(string? value)
	{
		return Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) && uri.Scheme is "ipp" or "ipps" ? uri : null;
	}

	/// <summary>
	/// Deletes a file if it can, leaving it otherwise.
	/// </summary>
	/// <param name="file">The file.</param>
	private static void TryDelete(string file)
	{
		try
		{
			File.Delete(file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// Left behind: harmless, and the next write uses another name
		}
	}
}
