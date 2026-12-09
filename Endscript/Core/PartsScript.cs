using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Endscript.Commands;
using Endscript.Enums;
using Endscript.Exceptions;
using Nikki.Reflection.Enum;
using Nikki.Reflection.Enum.CP;
using Nikki.Reflection.Abstract;
using Nikki.Reflection.Interface;
using Nikki.Support.Shared.Class;
using Nikki.Support.Shared.Parts.CarParts;
using Nikki.Utils;



namespace Endscript.Core
{
	/// <summary>
	/// Finds parts and attributes for the _inparts commands, and writes scripts that make parts and attributes.
	/// <para>
	/// A part is named by <see cref="RealCarPart.ScriptName"/> (its label in Underground 1, Underground 2 and Most
	/// Wanted, the name built from its part name attributes in Carbon, ProStreet and Undercover), or by its position
	/// as #0, #1 and so on, which is how a part whose name isn't unique is found. An attribute is named by its label,
	/// like PART_NAME_OFFSETS, or its key in hexadecimal, like 0xBB318B8F; a custom attribute by its name.
	/// </para>
	/// </summary>
	public static class PartsScript
	{
		private static readonly Type[] KeyEnums = typeof(eAttribInt).Assembly.GetTypes()
			.Where(_ => _.IsEnum && _.Namespace == typeof(eAttribInt).Namespace).ToArray();

		#region Finding

		/// <summary>
		/// Index of a part, or -1 if there is none.
		/// </summary>
		public static int TryFindPart(DBModelPart model, string part)
		{
			if (part.StartsWith('#'))
			{

				return Int32.TryParse(part.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var index) &&
					index < model.ModelCarParts.Count ? index : -1;

			}

			return model.ModelCarParts.FindIndex(_ => _.ScriptName == part);
		}

		/// <summary>
		/// Index of a part.
		/// </summary>
		public static int FindPart(DBModelPart model, string part)
		{
			var index = TryFindPart(model, part);
			if (index < 0) throw new LookupFailException($"Part named {part} does not exist in {model.CollectionName}");
			return index;
		}

		/// <summary>
		/// How a script finds a part: its name if it is the only part with that name, its position otherwise.
		/// </summary>
		public static string PartReference(DBModelPart model, int index)
		{
			var name = model.ModelCarParts[index].ScriptName;

			if (!String.IsNullOrEmpty(name) && !name.StartsWith('#') &&
				model.ModelCarParts.Count(_ => _.ScriptName == name) == 1) return name;

			return "#" + index.ToString(CultureInfo.InvariantCulture);
		}

		/// <summary>
		/// Key of an attribute given by its label or its key in hexadecimal.
		/// </summary>
		public static uint ResolveKey(string attribute)
		{
			if (attribute.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
				UInt32.TryParse(attribute.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var key)) return key;

			foreach (var type in KeyEnums)
			{

				if (Enum.GetNames(type).Contains(attribute)) return Convert.ToUInt32(Enum.Parse(type, attribute));

			}

			return attribute.BinHash();
		}

		/// <summary>
		/// Index of an attribute in a part, or -1 if there is none.
		/// </summary>
		public static int TryFindAttribute(RealCarPart part, string attribute)
		{
			var custom = part.Attributes.FindIndex(_ => _ is ICustomAttrib c && c.Name == attribute);
			if (custom >= 0) return custom;

			var key = ResolveKey(attribute);
			return part.Attributes.FindIndex(_ => _.Key == key);
		}

		/// <summary>
		/// Index of an attribute in a part.
		/// </summary>
		public static int FindAttribute(RealCarPart part, string attribute)
		{
			var index = TryFindAttribute(part, attribute);
			if (index < 0) throw new LookupFailException($"Part {part.ScriptName} has no attribute {attribute}");
			return index;
		}

		/// <summary>
		/// How a script names an attribute: its label if it has one, its key otherwise; a custom one by its name.
		/// </summary>
		public static string AttributeReference(CPAttribute attribute)
		{
			if (attribute is ICustomAttrib custom) return custom.Name;

			if (attribute.GetType().GetProperty("Type")?.GetValue(attribute) is Enum type && Enum.IsDefined(type.GetType(), type))
			{

				var label = type.ToString();
				if (ResolveKey(label) == attribute.Key) return label;

			}

			return $"0x{attribute.Key:X8}";
		}

