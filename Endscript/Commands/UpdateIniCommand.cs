using System;
using System.IO;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Helpers;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'update_ini [path] [section] [key] [value] ([comment])'. Same syntax as add_or_update_ini.
	/// Updates the value of an existing key and keeps its inline comment unless a new comment is given; fails if the file or the key
	/// does not exist.
	/// </summary>
	public class UpdateIniCommand : IniCommand
	{
		public override eCommandType Type => eCommandType.update_ini;

		public override void Execute(CollectionMap map)
		{
			var path = this.GetFullPath(map);

			if (!TryRead(path, out var text, out var encoding))
				throw new FileNotFoundException($"INI file {this._path} does not exist");

			if (!IniEditor.TryGetValue(text, this._section, this._key, out _))
				throw new Exception($"{this.Describe()} does not exist; use add_ini or add_or_update_ini to add it");

			Write(path, IniEditor.AddOrUpdate(text, this._section, this._key, this._value, this._comment), encoding);
		}
	}
}
