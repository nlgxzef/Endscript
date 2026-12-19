using Endscript.Core;
using Endscript.Enums;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'update_file [filename] [property] [value]'.
	/// </summary>
	public class UpdateFileCommand : BaseCommand, ISingleParsable
	{
		private string _filename;
		private string _property;
		private string _value;

		public override eCommandType Type => eCommandType.update_file;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 4) throw new InvalidArgsNumberException(splits.Length, 4);

			this._filename = splits[1].ToUpperInvariant();
			this._property = splits[2];
			this._value = splits[3];
		}

		public override void Execute(CollectionMap map) => this.SingleExecution(map.Profile);

		public void SingleExecution(BaseProfile profile)
		{
			var sdb = profile[this._filename];

			if (sdb is null)
			{

				throw new LookupFailException($"File {this._filename} was never loaded");

			}

			FileProperties.Of(sdb).SetValue(this._property, this._value);
		}
	}
}
