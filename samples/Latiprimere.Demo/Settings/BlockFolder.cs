using System.Globalization;
using Latiprimere.Documents.Designer;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Demo.Settings;

/// <summary>
/// Keeps the designer's saved blocks in a folder, each as a template file of its name, which can be opened, copied and
/// shared as any template can. A file that can't be read is left where it is, and one marked read-only is a block the user
/// can place but not change. Latiprimere Designer keeps its blocks with this class too.
/// </summary>
internal sealed class BlockFolder
{
	/// <summary>The most characters of a block's name used in its file's: short enough for any file system, whatever the
	/// script.</summary>
	private const int MaxFileName = 60;

	/// <summary>The characters a file's name can't have on one system or another, so the folder can be copied between
	/// them.</summary>
	private const string NotInFileNames = "<>:\"/\\|?*";

	/// <summary>The names Windows keeps for devices.</summary>
	private static readonly string[] DeviceNames =
	[
		"CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
		"LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
	];

	/// <summary>The folder.</summary>
	private readonly string path;

	/// <summary>Each block's file, by its name.</summary>
	private readonly Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	/// <summary>The files of blocks renamed or deleted that couldn't be deleted yet, as when another program had them
	/// open.</summary>
	private readonly List<string> leftovers = new List<string>();

	/// <summary>
	/// Initialises a new instance of the <see cref="BlockFolder"/> class.
	/// </summary>
	/// <param name="path">The folder, which is made when the first block is saved.</param>
	public BlockFolder(string path)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(path);

