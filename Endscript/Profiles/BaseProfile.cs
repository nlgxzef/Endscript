using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Interfaces;
using Endscript.Exceptions;
using Nikki.Core;
using CoreExtensions.Management;



namespace Endscript.Profiles
{
	public abstract class BaseProfile : IGameProfile
	{
		private static readonly SynchronizedDatabase[] _empty;
		private int _capacity => this._sdb.Length;
		private SynchronizedDatabase[] _sdb;
		private int _size;

		public abstract GameINT GameINT { get; }
		public abstract string GameSTR { get; }
		public abstract string Directory { get; }

		/// <summary>
		/// Platform or build of the game the profile edits; PC for every game but NFS World, NFS Carbon and NFS Hot Pursuit 2 (PS2).
		/// </summary>
		public virtual string Build => Launch.PcBuild;

		/// <summary>
		/// The main, custom and attribute name lists of the game; the last is null for games without one.
		/// </summary>
		internal virtual (string Main, string Custom, string Attrib) HashLists => (null, null, null);

		/// <summary>
		/// The name an open file would have in the profile: a path from the game folder, as given.
		/// </summary>
		internal virtual string GetFileName(string filename) => filename;

		/// <summary>
		/// The game folder, for what can't be done without one.
		/// </summary>
		internal virtual string GetGameDirectory() => this.Directory;

		/// <summary>
		/// Full path of a path from the game folder. A full path stays as it is.
		/// </summary>
		internal virtual string GetFullPath(string path) => Path.Combine(this.Directory, path);

		// A file of the profile's game that is not loaded yet
		private protected virtual SynchronizedDatabase CreateFile(string filename) =>
			new SynchronizedDatabase(this.GameINT, this.Directory, filename, this.Build);

		public SynchronizedDatabase this[int index]
		{
			get
			{
				if (index < 0 || index > this._size)
				{

					throw new IndexOutOfRangeException();

				}
				else
				{

					return this._sdb[index];

				}
			}
			set
			{
				if (index < 0 || index > this._size)
				{

					throw new IndexOutOfRangeException();

				}
				else
				{

					if (this.Contains(value.Filename))
					{

						throw new DatabaseExistenceException(value.Filename);

					}

					this._sdb[index] = value;

				}
			}
		}
		public SynchronizedDatabase this[string filename] => this.Find(filename);

		public int Capacity
		{
			get
			{
				return this._capacity;
			}
			set
			{
				if (value < this._size || value == this._capacity)
				{

					return;

				}

				if (value > 0)
				{

					var data = new SynchronizedDatabase[value];

					for (int i = 0; i < this._size; ++i)
					{

						data[i] = this._sdb[i];

					}

					this._sdb = data;

				}
				else
				{

					this._sdb = BaseProfile._empty;

				}
			}
		}
		public int Count => this._size;
		public bool IsReadOnly => false;

		#region Main

		static BaseProfile()
		{
			BaseProfile._empty = new SynchronizedDatabase[0];
		}

		public BaseProfile()
		{
			this._sdb = BaseProfile._empty;
		}

		public BaseProfile(int capacity)
		{
			this._sdb = capacity <= 0 ? BaseProfile._empty : (new SynchronizedDatabase[capacity]);
		}

		public BaseProfile(IEnumerable<SynchronizedDatabase> collection)
		{
			if (collection == null)
			{

				throw new ArgumentNullException(nameof(collection));

			}
			else
			{

				if (collection is ICollection<SynchronizedDatabase> elements)
				{

					if (elements.Count == 0)
					{

						this._sdb = BaseProfile._empty;
						return;

					}
					else
					{

						this._sdb = new SynchronizedDatabase[elements.Count];
						elements.CopyTo(this._sdb, 0);
						this._size = elements.Count;

					}

				}
				else
				{

					this._sdb = BaseProfile._empty;

					foreach (var element in collection)
					{

						this.Add(element);

					}

				}

			}

		}

