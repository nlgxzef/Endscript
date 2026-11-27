using System;
using System.IO;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Helpers;
using Endscript.Exceptions;
using Nikki.Reflection.Abstract;
using Nikki.Utils;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'import_all [type] [filename] [manager] [path]'.
	/// </summary>
	public class ImportAllCommand : BaseCommand
	{
		private eImportType _type;
		private string _filename;
		private string _manager;
		private string _path;

		public override eCommandType Type => eCommandType.import_all;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 5) throw new InvalidArgsNumberException(splits.Length, 5);

			this._filename = splits[2].ToUpperInvariant();
			this._manager = splits[3];
			this._path = splits[4];

			if (!Enum.TryParse(splits[1], out this._type))
			{

				throw new Exception($"Unable to recognize {splits[1]} serialization type");

			}
		}

		public override void Execute(CollectionMap map)
		{
			var sdb = map.Profile[this._filename];

			if (sdb is null)
			{

				throw new LookupFailException($"File {this._filename} was never loaded");

			}

			var manager = sdb.Database.GetManager(this._manager);

			if (manager is null)
			{

				throw new LookupFailException($"Manager named {this._manager} does not exist");

			}

			var path = Path.Combine(map.Directory, this._path);

			if (!SaveRedirect.DirectoryExists(path))
			{

				throw new DirectoryNotFoundException($"Directory with path {path} does not exist");

			}

			try
			{

				foreach (var file in SaveRedirect.GetFiles(path))
				{

					using var br = new EndiannessAwareBinaryReader(File.Open(SaveRedirect.Read(file), FileMode.Open, FileAccess.Read));
					manager.Import(EnumConverter.ImportToSerialize(this._type), br);

				}

			}
			finally
			{

				// Also when a file fails, as the ones before it are imported
				map.RefreshManager(this._filename, manager);

			}
		}
	}
}