		/// <summary>
		/// Groups of fields in a part, like LodStruct in Underground 2 and Most Wanted.
		/// </summary>
		public static IEnumerable<string> GetStructs(RealCarPart part) => part.GetType().GetProperties()
			.Where(_ => typeof(SubPart).IsAssignableFrom(_.PropertyType) && _.Name != nameof(RealCarPart.Model)).Select(_ => _.Name);

		/// <summary>
		/// A group of fields in a part.
		/// </summary>
		public static SubPart GetStruct(RealCarPart part, string name) =>
			GetStructs(part).Contains(name) ? (SubPart)part.GetType().GetProperty(name).GetValue(part)
			: throw new LookupFailException($"Part {part.ScriptName} has no group of fields named {name}");

		#endregion

		#region Values of attributes

		/// <summary>
		/// Checks the number of values given for an attribute, by its kind.
		/// </summary>
		public static void CheckAttributeValues(CPAttribute attribute, string[] values)
		{
			var (min, max, what) = attribute.AttribType switch
			{
				CarPartAttribType.TwoString => (1, 2, "one or two strings; a second one left out doesn't exist"),
				CarPartAttribType.Color => (4, 4, "red, green, blue and alpha"),
				CarPartAttribType.CarPartID => (2, 2, "the part ID and its level"),
				CarPartAttribType.ModelTable => (0, 0, "no values: set them with update_attribute_inparts"),
				_ => (1, 1, "one value"),
			};

			if (values.Length < min || values.Length > max)
				throw new Exception($"A {attribute.AttribType} attribute takes {what}, got {values.Length} value(s)");
		}

		/// <summary>
		/// Sets the values of an attribute by its kind.
		/// </summary>
		public static void SetAttributeValues(CPAttribute attribute, string[] values)
		{
			switch (attribute.AttribType)
			{
				case CarPartAttribType.String:
					attribute.SetValue("Value", values[0]);
					attribute.SetValue("ValueExists", eBoolean.True);
					return;

				case CarPartAttribType.TwoString:
					attribute.SetValue("Value1", values[0]);
					attribute.SetValue("Value1Exists", eBoolean.True);
					attribute.SetValue("Value2", values.Length > 1 ? values[1] : String.Empty);
					attribute.SetValue("Value2Exists", values.Length > 1 ? eBoolean.True : eBoolean.False);
					return;

				case CarPartAttribType.Color:
					attribute.SetValue("Red", values[0]);
					attribute.SetValue("Green", values[1]);
					attribute.SetValue("Blue", values[2]);
					attribute.SetValue("Alpha", values[3]);
					return;

				case CarPartAttribType.CarPartID:
					attribute.SetValue("ID", values[0]);
					attribute.SetValue("Level", values[1]);
					return;

				default:
					attribute.SetValue("Value", values[0]);
					return;
			}
		}

		/// <summary>
		/// Values of an attribute as add_attribute_inparts takes them, or null if they can't be given that way, like
		/// a string that doesn't exist or the fields of a model table.
		/// </summary>
		public static string[] GetAttributeValues(CPAttribute attribute)
		{
			bool Exists(string property) => attribute.GetValue(property) == eBoolean.True.ToString();

			switch (attribute.AttribType)
			{
				case CarPartAttribType.String:
					return Exists("ValueExists") ? new[] { attribute.GetValue("Value") } : null;

				case CarPartAttribType.TwoString:
					if (!Exists("Value1Exists")) return null;
					if (Exists("Value2Exists")) return new[] { attribute.GetValue("Value1"), attribute.GetValue("Value2") };
					return attribute.GetValue("Value2") == String.Empty ? new[] { attribute.GetValue("Value1") } : null;

				case CarPartAttribType.Color:
					return new[] { "Red", "Green", "Blue", "Alpha" }.Select(attribute.GetValue).ToArray();

				case CarPartAttribType.CarPartID:
					return new[] { attribute.GetValue("ID"), attribute.GetValue("Level") };

				case CarPartAttribType.ModelTable:
					return null;

				default:
					return attribute.GetAccessibles().Contains("Value") ? new[] { attribute.GetValue("Value") } : null;
			}
		}

