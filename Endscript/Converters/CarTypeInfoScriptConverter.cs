using CoreExtensions.Text;
using Nikki.Core;
using Nikki.Reflection.Abstract;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;



namespace Endscript.Converters
{
	/// <summary>
	/// Rewrites Underground 1 and Underground 2 CarTypeInfo commands written for the old Darius CarTypeInfo layout
	/// to the current one. It handles 'update_collection', 'static' and 'if collection_value_equals' lines on the
	/// CarTypeInfos manager; every other line is copied as it is. The field map is the embedded
	/// CarTypeInfoFieldMap.tsv (the same table as NFSU_CarTypeInfo_FieldMap.tsv).
	/// </summary>
	public static class CarTypeInfoScriptConverter
	{
		/// <summary>
		/// Prefix of lines the converter comments out.
		/// </summary>
		public const string CommentPrefix = "// [CarTypeInfo converter] ";

		private const string Manager = "CarTypeInfos";

		private enum Fix { None, FloatBitsToInt, IntToBoolean }

		private sealed class Target
		{
			public bool Drop;
			public string Reason;
			public string Group;
			public string SubPart;
			public string Property;
			public Fix Fix;
			public List<(string Group, string SubPart, string Property, string Op)> Copies = new();
		}

		/// <summary>
		/// What happened to one line.
		/// </summary>
		public sealed class Change
		{
			/// <summary>
			/// Line number, 1-based.
			/// </summary>
			public int Line { get; init; }

			/// <summary>
			/// Kind of change: Converted, Removed, Review or Unknown.
			/// </summary>
			public string Kind { get; init; }

			/// <summary>
			/// Explanation.
			/// </summary>
			public string Message { get; init; }

			/// <summary>
			/// Returns the change as one line of text.
			/// </summary>
			public override string ToString() => $"Line {this.Line}: {this.Kind}: {this.Message}";
		}

		/// <summary>
		/// Result of a conversion.
		/// </summary>
		public sealed class Result
		{
			/// <summary>
			/// Converted lines.
			/// </summary>
			public List<string> Lines { get; } = new List<string>();

			/// <summary>
			/// Every line that was changed or needs a look.
			/// </summary>
			public List<Change> Changes { get; } = new List<Change>();

			/// <summary>
			/// Number of lines rewritten to new names.
			/// </summary>
			public int Converted => this.Changes.Count(c => c.Kind == "Converted");

			/// <summary>
			/// Number of lines commented out.
			/// </summary>
			public int Removed => this.Changes.Count(c => c.Kind == "Removed");

			/// <summary>
			/// Number of lines that need a manual look.
			/// </summary>
			public int NeedsReview => this.Changes.Count(c => c.Kind == "Review" || c.Kind == "Unknown");

			/// <summary>
			/// Files included with 'append'; they are not converted and have to be converted on their own.
			/// </summary>
			public List<string> AppendedFiles { get; } = new List<string>();

			/// <summary>
			/// Returns a readable report of the conversion.
			/// </summary>
			public string Report()
			{
				var sb = new StringBuilder();
				sb.AppendLine($"{this.Converted} converted, {this.Removed} removed, {this.NeedsReview} to check by hand.");
				var added = this.Changes.Count(c => c.Kind == "Copies added");
				var dropped = this.Changes.Count(c => c.Kind == "Copies dropped");
				if (added > 0) sb.AppendLine($"{added} lines also got the side copies the old Darius wrote.");
				if (dropped > 0) sb.AppendLine($"{dropped} lines had side copies in the old Darius that were not repeated (see 'Copies dropped').");
				if (this.AppendedFiles.Count > 0)
					sb.AppendLine("Appended files are not converted with this file; convert them too: " + String.Join(", ", this.AppendedFiles));
				foreach (var change in this.Changes) sb.AppendLine(change.ToString());
				return sb.ToString();
			}
		}

		private static Dictionary<string, Dictionary<(string, string, string), Target>> _maps;

		private static Dictionary<(string, string, string), Target> GetMap(GameINT game)
		{
			if (_maps is null)
			{
				var maps = new Dictionary<string, Dictionary<(string, string, string), Target>>
				{
					["UG1"] = new Dictionary<(string, string, string), Target>(),
					["UG2"] = new Dictionary<(string, string, string), Target>(),
				};

				var asm = typeof(CarTypeInfoScriptConverter).Assembly;
				var name = asm.GetManifestResourceNames().First(n => n.EndsWith("CarTypeInfoFieldMap.tsv", StringComparison.Ordinal));
				using var reader = new StreamReader(asm.GetManifestResourceStream(name));
				reader.ReadLine(); // header

				string line;
				while ((line = reader.ReadLine()) != null)
				{
					// game, old_group, old_subpart, old_property, new_group, new_subpart, new_property, offset, status, note
					var c = line.Split('\t');
					if (c.Length < 10 || !maps.ContainsKey(c[0])) continue;

					var drop = c[8] == "drop";
					var target = new Target()
					{
						Drop = drop,
						Reason = c[9] switch
						{
							"not saved by old code" => "the old code never saved this field, so the command had no effect",
							"read-only now" => $"{c[6]} is read-only now and set by Darius",
							_ when c[9].StartsWith("padding", StringComparison.Ordinal) => "the old field wrote padding the game never reads",
							_ => c[9],
						},
						Group = c[4],
						SubPart = c[5],
						Property = c[6],
						Fix = c[9].Contains("Single -> Int32") ? Fix.FloatBitsToInt
							: c[9].Contains("-> eBoolean") ? Fix.IntToBoolean : Fix.None,
					};

					if (c.Length > 10 && c[10].Length > 0)
					{
						foreach (var copy in c[10].Split(';'))
						{
							var q = copy.Split('|');
							target.Copies.Add((q[0], q[1], q[2], q[3]));
						}
					}

					maps[c[0]][(c[1], c[2], c[3])] = target;
				}

				_maps = maps;
			}

			return game switch
			{
				GameINT.Underground1 => _maps["UG1"],
				GameINT.Underground2 => _maps["UG2"],
				_ => throw new ArgumentException($"Endscript conversion only supports Underground 1 and 2, not {game}"),
			};
		}

