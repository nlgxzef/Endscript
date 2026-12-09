using System;
using System.IO;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Exceptions;
using Endscript.Helpers;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'remove_ini [path] [section] ([key])'. Path and section work as in add_or_update_ini.
	/// With a key, removes the key (with its inline comment) and keeps the section; without one, removes the
	/// whole section with its keys ("" or [] removes the loose keys before the first section). Fails if the file,
	/// the section or the key does not exist.
	/// </summary>
	public class RemoveIniCommand : IniCommand
	{
		public override eCommandType Type => eCommandType.remove_ini;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 3 && splits.Length != 4) throw new InvalidArgsNumberException(splits.Length, 3, 4);

			this._path = splits[1];
			this._section = ParseSection(splits[2]);
			this._key = splits.Length == 4 ? ParseKey(splits[3]) : null;

			if (String.IsNullOrWhiteSpace(this._path)) throw new Exception("INI file path cannot be empty");
		}

		public override void Execute(CollectionMap map)
		{
			var path = this.GetFullPath(map);

			if (!TryRead(path, out var text, out var encoding))
				throw new FileNotFoundException($"INI file {this._path} does not exist");

			bool removed;

			if (this._key is null)
			{

				text = IniEditor.RemoveSection(text, this._section, out removed);

				if (!removed) throw new Exception(this._section.Length == 0
					? $"{this._path} has no keys before the first section"
					: $"Section [{this._section}] of {this._path} does not exist");

			}
			else
			{

				text = IniEditor.RemoveKey(text, this._section, this._key, out removed);
				if (!removed) throw new Exception($"{this.Describe()} does not exist");

			}

			Write(path, text, encoding);
		}
	}
}