		#endregion

		#region Custom attributes

		/// <summary>
		/// Type of a custom attribute: Boolean, Integer, Floating, Key, String, TwoString or Color.
		/// </summary>
		public static CarPartAttribType ParseCustomType(string value)
		{
			if (Enum.TryParse<CarPartAttribType>(value, true, out var type) && !Int32.TryParse(value, out _))
			{

				switch (type)
				{
					case CarPartAttribType.Boolean:
					case CarPartAttribType.Integer:
					case CarPartAttribType.Floating:
					case CarPartAttribType.Key:
					case CarPartAttribType.String:
					case CarPartAttribType.TwoString:
					case CarPartAttribType.Color:
						return type;
				}

			}

			throw new Exception($"Unknown custom attribute type {value}: use Boolean, Integer, Floating, Key, String, TwoString or Color");
		}

		/// <summary>
		/// Checks the number of values given for a custom attribute type.
		/// </summary>
		public static void CheckCustomValues(CarPartAttribType type, string[] values)
		{
			var (min, max, what) = type switch
			{
				CarPartAttribType.String => (0, 1, "a string, or none for no string"),
				CarPartAttribType.TwoString => (0, 2, "up to two strings; the ones left out don't exist"),
				CarPartAttribType.Color => (4, 4, "red, green, blue and alpha"),
				_ => (1, 1, "one value"),
			};

			if (values.Length < min || values.Length > max)
				throw new Exception($"A {type} custom attribute takes {what}, got {values.Length} value(s)");
		}

		/// <summary>
		/// Sets the values of a custom attribute by its type.
		/// </summary>
		public static void SetCustomValues(CPAttribute attribute, string[] values)
		{
			var type = ((ICustomAttrib)attribute).Type;

			switch (type)
			{
				case CarPartAttribType.Boolean: attribute.SetValue("ValueBoolean", values[0]); return;
				case CarPartAttribType.Integer: attribute.SetValue("ValueInteger", values[0]); return;
				case CarPartAttribType.Floating: attribute.SetValue("ValueFloating", values[0]); return;
				case CarPartAttribType.Key: attribute.SetValue("ValueKey", values[0]); return;

				case CarPartAttribType.String:
					attribute.SetValue("ValueStringExists", values.Length > 0 ? eBoolean.True : eBoolean.False);
					attribute.SetValue("ValueString", values.Length > 0 ? values[0] : String.Empty);
					return;

				case CarPartAttribType.TwoString:
					attribute.SetValue("ValueString1Exists", values.Length > 0 ? eBoolean.True : eBoolean.False);
					attribute.SetValue("ValueString1", values.Length > 0 ? values[0] : String.Empty);
					attribute.SetValue("ValueString2Exists", values.Length > 1 ? eBoolean.True : eBoolean.False);
					attribute.SetValue("ValueString2", values.Length > 1 ? values[1] : String.Empty);
					return;

				case CarPartAttribType.Color:
					attribute.SetValue("ValueColorRed", values[0]);
					attribute.SetValue("ValueColorGreen", values[1]);
					attribute.SetValue("ValueColorBlue", values[2]);
					attribute.SetValue("ValueColorAlpha", values[3]);
					return;
			}
		}

		/// <summary>
		/// Values of a custom attribute by its type.
		/// </summary>
		public static string[] GetCustomValues(CPAttribute attribute)
		{
			bool Exists(string property) => attribute.GetValue(property) == eBoolean.True.ToString();

			switch (((ICustomAttrib)attribute).Type)
			{
				case CarPartAttribType.Boolean: return new[] { attribute.GetValue("ValueBoolean") };
				case CarPartAttribType.Integer: return new[] { attribute.GetValue("ValueInteger") };
				case CarPartAttribType.Floating: return new[] { attribute.GetValue("ValueFloating") };
				case CarPartAttribType.Key: return new[] { attribute.GetValue("ValueKey") };

				case CarPartAttribType.String:
					return Exists("ValueStringExists") ? new[] { attribute.GetValue("ValueString") } : new string[0];

				case CarPartAttribType.TwoString:
					// A second string without a first can only be written with an empty first one
					if (Exists("ValueString2Exists")) return new[] { attribute.GetValue("ValueString1"), attribute.GetValue("ValueString2") };
					return Exists("ValueString1Exists") ? new[] { attribute.GetValue("ValueString1") } : new string[0];

				case CarPartAttribType.Color:
					return new[] { "ValueColorRed", "ValueColorGreen", "ValueColorBlue", "ValueColorAlpha" }.Select(attribute.GetValue).ToArray();

				default: return new string[0];
			}
		}

