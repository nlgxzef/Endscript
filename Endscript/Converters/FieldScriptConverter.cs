using CoreExtensions.Text;
using Nikki.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;



namespace Endscript.Converters
{
	/// <summary>
	/// Rewrites the fields Binarius 2.12 renamed or reinterpreted, in every supported game, in the lines of a script.
	/// It handles collection, career and texture commands that name a field; the table is the embedded
	/// EndscriptFieldMap.tsv. Used by <see cref="CarTypeInfoScriptConverter"/>, which runs the conversion of a whole
	/// script and of the scripts it appends.
	/// </summary>
	public static class FieldScriptConverter
	{
		/// <summary>
		/// Prefix of lines the converter comments out.
		/// </summary>
		public const string CommentPrefix = "// [Field converter] ";

		private enum Scope { Collection, InCareer, Texture }

		private enum Command { Set, Change, Static, If }

		private sealed class Action
		{
			public char Kind; // '=' keep, '-' remove, '?' review, 'r' rename
			public string[] Names;
			public string Fix; // null, int, float2int, low8, split16
		}

		private sealed class Rule
		{
			public HashSet<string> Games;
			public Scope Scope;
			public string Manager;
			public string Parent;
			public string Property;
			public Action Default;
			public Action Mistakes;
			public string Note;
		}

		private static List<Rule> _rules;

		private static string GameCode(GameINT game) => game switch
		{
			GameINT.Underground1 => "UG1",
			GameINT.Underground2 => "UG2",
			GameINT.MostWanted => "MW",
			GameINT.Carbon => "C",
			GameINT.Prostreet => "PS",
			GameINT.Undercover => "UC",
			GameINT.World => "W",
			GameINT.HotPursuit2 => "HP2",
			_ => String.Empty,
		};

		private static Action ParseAction(string text)
		{
			if (text == "=" || text == "-" || text == "?") return new Action() { Kind = text[0] };

			var parts = text.Split(':');
			return new Action()
			{
				Kind = 'r',
				Names = parts[0].Split('+'),
				Fix = parts.Length > 1 ? parts[1] : null,
			};
		}

		private static List<Rule> GetRules()
		{
			if (_rules != null) return _rules;

			var rules = new List<Rule>();
			var asm = typeof(FieldScriptConverter).Assembly;
			var name = asm.GetManifestResourceNames().First(n => n.EndsWith("EndscriptFieldMap.tsv", StringComparison.Ordinal));
			using var reader = new StreamReader(asm.GetManifestResourceStream(name));
			reader.ReadLine(); // header

			string line;
			while ((line = reader.ReadLine()) != null)
			{
				// game, scope, manager, parent, old_property, default, keep_mistakes, note
				var c = line.Split('\t');
				if (c.Length < 8) continue;

				var action = ParseAction(c[5]);
				rules.Add(new Rule()
				{
					Games = new HashSet<string>(c[0].Split(','), StringComparer.Ordinal),
					Scope = c[1] switch { "incareer" => Scope.InCareer, "texture" => Scope.Texture, _ => Scope.Collection },
					Manager = c[2],
					Parent = c[3],
					Property = c[4],
					Default = action,
					Mistakes = c[6].Length == 0 ? action : ParseAction(c[6]),
					Note = c[7],
				});
			}

			_rules = rules;
			return _rules;
		}

		private sealed class Parsed
		{
			public List<string> Tokens;
			public Scope Scope;
			public Command Command;
			public string Manager;
			public int FieldStart; // first path token
			public int PropertyIndex => this.Tokens.Count - 2;
			public IEnumerable<string> Path => this.Tokens.Skip(this.FieldStart).Take(this.PropertyIndex - this.FieldStart);
		}

