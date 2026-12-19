using System;
using System.IO;
using Endscript.Enums;



namespace Endscript.Core
{
	/// <summary>
	/// Settings and shortcuts of saving to temporary files first. See <see cref="SaveTransaction"/>.
	/// </summary>
	public static class SafeSave
	{
		/// <summary>
		/// Name of the temporary folder created in the game or launcher directory.
		/// </summary>
		public const string FolderName = "_BinariusTemp";

		/// <summary>
		/// True to write to temporary files and replace the actual files only when saving succeeds. Off unless the
		/// program using this library turns it on.
		/// </summary>
		public static bool Enabled { get; set; }

		/// <summary>
		/// Where the temporary files are written.
		/// </summary>
		public static eTempLocation Location { get; set; } = eTempLocation.Game;

		/// <summary>
		/// Folder used with <see cref="eTempLocation.Custom"/>.
		/// </summary>
		public static string CustomDirectory { get; set; } = String.Empty;

		/// <summary>
		/// True to keep the temporary folder of each save, with the files written to it, whether saving succeeds or not.
		/// </summary>
		public static bool KeepFiles { get; set; }

		/// <summary>
		/// Game directory of the last launcher loaded.
		/// </summary>
		public static string GameDirectory { get; private set; }

		/// <summary>
		/// Directory of the last launcher loaded.
		/// </summary>
		public static string LauncherDirectory { get; private set; }

		// Files opened without a launcher
		internal static void ClearContext()
		{
			GameDirectory = null;
			LauncherDirectory = null;
		}

		internal static void SetContext(Launch launch)
		{
			GameDirectory = String.IsNullOrEmpty(launch.Directory) ? null : Path.GetFullPath(launch.Directory);

			// An empty folder means that the launcher was given by its file name only
			LauncherDirectory = launch.ThisDir is null ? null : Path.GetFullPath(launch.ThisDir.Length == 0 ? "." : launch.ThisDir);
		}

		/// <summary>
		/// Saves one file.
		/// </summary>
		/// <param name="path">File to save.</param>
		/// <param name="write">Writes the file at the path it gets, and closes it.</param>
		public static void Write(string path, Action<string> write)
		{
			using var save = new SaveTransaction();
			write(save.Stage(path));
			save.Commit();
		}

		/// <summary>
		/// Copies one file over another.
		/// </summary>
		/// <param name="from">File to copy.</param>
		/// <param name="to">File to create or replace.</param>
		/// <param name="replaceProtected">True to also replace read-only and hidden files when temporary saving is off.</param>
		public static void Copy(string from, string to, bool replaceProtected = false)
		{
			using var save = new SaveTransaction();
			save.Copy(from, to, replaceProtected);
			save.Commit();
		}
	}
}
