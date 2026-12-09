using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;



namespace Endscript.Helpers
{
	/// <summary>
	/// Minimal, format-preserving INI editor. Only the lines that need to change are touched:
	/// comments, blank lines, ordering, spacing and line endings of everything else are kept.
	/// Section and key names are matched case-insensitively.
	/// </summary>
	public static class IniEditor
	{
		// Inline comment: '//', ';' or '#' at the start of the value or preceded by whitespace,
		// so values like "http://site" or "a;b" are not cut.
		private static readonly Regex s_comment = new Regex(@"(?<=^|\s)(//|;|#)", RegexOptions.Compiled);

		/// <summary>
		/// Adds or updates <paramref name="key"/> in <paramref name="section"/> of the INI text.
		/// An empty <paramref name="section"/> targets loose keys placed before the first section.
		/// </summary>
		/// <param name="text">Current file contents; null or empty for a new file.</param>
		/// <param name="section">Section name without brackets, or empty for loose keys.</param>
		/// <param name="key">Key name.</param>
		/// <param name="value">New value.</param>
		/// <param name="comment">Optional inline comment, already starting with its delimiter (see
		/// <see cref="FormatComment"/>). Null keeps the comment an updated key already has.</param>
		/// <returns>Updated file contents.</returns>
		public static string AddOrUpdate(string text, string section, string key, string value, string comment = null)
		{
			text ??= String.Empty;
			section = section?.Trim() ?? String.Empty;
			key = key.Trim();
			value = value?.Trim() ?? String.Empty;

			var newline = text.Contains("\r\n") ? "\r\n" : text.Contains('\n') ? "\n" : "\r\n";
			var trailingNewline = text.Length == 0 || text.EndsWith('\n');

			var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
			if (lines.Count > 0 && lines[^1].Length == 0 && text.EndsWith('\n')) lines.RemoveAt(lines.Count - 1);
			if (text.Length == 0) lines.Clear();

			var spaced = UsesSpacedEquals(lines);
			var ranges = FindSectionRanges(lines, section); // [start, end) of each matching section body
			var updated = false;

			foreach (var (start, end) in ranges)
			{

				for (int i = start; i < end; ++i)
				{

					if (TryGetKey(lines[i], out var name) && String.Equals(name, key, StringComparison.OrdinalIgnoreCase))
					{

						lines[i] = ReplaceValue(lines[i], value, comment);
						updated = true;

					}

				}

			}

			if (!updated)
			{

				var entry = spaced ? $"{key} = {value}" : $"{key}={value}";
				if (!String.IsNullOrEmpty(comment)) entry += " " + comment;

				if (ranges.Count > 0)
				{

					// Insert after the last non-blank line of the first matching section
					var (start, end) = ranges[0];
					var at = end;
					while (at > start && String.IsNullOrWhiteSpace(lines[at - 1])) --at;
					lines.Insert(at, entry);

				}
				else if (section.Length == 0)
				{

					// No loose-key area yet (file starts with a section): put the key at the top
					lines.Insert(0, entry);
					if (lines.Count > 1 && !String.IsNullOrWhiteSpace(lines[1])) lines.Insert(1, String.Empty);

				}
				else
				{

					// New section at the end of the file
					if (lines.Count > 0 && !String.IsNullOrWhiteSpace(lines[^1])) lines.Add(String.Empty);
					lines.Add($"[{section}]");
					lines.Add(entry);

				}

			}

			var result = String.Join(newline, lines);
			if (trailingNewline && lines.Count > 0) result += newline;
			return result;
		}

		/// <summary>
		/// Removes <paramref name="key"/> from <paramref name="section"/> of the INI text, with the same matching as
		/// <see cref="AddOrUpdate"/>. Every line of the key goes (with its inline comment); the section stays, even
		/// when it gets empty.
		/// </summary>
		/// <param name="text">Current file contents.</param>
		/// <param name="section">Section name without brackets, or empty for loose keys.</param>
		/// <param name="key">Key name.</param>
		/// <param name="removed">True if the key was found.</param>
		/// <returns>Updated file contents.</returns>
		public static string RemoveKey(string text, string section, string key, out bool removed)
		{
			section = section?.Trim() ?? String.Empty;
			key = key.Trim();

			var lines = Split(text ?? String.Empty, out var newline, out var trailing);
			var ranges = FindSectionRanges(lines, section);
			removed = false;

			// Backwards, so that removed lines don't move the ranges still to be read
			for (int r = ranges.Count - 1; r >= 0; --r)
			{

				var (start, end) = ranges[r];

				for (int i = end - 1; i >= start; --i)
				{

					if (TryGetKey(lines[i], out var name) && String.Equals(name, key, StringComparison.OrdinalIgnoreCase))
					{

						lines.RemoveAt(i);
						removed = true;

					}

				}

			}

			return Join(lines, newline, trailing);
		}