		#endregion

		#region Writing scripts

		/// <summary>
		/// Writes the commands that add a part, as it is, to a collection that doesn't have it.
		/// </summary>
		/// <param name="filename">File of the collection.</param>
		/// <param name="model">Collection with the part.</param>
		/// <param name="index">Index of the part.</param>
		public static List<string> ScriptPart(string filename, DBModelPart model, int index)
		{
			var temp = Copy(model);
			temp.ModelCarParts.RemoveAt(index);
			var script = new Script(filename, temp);
			script.AddPart(model.ModelCarParts[index]);
			return script.Lines;
		}

		/// <summary>
		/// Writes the commands that add all parts of a collection, in order, to a collection that has no parts.
		/// </summary>
		/// <param name="filename">File of the collection.</param>
		/// <param name="model">Collection to write.</param>
		public static List<string> ScriptAllParts(string filename, DBModelPart model)
		{
			var temp = Copy(model);
			temp.ModelCarParts.Clear();
			var script = new Script(filename, temp);
			foreach (var part in model.ModelCarParts) script.AddPart(part);
			return script.Lines;
		}

		/// <summary>
		/// Writes the commands that make the parts of a collection the same as those of another, part by part: the
		/// parts are matched by name (the first part of a name with the first of that name, and so on); the ones the
		/// other has not are removed (or kept after the others), the ones it has more are added, and the fields and
		/// attributes that differ are set. Then the parts that are out of place are moved, in order, to the end.
		/// </summary>
		/// <param name="filename">File of the collection.</param>
		/// <param name="source">Collection with the parts to make.</param>
		/// <param name="target">Collection to change; it is not changed.</param>
		/// <param name="remove">Whether to remove the parts of the target that the source does not have.</param>
		/// <returns>The lines, in order; null if a part has no name to find it by, an attribute is there twice, or
		/// a line can't be written.</returns>
		public static List<string> ScriptDiff(string filename, DBModelPart source, DBModelPart target, bool remove = true)
		{
			var script = new Script(filename, Copy(target));
			script.Sync(source.ModelCarParts, remove);
			return script.Failed ? null : script.Lines.Where(_ => !_.StartsWith("//")).ToList();
		}

		/// <summary>
		/// Writes the commands that give a part an attribute with the values of the one given: adds it if the part
		/// doesn't have it, and sets its values.
		/// </summary>
		/// <param name="filename">File of the collection.</param>
		/// <param name="model">Collection with the part.</param>
		/// <param name="index">Index of the part.</param>
		/// <param name="attribute">Attribute to give, from any part.</param>
		public static List<string> ScriptAttribute(string filename, DBModelPart model, int index, CPAttribute attribute)
		{
			var script = new Script(filename, Copy(model));
			script.AddAttribute(index, attribute);
			return script.Lines;
		}

		/// <summary>
		/// Writes one command that edits parts, with its arguments quoted.
		/// </summary>
		/// <param name="filename">File of the collection.</param>
		/// <param name="model">Collection.</param>
		/// <param name="type">Command.</param>
		/// <param name="args">Arguments after the model.</param>
		/// <returns>The line, or a comment if a value has a line break.</returns>
		public static string Line(string filename, DBModelPart model, eCommandType type, params string[] args)
		{
			var tokens = new List<string>() { type.ToString(), filename, "DBModelParts", model.CollectionName };
			tokens.AddRange(args);

			var quoted = tokens.Select((_, i) => EndArguments.Quote(_, EndArguments.IsText(tokens.Take(i).ToList(), i))).ToList();

			return quoted.Any(_ => _ is null)
				? $"// {type} {model.CollectionName} {String.Join(" ", args.Take(2))}: a value has a line break or a quote that can't be written in a script line"
				: String.Join(" ", quoted);
		}

