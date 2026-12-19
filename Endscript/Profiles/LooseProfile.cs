using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Endscript.Core;
using Nikki.Core;
using Nikki.Reflection.Abstract;



namespace Endscript.Profiles
{
	/// <summary>
	/// Files opened on their own, without a launcher. They can be of several games and builds, so each file has its
	/// own; the profile has a game, a build and a game folder only while all its files agree on them. Files are
	/// named by their full paths.
	/// </summary>
	public class LooseProfile : BaseProfile
	{
		// Game folder of each file opened, by its full path; null where it isn't in one
		private readonly Dictionary<string, string> _folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		// Path each file was opened with; their names are in upper case
		private readonly Dictionary<string, string> _paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		// Names that came from each game's files. Names in none of these are the ones the user made.
		private readonly Dictionary<GameINT, List<string>> _names = new Dictionary<GameINT, List<string>>();
		private readonly HashSet<string> _known;

		/// <summary>
		/// Game of the open files; <see cref="GameINT.None"/> if they are of several.
		/// </summary>
		public override GameINT GameINT
		{
			get
			{
				if (this.Count == 0) return GameINT.None;
				var game = this[0].Database.GameINT;
				return this.All(_ => _.Database.GameINT == game) ? game : GameINT.None;
			}
		}

		public override string GameSTR => this.GameINT.ToString();

		/// <summary>
		/// Build of the open files; null if they are of several games or builds.
		/// </summary>
		public override string Build
		{
			get
			{
				if (this.GameINT == GameINT.None) return null;
				var build = this[0].Build;
				return this.All(_ => _.Build == build) ? build : null;
			}
		}

		/// <summary>
		/// Game folder the open files are in; null unless they are all of the same game and build, and in the same
		/// game folder.
		/// </summary>
		public override string Directory
		{
			get
			{
				if (this.Build is null) return null;
				var folder = this.GetGameFolder(this[0]);
				return folder != null && this.All(_ => String.Equals(this.GetGameFolder(_), folder, StringComparison.OrdinalIgnoreCase)) ? folder : null;
			}
		}

		public LooseProfile() : base()
		{
			SafeSave.ClearContext();
			Map.ReloadBinKeys();
			this._known = new HashSet<string>(Map.BinKeys.Values);
		}

		/// <summary>
		/// Finds the game folder a file is in: the closest folder above it that has GLOBAL\GlobalB.
		/// </summary>
		/// <param name="path">Full path of the file.</param>
		/// <returns>The folder; null if there is none.</returns>
		public static string FindGameFolder(string path)
		{
			for (var folder = Path.GetDirectoryName(Path.GetFullPath(path)); folder != null; folder = Path.GetDirectoryName(folder))
			{

				if (File.Exists(Path.Combine(folder, @"GLOBAL\GLOBALB.LZC")) ||
					File.Exists(Path.Combine(folder, @"GLOBAL\GLOBALB.BUN"))) return folder;

			}

			return null;
		}

		private string GetGameFolder(SynchronizedDatabase sdb)
		{
			if (!this._folders.TryGetValue(sdb.FullPath, out var folder))
			{

				this._folders[sdb.FullPath] = folder = FindGameFolder(sdb.FullPath);

			}

			return folder;
		}

		/// <summary>
		/// Path a file was opened with, to open it again.
		/// </summary>
		public string GetOpenedPath(SynchronizedDatabase sdb) => this._paths.TryGetValue(sdb.FullPath, out var path) ? path : sdb.FullPath;

		/// <summary>
		/// Loads a file, after the names of its game, and adds it.
		/// </summary>
		/// <param name="game">Game the file is from.</param>
		/// <param name="build">Build of the game the file is from.</param>
		/// <param name="path">Full path of the file.</param>
		/// <returns>The file.</returns>
		public SynchronizedDatabase Open(GameINT game, string build, string path)
		{
			this.LoadNames(game);

			var full = Path.GetFullPath(path);
			var sdb = new SynchronizedDatabase(game, Path.GetDirectoryName(full), full, build);

			this.TakeNames(null); // not from this file
			sdb.Load();
			this.TakeNames(this._names[game]);
			this.Add(sdb, full);
			return sdb;
		}

		/// <summary>
		/// Adds a file that was loaded already.
		/// </summary>
		/// <param name="sdb">The file.</param>
		/// <param name="path">Its full path, in the letter case to keep.</param>
		public void Add(SynchronizedDatabase sdb, string path)
		{
			this._folders[sdb.FullPath] = FindGameFolder(path);
			this._paths[sdb.FullPath] = path;
			this.Add(sdb);
		}

