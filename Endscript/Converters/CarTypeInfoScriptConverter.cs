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
	/// Converts scripts written for older Binarius versions. Two conversions can be picked (see
	/// <see cref="Conversions"/>):
	/// <list type="bullet">
	/// <item>Underground 1 and Underground 2 CarTypeInfo commands written for the old Darius CarTypeInfo layout
	/// (before Binarius 2.11). It handles 'update_collection', 'static' and 'if collection_value_equals' lines on the
	/// CarTypeInfos manager. The field map is the embedded CarTypeInfoFieldMap.tsv (the same table as
	/// NFSU_CarTypeInfo_FieldMap.tsv).</item>
	/// <item>Fields renamed or reinterpreted in Binarius 2.12, in every game (see <see cref="FieldScriptConverter"/>).</item>
	/// </list>
	/// Every other line is copied as it is.
	/// </summary>
	public static class CarTypeInfoScriptConverter
	{
		/// <summary>
		/// Prefix of lines the converter comments out.
		/// </summary>
		public const string CommentPrefix = "// [CarTypeInfo converter] ";

		/// <summary>
		/// Prefix of the comments the converter writes around appended scripts.
		/// </summary>
		public const string MarkerPrefix = "// [Endscript converter] ";

		/// <summary>
		/// Conversions to run on a script.
		/// </summary>
		[Flags]
		public enum Conversions
		{
			/// <summary>
			/// Nothing: lines are copied, appended scripts are still followed.
			/// </summary>
			None = 0,

			/// <summary>
			/// Old Underground 1 and Underground 2 CarTypeInfo fields (before Binarius 2.11).
			/// </summary>
			CarTypeInfo = 1,

			/// <summary>
			/// Fields renamed or reinterpreted in Binarius 2.12, in every game.
			/// </summary>
			Fields = 2,
		}

		/// <summary>
		/// True if the CarTypeInfo conversion supports the game (Underground 1 and Underground 2).
		/// </summary>
		public static bool SupportsCarTypeInfo(GameINT game) => game == GameINT.Underground1 || game == GameINT.Underground2;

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
			/// File the line is in, as its 'append' command names it, or null for the script converted.
			/// </summary>
			public string File { get; internal set; }

			/// <summary>
			/// Returns the change as one line of text.
			/// </summary>
			public override string ToString() => (this.File is null ? "" : this.File + ", ") + $"Line {this.Line}: {this.Kind}: {this.Message}";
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
		/// What to do with the scripts a converted script pulls in with 'append'.
		/// </summary>
		public enum AppendMode
		{
			/// <summary>
			/// Convert only the script; the files it appends are listed in <see cref="Result.AppendedFiles"/>.
			/// </summary>
			None,

			/// <summary>
			/// Write everything to one file: each 'append' line is commented out and the converted lines of the script
			/// it appends follow it, with the scripts those append in turn.
			/// </summary>
			Inline,

			/// <summary>
			/// Convert every appended script to a file of its own, next to it and named '&lt;name&gt;_converted', and
			/// point the 'append' lines of the converted scripts at the converted files.
			/// </summary>
			Separate,
		}

		/// <summary>
		/// One file of a <see cref="Conversion"/>.
		/// </summary>
		public sealed class FileResult
		{
			/// <summary>
			/// Full path of the script converted.
			/// </summary>
			public string Input { get; init; }

			/// <summary>
			/// Full path the converted script is saved to.
			/// </summary>
			public string Output { get; init; }

			/// <summary>
			/// Path of the script as the 'append' command names it, or null for the script the conversion started with.
			/// </summary>
			public string Name { get; init; }

			/// <summary>
			/// Result of the conversion.
			/// </summary>
			public Result Result { get; internal set; }
		}

		/// <summary>
		/// A script converted together with the scripts it appends; nothing is written until <see cref="Save"/>.
		/// </summary>
		public sealed class Conversion
		{
			/// <summary>
			/// Files to write; the first is the script the conversion started with.
			/// </summary>
			public List<FileResult> Files { get; } = new List<FileResult>();

			/// <summary>
			/// Number of lines rewritten to new names, in all files.
			/// </summary>
			public int Converted => this.Files.Sum(f => f.Result.Converted);

			/// <summary>
			/// Number of lines commented out, in all files.
			/// </summary>
			public int Removed => this.Files.Sum(f => f.Result.Removed);

			/// <summary>
			/// Number of lines that need a manual look, in all files.
			/// </summary>
			public int NeedsReview => this.Files.Sum(f => f.Result.NeedsReview);

			/// <summary>
			/// Appended files that were not converted (with <see cref="AppendMode.None"/>).
			/// </summary>
			public IEnumerable<string> AppendedFiles => this.Files.SelectMany(f => f.Result.AppendedFiles);

			/// <summary>
			/// Returns a readable report of the conversion.
			/// </summary>
			public string Report()
			{
				if (this.Files.Count == 1) return this.Files[0].Result.Report();

				var sb = new StringBuilder();
				sb.AppendLine($"{this.Converted} converted, {this.Removed} removed, {this.NeedsReview} to check by hand, in {this.Files.Count} files.");

				foreach (var file in this.Files)
				{
					sb.AppendLine();
					sb.AppendLine($"== {file.Name ?? Path.GetFileName(file.Input)}: {file.Input} -> {file.Output}");
					sb.Append(file.Result.Report());
				}

				return sb.ToString();
			}

			/// <summary>
			/// Writes every converted file.
			/// </summary>
			public void Save()
			{
				foreach (var file in this.Files)
				{
					Core.SafeSave.Write(file.Output, target => File.WriteAllLines(target, file.Result.Lines));
				}
			}
		}

		private enum ScriptKind { Script, Description, Invalid }

		// The same checks as EndScriptParser: .endxml files and files starting with [VERSN3] are description pages,
		// .endscript files need no header, and every other file has to start with [VERSN2]
		private static ScriptKind GetKind(string path, string[] lines, out int header)
		{
			header = -1;
			var ext = Path.GetExtension(path).ToLowerInvariant();
			if (ext == ".endxml") return ScriptKind.Description;
			if (ext == ".endscript") return ScriptKind.Script;

			var first = lines.Length > 0 ? lines[0] : null;
			if (first == "[VERSN3]") return ScriptKind.Description;
			if (first != "[VERSN2]") return ScriptKind.Invalid;

			header = 0;
			return ScriptKind.Script;
		}

		// Finds the file of an 'append' the way EndScriptParser does: relative to the folder of the script the launcher
		// runs, also in appended scripts. Returns the full path, or null if the path is not valid; problem says why the
		// file can't be followed.
		private static string Resolve(string rootDir, string path, out string[] lines, out int header, out string problem)
		{
			lines = null;
			header = -1;
			problem = null;
			string full;

			try
			{
				full = Path.GetFullPath(Path.Combine(rootDir, path));
			}
			catch (Exception)
			{
				problem = $"{path} is not a valid path";
				return null;
			}

			if (!File.Exists(full))
			{
				problem = $"{full} does not exist";
				return full;
			}

			lines = File.ReadAllLines(full);

			switch (GetKind(full, lines, out header))
			{
				case ScriptKind.Description: problem = $"{path} is a description page for the mod launcher, not a script"; break;
				case ScriptKind.Invalid: problem = $"{path} does not start with [VERSN2], so Endscript can't read it"; break;
			}

			return full;
		}

		// Appended scripts a script pulls in, nested ones included: full paths, each once, without the script itself
		private static List<string> FindAppends(string root)
		{
			var rootDir = Path.GetDirectoryName(root);
			var found = new List<string>();
			var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root };

			void Visit(string[] lines)
			{
				foreach (var raw in lines)
				{
					var trimmed = raw.Trim();
					if (!trimmed.StartsWith("append", StringComparison.Ordinal)) continue;

					var args = Core.EndArguments.Split(trimmed);
					if (args.Length != 2 || args[0] != "append") continue;

					var full = Resolve(rootDir, args[1], out var appended, out _, out var problem);
					if (problem != null || !seen.Add(full)) continue;

					found.Add(full);
					Visit(appended);
				}
			}

			Visit(File.ReadAllLines(root));
			return found;
		}

		/// <summary>
		/// Returns the scripts a script pulls in with 'append', nested ones included, as full paths. Files that don't
		/// exist or aren't scripts are left out.
		/// </summary>
		/// <param name="input">Script to look at.</param>
		/// <returns>Full paths of the appended scripts, each once.</returns>
		public static List<string> FindAppendedFiles(string input) => FindAppends(Path.GetFullPath(input));

		/// <summary>
		/// Converts a script and, depending on <paramref name="mode"/>, the scripts it appends. Nothing is written:
		/// call <see cref="Conversion.Save"/>.
		/// <para>
		/// Paths of 'append' are read relative to the folder of the script converted, also in appended scripts, as
		/// Endscript reads them. Appended paths written by the converter are relative to the folder of
		/// <paramref name="output"/>. A file that appends a script it is itself appended from (a cycle, which Endscript
		/// would follow without end) is not followed again and is listed for review.
		/// </para>
		/// </summary>
		/// <param name="input">Script to convert.</param>
		/// <param name="output">File to save the converted script to.</param>
		/// <param name="game">Game the script is for.</param>
		/// <param name="reproduceOldCopies">See <see cref="Convert(IEnumerable{string}, GameINT, bool)"/>.</param>
		/// <param name="mode">What to do with appended scripts.</param>
		/// <returns>The converted files.</returns>
		public static Conversion ConvertWithAppends(string input, string output, GameINT game, bool reproduceOldCopies, AppendMode mode) =>
			ConvertWithAppends(input, output, game, Conversions.CarTypeInfo, reproduceOldCopies, mode);

		/// <summary>
		/// Converts a script and, depending on <paramref name="mode"/>, the scripts it appends, with the conversions
		/// picked. Nothing is written: call <see cref="Conversion.Save"/>. See
		/// <see cref="ConvertWithAppends(string, string, GameINT, bool, AppendMode)"/> for how appended scripts are
		/// followed.
		/// </summary>
		/// <param name="input">Script to convert.</param>
		/// <param name="output">File to save the converted script to.</param>
		/// <param name="game">Game the script is for.</param>
		/// <param name="what">Conversions to run. The CarTypeInfo conversion is skipped for games other than
		/// Underground 1 and Underground 2.</param>
		/// <param name="keepMistakes">True to reproduce the exact result the old Darius gave, mistakes included:
		/// the side copies of old CarTypeInfo fields and the fields the old Darius read and wrote at the wrong place.
		/// False (default) converts to what the script meant.</param>
		/// <param name="mode">What to do with appended scripts.</param>
		/// <returns>The converted files.</returns>
		public static Conversion ConvertWithAppends(string input, string output, GameINT game, Conversions what, bool keepMistakes, AppendMode mode)
		{
			var reproduceOldCopies = keepMistakes;
			var root = Path.GetFullPath(input);
			var rootDir = Path.GetDirectoryName(root);
			var outFull = Path.GetFullPath(output);
			var outDir = Path.GetDirectoryName(outFull);
			var conversion = new Conversion();
			var comparer = StringComparer.OrdinalIgnoreCase;

			if (mode == AppendMode.None)
			{
				conversion.Files.Add(new FileResult() { Input = root, Output = outFull, Result = Convert(File.ReadAllLines(root), game, what, reproduceOldCopies, null) });
				return conversion;
			}

			var inputs = new HashSet<string>(FindAppends(root), comparer) { root };
			if (inputs.Contains(outFull))
				throw new ArgumentException($"The converted script would overwrite {outFull}, which is one of the scripts converted. Save it under another name.");

			var chain = new List<string>(); // scripts being converted, from the first one down to the current one

			// An append that is not followed: kept, pointing at the same file from the folder of the converted script
			void Keep(Result result, string raw, string indent, string path, string full, int number, string problem)
			{
				result.Changes.Add(new Change() { Line = number, Kind = "Review", Message = $"append not followed: {problem}" });

				if (full is null || comparer.Equals(rootDir, outDir))
				{
					result.Lines.Add(raw);
					return;
				}

				var moved = Path.GetRelativePath(outDir, full);
				result.Lines.Add(indent + "append " + (Core.EndArguments.Quote(moved, false) ?? "\"" + moved + "\""));
				result.Changes.Add(new Change() { Line = number, Kind = "Appended", Message = $"path {path} -> {moved}, for the folder of the converted script" });
			}

			if (mode == AppendMode.Inline)
			{
				Result Inline(string path, string[] lines, string name)
				{
					chain.Add(path);

					var result = Convert(lines, game, what, reproduceOldCopies, (parent, raw, indent, appended, number) =>
					{
						var full = Resolve(rootDir, appended, out var inner, out var header, out var problem);

						if (problem is null && chain.Contains(full, comparer))
						{
							// Following it would never end, in Endscript as well
							parent.Lines.Add(indent + MarkerPrefix + "removed, append cycle, the file is already being appended: " + raw.Trim());
							parent.Changes.Add(new Change() { Line = number, Kind = "Review", Message = $"{appended} is already being appended above this line; Endscript would append it without end, so the line is commented out" });
							return;
						}

						if (problem != null)
						{
							Keep(parent, raw, indent, appended, full, number, problem);
							return;
						}

						parent.Lines.Add(indent + MarkerPrefix + "appended below: " + raw.Trim());
						parent.Changes.Add(new Change() { Line = number, Kind = "Appended", Message = $"{appended} converted and placed below this line" });

						if (header >= 0) inner[header] = MarkerPrefix + "header of " + appended + ": " + inner[header];

						var converted = Inline(full, inner, appended);
						foreach (var line in converted.Lines) parent.Lines.Add(line.Length == 0 ? line : indent + line);
						parent.Changes.AddRange(converted.Changes);
						parent.AppendedFiles.AddRange(converted.AppendedFiles);

						parent.Lines.Add(indent + MarkerPrefix + "end of " + appended);
					});

					foreach (var change in result.Changes) change.File ??= name;
					chain.RemoveAt(chain.Count - 1);
					return result;
				}

				conversion.Files.Add(new FileResult() { Input = root, Output = outFull, Result = Inline(root, File.ReadAllLines(root), null) });
				return conversion;
			}

			// Separate files: <name>_converted next to each appended script, never one of the scripts converted
			var outputs = new Dictionary<string, string>(comparer) { [root] = outFull };
			var used = new HashSet<string>(inputs, comparer) { outFull };

			string OutputFor(string full)
			{
				if (outputs.TryGetValue(full, out var known)) return known;

				var stem = Path.Combine(Path.GetDirectoryName(full), Path.GetFileNameWithoutExtension(full) + "_converted");
				var ext = Path.GetExtension(full);
				var candidate = stem + ext;
				for (int n = 2; used.Contains(candidate); ++n) candidate = stem + n.ToString(CultureInfo.InvariantCulture) + ext;

				used.Add(candidate);
				outputs[full] = candidate;
				return candidate;
			}

			void Separate(string path, string[] lines, string name)
			{
				chain.Add(path);
				var file = new FileResult() { Input = path, Output = OutputFor(path), Name = name };
				conversion.Files.Add(file);

				file.Result = Convert(lines, game, what, reproduceOldCopies, (parent, raw, indent, appended, number) =>
				{
					var full = Resolve(rootDir, appended, out var inner, out _, out var problem);

					if (problem != null)
					{
						Keep(parent, raw, indent, appended, full, number, problem);
						return;
					}

					var target = OutputFor(full);
					var relative = Path.GetRelativePath(outDir, target);
					parent.Lines.Add(indent + "append " + (Core.EndArguments.Quote(relative, false) ?? "\"" + relative + "\""));
					parent.Changes.Add(new Change() { Line = number, Kind = "Appended", Message = $"{appended} -> {relative}" });

					if (chain.Contains(full, comparer))
					{
						parent.Changes.Add(new Change() { Line = number, Kind = "Review", Message = $"append cycle: {appended} is already being appended above this line, so Endscript would append it without end, as with the original scripts" });
					}
					else if (!conversion.Files.Any(f => comparer.Equals(f.Input, full)))
					{
						Separate(full, inner, appended);
					}
				});

				chain.RemoveAt(chain.Count - 1);
			}

			Separate(root, File.ReadAllLines(root), null);
			return conversion;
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
		public static Result Convert(IEnumerable<string> lines, GameINT game, bool reproduceOldCopies = false) =>
			Convert(lines, game, Conversions.CarTypeInfo, reproduceOldCopies, null);

		/// <summary>
		/// Converts lines of a script with the conversions picked.
		/// </summary>
		/// <param name="lines">Lines of the script.</param>
		/// <param name="game">Game the script is for.</param>
		/// <param name="what">Conversions to run.</param>
		/// <param name="keepMistakes">See <see cref="ConvertWithAppends(string, string, GameINT, Conversions, bool, AppendMode)"/>.</param>
		/// <returns>Result of the conversion.</returns>
		public static Result Convert(IEnumerable<string> lines, GameINT game, Conversions what, bool keepMistakes) =>
			Convert(lines, game, what, keepMistakes, null);

		// onAppend gets the result, the line, its indent, the path and the number of each 'append' line with one path,
		// and writes what replaces it; null keeps the line and lists the file in AppendedFiles
		private static Result Convert(IEnumerable<string> lines, GameINT game, Conversions what, bool reproduceOldCopies,
			Action<Result, string, string, string, int> onAppend)
		{
			var cti = what.HasFlag(Conversions.CarTypeInfo) && SupportsCarTypeInfo(game);
			var fields = what.HasFlag(Conversions.Fields);
			var map = cti ? GetMap(game) : null;
			var sample = cti ? NewCarTypeInfo(game) : null;
			var result = new Result();
			int number = 0;

			foreach (var raw in lines)
			{
				++number;
				var before = result.Lines.Count;

				if (ConvertLine(raw, number, game, cti, fields, map, sample, reproduceOldCopies, onAppend, result) && fields)
				{
					// The CarTypeInfo conversion wrote its lines: run the field conversion on each of them
					var written = result.Lines.GetRange(before, result.Lines.Count - before);
					result.Lines.RemoveRange(before, written.Count);

					foreach (var line in written)
					{
						var trimmed = line.Trim();
						var indent = line.Substring(0, line.Length - line.TrimStart().Length);

						if (trimmed.Length == 0 || trimmed.StartsWith("//") ||
							!FieldScriptConverter.ConvertLine(line, indent, trimmed.SmartSplitString().ToList(), number, game, reproduceOldCopies, result))
						{
							result.Lines.Add(line);
						}
					}
				}
			}

			return result;
		}

		// Converts one line into result. Returns true if the field conversion may run on the lines written (false for
		// appends, which are converted on their own)
		private static bool ConvertLine(string raw, int number, GameINT game, bool cti, bool fields,
			Dictionary<(string, string, string), Target> map, Collectable sample, bool reproduceOldCopies,
			Action<Result, string, string, string, int> onAppend, Result result)
		{
			{
				var trimmed = raw.Trim();
				var indent = raw.Substring(0, raw.Length - raw.TrimStart().Length);

				if (trimmed.Length == 0 || trimmed.StartsWith("//") || trimmed.StartsWith('#') ||
					trimmed.StartsWith('{') || trimmed.StartsWith('}') || trimmed.StartsWith('['))
				{
					result.Lines.Add(raw);
					return true;
				}

				var tokens = trimmed.SmartSplitString().ToList();

				if (tokens[0] == "append")
				{
					// Arguments as the parser reads them
					var args = Core.EndArguments.Split(trimmed);

					if (args.Length == 2 && onAppend != null)
					{
						onAppend(result, raw, indent, args[1], number);
						return false;
					}

					if (args.Length == 2) result.AppendedFiles.Add(args[1]);
					result.Lines.Add(raw);
					return false;
				}

				// Position of the manager token and of the field tokens, per command
				int first; // index of the manager token
				switch (tokens[0])
				{
					case "update_collection" when tokens.Count == 6 || tokens.Count == 8: first = 2; break;
					case "static" when tokens.Count == 5: first = 2; break;
					case "if" when tokens.Count >= 2 && tokens[1] == "collection_value_equals" && (tokens.Count == 7 || tokens.Count == 9): first = 3; break;
					default: result.Lines.Add(raw); return true;
				}

				if (!cti || !String.Equals(tokens[first], Manager, StringComparison.Ordinal))
				{
					result.Lines.Add(raw);
					return true;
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
					else if (FieldScriptConverter.Knows(tokens, game))
					{
						result.Lines.Add(raw); // a field Binarius 2.12 renamed
						if (!fields) result.Changes.Add(new Change() { Line = number, Kind = "Review", Message = $"{Describe(key)} was renamed in Binarius 2.12; convert the Endscript fields too" });
					}
					else
					{
						result.Lines.Add(raw);
						result.Changes.Add(new Change() { Line = number, Kind = "Unknown", Message = $"{Describe(key)} is not an old or a current {game} CarTypeInfo field; left as is" });
					}
					return true;
				}

				if (target.Drop)
				{
					if (tokens[0] == "if")
					{
						result.Lines.Add(raw);
						result.Changes.Add(new Change() { Line = number, Kind = "Review", Message = $"condition on {Describe(key)}: {target.Reason}. Left as is; fix the if-statement by hand" });
						return true;
					}

					result.Lines.Add(indent + CommentPrefix + "removed, " + target.Reason + ": " + trimmed);
					result.Changes.Add(new Change() { Line = number, Kind = "Removed", Message = $"{Describe(key)}: {target.Reason}" });
					if (tokens[0] == "update_collection") AddCopies(result, tokens, fieldStart, tokens[valueIndex], target, reproduceOldCopies, indent, number);
					return true;
				}

				var newKey = (target.Group, target.SubPart, target.Property);
				var toSubPart = !String.IsNullOrEmpty(target.Group);

				if (tokens[0] == "static" && toSubPart)
				{
					result.Lines.Add(indent + CommentPrefix + $"needs review, static cannot set {Describe(newKey)} (a sub-part field); use update_collection per car: " + trimmed);
					result.Changes.Add(new Change() { Line = number, Kind = "Review", Message = $"static on {Describe(key)} now targets {Describe(newKey)}, which static cannot set; commented out" });
					return true;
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

			return true;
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