		// Not in any manager, so it can have the same name as the collection
		private static DBModelPart Copy(DBModelPart model)
		{
			var copy = (DBModelPart)Activator.CreateInstance(model.GetType());
			copy.CollectionName = model.CollectionName;

			foreach (var part in model.ModelCarParts)
			{

				var plain = (RealCarPart)part.PlainCopy();
				plain.Model = copy;
				copy.ModelCarParts.Add(plain);

			}

			return copy;
		}

		// Writes lines and runs each on a copy of the collection, so a line finds the part by the name it has then
		private sealed class Script
		{
			private readonly string _filename;
			private readonly DBModelPart _model;
			public List<string> Lines { get; } = new List<string>();

			/// <summary>
			/// A line could not be written or did not run, so the lines after it may not do what they should.
			/// </summary>
			public bool Failed { get; private set; }

			public Script(string filename, DBModelPart model)
			{
				this._filename = filename;
				this._model = model;
			}

			public void Run(eCommandType type, params string[] args)
			{
				var line = Line(this._filename, this._model, type, args);
				this.Lines.Add(line);

				if (line.StartsWith("//"))
				{

					this.Failed = true;
					return;

				}

				try
				{

					var command = (InPartsCommand)EndScriptParser.CreateCommand(type);
					command.Prepare(EndArguments.Split(line));
					command.Apply(this._model);

				}
				catch (Exception ex)
				{

					this.Failed = true;
					this.Lines.Add($"// The line above may not work: {ex.Message}");

				}
			}

			// What an attribute is found by in a part: its key, or the name of a custom one
			private static string Id(CPAttribute attribute) =>
				attribute is ICustomAttrib custom ? "custom " + custom.Name : attribute.Key.ToString("X8", CultureInfo.InvariantCulture);

			// Each name with the number of parts before it that have it: what matches a part with another
			private static List<(string Name, int Nth)> Keys(IEnumerable<RealCarPart> parts)
			{
				var seen = new Dictionary<string, int>();
				var keys = new List<(string, int)>();

				foreach (var part in parts)
				{

					var name = part.ScriptName ?? String.Empty;
					seen.TryGetValue(name, out var nth);
					seen[name] = nth + 1;
					keys.Add((name, nth));

				}

				return keys;
			}

			public void Sync(IList<RealCarPart> parts, bool remove)
			{
				var wanted = Keys(parts);

				// A part without a name can't be found or added by a line
				if (wanted.Any(_ => _.Name.Length == 0 || _.Name.StartsWith('#')))
				{

					this.Failed = true;
					return;

				}

				// The parts the source does not have, from the last
				var have = Keys(this._model.ModelCarParts);
				var keep = new HashSet<(string, int)>(wanted);

				for (int i = have.Count - 1; i >= 0 && remove; --i)
				{

					if (!keep.Contains(have[i])) this.Run(eCommandType.remove_inparts, this.Part(i));

				}

				if (this.Failed) return;

				// Each part of the source: the one of the target set as it is, else added
				var matched = new RealCarPart[parts.Count];
				have = Keys(this._model.ModelCarParts);

				for (int i = 0; i < parts.Count && !this.Failed; ++i)
				{

					var index = have.IndexOf(wanted[i]);

					if (index < 0)
					{

						this.AddPart(parts[i]);
						matched[i] = this._model.ModelCarParts[^1];
						have = Keys(this._model.ModelCarParts);

					}
					else
					{

						matched[i] = this._model.ModelCarParts[index];
						this.SyncPart(index, parts[i]);

					}

				}

				if (this.Failed) return;

				// The parts from the first one out of place go to the end in order, or the ones up to the last one out of
				// place go to the start, whichever takes fewer lines
				// The parts kept that the source does not have stay after its parts, in the order they are in
				var order = matched.Concat(this._model.ModelCarParts.Where(_ => !matched.Any(m => ReferenceEquals(m, _)))).ToArray();
				bool Placed(int i) => ReferenceEquals(this._model.ModelCarParts[i], order[i]);
				var first = Enumerable.Range(0, order.Length).FirstOrDefault(_ => !Placed(_), -1);
				if (first < 0) return;
				var last = Enumerable.Range(0, order.Length).Last(_ => !Placed(_));

				if (order.Length - first <= last + 1)
				{

					for (int i = first; i < order.Length; ++i)
						this.Run(eCommandType.move_inparts, this.Part(this._model.ModelCarParts.IndexOf(order[i])), "last");

				}
				else
				{

					for (int i = last; i >= 0; --i)
						this.Run(eCommandType.move_inparts, this.Part(this._model.ModelCarParts.IndexOf(order[i])), "first");

				}
			}