		public static BaseProfile NewProfile(GameINT game, string directory, string build = Launch.PcBuild)
		{
			return game switch
			{
				GameINT.World => new WorldProfile(directory, build),
				GameINT.Carbon => new CarbonProfile(directory, build),
				GameINT.MostWanted => new MostWantedProfile(directory),
				GameINT.Prostreet => new ProstreetProfile(directory),
				GameINT.Undercover => new UndercoverProfile(directory),
				GameINT.Underground1 => new Underground1Profile(directory),
				GameINT.Underground2 => new Underground2Profile(directory),
				GameINT.HotPursuit2 when !Nikki.Reflection.Abstract.FileBase.ExperimentalManagers => throw new InvalidOperationException(SynchronizedDatabase.HotPursuit2Experimental),
				GameINT.HotPursuit2 => new HotPursuit2Profile(directory),
				_ => throw new InvalidGameException(game)
			};
		}

		public static BaseProfile NewProfile(string game, string directory, string build = Launch.PcBuild)
		{
			if (!Enum.TryParse(game, out GameINT type))
			{

				throw new InvalidGameException(game);

			}

			return NewProfile(type, directory, build);
		}

		#endregion

		#region Enumerator

		public struct Enumerator : IEnumerator<SynchronizedDatabase>, IDisposable, IEnumerator
		{
			private BaseProfile _profile;
			private int _index;
			private SynchronizedDatabase _current;

			internal Enumerator(BaseProfile profile)
			{
				this._profile = profile;
				this._index = 0;
				this._current = null;
			}

			public SynchronizedDatabase Current => this._current;

			object IEnumerator.Current
			{
				get
				{
					if (this._index == 0 || this._index == this._profile._size + 1)
					{

						throw new InvalidOperationException();

					}

					return this._current;
				}
			}

			public void Dispose() { }

			public bool MoveNext()
			{
				if (this._index < this._profile._size)
				{

					this._current = this._profile._sdb[this._index++];
					return true;

				}

				this._index = this._profile._size + 1;
				this._current = null;
				return false;
			}

			public void Reset()
			{
				this._index = 0;
				this._current = null;
			}
		}

		public IEnumerator<SynchronizedDatabase> GetEnumerator() => new Enumerator(this);

		IEnumerator IEnumerable.GetEnumerator() => new Enumerator(this);

		#endregion

		public void Add(string filename)
		{
			if (this.Contains(filename))
			{

				throw new DatabaseExistenceException(filename);

			}

			var sdb = this.CreateFile(filename); // first, as it can fail
			if (this._size == this._capacity) ++this.Capacity;
			this._sdb[this._size++] = sdb;
		}

		public void Add(SynchronizedDatabase item)
		{
			if (this.Contains(item))
			{

				throw new DatabaseExistenceException(item.Filename);

			}

			if (this._size == this._capacity) ++this.Capacity;
			this._sdb[this._size++] = item;
		}
		
		public SynchronizedDatabase AddNew(string filename)
		{
			if (this.Contains(filename))
			{

				throw new DatabaseExistenceException(filename);

			}

			var sdb = this.CreateFile(filename); // first, as it can fail
			if (this._size == this._capacity) ++this.Capacity;
			this._sdb[this._size++] = sdb;
			return sdb;
		}

		public void Clear()
		{
			if (this._size > 0)
			{

				Array.Clear(this._sdb, 0, this._size);
				this._size = 0;

			}
		}

		public bool Contains(string filename)
		{
			if (String.IsNullOrEmpty(filename)) return false;
			filename = this.GetFileName(filename);

			for (int i = 0; i < this._size; ++i)
			{

				if (String.Equals(this._sdb[i].Filename, filename, StringComparison.OrdinalIgnoreCase))
				{

					return true;

				}

			}

			return false;
		}

