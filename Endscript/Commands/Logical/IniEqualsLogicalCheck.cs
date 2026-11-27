using System;
using System.IO;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Helpers;
using Endscript.Exceptions;
using Endscript.Interfaces;



namespace Endscript.Commands.Logical
{
	/// <summary>
	/// Check of type 'if ini_equals [path] [section] [key] [value]'. True if the key exists in that section of the
	/// INI file and its value (without its inline comment and surrounding spaces) is exactly the value given.
	/// Path is relative to the game directory; section works as in add_or_update_ini ("" or [] for loose keys).
	/// </summary>
	public class IniEqualsLogicalCheck : ILogical
	{
		private string _path;
		private string _section;
		private string _key;
		private string _value;

		public eLogicType LogicType => eLogicType.ini_equals;

		public void Parse(string[] splits)
		{
			// Considering first 2 tokens are 'if' and 'ini_equals'

			if (splits.Length != 6) throw new InvalidArgsNumberException(splits.Length, 6);

			this._path = splits[2];
			this._section = IniCommand.ParseSection(splits[3]);
			this._key = IniCommand.ParseKey(splits[4]);
			this._value = splits[5].Trim();
		}

		public bool Evaluate(CollectionMap map)
		{
			try
			{

				var path = Path.Combine(map.Profile.Directory, this._path);

				return IniCommand.TryRead(path, out var text, out _) &&
					IniEditor.TryGetValue(text, this._section, this._key, out var value) &&
					String.Equals(value, this._value, StringComparison.Ordinal);

			}
			catch { return false; }
		}
	}
}