		/// <summary>
		/// Removes <paramref name="section"/> from the INI text: its header and every line below it up to the next
		/// section, except a block of comments that is right above the next section's header after a blank line
		/// (which describes that section). Such a block above its own header goes with it. Every section of that
		/// name goes. An empty name removes the loose keys
		/// before the first section, and keeps the comments and blank lines there.
		/// </summary>
		/// <param name="text">Current file contents.</param>
		/// <param name="section">Section name without brackets, or empty for loose keys.</param>
		/// <param name="removed">True if the section was found.</param>
		/// <returns>Updated file contents.</returns>
		public static string RemoveSection(string text, string section, out bool removed)
		{
			section = section?.Trim() ?? String.Empty;

			var lines = Split(text ?? String.Empty, out var newline, out var trailing);
			removed = false;

			if (section.Length == 0)
			{

				foreach (var (start, end) in FindSectionRanges(lines, section))
				{

					for (int i = end - 1; i >= start; --i)
					{

						if (TryGetKey(lines[i], out _))
						{
							lines.RemoveAt(i);
							removed = true;
						}

					}

				}

				return Join(lines, newline, trailing);

			}

			// One section at a time, the last first, finding them again after each removal
			for (var ranges = FindSectionRanges(lines, section); ranges.Count > 0; ranges = FindSectionRanges(lines, section))
			{

				var (start, end) = ranges[^1];
				var header = start - 1;

				// Comments right above the next header, after a blank line, belong to the next section
				var at = end;

				if (end < lines.Count)
				{

					while (at > start && IsComment(lines[at - 1].Trim())) --at;
					if (at == end || at == start || !String.IsNullOrWhiteSpace(lines[at - 1])) at = end;

				}

				// Likewise, the comments right above this header, after a blank line, go with it
				var from = header;
				while (from > 0 && IsComment(lines[from - 1].Trim())) --from;
				if (from == header || from == 0 || !String.IsNullOrWhiteSpace(lines[from - 1])) from = header;

				lines.RemoveRange(from, at - from);
				removed = true;

			}

			return Join(lines, newline, trailing);
		}

		private static List<string> Split(string text, out string newline, out bool trailing)
		{
			newline = text.Contains("\r\n") ? "\r\n" : text.Contains('\n') ? "\n" : "\r\n";
			trailing = text.EndsWith('\n');

			var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
			if (lines.Count > 0 && lines[^1].Length == 0 && trailing) lines.RemoveAt(lines.Count - 1);
			if (text.Length == 0) lines.Clear();
			return lines;
		}

		private static string Join(List<string> lines, string newline, bool trailing)
		{
			var result = String.Join(newline, lines);
			if (trailing && lines.Count > 0) result += newline;
			return result;
		}

		/// <summary>
		/// Default delimiter put in front of a comment that does not start with one.
		/// </summary>
		public const string DefaultCommentDelimiter = "//";

		/// <summary>
		/// Makes an inline comment from a script argument: kept as is when it starts with a comment delimiter
		/// ('//', ';' or '#'), otherwise prefixed with <see cref="DefaultCommentDelimiter"/> and a space.
		/// </summary>
		/// <param name="comment">Comment argument; null or blank for none.</param>
		/// <returns>Comment with its delimiter, or null when there is none.</returns>
		public static string FormatComment(string comment)
		{
			if (String.IsNullOrWhiteSpace(comment)) return null;

			comment = comment.Trim();
			if (comment.Contains('\r') || comment.Contains('\n')) throw new ArgumentException("INI comment cannot contain line breaks");
			if (comment.StartsWith("//") || comment.StartsWith(';') || comment.StartsWith('#')) return comment;
			return DefaultCommentDelimiter + " " + comment;
		}