		private static Parsed Parse(List<string> tokens)
		{
			var n = tokens.Count;
			var p = new Parsed() { Tokens = tokens };

			switch (tokens[0])
			{
				case "update_collection" when n >= 6:
					p.Scope = Scope.Collection; p.Command = Command.Set; p.Manager = tokens[2]; p.FieldStart = 4; return p;

				case "increase_collection" when n >= 6:
				case "decrease_collection" when n >= 6:
					p.Scope = Scope.Collection; p.Command = Command.Change; p.Manager = tokens[2]; p.FieldStart = 4; return p;

				case "static" when n == 5:
					p.Scope = Scope.Collection; p.Command = Command.Static; p.Manager = tokens[2]; p.FieldStart = 3; return p;

				case "update_incareer" when n >= 8:
					p.Scope = Scope.InCareer; p.Command = Command.Set; p.Manager = tokens[4]; p.FieldStart = 6; return p;

				case "update_texture" when n == 7:
					p.Scope = Scope.Texture; p.Command = Command.Set; p.Manager = tokens[2]; p.FieldStart = 5; return p;

				case "if" when n >= 2:
					switch (tokens[1])
					{
						case "collection_value_equals" when n >= 7:
							p.Scope = Scope.Collection; p.Command = Command.If; p.Manager = tokens[3]; p.FieldStart = 5; return p;

						case "incareer_value_equals" when n >= 9:
							p.Scope = Scope.InCareer; p.Command = Command.If; p.Manager = tokens[5]; p.FieldStart = 7; return p;

						case "texture_value_equals" when n == 8:
							p.Scope = Scope.Texture; p.Command = Command.If; p.Manager = tokens[3]; p.FieldStart = 6; return p;
					}
					return null;

				default:
					return null;
			}
		}

		private static Rule Find(GameINT game, Parsed p)
		{
			var code = GameCode(game);
			var property = p.Tokens[p.PropertyIndex];
			var path = p.Path.ToList();

			foreach (var rule in GetRules())
			{
				if (rule.Property != property || rule.Scope != p.Scope || !rule.Games.Contains(code)) continue;
				if (rule.Manager != "*" && !String.Equals(rule.Manager, p.Manager, StringComparison.Ordinal)) continue;

				if (rule.Parent.Length == 0 ? path.Count != 0 : !path.Contains(rule.Parent, StringComparer.Ordinal)) continue;

				return rule;
			}

			return null;
		}

		/// <summary>
		/// True if a command line names a field this converter rewrites for the game (in either mode).
		/// </summary>
		internal static bool Knows(List<string> tokens, GameINT game)
		{
			var p = Parse(tokens);
			return p != null && Find(game, p) != null;
		}

		private static string Quote(string token) =>
			token.Length == 0 || token.Contains(' ') ? "\"" + token + "\"" : token;

		private static string Describe(Parsed p)
		{
			var path = String.Join(" ", p.Path);
			return path.Length == 0 ? p.Tokens[p.PropertyIndex] : path + " " + p.Tokens[p.PropertyIndex];
		}