		#region Names

		private void LoadNames(GameINT game)
		{
			if (this._names.ContainsKey(game)) return;

			var lists = GetLists(game);

			this.TakeNames(null); // the ones made until now stay the user's
			Loader.LoadBinKeys(new[] { lists.Main, lists.Custom });
			if (lists.Attrib != null) Loader.LoadVltKeys(new[] { lists.Attrib });

			this._known.UnionWith(Map.BinKeys.Values);
			this._names[game] = new List<string>();
		}

		private static (string Main, string Custom, string Attrib) GetLists(GameINT game) =>
			NewProfile(game, String.Empty, GameBuilds.Default(game)).HashLists;

		// Names the user made, which any of the open files can use
		private readonly List<string> _made = new List<string>();

		private void TakeNames(List<string> names)
		{
			foreach (var label in Map.BinKeys.Values)
			{

				if (this._known.Add(label)) (names ?? this._made).Add(label);

			}
		}

		public override void LoadHashList()
		{
			foreach (var sdb in this) this.LoadNames(sdb.Database.GameINT);
		}

		// Names in a file that are known from the lists of other games. Only these are missing from the list of its
		// own game without being new.
		private void TakeUsedNames(SynchronizedDatabase sdb)
		{
			var names = this._names[sdb.Database.GameINT];

			foreach (var manager in sdb.Database.Managers)
			{

				foreach (Collectable collection in manager)
				{

					foreach (var property in collection.GetAccessibles())
					{

						string value;

						try { value = collection.GetValue(property); }
						catch (Exception) { continue; } // has no plain value

						if (!String.IsNullOrEmpty(value) && this._known.Contains(value)) names.Add(value);

					}

				}

			}
		}

		// Adds the new names to the custom list of each game: the ones of its files, and the ones the user made
		public override void SaveHashList()
		{
			this.TakeNames(null);

			foreach (var sdb in this.Where(_ => _.HasNewNames))
			{

				if (this._names.Count > 1) this.TakeUsedNames(sdb);
				sdb.HasNewNames = false;

			}

			foreach (var game in this.Select(_ => _.Database.GameINT).Distinct().ToList())
			{

				var lists = GetLists(game);
				if (String.IsNullOrEmpty(lists.Custom)) continue;

				var custom = ReadList(lists.Custom);
				var listed = new HashSet<string>(ReadList(lists.Main).Concat(custom));
				var added = this._made.Concat(this._names.TryGetValue(game, out var names) ? names : new List<string>())
					.Where(_ => !String.IsNullOrEmpty(_) && listed.Add(_)).ToList();

				if (added.Count == 0) continue;

				System.IO.Directory.CreateDirectory(Path.GetDirectoryName(lists.Custom));
				using var save = new SaveTransaction(temporary: false); // keys files are not game files
				File.WriteAllLines(save.Stage(lists.Custom), custom.Concat(added));
				save.Commit();

			}
		}

		private static string[] ReadList(string file) => File.Exists(file) ? File.ReadAllLines(file) : Array.Empty<string>();

		#endregion

		#region Paths

		internal override string GetFileName(string filename)
		{
			if (String.IsNullOrEmpty(filename)) return filename;

			try
			{

				if (Path.IsPathFullyQualified(filename)) return Path.GetFullPath(filename).ToUpperInvariant();

				// A path from the game folder, as scripts for launchers have them
				var folder = this.Directory;
				return folder is null ? filename : Path.GetFullPath(Path.Combine(folder, filename)).ToUpperInvariant();

			}
			catch (ArgumentException)
			{

				return filename;

			}
		}

		internal override string GetGameDirectory() => this.Directory ?? throw new InvalidOperationException(this.Count == 0
			? "No files are open."
			: "This needs the game folder, and the open files are not all of the same game and build, in the same game folder.");

		internal override string GetFullPath(string path) =>
			Path.IsPathFullyQualified(path) ? path : Path.Combine(this.GetGameDirectory(), path);

		private protected override SynchronizedDatabase CreateFile(string filename)
		{
			if (this.Build is null)
			{

				throw new InvalidOperationException(this.Count == 0
					? "No files are open, so the game of the new file can't be told."
					: "The open files are of several games or builds, so the game of the new file can't be told. Open it with Main > Open Loose File.");

			}

			var full = this.GetFullPath(filename);
			return new SynchronizedDatabase(this.GameINT, Path.GetDirectoryName(full), full, this.Build);
		}

		#endregion
	}
}
