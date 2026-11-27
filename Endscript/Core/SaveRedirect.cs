using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;



namespace Endscript.Core
{
	/// <summary>
	/// Saves to another folder, like one on the desktop, when the game folder cannot be written to.
	/// <para>
	/// While active, every write in the game folder goes to the same place in <see cref="Output"/>. Reads take the file
	/// there if it exists, and the one in the game folder if not. Nothing in the game folder is changed, so what
	/// gets erased is only listed in the information file of the output folder, and is treated as missing.
	/// </para>
	/// </summary>
	public static class SaveRedirect
	{
		/// <summary>
		/// Name of the information file in the output folder.
		/// </summary>
		public const string InfoName = "_Binarius Desktop Save.txt";

		private const string GameKey = "Game folder: ";
		private const string EraseKey = "Delete: ";
		private const int WriteProtected = unchecked((int)0x80070013);

		private static readonly object _lock = new object();
		private static readonly HashSet<string> _erased = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		/// <summary>
		/// True while saving to another folder.
		/// </summary>
		public static bool Active => !(Output is null);

		/// <summary>
		/// Game folder that is left untouched.
		/// </summary>
		public static string Game { get; private set; }

		/// <summary>
		/// Folder saved to instead.
		/// </summary>
		public static string Output { get; private set; }

		/// <summary>
		/// Launcher this was started for.
		/// </summary>
		public static string Launcher { get; private set; }

		#region Start and Stop

		/// <summary>
		/// Finds the folder to save to: the one named after the launcher, unless it has other files in it.
		/// </summary>
		/// <param name="parent">Where the folder is, like the desktop.</param>
		/// <param name="launcher">Launcher file.</param>
		/// <param name="game">Game folder.</param>
		/// <param name="reused">True if it has files saved earlier for this game.</param>
		/// <returns>Full path of the folder, which may not exist yet.</returns>
		public static string FindFolder(string parent, string launcher, string game, out bool reused)
		{
			if (String.IsNullOrEmpty(parent)) throw new IOException("The folder to save to could not be found.");

			game = Normalize(game);

			var name = Path.GetFileNameWithoutExtension(launcher).Trim(' ', '.');
			if (name.Length == 0) name = "Binarius";

			string free = null;

			for (int i = 1; i <= 1000; ++i)
			{

				var folder = Normalize(Path.Combine(parent, i == 1 ? name : $"{name} ({i})"));

				if (File.Exists(folder)) continue;

				var info = Path.Combine(folder, InfoName);

				if (File.Exists(info))
				{

					var owner = File.ReadLines(info).FirstOrDefault(_ => _.StartsWith(GameKey, StringComparison.Ordinal));

					if (String.Equals(owner?.Substring(GameKey.Length), game, StringComparison.OrdinalIgnoreCase))
					{

						reused = true;
						return folder;

					}

					continue;

				}

				if (free is null && !String.Equals(folder, game, StringComparison.OrdinalIgnoreCase) &&
					(!Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any()))
				{

					free = folder;

				}

			}

			reused = false;
			return free ?? throw new IOException($"There is no free folder named {name} in {parent}.");
		}

		/// <summary>
		/// Starts saving to another folder. Keeps what was saved to it earlier.
		/// </summary>
		/// <param name="game">Game folder.</param>
		/// <param name="output">Folder to save to, from <see cref="FindFolder"/>.</param>
		/// <param name="launcher">Launcher file.</param>
		public static void Start(string game, string output, string launcher)
		{
			game = Normalize(game);
			output = Normalize(output);

			Directory.CreateDirectory(output);

			var info = Path.Combine(output, InfoName);
			var erased = new string[0];

			if (File.Exists(info))
			{

				erased = File.ReadLines(info)
					.Where(_ => _.StartsWith(EraseKey, StringComparison.Ordinal))
					.Select(_ => _.Substring(EraseKey.Length))
					.ToArray();

			}

			lock (_lock)
			{

				WriteInfo(game, output, erased);

				_erased.Clear();
				_erased.UnionWith(erased);

				Game = game;
				Output = output;
				Launcher = Path.GetFullPath(launcher);

			}
		}

		/// <summary>
		/// Saves to the game folder again.
		/// </summary>
		public static void Stop()
		{
			lock (_lock)
			{

				Game = Output = Launcher = null;
				_erased.Clear();

			}
		}

