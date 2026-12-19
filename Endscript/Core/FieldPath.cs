using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using CoreExtensions.Conversions;
using CoreExtensions.Reflection;
using Endscript.Exceptions;
using Nikki.Reflection.Abstract;
using Nikki.Reflection.Interface;



namespace Endscript.Core
{
	/// <summary>
	/// A field of a collection reached by the names between the collection and the field in a command:
	/// nothing for a top-level field, '[node] [subpart]' for a field of a sub-part, or any path shown in the
	/// editor's property grid, such as 'Layers [003] Fill Color'. List items are written as '[003]', '[3]' or '3'.
	/// </summary>
	public sealed class FieldPath
	{
		private static readonly Attribute[] _browsable = new Attribute[] { BrowsableAttribute.Yes };

		// One step of a path: the object and the descriptor through which the next object was read
		private readonly struct Step
		{
			public readonly object Owner;
			public readonly PropertyDescriptor Descriptor;

			public Step(object owner, PropertyDescriptor descriptor)
			{
				this.Owner = owner;
				this.Descriptor = descriptor;
			}
		}

		private readonly List<Step> _steps;
		private readonly IReflective _reflective; // the field belongs to a collection or a sub-part
		private readonly object _owner;
		private readonly PropertyDescriptor _descriptor;
		private readonly string _property;

		/// <summary>
		/// Name of the field, as written in the command.
		/// </summary>
		public string Property => this._property;

		/// <summary>
		/// Type of the field's value.
		/// </summary>
		public Type PropertyType { get; }

		private FieldPath(List<Step> steps, IReflective reflective, object owner, PropertyDescriptor descriptor, string property, Type type)
		{
			this._steps = steps;
			this._reflective = reflective;
			this._owner = owner;
			this._descriptor = descriptor;
			this._property = property;
			this.PropertyType = type;
		}

		/// <summary>
		/// Finds the field named by a path in a collection.
		/// </summary>
		/// <param name="collection">The collection.</param>
		/// <param name="path">Names between the collection and the field; may be empty.</param>
		/// <param name="property">Name of the field.</param>
		public static FieldPath Resolve(IReflective collection, IReadOnlyList<string> path, string property)
		{
			if (collection is null) throw new ArgumentNullException(nameof(collection));

			// The forms that existed before paths: a top-level field, and '[node] [subpart]'
			if (path.Count == 0) return Reflected(new List<Step>(), collection, property);

			if (path.Count == 2 && collection is Collectable c)
			{
				var part = c.GetSubPart(path[1], path[0]);
				if (part != null) return Reflected(new List<Step>(), part, property);

				// A node of the editor tree with a sub-part that isn't there
				if (c.GetAllNodes().Exists(_ => _.NodeName == path[0]))
					throw new LookupFailException($"SubPart named {path[1]} in node {path[0]} does not exist");
			}

			var steps = new List<Step>();
			object current = collection;
			object parent = null;
			PropertyDescriptor through = null;

			for (int i = 0; i < path.Count; ++i)
			{
				var name = path[i];

				// '[node] [subpart]' anywhere a collection is: nodes are groups of the editor tree, not fields
				if (current is Collectable collectable && i + 1 < path.Count &&
					collectable.GetSubPart(path[i + 1], name, out var sub) && sub != null)
				{
					steps.Clear(); // a sub-part is a reference, nothing has to be written back
					current = sub;
					parent = null;
					through = null;
					++i;
					continue;
				}

				var descriptor = Find(current, through, parent, name);
				if (descriptor is null) throw new LookupFailException($"{Describe(path, i)} does not exist");

				var next = descriptor.GetValue(current);
				if (next is null) throw new LookupFailException($"{Describe(path, i)} is empty");

				steps.Add(new Step(current, descriptor));
				parent = current;
				current = next;
				through = descriptor;
			}

			// A field of a collection or a sub-part keeps its rules (only fields marked as modifiable)
			if (current is IReflective reflective && current.GetFastProperty(property) != null)
			{
				return Reflected(steps, reflective, property);
			}

			var field = Find(current, through, parent, property);
			if (field is null) throw new LookupFailException($"Field or property named {property} does not exist in {Describe(path, path.Count - 1)}");

			return new FieldPath(steps, null, current, field, property, field.PropertyType);
		}