			// Each attribute with the number of attributes before it that have its key (or name)
			private static List<(string Id, int Nth)> Numbered(IEnumerable<CPAttribute> attributes)
			{
				var seen = new Dictionary<string, int>();
				var keys = new List<(string, int)>();

				foreach (var attribute in attributes)
				{

					var id = Id(attribute);
					seen.TryGetValue(id, out var nth);
					seen[id] = nth + 1;
					keys.Add((id, nth));

				}

				return keys;
			}

			// Sets the fields and the attributes of a part as those of another part with its name
			private void SyncPart(int index, RealCarPart part)
			{
				var created = this._model.ModelCarParts[index];

				// Fields of the part (Underground 1, Underground 2 and Most Wanted); the label, its name, last
				var fields = part.GetAccessibles().ToList();
				foreach (var field in fields.Where(_ => _ != "PartLabel").Append("PartLabel").Where(fields.Contains))
				{

					if (part.GetValue(field) != created.GetValue(field)) this.Run(eCommandType.update_inparts, this.Part(index), field, part.GetValue(field));

				}

				foreach (var group in GetStructs(part))
				{

					var from = GetStruct(part, group);
					var to = GetStruct(created, group);

					foreach (var field in from.GetAccessibles())
						if (from.GetValue(field) != to.GetValue(field)) this.Run(eCommandType.update_inparts, this.Part(index), group, field, from.GetValue(field));

				}

				// Attributes are matched by key (or name), the first with the first; a line finds only the first of a
				// key, so one that is there twice can't be changed or moved
				var wanted = Numbered(part.Attributes);
				if (created.Equals(part) && Numbered(created.Attributes).SequenceEqual(wanted)) return;

				var twice = new HashSet<string>(wanted.Concat(Numbered(created.Attributes)).Where(_ => _.Nth > 0).Select(_ => _.Id));

				CPAttribute Matching(RealCarPart of, (string Id, int Nth) key)
				{
					var at = Numbered(of.Attributes).IndexOf(key);
					return at < 0 ? null : of.Attributes[at];
				}

				bool Change(string id)
				{
					if (twice.Contains(id)) this.Failed = true;
					return !this.Failed;
				}

				// The ones the source has not, and the ones of another kind
				var current = Numbered(created.Attributes);

				for (int i = created.Attributes.Count - 1; i >= 0; --i)
				{

					var attribute = created.Attributes[i];
					var other = Matching(part, current[i]);

					if (other is null || other.GetType() != attribute.GetType() ||
						(attribute is ICustomAttrib a && other is ICustomAttrib b && a.Type != b.Type))
					{

						if (!Change(current[i].Id)) return;
						this.Run(eCommandType.remove_attribute_inparts, this.Part(index), AttributeReference(attribute));

					}

				}

				for (int i = 0; i < part.Attributes.Count; ++i)
				{

					var attribute = part.Attributes[i];
					var label = AttributeReference(attribute);
					var have = Matching(created, wanted[i]);

					if (have is null)
					{

						if (!Change(wanted[i].Id)) return;
						this.AddAttribute(index, attribute);
						continue;

					}

					if (attribute is ICustomAttrib custom)
					{

						var values = GetCustomValues(attribute);
						if (values.SequenceEqual(GetCustomValues(have))) continue;
						if (!Change(wanted[i].Id)) return;
						this.Run(eCommandType.update_custom_attribute_inparts, new[] { this.Part(index), custom.Name }.Concat(values).ToArray());
						continue;

					}

					foreach (var property in attribute.GetAccessibles().Where(_ => _ != "Type"))
					{

						var value = attribute.GetValue(property);
						if (have.GetValue(property) == value) continue;
						if (!Change(wanted[i].Id)) return;
						this.Run(eCommandType.update_attribute_inparts, this.Part(index), label, property, value);

					}

				}

				// The attributes from the first one out of place go to the end, in order
				current = Numbered(created.Attributes);
				var first = Enumerable.Range(0, wanted.Count).FirstOrDefault(_ => _ >= current.Count || current[_] != wanted[_], -1);

				for (int i = first; i >= 0 && i < wanted.Count; ++i)
				{

					if (!Change(wanted[i].Id)) return;
					this.Run(eCommandType.move_attribute_inparts, this.Part(index), AttributeReference(part.Attributes[i]), "last");

				}
			}