		public bool Contains(SynchronizedDatabase item)
		{
			for (int i = 0; i < this._size; ++i)
			{

				if (this._sdb[i].Equals(item))
				{

					return true;

				}

			}

			return false;
		}

		public void CopyTo(SynchronizedDatabase[] array)
		{
			this.CopyTo(array, 0);
		}

		public void CopyTo(SynchronizedDatabase[] array, int arrayIndex)
		{
			Array.Copy(this._sdb, 0, array, arrayIndex, this._size);
		}

		public SynchronizedDatabase Find(string filename)
		{
			if (String.IsNullOrEmpty(filename)) return null;
			filename = this.GetFileName(filename);

			for (int i = 0; i < this._size; ++i)
			{

				if (String.Equals(this._sdb[i].Filename, filename, StringComparison.OrdinalIgnoreCase))
				{

					return this._sdb[i];

				}

			}

			return null;
		}

		public SynchronizedDatabase Find(Predicate<SynchronizedDatabase> predicate)
		{
			if (predicate == null)
			{

				throw new ArgumentNullException(nameof(predicate));

			}
			else
			{

				for (int i = 0; i < this._size; ++i)
				{

					if (predicate(this._sdb[i]))
					{

						return this._sdb[i];

					}

				}

			}

			return null;
		}

		public void ForEach(Action<SynchronizedDatabase> action)
		{
			if (action == null)
			{

				throw new ArgumentNullException(nameof(action));

			}
			else
			{

				for (int i = 0; i < this._size; ++i)
				{

					action(this._sdb[i]);

				}

			}
		}
		
		public int IndexOf(string filename)
		{
			if (String.IsNullOrEmpty(filename)) return -1;
			filename = this.GetFileName(filename);

			for (int i = 0; i < this._size; ++i)
			{

				if (String.Equals(this._sdb[i].Filename, filename, StringComparison.OrdinalIgnoreCase))
				{

					return i;

				}

			}

			return -1;
		}

		public int IndexOf(SynchronizedDatabase item)
		{
			for (int i = 0; i < this._size; ++i)
			{

				if (this._sdb[i].Equals(item)) return i;

			}

			return -1;
		}
		
		public void Insert(int index, string filename)
		{
			if (index < 0 || index > this._size)
			{

				throw new ArgumentOutOfRangeException(nameof(index));

			}

			if (this.Contains(filename))
			{

				throw new DatabaseExistenceException(filename);

			}

			var sdb = this.CreateFile(filename); // first, as it can fail
			if (this._size == this._capacity) ++this.Capacity;

			if (index < this._size)
			{

				Array.Copy(this._sdb, index, this._sdb, index + 1, this._size - index);

			}


			this._sdb[index] = sdb;
			++this._size;
		}

		public void Insert(int index, SynchronizedDatabase item)
		{
			if (index < 0 || index > this._size)
			{

				throw new ArgumentOutOfRangeException(nameof(index));

			}

			if (this.Contains(item))
			{

				throw new DatabaseExistenceException(item.Filename);

			}

			if (this._size == this._capacity) ++this.Capacity;

			if (index < this._size)
			{

				Array.Copy(this._sdb, index, this._sdb, index + 1, this._size - index);

			}

			this._sdb[index] = item;
			++this._size;
		}
		
		public void Remove(string filename)
		{
			int index = this.IndexOf(filename);

			if (index != -1) this.RemoveAt(index);
			else throw new ArgumentException($"File named {filename} was never loaded");
		}

		public bool Remove(SynchronizedDatabase item)
		{
			int index = this.IndexOf(item);

			if (index != -1)
			{

				this.RemoveAt(index);
				return true;

			}

			return false;
		}

		public void RemoveAt(int index)
		{
			if (index >= this._size || index < 0)
			{

				throw new ArgumentOutOfRangeException(nameof(index));

			}

			--this._size;

			if (index < this._size)
			{

				Array.Copy(this._sdb, index + 1, this._sdb, index, this._size - index);

			}

			this._sdb[this._size] = null;
		}

