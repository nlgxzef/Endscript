using Endscript.Core;
using Endscript.Enums;
using Endscript.Helpers;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'add_or_update_ini [path] [section] [key] [value] ([comment])'.
	/// Path is relative to the game directory. Section can be given as Section or [Section].
	/// Use "" (or []) as section for loose keys
	/// placed before the first section. Creates the file, section and key when missing;
	/// otherwise updates the key's value and keeps its inline comment, unless a new comment is given.
	/// </summary>
	public class AddOrUpdateIniCommand : IniCommand
	{
		public override eCommandType Type => eCommandType.add_or_update_ini;

		public override void Execute(CollectionMap map)
		{
			var path = this.GetFullPath(map);
			TryRead(path, out var text, out var encoding);
			Write(path, IniEditor.AddOrUpdate(text, this._section, this._key, this._value, this._comment), encoding);
		}
	}
}
