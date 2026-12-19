using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Nikki.Core;
using Nikki.Reflection.Abstract;



namespace Endscript.Core
{
	public class SynchronizedDatabase : IComparable<SynchronizedDatabase>
	{
		public FileBase Database { get; }
		public string Filename { get; }
		public string Folder { get; }
		public string FullPath => Path.Combine(this.Folder, this.Filename);

		/// <summary>
		/// Build of the game the file is opened for.
		/// </summary>
		public string Build { get; }

		/// <summary>
		/// True if the file was changed since it was opened or last saved. Commands set it; whatever else changes the
		/// file has to.
		/// </summary>
		public bool Modified { get; set; }

		// True if it was saved with changes, so names of other games may have got in it
		internal bool HasNewNames { get; set; }

		/// <summary>
		/// Why files of NFS Hot Pursuit 2 cannot be opened while the experimental managers are off.
		/// </summary>
		public const string HotPursuit2Experimental = "NFS Hot Pursuit 2 is experimental. To open its files, turn on Managers added in v2.13, and NFS Hot Pursuit 2 in Options > Experimental.";

		public SynchronizedDatabase(GameINT game, string folder, string file, string build = Launch.PcBuild)
		{
			this.Database = game switch
			{
				GameINT.World => new Nikki.Support.World.Datamap(build),
				GameINT.Carbon => new Nikki.Support.Carbon.Datamap(build),
				GameINT.MostWanted => new Nikki.Support.MostWanted.Datamap(),
				GameINT.Prostreet => new Nikki.Support.Prostreet.Datamap(),
				GameINT.Undercover => new Nikki.Support.Undercover.Datamap(),
				GameINT.Underground1 => new Nikki.Support.Underground1.Datamap(),
				GameINT.Underground2 => new Nikki.Support.Underground2.Datamap(),
				GameINT.HotPursuit2 when !Nikki.Reflection.Abstract.FileBase.ExperimentalManagers => throw new InvalidOperationException(HotPursuit2Experimental),
				GameINT.HotPursuit2 => new Nikki.Support.HotPursuit2.Datamap(),
				_ => throw new ArgumentException(nameof(game)),
			};

			this.Build = this.Database switch
			{
				Nikki.Support.World.Datamap world => world.Build.Name,
				Nikki.Support.Carbon.Datamap carbon => carbon.Build.Name,
				_ => GameBuilds.Default(game),
			};

			this.Folder = folder;
			this.Filename = file.ToUpperInvariant();

			// Also for a file that is only created
			this.Database.SetLanguageFile(this.FullPath, SaveRedirect.Read);
		}

		// Set by 'new override' on an existing file: its content is discarded when saved, rather than right away
		private (long Length, DateTime Written)? _discarded;

		public void Load()
		{
			// The real path tells the language, the one that is read can be in the Desktop folder
			this.Database.SetLanguageFile(this.FullPath, SaveRedirect.Read);
			this.Database.Load(new Options() { File = SaveRedirect.Read(this.FullPath) });
		}

		public string Save()
		{
			using var save = new SaveTransaction(this.Folder);
			var message = this.Write(save);
			save.Commit();
			this.MarkSaved();
			return message;
		}

		/// <summary>
		/// Writes this file as a part of a save operation.
		/// </summary>
		/// <param name="save">Save operation to write in.</param>
		/// <returns>Warning of the saver, if it had one.</returns>
		internal string Write(SaveTransaction save)
		{
			// If something else wrote the file since 'new override', like move_file, that content is kept
			var empty = this._discarded.HasValue && this._discarded == this.GetStamp();
			var path = save.Stage(this.FullPath, seed: !empty);

			if (empty) File.Create(path).Dispose();

			var options = new Options() { File = path };
			return this.Database.Save(options);
		}

		internal void DiscardContentOnSave() => this._discarded = this.GetStamp();

		internal void MarkSaved()
		{
			this._discarded = null;
			this.HasNewNames |= this.Modified;
			this.Modified = false;
		}

		private (long, DateTime)? GetStamp()
		{
			var info = new FileInfo(SaveRedirect.Read(this.FullPath));
			if (info.Exists) return (info.Length, info.LastWriteTimeUtc);
			return null;
		}

		public override bool Equals(object obj) => obj is SynchronizedDatabase sdb && this == sdb;
		public override int GetHashCode() => this.FullPath.GetHashCode();
		public static bool operator ==(SynchronizedDatabase sdb1, SynchronizedDatabase sdb2)
		{
			if (sdb1 is null) return sdb2 is null;
			else if (sdb2 is null) return false;
			return String.Equals(sdb1.FullPath, sdb2.FullPath, StringComparison.OrdinalIgnoreCase);
		}
		public static bool operator !=(SynchronizedDatabase sdb1, SynchronizedDatabase sdb2) => !(sdb1 == sdb2);
		public override string ToString() => this.FullPath.ToUpperInvariant();
		public int CompareTo([AllowNull] SynchronizedDatabase other)
		{
			return String.Compare(this.Filename, other?.Filename, StringComparison.OrdinalIgnoreCase);
		}
	}
}