		this.path = path;
	}

	/// <summary>
	/// Reads the blocks.
	/// </summary>
	/// <returns>Them, or none when there's no folder or it can't be read.</returns>
	public IReadOnlyList<SavedBlock> Load()
	{
		this.files.Clear();
		this.leftovers.Clear();

		List<SavedBlock> blocks = new List<SavedBlock>();
		string[] found;

		try
		{
			found = Directory.Exists(this.path) ? Directory.GetFiles(this.path, "*" + DocumentTemplate.FileExtension) : [];
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return blocks;
		}

		foreach (string file in found.Order(StringComparer.OrdinalIgnoreCase))
		{
			try
			{
				using FileStream stream = File.OpenRead(file);
				DocumentTemplate template = DocumentTemplate.Load(stream);

				if (this.NameOf(file, template) is string name)
				{
					blocks.Add(new SavedBlock(name, template) { IsReadOnly = new FileInfo(file).IsReadOnly });
					this.files[name] = file;
				}
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DocumentTemplateException)
			{
				// Not a block this can read; it's left for whoever put it there
			}
		}

		return blocks;
	}

	/// <summary>
	/// Keeps what the user changed. A block is written in full before it takes the place of the one before it, so none is
	/// lost if it can't be. A file that can't be deleted is tried again with the next change, so its block doesn't come back.
	/// </summary>
	/// <param name="change">The change, as <see cref="DocumentDesigner.SavedBlocksChanged"/> gives it.</param>
	/// <exception cref="IOException">The files can't be changed.</exception>
	/// <exception cref="UnauthorizedAccessException">The user may not change them.</exception>
	public void Keep(SavedBlocksChangedEventArgs change)
	{
		ArgumentNullException.ThrowIfNull(change);

		string? before = change.Removed is SavedBlock removed ? this.files.GetValueOrDefault(removed.Name) : null;
		this.DeleteLeftovers(isTold: false);

		if (change.Added is SavedBlock added)
		{
			Directory.CreateDirectory(this.path);

			string after = this.FileFor(added.Name, before);
			string writing = after + ".tmp";

			using (FileStream stream = File.Create(writing))
			{
				added.Template.Save(stream);
			}

			File.Move(writing, after, overwrite: true);

			// Noted before the old file is deleted, which may fail
			this.Forget(change.Removed);
			this.files[added.Name] = after;

			if (before == after)
			{
				return;
			}
		}
		else
		{
			this.Forget(change.Removed);
		}

		if (before is not null)
		{
			this.leftovers.Add(before);
			this.DeleteLeftovers(isTold: true);
		}
	}

	/// <summary>
	/// Forgets which file a block has.
	/// </summary>
	/// <param name="block">The block, or <see langword="null"/>.</param>
	private void Forget(SavedBlock? block)
	{
		if (block is not null)
		{
			this.files.Remove(block.Name);
		}
	}

	/// <summary>
	/// Deletes the files whose blocks are gone. One that can't be deleted is kept in mind for the next time.
	/// </summary>
	/// <param name="isTold">Whether the first that can't be is thrown, for the user to be told.</param>
	private void DeleteLeftovers(bool isTold)
	{
		foreach (string file in this.leftovers.ToArray())
		{
			try
			{
				File.Delete(file);
				this.leftovers.Remove(file);
			}
			catch (Exception exception) when (!isTold && exception is (IOException or UnauthorizedAccessException))
			{
				// Tried again with the next change
			}
		}
	}

	/// <summary>
	/// Makes a file's name of a block's, without what a file's name can't have.
	/// </summary>
	/// <param name="name">The block's name.</param>
	/// <returns>The file's name, without its extension.</returns>
	private static string FileName(string name)
	{
		string file = string.Concat(name.Trim().Select(letter => char.IsControl(letter) || BlockFolder.NotInFileNames.Contains(letter, StringComparison.Ordinal) ? '_' : letter));

		if (file.Length > BlockFolder.MaxFileName)
		{
			// Never half of a character that takes two
			file = file[..(char.IsHighSurrogate(file[BlockFolder.MaxFileName - 1]) ? BlockFolder.MaxFileName - 1 : BlockFolder.MaxFileName)];
		}

		file = file.TrimEnd('.', ' ');

		return file.Length == 0 ? "Block" : BlockFolder.DeviceNames.Contains(file.Split('.')[0].TrimEnd(), StringComparer.OrdinalIgnoreCase) ? "_" + file : file;
	}

	/// <summary>
	/// Adds a number to a file's name, after the first.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <param name="number">The number, from 1.</param>
	/// <returns>The name.</returns>
	private static string Numbered(string name, int number)
	{
		return number == 1 ? name : string.Create(CultureInfo.InvariantCulture, $"{name} ({number})");
	}

	/// <summary>
	/// Finds the name of the block in a file: its template's title, when the file is named after that, or else the
	/// file's name, as when someone renamed it.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="template">What's in it.</param>
	/// <returns>A name no block has yet, or <see langword="null"/> for a file with none.</returns>
	private string? NameOf(string file, DocumentTemplate template)
	{
		string own = Path.GetFileNameWithoutExtension(file);

		if (string.IsNullOrWhiteSpace(own))
		{
			return null;
		}

		string named = template.Title is string title && !string.IsNullOrWhiteSpace(title) ? BlockFolder.FileName(title) : string.Empty;
		bool isTitled = named.Length > 0 && (string.Equals(own, named, StringComparison.OrdinalIgnoreCase)
			|| (own.StartsWith(named + " (", StringComparison.OrdinalIgnoreCase) && own.EndsWith(')') && own[(named.Length + 2)..^1].All(char.IsAsciiDigit)));
		string name = isTitled ? template.Title!.Trim() : own;

		return Enumerable.Range(1, int.MaxValue).Select(number => BlockFolder.Numbered(name, number)).First(free => !this.files.ContainsKey(free));
	}

	/// <summary>
	/// Finds the file for a block: the one it has already, or one of its name that isn't there yet.
	/// </summary>
	/// <param name="name">The block's name.</param>
	/// <param name="before">The file of the block it takes the place of, or <see langword="null"/>.</param>
	/// <returns>The file.</returns>
	private string FileFor(string name, string? before)
	{
		string named = BlockFolder.FileName(name);

		foreach (int number in Enumerable.Range(1, int.MaxValue))
		{
			string file = Path.Combine(this.path, BlockFolder.Numbered(named, number) + DocumentTemplate.FileExtension);

			// Only its case may differ, which is the same file on some systems
			if (string.Equals(file, before, StringComparison.OrdinalIgnoreCase))
			{
				return before!;
			}

			if (!File.Exists(file))
			{
				return file;
			}
		}

		throw new IOException("There are too many files called " + named + ".");
	}
}