		private static FieldPath Reflected(List<Step> steps, IReflective owner, string property)
		{
			var info = owner.GetFastProperty(property);
			if (info is null) throw new LookupFailException($"Field or property named {property} does not exist");
			return new FieldPath(steps, owner, owner, null, property, info.PropertyType);
		}

		private static string Describe(IReadOnlyList<string> path, int last)
		{
			var names = new string[last + 1];
			for (int i = 0; i <= last; ++i) names[i] = path[i];
			return String.Join(" ", names);
		}

		// The fields the property grid shows for an object, as it gets them
		private static PropertyDescriptorCollection GetProperties(object value, PropertyDescriptor through, object parent)
		{
			var converter = through?.Converter ?? TypeDescriptor.GetConverter(value);
			var context = new Context(parent, through);

			if (converter != null && converter.GetPropertiesSupported(context))
			{
				var props = converter.GetProperties(context, value, _browsable);
				if (props != null) return props;
			}

			return TypeDescriptor.GetProperties(value, _browsable);
		}

		/// <summary>
		/// Fields below the top level of an object that a script can set, as paths (the names, then the field) and
		/// their values as text. Fields of sub-parts in the editor tree ('[node] [subpart]') are not included; walk
		/// those sub-parts on their own. A list's Count comes before its items, so the lines can be run in order.
		/// </summary>
		/// <param name="root">A collection or a sub-part.</param>
		public static IEnumerable<(string[] Path, string Value)> GetNestedFields(object root)
		{
			var result = new List<(string[], string)>();
			var visited = new HashSet<object>(ReferenceEqualityComparer.Instance) { root };
			Walk(root, null, null, new List<string>(), result, visited);
			return result;
		}

		private static void Walk(object value, PropertyDescriptor through, object parent, List<string> path,
			List<(string[], string)> result, HashSet<object> visited)
		{
			if (path.Count > 24) return;

			PropertyDescriptorCollection props;
			try { props = GetProperties(value, through, parent); }
			catch (Exception) { return; }

			// A list's Count first, so that its items exist when they are set
			var ordered = props.Cast<PropertyDescriptor>().OrderBy(_ => _ is Nikki.Utils.ListCountPropertyDescriptor ? 0 : 1).ToList();

			foreach (var prop in ordered)
			{
				// A list's capacity is not data (lists show it directly or through the item that holds them)
				if (prop.Name == "Capacity" && prop.PropertyType == typeof(int)) continue;

				// Sub-parts of a collection are reached through the editor tree
				if (path.Count == 0 && value is Collectable c && c.GetAllNodes().Exists(n => n.SubNodes.Exists(_ => _.NodeName == prop.Name))) continue;

				object child;
				try { child = prop.GetValue(value); }
				catch (Exception) { continue; }

				var type = prop.PropertyType ?? child?.GetType();
				if (type is null) continue;

				if (IsScalar(type))
				{
					// Top-level fields are written as before, by the caller
					if (path.Count == 0 || prop.IsReadOnly) continue;

					// A collection or sub-part lets scripts change only the fields marked for them
					if (value is IReflective reflective && value.GetFastProperty(prop.Name) != null &&
						!reflective.GetAccessibles().Contains(prop.Name)) continue;

					var names = new List<string>(path) { prop.Name };
					result.Add((names.ToArray(), child?.ToString() ?? String.Empty));
					continue;
				}

				if (child is null || child is Collectable) continue;
				if (!type.IsValueType && !visited.Add(child)) continue; // reached already, through another link

				var converter = prop.Converter;
				if (converter is null || !converter.GetPropertiesSupported(new Context(value, prop))) continue;

				path.Add(prop.Name);
				Walk(child, prop, value, path, result, visited);
				path.RemoveAt(path.Count - 1);
			}
		}