		/// <summary>
		/// Converts one line. Returns false if the line is not a command this converter handles, and then adds nothing;
		/// otherwise adds the converted lines and the changes to <paramref name="result"/>.
		/// </summary>
		internal static bool ConvertLine(string raw, string indent, List<string> tokens, int number, GameINT game,
			bool keepMistakes, CarTypeInfoScriptConverter.Result result)
		{
			var p = Parse(tokens);
			if (p is null) return false;

			var rule = Find(game, p);
			if (rule is null) return false;

			var action = keepMistakes ? rule.Mistakes : rule.Default;
			var trimmed = raw.Trim();
			var field = Describe(p);
			var why = rule.Note.Length == 0 ? String.Empty : ": " + rule.Note;

			void Review(string message)
			{
				result.Lines.Add(raw);
				result.Changes.Add(new CarTypeInfoScriptConverter.Change() { Line = number, Kind = "Review", Message = message });
			}

			switch (action.Kind)
			{
				case '=':
					result.Lines.Add(raw);
					return true;

				case '?':
					Review($"{field}{why}. Left as is");
					return true;

				case '-':
					if (p.Command == Command.If)
					{
						Review($"condition on {field}{why}. Left as is; fix the if-statement by hand");
						return true;
					}

					result.Lines.Add(indent + CommentPrefix + "removed, " + (rule.Note.Length == 0 ? "the field no longer exists" : rule.Note) + ": " + trimmed);
					result.Changes.Add(new CarTypeInfoScriptConverter.Change() { Line = number, Kind = "Removed", Message = field + why });
					return true;
			}

			var value = p.Tokens[p.Tokens.Count - 1];
			var head = p.Tokens.Take(p.PropertyIndex).ToList();
			string Line(string property, string newValue) => indent + String.Join(" ", head.Append(property).Append(newValue).Select(Quote));
			string Converted(string to, string note = "") => $"{field} -> {to}{note}";

			switch (action.Fix)
			{
				case "split16":
				{
					if (p.Command == Command.Set || p.Command == Command.Static)
					{
						if (Int64.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= Int32.MinValue && v <= UInt32.MaxValue)
						{
							var bits = (uint)v;
							var low = ((short)(bits & 0xFFFF)).ToString(CultureInfo.InvariantCulture);
							var high = ((short)(bits >> 16)).ToString(CultureInfo.InvariantCulture);
							result.Lines.Add(Line(action.Names[0], low));
							result.Lines.Add(Line(action.Names[1], high));
							result.Changes.Add(new CarTypeInfoScriptConverter.Change() { Line = number, Kind = "Converted", Message = Converted($"{action.Names[0]} {low} and {action.Names[1]} {high}", ", " + rule.Note) });
							return true;
						}

						Review($"{field} is now {action.Names[0]} and {action.Names[1]}{why}; the value {value} is not a whole number. Left as is");
						return true;
					}

					Review($"{field} is now {action.Names[0]} and {action.Names[1]}{why}; rewrite this line by hand. Left as is");
					return true;
				}

				case "float2int":
				{
					if (p.Command == Command.Change)
					{
						Review($"{field} is now {action.Names[0]}, a whole number, and the old Darius stored the bits of a float; an amount can't be converted. Left as is");
						return true;
					}

					if (Single.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
					{
						var bits = BitConverter.SingleToInt32Bits(f).ToString(CultureInfo.InvariantCulture);
						result.Lines.Add(Line(action.Names[0], bits));
						result.Changes.Add(new CarTypeInfoScriptConverter.Change() { Line = number, Kind = "Converted", Message = Converted(action.Names[0], $", value {value} reinterpreted as int {bits}") });
						return true;
					}

					break;
				}

				case "int":
				{
					if (Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d == Math.Floor(d) && d >= Int32.MinValue && d <= Int32.MaxValue)
					{
						var whole = ((int)d).ToString(CultureInfo.InvariantCulture);
						result.Lines.Add(Line(action.Names[0], whole));
						result.Changes.Add(new CarTypeInfoScriptConverter.Change() { Line = number, Kind = "Converted", Message = Converted(action.Names[0], whole == value ? "" : $", value {value} -> {whole}") });
						return true;
					}

					result.Lines.Add(Line(action.Names[0], value));
					result.Changes.Add(new CarTypeInfoScriptConverter.Change() { Line = number, Kind = "Review", Message = $"{field} -> {action.Names[0]}, which is a whole number now; the value {value} is not. Fix it by hand" });
					return true;
				}

				case "low8":
				{
					if (p.Command != Command.Change && UInt64.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var u))
					{
						var low = (u & 0xFF).ToString(CultureInfo.InvariantCulture);
						result.Lines.Add(Line(action.Names[0], low));
						var note = low == value ? "" : $", value {value} -> {low} ({rule.Note})";
						result.Changes.Add(new CarTypeInfoScriptConverter.Change() { Line = number, Kind = "Converted", Message = Converted(action.Names[0], note) });
						return true;
					}

					break;
				}
			}

			// Plain rename, or a value the fix could not read: renamed, value kept
			result.Lines.Add(Line(action.Names[0], value));
			result.Changes.Add(new CarTypeInfoScriptConverter.Change() { Line = number, Kind = "Converted", Message = Converted(action.Names[0]) });
			return true;
		}
	}
}
