using Endscript.Enums;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'increase_collection [filename] [manager] [collection] ([node] [subpart]) [property] [amount]'.
	/// Adds the amount to a number property; a negative amount decreases it.
	/// </summary>
	public class IncreaseCollectionCommand : ChangeCollectionCommand
	{
		public override eCommandType Type => eCommandType.increase_collection;

		protected override int Sign => 1;
	}
}
