using System;
using System.IO;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Exceptions;
using Nikki.Utils;
using Nikki.Support.Shared.Class;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'add_texture [filename] [manager] [tpkblock] [texname] [path] (fix_palette)'.
	/// </summary>
	public class AddTextureCommand : BaseCommand
	{
		private string _filename;
		private string _manager;
		private string _tpk;
		private string _cname;
		private string _path;
		private bool _fix;

		public override eCommandType Type => eCommandType.add_texture;

		public override void Prepare(string[] splits)
		{
			this._fix = PaletteArgument.Read(splits, 6);

			this._filename = splits[1].ToUpperInvariant();
			this._manager = splits[2];
			this._tpk = splits[3];
			this._cname = splits[4];
			this._path = splits[5];
		}

		public override void Execute(CollectionMap map)
		{
			var collection = map.GetCollection(this._filename, this._manager, this._tpk);

			if (collection is TPKBlock tpk)
			{

				var path = SaveRedirect.Read(Path.Combine(map.Directory, this._path));
				tpk.AddTexture(this._cname, path);
				PaletteArgument.Apply(tpk, this._cname.BinHash(), this._fix);

			}
			else
			{

				throw new Exception($"Object {this._tpk} is not a TPKBlock");

			}
		}
	}
}
