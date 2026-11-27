using System;
using System.IO;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Helpers;
using Endscript.Exceptions;
using Endscript.Commands.Logical;



namespace Endscript.Commands
{
    /// <summary>
    /// Command of type 'move_folder [movetype] [pathfromtype] [pathtotype] [pathfrom] [pathto]'.
    /// </summary>
    public class MoveFolderCommand : BaseCommand
	{
		private eImportType _import;
		private ePathType _type_from;
		private ePathType _type_to;
		private string _path_from;
		private string _path_to;

		public override eCommandType Type => eCommandType.move_folder;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 6) throw new InvalidArgsNumberException(splits.Length, 6);

			if (!Enum.TryParse(splits[1], out this._import))
			{

				throw new Exception($"Unable to recognize {splits[1]} serialization type");

			}

			this._type_from = EnumConverter.StringToPathType(splits[2]);
			if (this._type_from == ePathType.Invalid) throw new Exception($"Path type {splits[2]} is an invalid type");

			this._type_to = EnumConverter.StringToPathType(splits[3]);
			if (this._type_to == ePathType.Invalid) throw new Exception($"Path type {splits[3]} is an invalid type");

			this._path_from = splits[4];
			this._path_to = splits[5];
		}

		public override void Execute(CollectionMap map)
		{
			this._path_from = this._type_from == ePathType.Relative
				? Path.Combine(map.Directory, this._path_from)
				: Path.Combine(map.Profile.Directory, this._path_from);

			this._path_to = this._type_to == ePathType.Relative
				? Path.Combine(map.Directory, this._path_to)
				: Path.Combine(map.Profile.Directory, this._path_to);

			if (!SaveRedirect.DirectoryExists(this._path_from))
			{

				throw new DirectoryNotFoundException($"Directory with path {this._path_from} does not exist");

			}

            using var save = new SaveTransaction(map.Profile.Directory);
            CopyDirectory(this._path_from, this._path_to, true, save);
            save.Commit(); // the whole folder, or none of it
        }

		private void CopyDirectory(string sourceDir, string destinationDir, bool recursive, SaveTransaction save)
        {
            // Cache directories before we start copying
            string[] dirs = SaveRedirect.GetDirectories(sourceDir);

            // Create the destination directory if it doesn't exist
            if (!SaveRedirect.DirectoryExists(destinationDir))
            {
                SaveRedirect.CreateDirectory(destinationDir);
            }

            // Get the files in the source directory and copy to the destination directory
            foreach (string file in SaveRedirect.GetFiles(sourceDir))
            {
                string targetFilePath = Path.Combine(destinationDir, Path.GetFileName(file));

				if (this._import == eImportType.negate && SaveRedirect.FileExists(targetFilePath)) continue; // Skip existing files if negate

                // Override if the file exists in the destination
				if (!SaveRedirect.FileExists(targetFilePath))
				{
					save.Copy(file, targetFilePath, replaceProtected: true);
                }
				else
				{
					// Clear read-only/hidden/system flags; Windows refuses to overwrite hidden files
					save.Copy(file, targetFilePath, replaceProtected: true);
                }
            }

            // If recursive and copying subdirectories, recursively call this method
            if (recursive)
            {
                foreach (string subDir in dirs)
                {
                    string newDestinationDir = Path.Combine(destinationDir, Path.GetFileName(subDir));
                    CopyDirectory(subDir, newDestinationDir, true, save);
                }
            }
        }
    }
}
