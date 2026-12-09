using System;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'update_collection [filename] [manager] [collection] ([path...]) [property] [value]'.
	/// The path is empty for a top-level field, '[node] [subpart]' for a field of a sub-part, or the names shown in
	/// the editor's property grid down to the field, e.g. 'Layers [003] Fill'.
	/// </summary>
	public class UpdateCollectionCommand : BaseCommand, ISingleParsable
	{
		private string _filename;
		private string _manager;
		private string _collection;
		private string[] _path;
		private string _property;
		private string _value;

		public override eCommandType Type => eCommandType.update_collection;

		public override void Prepare(string[] splits)
		{
			if (splits.Length < 6) throw InvalidArgsNumberException.AtLeast(splits.Length, 6);

			this._filename = splits[1].ToUpperInvariant();
			this._manager = splits[2];
			this._collection = splits[3];
			this._path = splits[4..^2];
			this._property = splits[^2];
			this._value = splits[^1];
		}

		public override void Execute(CollectionMap map)
		{
			var collection = map.GetCollection(this._filename, this._manager, this._collection);

			FieldPath.Resolve(collection, this._path, this._property).SetValue(this._value);

			if (this._path.Length == 0 && this._property == "CollectionName")
			{

				map.RemoveCollection(this._filename, this._manager, this._collection);
				map.AddCollection(this._filename, this._manager, this._value, collection);

			}
		}

		public void SingleExecution(BaseProfile profile)
		{
			var collection = this.GetManualCollection(this._filename, this._manager, this._collection, profile);
			FieldPath.Resolve(collection, this._path, this._property).SetValue(this._value);
		}
	}
}