		/// <summary>
		/// True if already saving to another folder for this launcher and game.
		/// </summary>
		public static bool IsFor(string game, string launcher)
		{
			return Active &&
				String.Equals(Game, Normalize(game), StringComparison.OrdinalIgnoreCase) &&
				String.Equals(Launcher, Path.GetFullPath(launcher), StringComparison.OrdinalIgnoreCase);
		}

		#endregion

		#region Paths

		/// <summary>
		/// Returns the path to write at.
		/// </summary>
		public static string Write(string path)
		{
			return TryRelative(path, out var relative) ? InOutput(relative) : path;
		}

		/// <summary>
		/// Returns the path to read from. It does not exist if the file or folder doesn't, or was erased.
		/// </summary>
		public static string Read(string path)
		{
			if (!TryRelative(path, out var relative) || relative.Length == 0) return path;

			var saved = InOutput(relative);

			return File.Exists(saved) || Directory.Exists(saved) || IsErased(relative) ? saved : path;
		}

		/// <summary>
		/// Returns the game folder path of a path in the output folder; other paths are returned as they are.
		/// </summary>
		public static string ToOriginal(string path)
		{
			if (!Active || String.IsNullOrEmpty(path)) return path;

			var full = Normalize(path);

			return IsInside(full, Output, out var relative)
				? (relative.Length == 0 ? Game : Path.Combine(Game, relative))
				: path;
		}

		#endregion

		#region File System

		public static bool FileExists(string path) => File.Exists(Read(path));

		public static bool DirectoryExists(string path) => Directory.Exists(Read(path));

		public static void CreateDirectory(string path) => Directory.CreateDirectory(Write(path));

		/// <summary>
		/// Lists the files of a folder in both places, as paths in the game folder.
		/// </summary>
		public static string[] GetFiles(string directory) => List(directory, Directory.GetFiles, FileExists);

		/// <summary>
		/// Lists the folders of a folder in both places, as paths in the game folder.
		/// </summary>
		public static string[] GetDirectories(string directory) => List(directory, Directory.GetDirectories, DirectoryExists);

		/// <summary>
		/// Erases a file. One in the game folder only gets listed as erased while saving to another folder.
		/// </summary>
		public static void DeleteFile(string path)
		{
			if (!TryRelative(path, out var relative))
			{

				if (File.Exists(path)) File.Delete(path);
				return;

			}

			var saved = InOutput(relative);

			if (File.Exists(saved))
			{

				File.SetAttributes(saved, FileAttributes.Normal);
				File.Delete(saved);

			}

			if (File.Exists(path)) Erase(relative);
		}

		/// <summary>
		/// Erases a folder with everything in it. One in the game folder only gets listed as erased while saving to
		/// another folder.
		/// </summary>
		public static void DeleteDirectory(string path)
		{
			if (!TryRelative(path, out var relative))
			{

				if (Directory.Exists(path)) Directory.Delete(path, true);
				return;

			}

			if (relative.Length == 0) throw new IOException("The game folder itself cannot be erased while saving to another folder.");

			var saved = InOutput(relative);

			if (Directory.Exists(saved))
			{

				foreach (var file in Directory.EnumerateFiles(saved, "*", SearchOption.AllDirectories))
				{

					File.SetAttributes(file, FileAttributes.Normal);

				}

				Directory.Delete(saved, true);

			}

			if (Directory.Exists(path)) Erase(relative);
		}

		/// <summary>
		/// Renames a file. While saving to another folder, the renamed file is a copy there and the old one is listed
		/// as erased.
		/// </summary>
		public static void MoveFile(string from, string to)
		{
			if (!Active)
			{

				File.Move(from, to);
				return;

			}

			SafeSave.Copy(from, to);
			DeleteFile(from);
		}

		#endregion

		#region Permissions

		/// <summary>
		/// Checks if the game files of a launcher can be saved.
		/// </summary>
		/// <param name="game">Game folder.</param>
		/// <param name="files">Files of the launcher.</param>
		/// <returns>The first folder or file access to which is denied; null if none.</returns>
		public static string FindDenied(string game, IEnumerable<string> files)
		{
			var paths = files.Select(_ => Path.GetFullPath(Path.Combine(game, _))).ToArray();

			var folders = new[] { Path.GetFullPath(game) }
				.Concat(paths.Select(Path.GetDirectoryName))
				.Where(_ => !String.IsNullOrEmpty(_))
				.Distinct(StringComparer.OrdinalIgnoreCase);

			foreach (var folder in folders)
			{

				if (!CanWrite(folder)) return folder;

			}

			foreach (var path in paths)
			{

				// Saving takes read-only off by itself
				if (!File.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly)) continue;

				try { using var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete); }
				catch (UnauthorizedAccessException) { return path; }
				catch (IOException ex) when (ex.HResult == WriteProtected) { return path; }
				catch (IOException) { } // in use, which is not about permissions

			}