		private static bool IsScalar(Type type) =>
			type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal);

		private static PropertyDescriptor Find(object value, PropertyDescriptor through, object parent, string name)
		{
			var props = GetProperties(value, through, parent);

			foreach (PropertyDescriptor prop in props)
			{
				if (prop.Name == name) return prop;
			}

			foreach (PropertyDescriptor prop in props)
			{
				if (prop.DisplayName == name) return prop;
			}

			// List items: '[003]', '[3]' or '3', and from the end like C#: '[^1]' or '^1' is the last item
			if (TryIndexFromEnd(name, out int fromEnd))
			{
				int count = 0;

				foreach (PropertyDescriptor prop in props)
				{
					if (prop.Name.StartsWith("[") && TryIndex(prop.Name, out _)) ++count;
				}

				if (fromEnd < 1 || fromEnd > count) return null;
				name = (count - fromEnd).ToString(CultureInfo.InvariantCulture);
			}

			if (TryIndex(name, out int index))
			{
				foreach (PropertyDescriptor prop in props)
				{
					if (!TryIndex(prop.Name, out int other) || other != index) continue;

					// A numbered value is also found without the zeros before its number: '1' for '01'
					if (prop.Name.StartsWith("[") || (prop is Nikki.Utils.ValueListItemDescriptor && !name.StartsWith("["))) return prop;
				}
			}

			// List items by name: animations, their frames and texture pages of texture packs, and scenes of animation directories
			foreach (PropertyDescriptor prop in props)
			{
				if (!prop.Name.StartsWith("[") || !TryIndex(prop.Name, out _)) continue;

				object item;
				try { item = prop.GetValue(value); }
				catch (Exception) { continue; }

				if (IsNamed(item, name)) return prop; // the first item with the name, when several have it
			}

			return null;
		}

		// Fields that name a list item, in the order they are tried
		private static readonly string[] _itemNames = { "SceneName", "Name", "LiveryName", "TextureName", "NameHash" };

		/// <summary>
		/// True if a list item is the one a name gives: an animation or a frame by its name, a texture page by the name
		/// of its texture, or any of them by its key in hexadecimal. A name that was cut short in the file is also
		/// found by its full name, which the key is the hash of. Other items are found by the field that names them
		/// (SceneName, Name, LiveryName, TextureName or NameHash), or by its key in hexadecimal.
		/// </summary>
		public static bool IsNamed(object item, string name)
		{
			if (String.IsNullOrEmpty(name) || item is null) return false;

			string own;
			uint key;

			switch (item)
			{
				case Nikki.Support.Shared.Parts.TPKParts.AnimSlot anim: own = anim.Name; key = anim.BinKey; break;
				case Nikki.Support.Shared.Parts.TPKParts.FrameEntry frame: own = frame.Name; key = frame.BinKey; break;
				case Nikki.Support.Shared.Parts.TPKParts.TexturePage page: own = page.TextureName; key = page.TextureKey; break;
				default: return IsNamedByField(item, name);
			}

			if (name == own) return true;

			if (name.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
				UInt32.TryParse(name.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex)) return hex == key;

			return Nikki.Utils.Hashing.BinHash(name) == key;
		}

		/// <summary>
		/// The name a list item is found by (see <see cref="IsNamed"/>); null if it has none.
		/// </summary>
		public static string ItemName(object item)
		{
			switch (item)
			{
				case null: return null;
				case Nikki.Support.Shared.Parts.TPKParts.AnimSlot anim: return anim.Name;
				case Nikki.Support.Shared.Parts.TPKParts.FrameEntry frame: return frame.Name;
				case Nikki.Support.Shared.Parts.TPKParts.TexturePage page: return page.TextureName;
			}

			foreach (var field in _itemNames)
			{
				if (item.GetType().GetProperty(field)?.GetValue(item) is string own) return own.Length == 0 ? null : own;
			}

			return null;
		}

