using System;
using System.Linq;
using System.Text.RegularExpressions;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;
using Nikki.Reflection.Enum;
using Nikki.Reflection.Interface;
using Nikki.Support.Shared.Class;
using Nikki.Support.Shared.Parts.CarParts;



namespace Endscript.Commands
{
	/// <summary>
	/// Base of the commands that edit the parts of a DBModelParts collection: '[command] [filename] [manager]
	/// [model] ...'. See <see cref="PartsScript"/> for how parts and attributes are named.
	/// </summary>
	public abstract class InPartsCommand : BaseCommand, ISingleParsable
	{
		private string _filename;
		private string _manager;
		private string _model;

		/// <summary>
		/// Numbers of arguments the command takes, the command included.
		/// </summary>
		protected abstract int[] Counts { get; }

		public override void Prepare(string[] splits)
		{
			if (!this.Counts.Contains(splits.Length)) throw new InvalidArgsNumberException(splits.Length, this.Counts);

			this._filename = splits[1].ToUpperInvariant();
			this._manager = splits[2];
			this._model = splits[3];
			this.Read(splits);
		}

		/// <summary>
		/// Reads the arguments after the model.
		/// </summary>
		protected abstract void Read(string[] splits);

		/// <summary>
		/// Makes the change in a collection.
		/// </summary>
		/// <param name="model">Collection to change.</param>
		public abstract void Apply(DBModelPart model);

		public override void Execute(CollectionMap map) =>
			this.Apply(this.AsModel(map.GetCollection(this._filename, this._manager, this._model)));

		public void SingleExecution(BaseProfile profile) =>
			this.Apply(this.AsModel(this.GetManualCollection(this._filename, this._manager, this._model, profile)));

		private DBModelPart AsModel(object collection) => collection as DBModelPart ??
			throw new Exception($"Collection named {this._model} is not a DBModelParts collection");

		protected static void Move<T>(System.Collections.Generic.List<T> list, int index, string where)
		{
			var item = list[index];
			int to = where switch
			{
				"up" => index - 1,
				"down" => index + 1,
				"first" => 0,
				"last" => list.Count - 1,
				_ => throw new Exception($"Unknown direction {where}: use up, down, first or last"),
			};

			if (to < 0 || to >= list.Count) throw new Exception($"Can't move {where}: it is already at the {(to < 0 ? "top" : "bottom")}");

			list.RemoveAt(index);
			list.Insert(to, item);
		}

		protected static string Direction(string value)
		{
			var where = value.ToLowerInvariant();
			if (where != "up" && where != "down" && where != "first" && where != "last")
				throw new Exception($"Unknown direction {value}: use up, down, first or last");
			return where;
		}
	}

	/// <summary>
	/// Command of type 'add_inparts [filename] [manager] [model] [part]'.
	/// </summary>
	public class AddInPartsCommand : InPartsCommand
	{
		private string _part;
		public override eCommandType Type => eCommandType.add_inparts;
		protected override int[] Counts => new[] { 5 };
		protected override void Read(string[] splits) => this._part = splits[4];

		public override void Apply(DBModelPart model)
		{
			if (String.IsNullOrEmpty(this._part) || this._part.StartsWith('#')) throw new Exception($"Invalid part name {this._part}");
			if (PartsScript.TryFindPart(model, this._part) >= 0) throw new Exception($"Part named {this._part} already exists");

			model.AddRealPart();
			model.GetLastPart().SetScriptName(this._part);
		}
	}

	/// <summary>
	/// Command of type 'copy_inparts [filename] [manager] [model] [part]'.
	/// </summary>
	public class CopyInPartsCommand : InPartsCommand
	{
		private string _part;
		public override eCommandType Type => eCommandType.copy_inparts;
		protected override int[] Counts => new[] { 5 };
		protected override void Read(string[] splits) => this._part = splits[4];

		public override void Apply(DBModelPart model)
		{
			var index = PartsScript.FindPart(model, this._part);
			model.ClonePart(index);

			// Right after the part, as Copy Part does
			var copy = model.GetLastPart();
			model.ModelCarParts.RemoveAt(model.ModelCarParts.Count - 1);
			model.ModelCarParts.Insert(index + 1, copy);
		}
	}