		public void Sort()
		{
			if (this._size <= 1) return;
			Array.Sort(this._sdb, 0, this._size);
		}

		public void New(eImportType type, string filename)
		{
			this.Add(filename);
			var sdb = this._sdb[this._size - 1];

			switch (type)
			{
				case eImportType.negate:
					if (SaveRedirect.FileExists(sdb.FullPath)) { NegateFile(); break; }
					else goto default;

				case eImportType.synchronize:
					if (SaveRedirect.FileExists(sdb.FullPath)) break;
					else goto default;

				default: // eImportType.@override
					var directory = Path.GetDirectoryName(sdb.FullPath);
					SaveRedirect.CreateDirectory(directory);

					// When saving to temporary files, an existing file is not emptied until saving succeeds
					if (SafeSave.Enabled && SaveRedirect.FileExists(sdb.FullPath)) sdb.DiscardContentOnSave();
					else File.Create(SaveRedirect.Write(sdb.FullPath)).Dispose();

					break;

			}

			void NegateFile()
			{
				var error = this.LoadOneSDB(sdb);

				if (!(error is null))
				{

					throw new Exception(error);

				}
			}
		}

		/// <summary>
		/// Saves one file and keeps it open; the other files are not written.
		/// </summary>
		/// <param name="filename">File to save.</param>
		/// <returns>Warning given while saving it, or null.</returns>
		public string SaveOne(string filename)
		{
			string warning;
			var sdb = this.Find(filename) ?? throw new ArgumentException($"File named {filename} was never loaded");

			this.BeforeWrite?.Invoke(sdb);

			using (var save = new SaveTransaction(this.Directory))
			{

				string error;
				(error, warning) = this.SaveOneSDB(sdb, save);

				if (!(error is null)) throw new Exception(error);

				save.Commit();
				sdb.MarkSaved();

			}

			// The file is saved by now, so this is only a warning, as in Save
			try
			{

				this.SaveHashList();

			}
			catch (Exception ex)
			{

				var failed = $"The list of custom names could not be saved -> {ex.GetLowestMessage()}";
				warning = warning is null ? failed : warning + Environment.NewLine + Environment.NewLine + failed;

			}

			return warning;
		}

		/// <summary>
		/// Saves a file, then closes it.
		/// </summary>
		/// <param name="filename">File to close.</param>
		/// <returns>Warning given while saving it, or null.</returns>
		public string Delete(string filename)
		{
			var index = this.IndexOf(filename);

			if (index == -1)
			{

				throw new ArgumentException($"File named {filename} was never loaded");

			}

			var warning = this.SaveOne(filename);
			this.RemoveAt(this.IndexOf(filename));
			ForcedX.GCCollect();
			return warning;
		}

		/// <summary>
		/// Closes a file without saving it: changes made to it since it was last saved are lost.
		/// </summary>
		/// <param name="filename">File to close.</param>
		public void Discard(string filename)
		{
			var index = this.IndexOf(filename);

			if (index == -1)
			{

				throw new ArgumentException($"File named {filename} was never loaded");

			}

			this.RemoveAt(index);
			ForcedX.GCCollect();
		}

		public string[] Load(Launch launch)
		{
			SafeSave.SetContext(launch);
			this.LoadHashList();
			launch.LoadLinks();

			if (launch.Files.Count == 0)
			{

				return new string[0];

			}

			launch.CheckFiles();

			var tasks = new Task<string>[launch.Files.Count];

			for (int i = 0; i < tasks.Length; ++i)
			{

				var sdb = this.AddNew(launch.Files[i]);
				tasks[i] = Task.Run(() => this.LoadOneSDB(sdb));

			}

			Task.WaitAll(tasks);

			this.RemoveFilesByErrors(tasks);

			return tasks.Select(_ => _.Result).Where(_ => !(_ is null)).ToArray();
		}

