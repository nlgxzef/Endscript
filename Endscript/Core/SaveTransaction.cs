using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Threading;
using Endscript.Enums;



namespace Endscript.Core
{
	/// <summary>
	/// One save operation of one or more files.
	/// <para>
	/// Each file is written at the path <see cref="Stage"/> returns. <see cref="Commit"/> then replaces all the
	/// actual files, or none of them if one cannot be replaced. Disposing without committing changes nothing.
	/// </para>
	/// <para>
	/// When <see cref="SafeSave.Enabled"/> is false, <see cref="Stage"/> returns the actual path and
	/// <see cref="Commit"/> does nothing, so files are written in place.
	/// </para>
	/// </summary>
	public sealed class SaveTransaction : IDisposable
	{
		private const int Attempts = 15;
		private const int RetryDelay = 100; // ms

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool CreateHardLink(string link, string existing, IntPtr security);

		private sealed class Entry
		{
			public string Target;
			public string Temp;
			public string Incoming; // the new file, next to the target: renames are atomic only on the same volume
			public string Previous; // another link to the old file (or a copy of it), kept until every file is replaced
			public FileAttributes? OldAttributes;
			public FileAttributes? NewAttributes;
			public bool Existed;
			public bool Installed;
			public bool KeepPrevious;
		}

		private readonly object _lock = new object();
		private readonly List<Entry> _entries = new List<Entry>();
		private readonly Dictionary<string, Entry> _byTarget = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
		private readonly string _gameDirectory;
		private readonly string _id = Guid.NewGuid().ToString("N");
		private string _root;
		private string _folder;
		private bool _ownsRoot;
		private readonly bool _keep;

		/// <summary>
		/// Name of the list of files in a kept temporary folder.
		/// </summary>
		public const string ListName = "_Files.txt";

		/// <summary>
		/// True if this operation writes to temporary files.
		/// </summary>
		public bool Enabled { get; }

		/// <summary>
		/// Starts a save operation.
		/// </summary>
		/// <param name="gameDirectory">Game directory; the one of the last launcher loaded if null.</param>
		/// <param name="temporary">False to write in place even when <see cref="SafeSave.Enabled"/> is on, for
		/// files that are not game files, like the keys files.</param>
		public SaveTransaction(string gameDirectory = null, bool temporary = true)
		{
			this.Enabled = SafeSave.Enabled && temporary;
			this._keep = SafeSave.KeepFiles;
			this._gameDirectory = String.IsNullOrEmpty(gameDirectory) ? SafeSave.GameDirectory : gameDirectory;
		}

		/// <summary>
		/// Returns the path to write a file at. Can be called from several threads.
		/// </summary>
		/// <param name="path">Actual file.</param>
		/// <param name="seed">True if the writer reads the current file, so the temporary one starts as a copy of it.</param>
		/// <returns>Path to write at.</returns>
		public string Stage(string path, bool seed = false)
		{
			var source = seed ? SaveRedirect.Read(path) : null;
			var target = SaveRedirect.Write(path);

			if (this.Enabled) return this.Add(target, source).Temp;
			if (!SaveRedirect.Active || target == path) return target;

			// Written in place in the folder saved to instead
			Directory.CreateDirectory(Path.GetDirectoryName(target));

			if (seed && !File.Exists(target) && File.Exists(source))
			{

				File.Copy(source, target);
				File.SetAttributes(target, FileAttributes.Normal);

			}

			return target;
		}

		/// <summary>
		/// Copies a file as a part of this operation.
		/// </summary>
		/// <param name="from">File to copy.</param>
		/// <param name="to">File to create or replace.</param>
		/// <param name="replaceProtected">True to also replace read-only and hidden files when temporary saving is off.</param>
		public void Copy(string from, string to, bool replaceProtected = false)
		{
			from = SaveRedirect.Read(from);
			to = SaveRedirect.Write(to);

			if (!this.Enabled)
			{

				if (SaveRedirect.Active) Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(to)));