		/// <summary>
		/// True if a name in a path is read as a position ('3', '[003]', '^1' or '[^1]'), not as the name of an item.
		/// </summary>
		public static bool IsPosition(string name) => TryIndex(name, out _) || TryIndexFromEnd(name, out _);

		private static bool IsNamedByField(object item, string name)
		{
			foreach (var field in _itemNames)
			{
				if (item.GetType().GetProperty(field)?.GetValue(item) is not string own) continue;
				if (own.Length == 0) return false;
				if (name == own) return true;

				// By key: the name hashed either way, or a name shown as its key
				if (name.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
					UInt32.TryParse(name.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
				{
					return Nikki.Utils.Hashing.BinHash(own, UInt32.MaxValue) == hex || Nikki.Utils.Hashing.VltHash(own) == hex ||
						(own.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
						 UInt32.TryParse(own.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var shown) && shown == hex);
				}

				return false;
			}

			return false;
		}

		// '^1' or '[^1]': the position counted from the end, where 1 is the last item
		private static bool TryIndexFromEnd(string name, out int fromEnd)
		{
			var text = name.Length > 2 && name[0] == '[' && name[^1] == ']' ? name[1..^1] : name;
			fromEnd = 0;
			return text.Length > 1 && text[0] == '^' &&
				Int32.TryParse(text.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out fromEnd);
		}

		private static bool TryIndex(string name, out int index)
		{
			var text = name.Length > 2 && name[0] == '[' && name[^1] == ']' ? name[1..^1] : name;
			return Int32.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out index);
		}

		/// <summary>
		/// Gets the value of the field as text.
		/// </summary>
		public string GetValue()
		{
			if (this._reflective != null) return this._reflective.GetValue(this._property);
			return this._descriptor.GetValue(this._owner)?.ToString() ?? String.Empty;
		}

		/// <summary>
		/// Gets the value of the field.
		/// </summary>
		public object GetRawValue()
		{
			if (this._reflective != null) return this._reflective.GetFastProperty(this._property).GetValue(this._reflective);
			return this._descriptor.GetValue(this._owner);
		}

		/// <summary>
		/// Sets the field to a value, given as text or as a value of the field's type.
		/// </summary>
		public void SetValue(object value)
		{
			if (this._reflective != null)
			{
				// Checks that the field may be changed by scripts
				this._reflective.SetValue(this._property, value);
			}
			else
			{
				if (this._descriptor.IsReadOnly)
					throw new ArgumentException($"Field or property named {this._property} is read-only");

				this._descriptor.SetValue(this._owner, this.Convert(value));
			}

			// Values that are copies (structs) are written back into what holds them
			var child = this._reflective ?? this._owner;

			for (int i = this._steps.Count - 1; i >= 0; --i)
			{
				if (!child.GetType().IsValueType) break;
				var step = this._steps[i];
				step.Descriptor.SetValue(step.Owner, child);
				child = step.Owner;
			}
		}

		private object Convert(object value)
		{
			var type = this._descriptor.PropertyType;
			if (type is null || value is null || type.IsInstanceOfType(value)) return value;

			if (type.IsEnum) return Enum.Parse(type, value.ToString());

			try
			{
				return value.ReinterpretCast(type);
			}
			catch (Exception) when (value is string text && this._descriptor.Converter?.CanConvertFrom(typeof(string)) == true)
			{
				// Formats the editor shows, e.g. hexadecimal hashes
				return this._descriptor.Converter.ConvertFromInvariantString(text);
			}
		}

		private sealed class Context : ITypeDescriptorContext
		{
			public Context(object instance, PropertyDescriptor descriptor)
			{
				this.Instance = instance;
				this.PropertyDescriptor = descriptor;
			}

			public IContainer Container => null;
			public object Instance { get; }
			public PropertyDescriptor PropertyDescriptor { get; }
			public object GetService(Type serviceType) => null;
			public void OnComponentChanged() { }
			public bool OnComponentChanging() => true;
		}
	}
}
