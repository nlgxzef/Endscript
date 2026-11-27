using System;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;
using Nikki.Utils;
using Nikki.Reflection;
using Nikki.Support.Shared.Parts.STRParts;
using CoreExtensions.Text;
using Nikki.Support.Shared.Class;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'add_or_update_string [filename] [manager] [strblock] [key] [label] [value]'.
	/// </summary>
	public class AddOrUpdateStringCommand : BaseCommand, ISingleParsable
	{
		private string _filename;
		private string _manager;
		private string _str;
		private string _key;
		private string _label;
		private string _value;

		public override eCommandType Type => eCommandType.add_or_update_string;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 7) throw new InvalidArgsNumberException(splits.Length, 7);

			this._filename = splits[1].ToUpperInvariant();
			this._manager = splits[2];
			this._str = splits[3];
			this._key = splits[4];
			this._label = splits[5];
			this._value = splits[6];
		}

		public override void Execute(CollectionMap map)
		{
			var collection = map.GetCollection(this._filename, this._manager, this._str);

			if (collection is STRBlock str)
			{

				this.AddOrUpdate(str);

			}
			else
			{

				throw new Exception($"Object {this._str} is not a STRBlock");

			}
		}

		public void SingleExecution(BaseProfile profile)
		{
			var collection = this.GetManualCollection(this._filename, this._manager, this._str, profile);

			if (collection is STRBlock str)
			{

				this.AddOrUpdate(str);

			}
			else
			{

				throw new Exception($"Object {this._str} is not a STRBlock");

			}
		}

		// The key decides which string it is. The label is only used for a new one, and to make the key with AUTO.
		private void AddOrUpdate(STRBlock str)
		{
			var key = this._key == BaseArguments.AUTO
				? this._label.BinHash()
				: this._key.IsHexString() ? Convert.ToUInt32(this._key, 16) : 0;

			var record = key == 0 ? null : str.GetRecord(key);

			// Adding also refuses a key that isn't valid
			if (record is null) str.AddRecord(this._key, this._label, this._value);
			else record.SetValue(StringRecord.text, this._value);
		}
	}
}