		private static Collectable NewCarTypeInfo(GameINT game) => game switch
		{
			GameINT.Underground1 => new Nikki.Support.Underground1.Class.CarTypeInfo(),
			GameINT.Underground2 => new Nikki.Support.Underground2.Class.CarTypeInfo(),
			_ => null,
		};

		// True if the field exists in the current classes: such a line is already in the new format
		private static bool IsCurrentField(Collectable sample, string group, string subpart, string property)
		{
			if (String.IsNullOrEmpty(group))
				return sample.GetAccessibles().Contains(property);

			var part = sample.GetSubPart(subpart, group);
			return part != null && part.GetAccessibles().Contains(property);
		}

		/// <summary>
		/// Converts a script file and writes the result to another file.
		/// </summary>
		/// <param name="input">Script to convert.</param>
		/// <param name="output">File to write the converted script to.</param>
		/// <param name="game">Game the script is for.</param>
		/// <returns>Result of the conversion.</returns>
		/// <param name="reproduceOldCopies">True to also write the side copies the old Darius wrote by mistake
		/// (see <see cref="Convert"/>).</param>
		public static Result ConvertFile(string input, string output, GameINT game, bool reproduceOldCopies = false)
		{
			var result = Convert(File.ReadAllLines(input), game, reproduceOldCopies);
			Core.SafeSave.Write(output, target => File.WriteAllLines(target, result.Lines));
			return result;
		}

