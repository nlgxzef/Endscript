using Endscript.Core;
using Endscript.Enums;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'discard [filename]'.
	/// </summary>
	public class DiscardCommand : BaseCommand, ISingleParsable
	{
		private string _filename;

		public override eCommandType Type => eCommandType.discard;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 2) throw new InvalidArgsNumberException(splits.Length, 2);

			this._filename = splits[1].ToUpperInvariant();
		}

		public override void Execute(CollectionMap map)
		{
			map.Profile.Discard(this._filename);
			map.LoadMapFromProfile(true);
		}

		public void SingleExecution(BaseProfile profile)
		{
			profile.Discard(this._filename);
		}
	}
}
