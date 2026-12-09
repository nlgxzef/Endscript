using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CoreExtensions.Text;
using Endscript.Enums;



namespace Endscript.Core
{
	/// <summary>
	/// Splits script lines into arguments, and writes values as arguments.
	/// <para>
	/// Arguments are separated by spaces, and an argument with spaces is put in double quotes. In text arguments
	/// (strings, labels, descriptions, options, messages and the values of fields, see <see cref="IsText"/>) a quote
	/// can be escaped with a backslash: <c>\"</c> is a quote inside the argument, and <c>\\"</c> is one backslash and
	/// a quote that ends it. Backslashes are escaped only right before a quote, the same as in Windows command lines.
	/// Other arguments, like file names, paths and INI values, are read as they always were, so a single backslash
	/// before a quote stays a backslash there.
	/// </para>
	/// </summary>
	public static class EndArguments
	{
		/// <summary>
		/// Splits a line into its arguments.
		/// </summary>
		/// <param name="line">Line to split.</param>
		/// <returns>Arguments of the line.</returns>
		public static string[] Split(string line)
		{
			if (String.IsNullOrWhiteSpace(line)) return new string[0];

			var result = new List<string>();
			var token = new List<(char Value, bool Quote)>();
			bool quoted = false;
			bool escapes = IsText(result, 0);

			void Flush()
			{
				if (token.Count == 0) return;

				// Only the quotes around the whole argument are removed, as before
				var inner = token.Count >= 2 && token[0].Quote && token[^1].Quote ? token.Skip(1).Take(token.Count - 2) : token;
				result.Add(new string(inner.Select(_ => _.Value).ToArray()));
				token.Clear();
				escapes = IsText(result, result.Count);
			}

			for (int i = 0; i < line.Length; ++i)
			{

				var c = line[i];

				if (c == ' ' && !quoted)
				{

					Flush();
					continue;

				}

				if (c == '\\' && escapes)
				{

					int run = 0;
					while (i + run < line.Length && line[i + run] == '\\') ++run;

					if (i + run < line.Length && line[i + run] == '"')
					{

						for (int k = 0; k < run / 2; ++k) token.Add(('\\', false));

						if (run % 2 == 0)
						{

							token.Add(('"', true));
							quoted = !quoted;

						}
						else token.Add(('"', false)); // escaped

						i += run;

					}
					else
					{

						for (int k = 0; k < run; ++k) token.Add(('\\', false));
						i += run - 1;

					}

					continue;

				}

				if (c == '"') quoted = !quoted;
				token.Add((c, c == '"'));

			}

			// A quote that is never closed: read the line as before, which doesn't split it at all
			if (quoted) return line.SmartSplitString().ToArray();

			Flush();
			return result.ToArray();
		}

		/// <summary>
		/// True if an argument is text, which can have escaped quotes.
		/// </summary>
		/// <param name="previous">Arguments before it.</param>
		/// <param name="index">Index of the argument; 0 is the command.</param>
		public static bool IsText(IReadOnlyList<string> previous, int index)
		{
			// A command name never has quotes; a line that doesn't start with one is a combobox or checkbox option
			if (index == 0) return true;

			var command = previous[0];

			if (!Enum.TryParse(command, out eCommandType type) || !Enum.IsDefined(typeof(eCommandType), type)) return true;

			switch (type)
			{
				case eCommandType.watermark:
				case eCommandType.infobox:
				case eCommandType.checkbox:
				case eCommandType.combobox:
					return true;

				// The value, after the names before it ([node] [subpart] [property] are names, never with quotes)
				case eCommandType.update_collection: return index >= 5;
				case eCommandType.update_incareer: return index >= 7;
				case eCommandType.@static: return index >= 4;
				case eCommandType.update_texture: return index >= 6;
				case eCommandType.update_string: return index >= 6;

				// The label and the text
				case eCommandType.add_string:
				case eCommandType.add_or_update_string:
					return index >= 5;

				// The comment; INI values are often paths, so they are read as before
				case eCommandType.add_ini:
				case eCommandType.update_ini:
				case eCommandType.add_or_update_ini:
					return index >= 5;

				// Part fields, attribute values, and the text find and replace use
				case eCommandType.update_inparts: return index >= 6; // [property] [value], or [struct] [property] [value]
				case eCommandType.update_attribute_inparts: return index >= 7;
				case eCommandType.add_attribute_inparts: return index >= 6;
				case eCommandType.add_custom_attribute_inparts: return index >= 7;
				case eCommandType.update_custom_attribute_inparts: return index >= 6;
				case eCommandType.replace_inparts: return index >= 6;

				case eCommandType.@if:
					if (previous.Count < 2) return false;
					return previous[1] switch
					{
						"collection_value_equals" => index >= 6,
						"string_value_equals" => index >= 7,
						"texture_value_equals" => index >= 7,
						"incareer_value_equals" => index >= 8,
						"inparts_value_equals" => index >= 7, // [property] [value], or [struct] [property] [value]
						"attribute_inparts_value_equals" => index >= 8,
						"custom_attribute_inparts_value_equals" => index >= 7,
						_ => false,
					};

				default:
					return false;
			}
		}

		/// <summary>
		/// Writes a value as an argument of a script line. Values that can be written as before are; others get
		/// their quotes escaped, which only text arguments read.
		/// </summary>
		/// <param name="value">Value to write.</param>
		/// <param name="text">True if the argument is text (see <see cref="IsText"/>).</param>
		/// <returns>The argument, or null if the value can't be one: a line break, or quotes in an argument that
		/// isn't text.</returns>
		public static string Quote(string value, bool text)
		{
			value ??= String.Empty;

			if (value.IndexOfAny(new[] { '\r', '\n' }) >= 0) return null;

			// Lines are trimmed, so a value at the end of a line keeps whitespace at its ends only in quotes
			if (value.Length > 0 && value.Trim() == value && ReadsAs(value, value, text)) return value;

			var quoted = "\"" + value + "\"";
			if (ReadsAs(quoted, value, text)) return quoted;

			if (!text) return null;

			var escaped = Escape(value);
			return ReadsAs(escaped, value, true) ? escaped : null;
		}

		private static string Escape(string value)
		{
			var sb = new StringBuilder("\"");
			int run = 0;

			foreach (var c in value)
			{

				if (c == '\\')
				{

					++run;
					continue;

				}

				sb.Append('\\', c == '"' ? run * 2 + 1 : run);
				sb.Append(c);
				run = 0;

			}

			sb.Append('\\', run * 2); // before the closing quote
			sb.Append('"');
			return sb.ToString();
		}

		// Read in a line where the argument is text (an infobox) or not (a file name of delete)
		private static bool ReadsAs(string argument, string value, bool text)
		{
			var read = Split((text ? "infobox " : "delete ") + argument + " x");
			return read.Length == 3 && read[1] == value;
		}
	}
}