		/// <summary>
		/// Converts lines of a script.
		/// </summary>
		/// <param name="lines">Lines of the script.</param>
		/// <param name="game">Game the script is for: <see cref="GameINT.Underground1"/> or
		/// <see cref="GameINT.Underground2"/>.</param>
		/// <param name="reproduceOldCopies">Some old fields also wrote their value, sometimes divided by 3 or 10, into
		/// other parts of the record (for example UG2 TOP_ENGINE torque into the Junkman upgrade). Those parts are their
		/// own fields now. False (default) drops these side copies, so only the field the script meant is set; true adds
		/// an update_collection line for each copy, which gives the exact result the old Darius gave.</param>
		/// <returns>Result of the conversion.</returns>
		public static Result Convert(IEnumerable<string> lines, GameINT game, bool reproduceOldCopies = false)
		{
			var map = GetMap(game);
			var sample = NewCarTypeInfo(game);
			var result = new Result();
			int number = 0;

			foreach (var raw in lines)
			{
				++number;
				var trimmed = raw.Trim();
				var indent = raw.Substring(0, raw.Length - raw.TrimStart().Length);

				if (trimmed.Length == 0 || trimmed.StartsWith("//") || trimmed.StartsWith('#') ||
					trimmed.StartsWith('{') || trimmed.StartsWith('}') || trimmed.StartsWith('['))
				{
					result.Lines.Add(raw);
					continue;
				}

				var tokens = trimmed.SmartSplitString().ToList();

				if (tokens.Count == 2 && tokens[0] == "append") result.AppendedFiles.Add(tokens[1]);

				// Position of the manager token and of the field tokens, per command
				int first; // index of the manager token
				switch (tokens[0])
				{
					case "update_collection" when tokens.Count == 6 || tokens.Count == 8: first = 2; break;
					case "static" when tokens.Count == 5: first = 2; break;
					case "if" when tokens.Count >= 2 && tokens[1] == "collection_value_equals" && (tokens.Count == 7 || tokens.Count == 9): first = 3; break;
					default: result.Lines.Add(raw); continue;
				}

				if (!String.Equals(tokens[first], Manager, StringComparison.Ordinal))
				{
					result.Lines.Add(raw);
					continue;
				}

				// Field tokens: static has no collection, the others have one before the field
				var fieldStart = tokens[0] == "static" ? first + 1 : first + 2;
				var valueIndex = tokens.Count - 1;
				var fieldCount = valueIndex - fieldStart; // 1 (property) or 3 (group, subpart, property)
				var key = fieldCount == 3
					? (tokens[fieldStart], tokens[fieldStart + 1], tokens[fieldStart + 2])
					: ("", "", tokens[fieldStart]);

				if (!map.TryGetValue(key, out var target))
				{
					if (IsCurrentField(sample, key.Item1, key.Item2, key.Item3))
					{
						result.Lines.Add(raw); // already new, or a name that did not change
					}
					else
					{
						result.Lines.Add(raw);
						result.Changes.Add(new Change() { Line = number, Kind = "Unknown", Message = $"{Describe(key)} is not an old or a current {game} CarTypeInfo field; left as is" });
					}
					continue;
				}

				if (target.Drop)
				{
					if (tokens[0] == "if")
					{
						result.Lines.Add(raw);
						result.Changes.Add(new Change() { Line = number, Kind = "Review", Message = $"condition on {Describe(key)}: {target.Reason}. Left as is; fix the if-statement by hand" });
						continue;
					}

					result.Lines.Add(indent + CommentPrefix + "removed, " + target.Reason + ": " + trimmed);
					result.Changes.Add(new Change() { Line = number, Kind = "Removed", Message = $"{Describe(key)}: {target.Reason}" });
					if (tokens[0] == "update_collection") AddCopies(result, tokens, fieldStart, tokens[valueIndex], target, reproduceOldCopies, indent, number);
					continue;
				}

				var newKey = (target.Group, target.SubPart, target.Property);
				var toSubPart = !String.IsNullOrEmpty(target.Group);

				if (tokens[0] == "static" && toSubPart)
				{
					result.Lines.Add(indent + CommentPrefix + $"needs review, static cannot set {Describe(newKey)} (a sub-part field); use update_collection per car: " + trimmed);
					result.Changes.Add(new Change() { Line = number, Kind = "Review", Message = $"static on {Describe(key)} now targets {Describe(newKey)}, which static cannot set; commented out" });
					continue;
				}

				var value = tokens[valueIndex];
				var valueNote = String.Empty;

				switch (target.Fix)
				{
					case Fix.FloatBitsToInt:
						if (Single.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
						{
							value = BitConverter.SingleToInt32Bits(f).ToString(CultureInfo.InvariantCulture);
							valueNote = $", value {tokens[valueIndex]} reinterpreted as int {value}";
						}
						break;

					case Fix.IntToBoolean:
						if (Int64.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
						{
							value = i == 0 ? "False" : "True";
							valueNote = $", value {tokens[valueIndex]} -> {value}";
						}
						break;
				}

				var rebuilt = tokens.Take(fieldStart).ToList();
				if (toSubPart) rebuilt.AddRange(new[] { target.Group, target.SubPart });
				rebuilt.Add(target.Property);
				rebuilt.Add(value);

				// Unchanged lines are copied exactly as written
				var unchanged = key == newKey && valueNote.Length == 0;
				result.Lines.Add(unchanged ? raw : indent + String.Join(" ", rebuilt.Select(Quote)));

				if (key != newKey || valueNote.Length > 0)
					result.Changes.Add(new Change() { Line = number, Kind = "Converted", Message = $"{Describe(key)} -> {Describe(newKey)}{valueNote}" });

				if (tokens[0] == "update_collection") AddCopies(result, tokens, fieldStart, tokens[valueIndex], target, reproduceOldCopies, indent, number);
			}

			return result;
		}

		private static void AddCopies(Result result, List<string> tokens, int fieldStart, string value, Target target,
			bool reproduce, string indent, int number)
		{
			if (target.Copies.Count == 0) return;

			var names = String.Join(", ", target.Copies.Select(c => Describe((c.Group, c.SubPart, c.Property)) + (c.Op == "*1/1" ? "" : $" (x {c.Op.Substring(1)})")));

			if (!reproduce)
			{
				result.Changes.Add(new Change() { Line = number, Kind = "Copies dropped", Message = $"the old Darius also wrote this value to {names}; those are their own fields now and are left alone" });
				return;
			}

			foreach (var (group, subpart, property, op) in target.Copies)
			{
				var copied = value;
				// op is "*p/q": the old code wrote value * p / q, computed in float
				var fraction = op.Substring(1).Split('/');
				var p = Single.Parse(fraction[0], CultureInfo.InvariantCulture);
				var q = Single.Parse(fraction[1], CultureInfo.InvariantCulture);

				if ((p != 1 || q != 1) && Single.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
				{
					copied = (f * p / q).ToString(CultureInfo.InvariantCulture);
				}

				var line = tokens.Take(fieldStart).Concat(new[] { group, subpart, property, copied });
				result.Lines.Add(indent + String.Join(" ", line.Select(Quote)));
			}

			result.Changes.Add(new Change() { Line = number, Kind = "Copies added", Message = $"also wrote {names}, as the old Darius did" });
		}

		private static string Describe((string Group, string SubPart, string Property) key) =>
			String.IsNullOrEmpty(key.Group) ? key.Property : $"{key.Group} {key.SubPart} {key.Property}";

		private static string Quote(string token) =>
			token.Length == 0 || token.Contains(' ') ? "\"" + token + "\"" : token;
	}
}