				if (replaceProtected && File.Exists(to)) File.SetAttributes(to, FileAttributes.Normal);
				File.Copy(from, to, true);
				return;

			}

			if (Directory.Exists(to)) throw new IOException($"Cannot copy a file over the folder {to}");

			var entry = this.Add(to, null);
			File.Copy(from, entry.Temp, true);
			File.SetAttributes(entry.Temp, FileAttributes.Normal);

			// Like File.Copy, the copy gets the attributes of its source
			var attributes = File.GetAttributes(from) &
				(FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive);

			entry.NewAttributes = attributes == 0 ? FileAttributes.Normal : attributes;
		}

		/// <summary>
		/// Replaces the actual files. If one fails, the ones already replaced are put back.
		/// </summary>
		public void Commit()
		{
			if (!this.Enabled || this._entries.Count == 0) return;

			Entry current = null;

			try
			{

				// Everything slow or likely to fail (copying, disk space) happens before any file is replaced
				foreach (var entry in this._entries)
				{

					current = entry;
					this.Prepare(entry);

				}

				foreach (var entry in this._entries)
				{

					current = entry;
					Install(entry);

				}

			}
			catch (Exception ex)
			{

				var stuck = this.Rollback();

				var message = $"Could not replace {current?.Target}: {ex.Message} ";

				message += stuck.Count == 0
					? "No file was changed. Close any program using the file and try again."
					: "These files could not be put back, their previous versions were kept: " + String.Join(", ", stuck);

				throw new IOException(message); // no inner exception, as only the innermost message is shown to users

			}

			foreach (var entry in this._entries)
			{

				if (entry.NewAttributes.HasValue) TrySetAttributes(entry.Target, entry.NewAttributes.Value);
				TryDelete(entry.Previous);

			}

			if (this._keep) this.WriteList(true);

			this._entries.Clear();
			this._byTarget.Clear();
		}

		/// <summary>
		/// Removes the temporary files.
		/// </summary>
		public void Dispose()
		{
			foreach (var entry in this._entries)
			{

				if (!entry.Installed) TryDelete(entry.Incoming);

			}

			if (this._folder is null) return;

			if (this._keep)
			{

				if (this._entries.Count > 0) this.WriteList(false); // what's left was not saved
				return;

			}

			// Only the folder created for this operation, never the folder the user chose
			try { Directory.Delete(this._folder, true); }
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }

			// The folder the user chose stays, also if it's named like the one Binarius creates
			if (!this._ownsRoot || IsCustomFolder(this._root)) return;

			// Fails while another save is still using it, which is what we want
			try { Directory.Delete(this._root, false); }
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}

		private Entry Add(string path, string seed)
		{
			var target = ResolveTarget(path);
			Entry entry;

			lock (this._lock)
			{

				if (this._byTarget.TryGetValue(target, out entry)) return entry;

				if (this._folder is null) this.CreateFolder(target);

				entry = new Entry()
				{
					Target = target,
					Temp = this.GetTempPath(target),
				};

				this._entries.Add(entry);
				this._byTarget.Add(target, entry);

			}

			Directory.CreateDirectory(Path.GetDirectoryName(entry.Temp));

			if (!(seed is null) && File.Exists(seed))
			{

				File.Copy(seed, entry.Temp, true);
				File.SetAttributes(entry.Temp, FileAttributes.Normal);

			}

			return entry;
		}

		/// <summary>
		/// Name of the folder in a temporary folder for files that are not in the game folder.
		/// </summary>
		public const string OutsideFolderName = "_OutsideGame";

		// The same folders as in the game folder (or the folder saved to instead), like saving to the Desktop does
		private string GetTempPath(string target)
		{
			foreach (var root in new[] { this._gameDirectory, SaveRedirect.Active ? SaveRedirect.Output : null })
			{

				if (String.IsNullOrEmpty(root)) continue;

				var relative = Path.GetRelativePath(Path.GetFullPath(root), target);

				if (relative != "." && !relative.StartsWith("..") && !Path.IsPathRooted(relative))
					return Path.Combine(this._folder, relative);

			}

			// Keeps its name, numbered as two such files can have the same name
			return Path.Combine(this._folder, OutsideFolderName, this._entries.Count.ToString("D5") + "_" + Path.GetFileName(target));
		}

		// A symbolic link has to stay a link, so the file it points to is the one replaced
		private static string ResolveTarget(string path)
		{
			var full = Path.GetFullPath(path);
			var info = new FileInfo(full);

			return info.LinkTarget is null ? full : info.ResolveLinkTarget(true).FullName;
		}

		private void WriteList(bool saved)
		{
			var lines = new List<string>()
			{
				saved ? "These files were saved." : "These files were not saved.",
				String.Empty,
			};

			lines.AddRange(this._entries.Select(_ => $"{Path.GetRelativePath(this._folder, _.Temp)} -> {_.Target}"));

			try { File.WriteAllLines(Path.Combine(this._folder, ListName), lines); }
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}

		private static bool IsCustomFolder(string folder)
		{
			var custom = SafeSave.CustomDirectory;

			if (String.IsNullOrWhiteSpace(custom) || !Path.IsPathFullyQualified(custom)) return false;

			try
			{

				return String.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(custom)),
					Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)), StringComparison.OrdinalIgnoreCase);

			}
			catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is NotSupportedException)
			{

				return true; // can't tell, so it stays

			}
		}

		private void CreateFolder(string target)
		{
			string root;
			var owns = true;

			if (SafeSave.Location == eTempLocation.Custom)
			{

				root = SafeSave.CustomDirectory;
				owns = false;

				if (String.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
					throw new IOException("The custom temporary folder is not set to a full path. Choose one in Settings.");

			}
			else
			{

				var parent = SafeSave.Location == eTempLocation.Launcher ? SafeSave.LauncherDirectory : this._gameDirectory;

				if (SaveRedirect.Active)
				{

					// The game folder can't be written to, and maybe the launcher's can't either
					if (SafeSave.Location == eTempLocation.Game || String.IsNullOrEmpty(parent) ||
						SaveRedirect.Write(parent) != parent || !SaveRedirect.CanWrite(parent))
					{

						parent = SaveRedirect.Output;

					}

				}

				// Files saved while no launcher is loaded (themes, exports and such) use their own folder
				if (String.IsNullOrEmpty(parent) || !Directory.Exists(parent)) parent = Path.GetDirectoryName(target);

				root = Path.Combine(Path.GetFullPath(parent), SafeSave.FolderName);

			}

			var folder = Path.Combine(root, this._keep
				? $"save-{DateTime.Now:yyyyMMdd-HHmmss}-{this._id.Substring(0, 8)}"
				: "save-" + this._id);

			for (int attempt = 1; ; ++attempt)
			{

				try
				{

					Directory.CreateDirectory(folder);
					break;

				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{

					// Another save may have been removing the parent folder at the same moment
					if (attempt < 3) continue;

					throw new IOException($"Cannot create the temporary folder {folder}: {ex.Message} " +
						"Choose another temporary folder in Settings.");

				}

			}

			this._root = root;
			this._folder = folder;
			this._ownsRoot = owns;
		}

		private void Prepare(Entry entry)
		{
			if (!File.Exists(entry.Temp)) throw new IOException("Nothing was written to its temporary file.");

			Directory.CreateDirectory(Path.GetDirectoryName(entry.Target));

			var prefix = $"{entry.Target}.binarius-{this._id.Substring(0, 8)}";
			entry.Existed = File.Exists(entry.Target);
			entry.Incoming = prefix + ".new";
			entry.Previous = entry.Existed ? prefix + ".old" : null;

			if (entry.Existed)
			{

				// A rename on the same volume, a copy otherwise
				if (this._keep) Retry(() => File.Copy(entry.Temp, entry.Incoming, true));
				else Retry(() => File.Move(entry.Temp, entry.Incoming, true));

				// On the disk before the good file is let go of
				Retry(() =>
				{
					using var fs = new FileStream(entry.Incoming, FileMode.Open, FileAccess.Write, FileShare.Read);
					fs.Flush(true);
				});

				entry.OldAttributes = File.GetAttributes(entry.Target);
				CopyMetadata(entry.Target, entry.Incoming);
				Retry(() => KeepPreviousFile(entry.Target, entry.Previous));

			}
			else
			{

				// Copied, so that a new file gets the permissions of its folder rather than of the temporary one
				Retry(() => File.Copy(entry.Temp, entry.Incoming, true));

			}
		}

		// The new file takes the place of the old one, so it has to look like it
		private static void CopyMetadata(string from, string to)
		{
			try
			{

				File.SetCreationTimeUtc(to, File.GetCreationTimeUtc(from));

				if (OperatingSystem.IsWindows())
				{

					var current = new FileInfo(from).GetAccessControl(AccessControlSections.Access);
					var security = new FileSecurity();
					security.SetSecurityDescriptorBinaryForm(current.GetSecurityDescriptorBinaryForm(), AccessControlSections.Access);
					new FileInfo(to).SetAccessControl(security);

				}

			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
				ex is NotSupportedException || ex is InvalidOperationException)
			{

				// File systems without permissions, like FAT

			}
		}

		// A hard link takes no time or space. File systems without them get a copy.
		private static void KeepPreviousFile(string target, string previous)
		{
			if (OperatingSystem.IsWindows() && CreateHardLink(previous, target, IntPtr.Zero)) return;

			File.Copy(target, previous, true);
		}

		// One rename, so there is no moment without a file at the target. File.Replace takes two renames, and a
		// process killed between them leaves no game file at all.
		private static void Install(Entry entry)
		{
			if (entry.Existed)
			{

				var old = entry.OldAttributes.Value;

				// Read-only files cannot be renamed over
				if (old.HasFlag(FileAttributes.ReadOnly)) File.SetAttributes(entry.Target, old & ~FileAttributes.ReadOnly);

				var keep = old & (FileAttributes.Hidden | FileAttributes.System);
				File.SetAttributes(entry.Incoming, keep | FileAttributes.Archive);

				Retry(() => File.Move(entry.Incoming, entry.Target, true));

			}
			else
			{

				Retry(() => File.Move(entry.Incoming, entry.Target));

			}

			entry.Installed = true;
		}

		private List<string> Rollback()
		{
			var stuck = new List<string>();

			foreach (var entry in Enumerable.Reverse(this._entries))
			{

				try
				{

					if (!entry.Installed) continue;

					if (entry.Existed) Retry(() => File.Move(entry.Previous, entry.Target, true));
					else Retry(() => File.Delete(entry.Target));

					entry.Installed = false;

				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{

					entry.KeepPrevious = true;
					stuck.Add(entry.Previous ?? entry.Target);

				}

			}

			foreach (var entry in this._entries)
			{

				if (entry.KeepPrevious) continue;

				TryDelete(entry.Incoming);
				TryDelete(entry.Previous);

				// Last, as a link shares its attributes with the file
				if (entry.OldAttributes.HasValue)
				{

					var old = entry.OldAttributes.Value;
					TrySetAttributes(entry.Target, old == 0 ? FileAttributes.Normal : old);

				}

			}

			return stuck;
		}

		// Virus scanners and indexers often hold a file that was just written for a moment
		private static void Retry(Action action)
		{
			for (int attempt = 1; ; ++attempt)
			{

				try
				{

					action();
					return;

				}
				catch (Exception ex) when (attempt < Attempts && (ex is IOException || ex is UnauthorizedAccessException))
				{

					Thread.Sleep(RetryDelay);

				}

			}
		}

		private static void TrySetAttributes(string path, FileAttributes attributes)
		{
			try { File.SetAttributes(path, attributes); }
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}

		private static void TryDelete(string path)
		{
			if (path is null || !File.Exists(path)) return;

			try
			{

				File.SetAttributes(path, FileAttributes.Normal);
				Retry(() => File.Delete(path));

			}
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}
	}
}
