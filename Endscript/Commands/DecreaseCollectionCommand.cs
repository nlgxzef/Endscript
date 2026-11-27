using Endscript.Enums;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'decrease_collection [filename] [manager] [collection] ([node] [subpart]) [property] [amount]'.
	/// Takes the amount from a number property; a negative amount increases it.
	/// </summary>
	public class DecreaseCollectionCommand : ChangeCollectionCommand
	{
		public override eCommandType Type => eCommandType.decrease_collection;

		protected override int Sign => -1;
	}
}
