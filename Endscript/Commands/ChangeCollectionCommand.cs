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
	/// '[command] [filename] [manager] [collection] ([node] [subpart]) [property] [amount]'.
	/// Adds the amount to (or takes it from) a number property. The amount may be negative and is written with
	/// '.' as the decimal separator. Integer properties need a whole amount, and the result must fit the
	/// property's type.
	/// </summary>
	public abstract class ChangeCollectionCommand : BaseCommand, ISingleParsable
	{
		private string _filename;
		private string _manager;
		private string _collection;
		private string _expand;
		private string _subpart;
		private string _property;
		private decimal _amount;

		/// <summary>
		/// +1 to increase, -1 to decrease.
		/// </summary>
		protected abstract int Sign { get; }

		public override void Prepare(string[] splits)
		{
			string amount;

			switch (splits.Length)
			{
				case 6:
					this._filename = splits[1].ToUpperInvariant();
					this._manager = splits[2];
					this._collection = splits[3];
					this._property = splits[4];
					amount = splits[5];
					break;

				case 8:
					this._filename = splits[1].ToUpperInvariant();
					this._manager = splits[2];
					this._collection = splits[3];
					this._expand = splits[4];
					this._subpart = splits[5];
					this._property = splits[6];
					amount = splits[7];
					break;

				default: // invalid
					throw new InvalidArgsNumberException(splits.Length, 6, 8);
			}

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
			var target = collection;

			if (this._expand != null)
			{

				target = collection is Nikki.Reflection.Abstract.Collectable c ? c.GetSubPart(this._subpart, this._expand) : null;
				if (target == null) throw new Exception($"SubPart named {this._subpart} in node {this._expand} does not exist");

			}

			var property = target.GetType().GetProperty(this._property);
			if (property is null) throw new LookupFailException($"Field or property named {this._property} does not exist");

			var type = property.PropertyType;
			var current = property.GetValue(target);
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
			target.SetValue(this._property, result);
		}
	}
}
