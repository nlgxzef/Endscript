using System.IO;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Helpers;
using Endscript.Exceptions;
using Endscript.Interfaces;



namespace Endscript.Commands.Logical
{
	/// <summary>
	/// Check of type 'if ini_exists [path] [section] [key]'. True if the key exists in that section of the INI file.
	/// Path is relative to the game directory; section works as in add_or_update_ini ("" or [] for loose keys).
	/// </summary>
	public class IniExistsLogicalCheck : ILogical
	{
		private string _path;
		private string _section;
		private string _key;

		public eLogicType LogicType => eLogicType.ini_exists;

		public void Parse(string[] splits)
		{
			// Considering first 2 tokens are 'if' and 'ini_exists'

			if (splits.Length != 5) throw new InvalidArgsNumberException(splits.Length, 5);

			this._path = splits[2];
			this._section = IniCommand.ParseSection(splits[3]);
			this._key = IniCommand.ParseKey(splits[4]);
		}

		public bool Evaluate(CollectionMap map)
		{
			try
			{

				var path = Path.Combine(map.Profile.Directory, this._path);
				return IniCommand.TryRead(path, out var text, out _) && IniEditor.TryGetValue(text, this._section, this._key, out _);

			}
			catch { return false; }
		}
	}
}