			return null;
		}

		/// <summary>
		/// False if creating files in a folder is denied.
		/// </summary>
		internal static bool CanWrite(string folder)
		{
			// A folder that doesn't exist gets created in the closest one that does
			while (!String.IsNullOrEmpty(folder) && !Directory.Exists(folder)) folder = Path.GetDirectoryName(folder);

			if (String.IsNullOrEmpty(folder)) return true;

			var probe = Path.Combine(folder, $".binarius-{Guid.NewGuid():N}.tmp");

			try
			{

				using var fs = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
				return true;

			}
			catch (UnauthorizedAccessException) { return false; }
			catch (IOException ex) when (ex.HResult == WriteProtected) { return false; }
			catch (IOException) { return true; }
		}

		#endregion

		private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

		private static string InOutput(string relative) => relative.Length == 0 ? Output : Path.Combine(Output, relative);

		// False when not active, outside of the game folder, or already in the output folder
		private static bool TryRelative(string path, out string relative)
		{
			relative = null;

			if (!Active || String.IsNullOrEmpty(path)) return false;

			var full = Normalize(path);

			return !IsInside(full, Output, out _) && IsInside(full, Game, out relative);
		}

		private static bool IsInside(string full, string root, out string relative)
		{
			relative = String.Empty;

			if (String.Equals(full, root, StringComparison.OrdinalIgnoreCase)) return true;

			var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;

			if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{

				relative = full.Substring(prefix.Length);
				return true;

			}

			relative = null;
			return false;
		}

		private static bool IsErased(string relative)
		{
			lock (_lock)
			{

				// Erasing a folder erases everything in it
				for (var path = relative; !String.IsNullOrEmpty(path); path = Path.GetDirectoryName(path))
				{

					if (_erased.Contains(path)) return true;

				}

				return false;

			}
		}

		private static void Erase(string relative)
		{
			lock (_lock)
			{

				if (_erased.Contains(relative)) return;

				WriteInfo(Game, Output, _erased.Append(relative));
				_erased.Add(relative);

			}
		}

		private static string[] List(string directory, Func<string, string[]> list, Func<string, bool> exists)
		{
			if (!TryRelative(directory, out var relative)) return list(directory);

			var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			void AddNames(string folder)
			{
				if (!Directory.Exists(folder)) return;

				foreach (var entry in list(folder)) names.Add(Path.GetFileName(entry));
			}

			AddNames(directory);
			AddNames(InOutput(relative));

			if (relative.Length == 0)
			{

				// These are Binarius' own
				names.Remove(InfoName);
				names.Remove(SafeSave.FolderName);

			}

			// The order NTFS lists in
			return names.OrderBy(_ => _, StringComparer.OrdinalIgnoreCase)
				.Select(_ => Path.Combine(directory, _))
				.Where(exists)
				.ToArray();
		}

		private static void WriteInfo(string game, string output, IEnumerable<string> erased)
		{
			erased = erased.ToList();
			var text = new StringBuilder()
				.AppendLine("Binarius could not write to the game folder, so it saved to this folder instead.")
				.AppendLine()
				.AppendLine(GameKey + game)
				.AppendLine()
				.AppendLine("To apply the changes:");

			// Copying can't remove what was deleted, so that step is there only when something was
			int step = 1;
			if (erased.Any()) text.AppendLine($"{step++}. Delete the files and folders listed at the end of this file from the game folder.");

			text.AppendLine($"{step++}. Copy everything in this folder, except this file and {SafeSave.FolderName}, into the game folder.")
				.AppendLine($"{step}. Delete this folder. As long as it exists, saving to the Desktop again for this game continues from its files.")
				.AppendLine();

			foreach (var relative in erased.OrderBy(_ => _, StringComparer.OrdinalIgnoreCase)) text.AppendLine(EraseKey + relative);

			var info = Path.Combine(output, InfoName);
			var temp = $"{info}.{Guid.NewGuid():N}.tmp";

			File.WriteAllText(temp, text.ToString(), Encoding.UTF8);
			File.Move(temp, info, true);
		}
	}
}