	/// <summary>
	/// Command of type 'remove_inparts [filename] [manager] [model] [part]'.
	/// </summary>
	public class RemoveInPartsCommand : InPartsCommand
	{
		private string _part;
		public override eCommandType Type => eCommandType.remove_inparts;
		protected override int[] Counts => new[] { 5 };
		protected override void Read(string[] splits) => this._part = splits[4];
		public override void Apply(DBModelPart model) => model.ModelCarParts.RemoveAt(PartsScript.FindPart(model, this._part));
	}

	/// <summary>
	/// Command of type 'update_inparts [filename] [manager] [model] [part] ([struct]) [property] [value]'. The struct
	/// is a group of fields in the part, like LodStruct in Underground 2 and Most Wanted.
	/// </summary>
	public class UpdateInPartsCommand : InPartsCommand
	{
		private string _part;
		private string _struct;
		private string _property;
		private string _value;
		public override eCommandType Type => eCommandType.update_inparts;
		protected override int[] Counts => new[] { 7, 8 };

		protected override void Read(string[] splits)
		{
			this._part = splits[4];
			this._struct = splits.Length == 8 ? splits[5] : null;
			this._property = splits[^2];
			this._value = splits[^1];
		}

		public override void Apply(DBModelPart model)
		{
			var part = model.ModelCarParts[PartsScript.FindPart(model, this._part)];
			if (this._struct is null) part.SetValue(this._property, this._value);
			else PartsScript.GetStruct(part, this._struct).SetValue(this._property, this._value);
		}
	}

	/// <summary>
	/// Command of type 'move_inparts [filename] [manager] [model] [part] [up/down/first/last]'.
	/// </summary>
	public class MoveInPartsCommand : InPartsCommand
	{
		private string _part;
		private string _where;
		public override eCommandType Type => eCommandType.move_inparts;
		protected override int[] Counts => new[] { 6 };

		protected override void Read(string[] splits)
		{
			this._part = splits[4];
			this._where = Direction(splits[5]);
		}

		public override void Apply(DBModelPart model) => Move(model.ModelCarParts, PartsScript.FindPart(model, this._part), this._where);
	}

	/// <summary>
	/// Command of type 'reverse_inparts [filename] [manager] [model]'.
	/// </summary>
	public class ReverseInPartsCommand : InPartsCommand
	{
		public override eCommandType Type => eCommandType.reverse_inparts;
		protected override int[] Counts => new[] { 4 };
		protected override void Read(string[] splits) { }
		public override void Apply(DBModelPart model) => model.ReverseParts();
	}

	/// <summary>
	/// Command of type 'sort_inparts [filename] [manager] [model]'.
	/// </summary>
	public class SortInPartsCommand : InPartsCommand
	{
		public override eCommandType Type => eCommandType.sort_inparts;
		protected override int[] Counts => new[] { 4 };
		protected override void Read(string[] splits) { }
		public override void Apply(DBModelPart model) => model.SortByProperty(nameof(RealCarPart.PartName));
	}

	/// <summary>
	/// Command of type 'clear_inparts [filename] [manager] [model]'.
	/// </summary>
	public class ClearInPartsCommand : InPartsCommand
	{
		public override eCommandType Type => eCommandType.clear_inparts;
		protected override int[] Counts => new[] { 4 };
		protected override void Read(string[] splits) { }
		public override void Apply(DBModelPart model) => model.ModelCarParts.Clear();
	}

	/// <summary>
	/// Command of type 'replace_inparts [filename] [manager] [model] [all/label] [case/nocase] [find] [replace]'.
	/// </summary>
	public class ReplaceInPartsCommand : InPartsCommand
	{
		private bool _label;
		private bool _case;
		private string _find;
		private string _replace;
		public override eCommandType Type => eCommandType.replace_inparts;
		protected override int[] Counts => new[] { 8 };

		protected override void Read(string[] splits)
		{
			this._label = splits[4].ToLowerInvariant() switch
			{
				"all" => false,
				"label" => true,
				_ => throw new Exception($"Unknown scope {splits[4]}: use all or label"),
			};

			this._case = splits[5].ToLowerInvariant() switch
			{
				"case" => true,
				"nocase" => false,
				_ => throw new Exception($"Unknown match {splits[5]}: use case or nocase"),
			};

			this._find = splits[6];
			this._replace = splits[7];
			if (String.IsNullOrEmpty(this._find)) throw new Exception("The text to find can't be empty");
		}