		/// <summary>
		/// Finds <paramref name="key"/> in <paramref name="section"/> of the INI text, using the same matching as
		/// <see cref="AddOrUpdate"/>: section and key names are case-insensitive, and an empty section means the
		/// loose keys before the first section. When the key is listed more than once, the first one is used.
		/// </summary>
		/// <param name="text">File contents; null or empty for a missing file.</param>
		/// <param name="section">Section name without brackets, or empty for loose keys.</param>
		/// <param name="key">Key name.</param>
		/// <param name="value">Value of the key, without its inline comment and surrounding spaces.</param>
		/// <returns>True if the key exists.</returns>
		public static bool TryGetValue(string text, string section, string key, out string value)
		{
			value = null;
			if (String.IsNullOrEmpty(text)) return false;

			section = section?.Trim() ?? String.Empty;
			key = key.Trim();

			var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));

			foreach (var (start, end) in FindSectionRanges(lines, section))
			{

				for (int i = start; i < end; ++i)
				{

					if (TryGetKey(lines[i], out var name) && String.Equals(name, key, StringComparison.OrdinalIgnoreCase))
					{

						var rest = lines[i][(lines[i].IndexOf('=') + 1)..];
						var match = s_comment.Match(rest);
						value = (match.Success ? rest[..match.Index] : rest).Trim();
						return true;

					}

				}

			}

			return false;
		}

		/// <summary>
		/// Returns body ranges [start, end) of all sections named <paramref name="section"/>;
		/// for an empty name, the loose-key area before the first section (if it has any lines).
		/// </summary>
		private static List<(int start, int end)> FindSectionRanges(List<string> lines, string section)
		{
			var result = new List<(int, int)>();
			var current = (string)null; // null = loose area
			var start = 0;

			for (int i = 0; i <= lines.Count; ++i)
			{

				var header = i < lines.Count ? GetSectionName(lines[i]) : null;
				if (i < lines.Count && header is null) continue;

				// Close the area that ends here
				var matches = current is null
					? section.Length == 0 && i > start
					: String.Equals(current, section, StringComparison.OrdinalIgnoreCase);

				if (matches) result.Add((start, i));

				current = header;
				start = i + 1;

			}

			return result;
		}

		private static string GetSectionName(string line)
		{
			var trimmed = line.Trim();
			if (!trimmed.StartsWith('[')) return null;
			var close = trimmed.IndexOf(']');
			return close < 0 ? null : trimmed[1..close].Trim();
		}

		private static bool IsComment(string trimmed) =>
			trimmed.StartsWith(';') || trimmed.StartsWith('#') || trimmed.StartsWith("//");

		private static bool TryGetKey(string line, out string key)
		{
			key = null;
			var trimmed = line.TrimStart();
			if (trimmed.Length == 0 || IsComment(trimmed) || trimmed.StartsWith('[')) return false;
			var eq = line.IndexOf('=');
			if (eq < 0) return false;
			key = line[..eq].Trim();
			return key.Length > 0;
		}

		/// <summary>
		/// Replaces the value of a key line, keeping indentation, spacing around '=' and the inline
		/// comment (or putting <paramref name="newComment"/> in its place). The comment stays in its original
		/// column when the new value fits.
		/// </summary>
		private static string ReplaceValue(string line, string value, string newComment = null)
		{
			var eq = line.IndexOf('=');
			var head = line[..(eq + 1)];
			var rest = line[(eq + 1)..];

			var match = s_comment.Match(rest);
			var region = match.Success ? rest[..match.Index] : rest;
			var comment = match.Success ? rest[match.Index..] : String.Empty;

			var lead = region.Length - region.TrimStart().Length;
			var leading = region[..lead];

			if (newComment != null)
			{

				if (comment.Length == 0) return head + leading + value + " " + newComment;
				comment = newComment;

			}

			if (comment.Length == 0) return head + leading + value;

			// Keep the comment column: pad to the old width, at least one space
			var width = region.Length - lead;
			var padding = Math.Max(1, width - value.Length);
			if (value.Length == 0 && leading.Length == 0) padding = Math.Max(padding, 1);
			return head + leading + value + new string(' ', padding) + comment;
		}

		private static bool UsesSpacedEquals(List<string> lines)
		{
			foreach (var line in lines)
			{

				if (!TryGetKey(line, out _)) continue;
				var eq = line.IndexOf('=');
				return eq > 0 && Char.IsWhiteSpace(line[eq - 1]);

			}

			return true; // default style for new files: "key = value"
		}
	}
}
