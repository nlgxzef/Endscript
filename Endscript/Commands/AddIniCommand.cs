using System;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Helpers;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'add_ini [path] [section] [key] [value] ([comment])'. Same syntax as add_or_update_ini.
	/// Adds the key (creating the file and section when missing); fails if the key already exists.
	/// </summary>
	public class AddIniCommand : IniCommand
	{
		public override eCommandType Type => eCommandType.add_ini;

		public override void Execute(CollectionMap map)
		{
			var path = this.GetFullPath(map);
			TryRead(path, out var text, out var encoding);

			if (IniEditor.TryGetValue(text, this._section, this._key, out _))
				throw new Exception($"{this.Describe()} already exists; use update_ini or add_or_update_ini to change it");

			Write(path, IniEditor.AddOrUpdate(text, this._section, this._key, this._value, this._comment), encoding);
		}
	}
}