		public override void Apply(DBModelPart model)
		{
			var options = this._case
				? RegexOptions.Multiline | RegexOptions.CultureInvariant
				: RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

			foreach (var part in model.ModelCarParts) part.MakeReplace(this._label, this._find, this._replace, options);
		}
	}

	/// <summary>
	/// Command of type 'add_attribute_inparts [filename] [manager] [model] [part] [attribute] ([value]...)'. A part
	/// that already has the attribute keeps it, with the values given if there are any.
	/// </summary>
	public class AddAttributeInPartsCommand : InPartsCommand
	{
		private string _part;
		private string _attribute;
		private string[] _values;
		public override eCommandType Type => eCommandType.add_attribute_inparts;
		protected override int[] Counts => new[] { 6, 7, 8, 9, 10 };

		protected override void Read(string[] splits)
		{
			this._part = splits[4];
			this._attribute = splits[5];
			this._values = splits.Skip(6).ToArray();
		}

		public override void Apply(DBModelPart model)
		{
			var part = model.ModelCarParts[PartsScript.FindPart(model, this._part)];
			var key = PartsScript.ResolveKey(this._attribute);
			var attribute = part.GetAttribute(key);

			if (attribute is null)
			{

				try { part.AddAttribute(key); }
				catch (Exception) { throw new Exception($"{this._attribute} is not a default attribute; add a custom one with add_custom_attribute_inparts"); }

				attribute = part.GetAttribute(key);

				// Checked after adding, as the kind of value comes with the attribute; a wrong count adds nothing
				if (this._values.Length > 0)
				{

					try { PartsScript.CheckAttributeValues(attribute, this._values); }
					catch (Exception) { part.Attributes.Remove(attribute); throw; }

				}

			}
			else if (this._values.Length > 0) PartsScript.CheckAttributeValues(attribute, this._values);

			if (this._values.Length > 0) PartsScript.SetAttributeValues(attribute, this._values);
		}
	}

	/// <summary>
	/// Command of type 'remove_attribute_inparts [filename] [manager] [model] [part] [attribute]'.
	/// </summary>
	public class RemoveAttributeInPartsCommand : InPartsCommand
	{
		private string _part;
		private string _attribute;
		public override eCommandType Type => eCommandType.remove_attribute_inparts;
		protected override int[] Counts => new[] { 6 };

		protected override void Read(string[] splits)
		{
			this._part = splits[4];
			this._attribute = splits[5];
		}

		public override void Apply(DBModelPart model)
		{
			var part = model.ModelCarParts[PartsScript.FindPart(model, this._part)];
			part.Attributes.RemoveAt(PartsScript.FindAttribute(part, this._attribute));
		}
	}

	/// <summary>
	/// Command of type 'update_attribute_inparts [filename] [manager] [model] [part] [attribute] [property] [value]'.
	/// </summary>
	public class UpdateAttributeInPartsCommand : InPartsCommand
	{
		private string _part;
		private string _attribute;
		private string _property;
		private string _value;
		public override eCommandType Type => eCommandType.update_attribute_inparts;
		protected override int[] Counts => new[] { 8 };

		protected override void Read(string[] splits)
		{
			this._part = splits[4];
			this._attribute = splits[5];
			this._property = splits[6];
			this._value = splits[7];
		}

		public override void Apply(DBModelPart model)
		{
			var part = model.ModelCarParts[PartsScript.FindPart(model, this._part)];
			var attribute = part.Attributes[PartsScript.FindAttribute(part, this._attribute)];

			if (attribute is ICustomAttrib)
				throw new Exception($"{this._attribute} is a custom attribute; change it with update_custom_attribute_inparts");

			attribute.SetValue(this._property, this._value);
		}
	}

	/// <summary>
	/// Command of type 'move_attribute_inparts [filename] [manager] [model] [part] [attribute] [up/down/first/last]'.
	/// </summary>
	public class MoveAttributeInPartsCommand : InPartsCommand
	{
		private string _part;
		private string _attribute;
		private string _where;
		public override eCommandType Type => eCommandType.move_attribute_inparts;
		protected override int[] Counts => new[] { 7 };

		protected override void Read(string[] splits)
		{
			this._part = splits[4];
			this._attribute = splits[5];
			this._where = Direction(splits[6]);
		}