			private string Part(int index) => PartReference(this._model, index);

			public void AddPart(RealCarPart part)
			{
				var name = part.ScriptName;

				if (String.IsNullOrEmpty(name))
				{

					this.Lines.Add($"// {part.PartName} is not in this script: it has no name to add it by");
					return;

				}

				// A name that isn't unique is given at the end, by the attributes or the label
				var add = name;
				for (int i = 2; TryFindPart(this._model, add) >= 0; ++i) add = $"{name}_{i}";

				this.Run(eCommandType.add_inparts, add);
				var index = this._model.ModelCarParts.Count - 1;
				var created = this._model.ModelCarParts[index];

				// Fields of the part (Underground 1, Underground 2 and Most Wanted); the label, its name, last
				var fields = part.GetAccessibles().ToList();
				foreach (var field in fields.Where(_ => _ != "PartLabel").Append("PartLabel").Where(fields.Contains))
				{

					if (part.GetValue(field) != created.GetValue(field)) this.Run(eCommandType.update_inparts, this.Part(index), field, part.GetValue(field));

				}

				// Groups of fields of the part
				foreach (var group in GetStructs(part))
				{

					var from = GetStruct(part, group);
					var to = GetStruct(created, group);

					foreach (var field in from.GetAccessibles())
						if (from.GetValue(field) != to.GetValue(field)) this.Run(eCommandType.update_inparts, this.Part(index), group, field, from.GetValue(field));

				}

				// The attributes in their order, as each one added goes at the end. add_inparts gave Carbon, ProStreet and
				// Undercover parts a PART_NAME_BASE_HASH first, to name them: moved to its place, or removed at the end.
				var baseHash = (uint)eAttribKey.PART_NAME_BASE_HASH;

				foreach (var attribute in part.Attributes)
				{

					if (attribute.Key == baseHash && part.Attributes.IndexOf(attribute) > 0 && !(created.GetAttribute(baseHash) is null))
						this.Run(eCommandType.move_attribute_inparts, this.Part(index), AttributeReference(attribute), "last");

					this.AddAttribute(index, attribute);

				}

				if (part.GetAttribute(baseHash) is null && !(created.GetAttribute(baseHash) is null))
				{

					this.Run(eCommandType.remove_attribute_inparts, this.Part(index), AttributeReference(created.GetAttribute(baseHash)));

				}

				// A script gives a part each attribute once, so a second one with the same key isn't in it
				var twice = part.Attributes.GroupBy(_ => _.Key).Where(_ => _.Count() > 1).Select(_ => AttributeReference(_.First())).ToList();
				if (twice.Count > 0) this.Lines.Add($"// {name} has {String.Join(", ", twice)} more than once; a script gives a part each attribute once");
				else if (!created.Equals(part)) this.Lines.Add($"// {name} may not be the same as the original after these lines");
			}

			public void AddAttribute(int index, CPAttribute attribute)
			{
				var label = AttributeReference(attribute);

				if (attribute is ICustomAttrib custom)
				{

					this.Run(eCommandType.add_custom_attribute_inparts,
						new[] { this.Part(index), custom.Name, custom.Type.ToString() }.Concat(GetCustomValues(attribute)).ToArray());
					return;

				}

				// Its values on the same line where they can be given that way
				var values = GetAttributeValues(attribute);
				this.Run(eCommandType.add_attribute_inparts, new[] { this.Part(index), label }.Concat(values ?? new string[0]).ToArray());

				var target = this._model.ModelCarParts[index];
				var at = TryFindAttribute(target, label);

				foreach (var property in attribute.GetAccessibles().Where(_ => _ != "Type"))
				{

					var value = attribute.GetValue(property);
					if (at >= 0 && target.Attributes[at].GetValue(property) == value) continue;
					this.Run(eCommandType.update_attribute_inparts, this.Part(index), label, property, value);

				}
			}
		}

		#endregion
	}
}
