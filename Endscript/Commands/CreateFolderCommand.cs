using System;
using System.IO;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Helpers;
using Endscript.Exceptions;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'create_folder [pathtype] [path]'. An empty or missing path is the game folder (absolute)
	/// or the script's folder (relative).
	/// </summary>
	public class CreateFolderCommand : BaseCommand
	{
		private ePathType _type;
		private string _path;

		public override eCommandType Type => eCommandType.create_folder;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 2 && splits.Length != 3) throw new InvalidArgsNumberException(splits.Length, 2, 3);

			this._type = EnumConverter.StringToPathType(splits[1]);
			if (this._type == ePathType.Invalid) throw new Exception($"Path type {splits[1]} is an invalid type");

			// A leading slash would make the path start at the root of the drive
			this._path = splits.Length == 3 ? splits[2].Trim().TrimStart('\\', '/') : String.Empty;
		}

		public override void Execute(CollectionMap map)
		{
			var root = this._type == ePathType.Relative ? map.Directory : map.Profile.GetGameDirectory();
			var path = this._path.Length == 0 ? root : Path.Combine(root, this._path);

			// Creates every missing folder of the path
			SaveRedirect.CreateDirectory(path);
		}
	}
}
