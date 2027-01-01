namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <summary>
/// A scanner in the dialog's list.
/// </summary>
internal sealed class ScannerEntry
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ScannerEntry"/> class.
	/// </summary>
	/// <param name="info">The scanner.</param>
	/// <param name="isNameShared">Whether another has its name, so more is said to tell them apart.</param>
	public ScannerEntry(ScannerInfo info, bool isNameShared)
	{
		ArgumentNullException.ThrowIfNull(info);

		string?[] details = isNameShared ? [info.Location, info.MakeAndModel, info.ScanSystemName] : [info.Location];

		this.Info = info;
		this.Detail = string.Join(" · ", details.Where(detail => !string.IsNullOrWhiteSpace(detail)));
	}

	/// <summary>Gets the scanner.</summary>
	public ScannerInfo Info { get; }

	/// <summary>Gets its name.</summary>
	public string Name
	{
		get
		{
			return this.Info.Name;
		}
	}

	/// <summary>Gets where it is, and what tells it from another of its name; or empty.</summary>
	public string Detail { get; }

	/// <summary>
	/// Makes the list, in the order the scanners were found.
	/// </summary>
	/// <param name="scanners">The scanners.</param>
	/// <returns>The list.</returns>
	public static IReadOnlyList<ScannerEntry> MakeList(IReadOnlyList<ScannerInfo> scanners)
	{
		ArgumentNullException.ThrowIfNull(scanners);

		HashSet<string> shared = [.. scanners.GroupBy(scanner => scanner.Name).Where(group => group.Count() > 1).Select(group => group.Key)];

		return [.. scanners.Select(scanner => new ScannerEntry(scanner, shared.Contains(scanner.Name)))];
	}

	/// <summary>
	/// Gives the name and the detail: a list is searched by how it starts as the user types, and a screen reader says all of
	/// it, so scanners of one name can be told apart.
	/// </summary>
	/// <returns>The name, and the detail if there is any.</returns>
	public override string ToString()
	{
		return this.Detail.Length == 0 ? this.Name : $"{this.Name}, {this.Detail}";
	}
}
