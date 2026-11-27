using System;
using System.IO;
using Nikki.Utils;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Exceptions;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'unlock_memory [all/file]'.
	/// </summary>
	public class UnlockMemoryCommand : BaseCommand
	{
		private string _file;

		public override eCommandType Type => eCommandType.unlock_memory;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 2) throw new InvalidArgsNumberException(splits.Length, 2);

			this._file = splits[1];
		}

		public override void Execute(CollectionMap map)
		{
			if (String.Compare(this._file, "all", StringComparison.OrdinalIgnoreCase) == 0)
			{

				UnlockAll(map.Profile.Directory);

			}
			else
			{

				if (String.Compare(this._file, @"GLOBAL\GLOBALMEMORYFILE.BIN", StringComparison.OrdinalIgnoreCase) == 0)
				{

					Unlock(Path.Combine(map.Profile.Directory, this._file), MemoryUnlock.LongUnlock);

				}
				else
				{

					Unlock(Path.Combine(map.Profile.Directory, this._file), MemoryUnlock.FastUnlock);

				}

			}
		}

		/// <summary>
		/// Unlocks all memory files of a game as one save operation.
		/// </summary>
		/// <param name="directory">Game directory.</param>
		public static void UnlockAll(string directory)
		{
			using var save = new SaveTransaction(directory);

			Unlock(directory + @"\GLOBAL\CARHEADERSMEMORYFILE.BIN", MemoryUnlock.FastUnlock, save);
			Unlock(directory + @"\GLOBAL\FRONTENDMEMORYFILE.BIN", MemoryUnlock.FastUnlock, save);
			Unlock(directory + @"\GLOBAL\INGAMEMEMORYFILE.BIN", MemoryUnlock.FastUnlock, save);
			Unlock(directory + @"\GLOBAL\PERMANENTMEMORYFILE.BIN", MemoryUnlock.FastUnlock, save);
			Unlock(directory + @"\GLOBAL\GLOBALMEMORYFILE.BIN", MemoryUnlock.LongUnlock, save);

			save.Commit();
		}

		private static void Unlock(string path, Action<string> unlock)
		{
			using var save = new SaveTransaction();
			Unlock(path, unlock, save);
			save.Commit();
		}

		private static void Unlock(string path, Action<string> unlock, SaveTransaction save)
		{
			// Only existing files are unlocked, and the unlocker checks that at the path it gets
			if (SaveRedirect.FileExists(path)) unlock(save.Stage(path, seed: true));
		}
	}
}
