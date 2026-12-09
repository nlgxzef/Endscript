using System;

using Endscript.Core;
using Endscript.Enums;
using Endscript.Exceptions;
using Endscript.Interfaces;



namespace Endscript.Commands.Logical
{
	public class CollectionValueEqualsLogicalCheck : ILogical
	{
		private string _filename;
		private string _manager;
		private string _collection;
		private string[] _path;
		private string _property;
		private string _value;

		public eLogicType LogicType => eLogicType.collection_value_equals;

		public void Parse(string[] splits)
		{
			// Considering first 2 tokens are 'if' and 'collection_value_equals'

			if (splits.Length < 7) throw InvalidArgsNumberException.AtLeast(splits.Length, 7);

			this._filename = splits[2].ToUpperInvariant();
			this._manager = splits[3];
			this._collection = splits[4];
			this._path = splits[5..^2];
			this._property = splits[^2];
			this._value = splits[^1];
		}

		public bool Evaluate(CollectionMap map)
		{
			try
			{

				var collection = map.GetCollection(this._filename, this._manager, this._collection);

				var check = FieldPath.Resolve(collection, this._path, this._property).GetValue();
				return String.Compare(check, this._value, StringComparison.Ordinal) == 0;
			
			}
			catch { return false; }
		}
	}
}