		public override void Apply(DBModelPart model)
		{
			var part = model.ModelCarParts[PartsScript.FindPart(model, this._part)];
			Move(part.Attributes, PartsScript.FindAttribute(part, this._attribute), this._where);
		}
	}

	/// <summary>
	/// Command of type 'reverse_attribute_inparts [filename] [manager] [model] [part]'.
	/// </summary>
	public class ReverseAttributeInPartsCommand : InPartsCommand
	{
		private string _part;
		public override eCommandType Type => eCommandType.reverse_attribute_inparts;
		protected override int[] Counts => new[] { 5 };
		protected override void Read(string[] splits) => this._part = splits[4];
		public override void Apply(DBModelPart model) => model.ModelCarParts[PartsScript.FindPart(model, this._part)].Attributes.Reverse();
	}

	/// <summary>
	/// Command of type 'sort_attribute_inparts [filename] [manager] [model] [part]'.
	/// </summary>
	public class SortAttributeInPartsCommand : InPartsCommand
	{
		private string _part;
		public override eCommandType Type => eCommandType.sort_attribute_inparts;
		protected override int[] Counts => new[] { 5 };
		protected override void Read(string[] splits) => this._part = splits[4];

		public override void Apply(DBModelPart model) =>
			model.ModelCarParts[PartsScript.FindPart(model, this._part)].Attributes.Sort((x, y) => x.Key.CompareTo(y.Key));
	}

	/// <summary>
	/// Command of type 'add_custom_attribute_inparts [filename] [manager] [model] [part] [name] [type] ([value]...)'.
	/// A part that already has a custom attribute with that name gets its type and values replaced.
	/// </summary>
	public class AddCustomAttributeInPartsCommand : InPartsCommand
	{
		private string _part;
		private string _name;
		private CarPartAttribType _type;
		private string[] _values;
		public override eCommandType Type => eCommandType.add_custom_attribute_inparts;
		protected override int[] Counts => new[] { 7, 8, 9, 10, 11 };

		protected override void Read(string[] splits)
		{
			this._part = splits[4];
			this._name = splits[5];
			this._type = PartsScript.ParseCustomType(splits[6]);
			this._values = splits.Skip(7).ToArray();
			if (this._values.Length > 0) PartsScript.CheckCustomValues(this._type, this._values);
		}

		public override void Apply(DBModelPart model)
		{
			var part = model.ModelCarParts[PartsScript.FindPart(model, this._part)];
			var index = PartsScript.TryFindAttribute(part, this._name);

			if (index >= 0 && !(part.Attributes[index] is ICustomAttrib))
				throw new Exception($"Part already has {this._name}, which is not a custom attribute");

			try
			{

				if (index < 0)
				{

					part.AddCustomAttribute(this._name, this._type);
					index = part.Attributes.Count - 1;

				}

				((ICustomAttrib)part.Attributes[index]).Type = this._type;

			}
			catch (Exception ex) when (!(ex is LookupFailException))
			{

				throw new Exception($"{this._type} custom attributes are not supported in this game");

			}

			var attribute = part.Attributes[index];
			if (this._values.Length > 0) PartsScript.SetCustomValues(attribute, this._values);
		}
	}

	/// <summary>
	/// Command of type 'update_custom_attribute_inparts [filename] [manager] [model] [part] [name] ([value]...)'.
	/// </summary>
	public class UpdateCustomAttributeInPartsCommand : InPartsCommand
	{
		private string _part;
		private string _name;
		private string[] _values;
		public override eCommandType Type => eCommandType.update_custom_attribute_inparts;
		protected override int[] Counts => new[] { 6, 7, 8, 9, 10 };

		protected override void Read(string[] splits)
		{
			this._part = splits[4];
			this._name = splits[5];
			this._values = splits.Skip(6).ToArray();
		}

		public override void Apply(DBModelPart model)
		{
			var part = model.ModelCarParts[PartsScript.FindPart(model, this._part)];
			var attribute = part.Attributes[PartsScript.FindAttribute(part, this._name)];

			if (!(attribute is ICustomAttrib custom))
				throw new Exception($"{this._name} is not a custom attribute; change it with update_attribute_inparts");

			PartsScript.CheckCustomValues(custom.Type, this._values);
			PartsScript.SetCustomValues(attribute, this._values);
		}
	}
}
