using System;
using System.Linq;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Exceptions;
using Endscript.Interfaces;
using Nikki.Reflection.Interface;
using Nikki.Support.Shared.Class;
using Nikki.Support.Shared.Parts.CarParts;



namespace Endscript.Commands.Logical
{
	/// <summary>
	/// Base of the checks on the parts of a DBModelParts collection: 'if [check] [filename] [manager] [model]
	/// [part] ...'. Parts and attributes are named as in the *_inparts commands (see <see cref="PartsScript"/>).
	/// A check is false when the collection, the part or the field does not exist.
	/// </summary>
	public abstract class InPartsLogicalCheck : ILogical
	{
		private string _filename;
		private string _manager;
		private string _model;
		private string _part;

		public abstract eLogicType LogicType { get; }

		/// <summary>
		/// Numbers of tokens the check takes, 'if' and the check included.
		/// </summary>
		protected abstract int[] Counts { get; }

		public void Parse(string[] splits)
		{
			// Considering first 2 tokens are 'if' and the check

			if (!this.Counts.Contains(splits.Length)) throw new InvalidArgsNumberException(splits.Length, this.Counts);

			this._filename = splits[2].ToUpperInvariant();
			this._manager = splits[3];
			this._model = splits[4];
			this._part = splits[5];
			this.Read(splits);
		}

		/// <summary>
		/// Reads the arguments after the part.
		/// </summary>
		protected virtual void Read(string[] splits) { }

		/// <summary>
		/// Checks a part that exists.
		/// </summary>
		protected abstract bool Check(RealCarPart part);

		public bool Evaluate(CollectionMap map)
		{
			try
			{

				if (!(map.GetCollection(this._filename, this._manager, this._model) is DBModelPart model)) return false;

				var index = PartsScript.TryFindPart(model, this._part);
				return index >= 0 && this.Check(model.ModelCarParts[index]);

			}
			catch { return false; }
		}

		protected static bool Same(string value, string other) => String.Equals(value ?? String.Empty, other, StringComparison.Ordinal);
	}

	/// <summary>
	/// Check of type 'if inparts_exists [filename] [manager] [model] [part]'.
	/// </summary>
	public class InPartsExistsLogicalCheck : InPartsLogicalCheck
	{
		public override eLogicType LogicType => eLogicType.inparts_exists;
		protected override int[] Counts => new[] { 6 };
		protected override bool Check(RealCarPart part) => true;
	}

	/// <summary>
	/// Check of type 'if inparts_value_equals [filename] [manager] [model] [part] ([struct]) [property] [value]'.
	/// Fields are named as in update_inparts.
	/// </summary>
	public class InPartsValueEqualsLogicalCheck : InPartsLogicalCheck
	{
		private string _struct;
		private string _property;
		private string _value;

		public override eLogicType LogicType => eLogicType.inparts_value_equals;
		protected override int[] Counts => new[] { 8, 9 };

		protected override void Read(string[] splits)
		{
			this._struct = splits.Length == 9 ? splits[6] : null;
			this._property = splits[^2];
			this._value = splits[^1];
		}

		protected override bool Check(RealCarPart part)
		{
			var value = this._struct is null
				? part.GetValue(this._property)
				: PartsScript.GetStruct(part, this._struct).GetValue(this._property);

			return Same(value, this._value);
		}
	}

	/// <summary>
	/// Check of type 'if attribute_inparts_exists [filename] [manager] [model] [part] [attribute]'. True for a
	/// default attribute (by its label or key) and for a custom one (by its name).
	/// </summary>
	public class AttributeInPartsExistsLogicalCheck : InPartsLogicalCheck
	{
		private string _attribute;

		public override eLogicType LogicType => eLogicType.attribute_inparts_exists;
		protected override int[] Counts => new[] { 7 };
		protected override void Read(string[] splits) => this._attribute = splits[6];
		protected override bool Check(RealCarPart part) => PartsScript.TryFindAttribute(part, this._attribute) >= 0;
	}

	/// <summary>
	/// Check of type 'if custom_attribute_inparts_exists [filename] [manager] [model] [part] [name]'. True only for
	/// a custom attribute of that name.
	/// </summary>
	public class CustomAttributeInPartsExistsLogicalCheck : InPartsLogicalCheck
	{
		private string _name;

		public override eLogicType LogicType => eLogicType.custom_attribute_inparts_exists;
		protected override int[] Counts => new[] { 7 };
		protected override void Read(string[] splits) => this._name = splits[6];
		protected override bool Check(RealCarPart part) => part.Attributes.Exists(_ => _ is ICustomAttrib c && c.Name == this._name);
	}

	/// <summary>
	/// Check of type 'if attribute_inparts_value_equals [filename] [manager] [model] [part] [attribute] [property]
	/// [value]'. Fields are named as in update_attribute_inparts.
	/// </summary>
	public class AttributeInPartsValueEqualsLogicalCheck : InPartsLogicalCheck
	{
		private string _attribute;
		private string _property;
		private string _value;

		public override eLogicType LogicType => eLogicType.attribute_inparts_value_equals;
		protected override int[] Counts => new[] { 9 };

		protected override void Read(string[] splits)
		{
			this._attribute = splits[6];
			this._property = splits[7];
			this._value = splits[8];
		}

		protected override bool Check(RealCarPart part)
		{
			var index = PartsScript.TryFindAttribute(part, this._attribute);
			return index >= 0 && Same(part.Attributes[index].GetValue(this._property), this._value);
		}
	}

	/// <summary>
	/// Check of type 'if custom_attribute_inparts_value_equals [filename] [manager] [model] [part] [name]
	/// ([value]...)'. True if the part has a custom attribute of that name whose values are the ones given, as
	/// update_custom_attribute_inparts takes them: as many values, each the same text.
	/// </summary>
	public class CustomAttributeInPartsValueEqualsLogicalCheck : InPartsLogicalCheck
	{
		private string _name;
		private string[] _values;

		public override eLogicType LogicType => eLogicType.custom_attribute_inparts_value_equals;
		protected override int[] Counts => new[] { 7, 8, 9, 10, 11 };

		protected override void Read(string[] splits)
		{
			this._name = splits[6];
			this._values = splits.Skip(7).ToArray();
		}

		protected override bool Check(RealCarPart part)
		{
			var attribute = part.Attributes.Find(_ => _ is ICustomAttrib c && c.Name == this._name);
			if (attribute is null) return false;

			var values = PartsScript.GetCustomValues(attribute);
			return values.Length == this._values.Length && values.Zip(this._values).All(_ => Same(_.First, _.Second));
		}
	}
}