		/// <summary>
		/// True if the last <see cref="Save"/> saved every file; it may still have returned warnings.
		/// </summary>
		public bool LastSaveSucceeded { get; private set; }

		/// <summary>
		/// Called for each file right before it is saved (by <see cref="Save"/> or <see cref="Delete"/>), such as to
		/// back it up. An exception stops the save.
		/// </summary>
		public Action<SynchronizedDatabase> BeforeWrite { get; set; }

		/// <summary>
		/// Saves all files. When saving to temporary files, either all of them get replaced or none of them.
		/// </summary>
		/// <returns>Errors and warnings to show.</returns>
		public string[] Save()
		{
			this.LastSaveSucceeded = false;

			for (int i = 0; i < this._size; ++i) this.BeforeWrite?.Invoke(this._sdb[i]);

			using var save = new SaveTransaction(this.Directory);
			var tasks = new Task<(string Error, string Warning)>[this._size];

			for (int i = 0; i < this._size; ++i)
			{

				var sdb = this._sdb[i];
				tasks[i] = Task.Run(() => this.SaveOneSDB(sdb, save));

			}

			Task.WaitAll(tasks);

			var errors = tasks.Select(_ => _.Result.Error).Where(_ => !(_ is null)).ToList();
			var warnings = tasks.Select(_ => _.Result.Warning).Where(_ => !(_ is null)).ToList();

			if (save.Enabled)
			{

				if (errors.Count > 0)
				{

					var reasons = String.Join(Environment.NewLine + Environment.NewLine, errors);
					var failure = "Saving failed, so none of the game files were replaced." + Environment.NewLine + Environment.NewLine + reasons;

					// The warnings can tell about changes that were made in memory, like copied performance tables
					return new[] { failure }.Concat(warnings).ToArray();

				}

				try
				{

					save.Commit();

				}
				catch (Exception ex)
				{

					return new[] { $"Saving failed. {ex.GetLowestMessage()}" }.Concat(warnings).ToArray();

				}

			}

			if (errors.Count == 0)
			{

				for (int i = 0; i < this._size; ++i) this._sdb[i].MarkSaved();
				this.LastSaveSucceeded = true;

			}

			try
			{

				this.SaveHashList();

			}
			catch (Exception ex)
			{

				warnings.Add($"The list of custom names could not be saved -> {ex.GetLowestMessage()}");

			}

			return errors.Concat(warnings).ToArray();
		}

		public abstract void LoadHashList();

		public abstract void SaveHashList();

		public void Serialize(string filename)
		{
			var serializer = new EndSerializer(this, filename);
			serializer.Serialize();
		}

		public void Deserialize(string filename)
		{
			var deserializer = new EndDeserializer(filename);
			deserializer.Deserialize();
		}

		private string LoadOneSDB(SynchronizedDatabase sdb)
		{
			try
			{

				sdb.Load();
				return null;

			}
			catch (Exception ex)
			{

				return $"Error when loading file {sdb.Filename} -> {ex.GetLowestMessage()}";

			}
		}

		private (string Error, string Warning) SaveOneSDB(SynchronizedDatabase sdb, SaveTransaction save)
		{
			try
			{

				var warning = sdb.Write(save);

				return (null, warning is null ? null : $"{sdb.Filename} -> {warning}");

			}
			catch (Exception ex)
			{

				return ($"Error when saving file {sdb.Filename} -> {ex.GetLowestMessage()}", null);

			}
		}

		private void RemoveFilesByErrors(Task<string>[] errors)
		{
			var removables = new List<string>(errors.Length);

			for (int i = 0; i < errors.Length; ++i)
			{

				if (!String.IsNullOrEmpty(errors[i].Result))
				{

					removables.Add(this._sdb[i].Filename);

				}

			}

			for (int i = 0; i < removables.Count; ++i)
			{

				this.Remove(removables[i]);

			}
		}
	}
}
