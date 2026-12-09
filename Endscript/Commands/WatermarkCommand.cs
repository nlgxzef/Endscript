using Endscript.Core;
using Endscript.Enums;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'watermark [description]'. Files are no longer watermarked: the command does nothing, like
	/// a comment, and takes any arguments, so the endscripts that have it run as before.
	/// </summary>
	public class WatermarkCommand : BaseCommand, ISingleParsable
	{
		public override eCommandType Type => eCommandType.watermark;

		public override void Prepare(string[] splits)
		{
		}

		public override void Execute(CollectionMap map)
		{
		}

		public void SingleExecution(BaseProfile profile)
		{
		}
	}
}
