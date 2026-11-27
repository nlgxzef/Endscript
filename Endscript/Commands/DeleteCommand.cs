using Endscript.Core;
using Endscript.Enums;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'delete [filename]'.
	/// </summary>
	public class DeleteCommand : BaseCommand, ISingleParsable
	{
		private string _filename;

		public override eCommandType Type => eCommandType.delete;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 2) throw new InvalidArgsNumberException(splits.Length, 2);

			this._filename = splits[1].ToUpperInvariant();
		}

		public override void Execute(CollectionMap map)
		{
			var warning = map.Profile.Delete(this._filename);
			map.LoadMapFromProfile(true);

			if (!(warning is null)) throw new EndscriptWarningException(warning); // the file is saved and closed
		}

		public void SingleExecution(BaseProfile profile)
		{
			var warning = profile.Delete(this._filename);

			if (!(warning is null)) throw new EndscriptWarningException(warning);
		}
	}
}
