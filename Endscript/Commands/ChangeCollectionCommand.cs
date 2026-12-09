using System;
using System.Globalization;
using Endscript.Core;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;
using Nikki.Reflection.Interface;



namespace Endscript.Commands
{
	/// <summary>
	/// Base of 'increase_collection' and 'decrease_collection', of type
	/// '[command] [filename] [manager] [collection] ([path...]) [property] [amount]', with the same paths as
	/// 'update_collection'.
	/// Adds the amount to (or takes it from) a number property. The amount may be negative and is written with
	/// '.' as the decimal separator. Integer properties need a whole amount, and the result must fit the
	/// property's type.
	/// </summary>
	public abstract class ChangeCollectionCommand : BaseCommand, ISingleParsable
	{
		private string _filename;
		private string _manager;
		private string _collection;
		private string[] _path;
		private string _property;
		private decimal _amount;

		/// <summary>
		/// +1 to increase, -1 to decrease.
		/// </summary>
		protected abstract int Sign { get; }

		public override void Prepare(string[] splits)
		{
			if (splits.Length < 6) throw InvalidArgsNumberException.AtLeast(splits.Length, 6);

			this._filename = splits[1].ToUpperInvariant();
			this._manager = splits[2];
			this._collection = splits[3];
			this._path = splits[4..^2];
			this._property = splits[^2];
			var amount = splits[^1];

			if (!Decimal.TryParse(amount, NumberStyles.Float, CultureInfo.InvariantCulture, out this._amount))
				throw new Exception($"Amount {amount} is not a number");
		}

		public override void Execute(CollectionMap map)
		{
			this.Apply(map.GetCollection(this._filename, this._manager, this._collection));
		}

		public void SingleExecution(BaseProfile profile)
		{
			this.Apply(this.GetManualCollection(this._filename, this._manager, this._collection, profile));
		}

		private void Apply(IReflective collection)
		{
			var target = FieldPath.Resolve(collection, this._path, this._property);

			var type = target.PropertyType;
			var current = target.GetRawValue();
			var delta = this._amount * this.Sign;
			object result;

			try
			{

				switch (System.Type.GetTypeCode(type))
				{
					case TypeCode.Single:
						result = (float)((float)current + (double)delta);
						if (Single.IsInfinity((float)result)) throw new OverflowException();
						break;

					case TypeCode.Double:
						result = (double)current + (double)delta;
						if (Double.IsInfinity((double)result)) throw new OverflowException();
						break;

					case TypeCode.Decimal:
						result = (decimal)current + delta;
						break;

					case TypeCode.SByte:
					case TypeCode.Byte:
					case TypeCode.Int16:
					case TypeCode.UInt16:
					case TypeCode.Int32:
					case TypeCode.UInt32:
					case TypeCode.Int64:
					case TypeCode.UInt64:
						if (type.IsEnum) throw new Exception($"{this._property} is not a number property");
						if (delta != Decimal.Truncate(delta))
							throw new Exception($"{this._property} is a whole number property; amount {this._amount.ToString(CultureInfo.InvariantCulture)} has a fraction");
						result = Convert.ChangeType(Convert.ToDecimal(current) + delta, type, CultureInfo.InvariantCulture);
						break;

					default:
						throw new Exception($"{this._property} is not a number property");
				}

			}
			catch (OverflowException)
			{

				throw new Exception($"{this._property} would be out of range for {type.Name} ({current} {(delta < 0 ? "-" : "+")} {Math.Abs(delta).ToString(CultureInfo.InvariantCulture)})");

			}

			// SetValue checks that the property may be changed by scripts
			target.SetValue(result);
		}
	}
}
