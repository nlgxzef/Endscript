using System;
using System.IO;
using System.Text;
using Endscript.Core;
using Endscript.Exceptions;
using Endscript.Helpers;



namespace Endscript.Commands
{
	/// <summary>
	/// Base of the INI commands of type '[command] [path] [section] [key] [value] ([comment])'.
	/// Path is relative to the game directory. Section can be given as Section or [Section];
	/// use "" (or []) as section for loose keys placed before the first section.
	/// The optional comment is written after the value. If it starts with a comment delimiter ('//', ';' or '#')
	/// it is written as is; otherwise "// " is put in front. Without it, an updated key keeps its comment.
	/// </summary>
	public abstract class IniCommand : BaseCommand
	{
		protected string _path;
		protected string _section;
		protected string _key;
		protected string _value;
		protected string _comment;

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 5 && splits.Length != 6) throw new InvalidArgsNumberException(splits.Length, 5, 6);

			this._path = splits[1];
			this._section = ParseSection(splits[2]);
			this._key = ParseKey(splits[3]);
			this._value = splits[4];
			this._comment = splits.Length == 6 ? IniEditor.FormatComment(splits[5]) : null;

			if (String.IsNullOrWhiteSpace(this._path)) throw new Exception("INI file path cannot be empty");
		}

		/// <summary>
		/// Section may be written with or without brackets: Main or [Main]; [] is the same as "" (loose keys).
		/// </summary>
		internal static string ParseSection(string token)
		{
			var section = token.Trim();
			if (section.StartsWith('[') && section.EndsWith(']')) section = section[1..^1].Trim();

			if (section.Contains('[') || section.Contains(']'))
				throw new Exception($"Section name {token} is invalid; use Section or [Section]");

			return section;
		}

		internal static string ParseKey(string token)
		{
			var key = token.Trim();

			if (key.Length == 0) throw new Exception("INI key cannot be empty");
			if (key.Contains('=')) throw new Exception($"INI key {key} cannot contain '='");
			if (key.StartsWith('[') || key.StartsWith(';') || key.StartsWith('#') || key.StartsWith("//"))
				throw new Exception($"INI key {key} cannot start with '[', ';', '#' or '//'");

			return key;
		}

		/// <summary>
		/// Full path of the INI file in the game directory.
		/// </summary>
		protected string GetFullPath(CollectionMap map) => Path.Combine(map.Profile.Directory, this._path);

		/// <summary>
		/// Reads an INI file; returns false if it does not exist.
		/// </summary>
		internal static bool TryRead(string path, out string text, out Encoding encoding)
		{
			text = String.Empty;
			encoding = new UTF8Encoding(false);

			path = SaveRedirect.Read(path);

			if (!File.Exists(path)) return false;

			using var sr = new StreamReader(path, new UTF8Encoding(false), true);
			text = sr.ReadToEnd();
			encoding = sr.CurrentEncoding;
			return true;
		}

		/// <summary>
		/// Writes an INI file, creating its folder if needed; read-only and hidden files are written in place
		/// and keep their encoding.
		/// </summary>
		protected static void Write(string path, string text, Encoding encoding)
		{
			using var save = new SaveTransaction();
			var target = SaveRedirect.Write(path);

			if (File.Exists(target))
			{

				// When saving to a temporary file, this is done only once the file gets replaced
				var attributes = File.GetAttributes(target);
				if (!save.Enabled && attributes.HasFlag(FileAttributes.ReadOnly)) File.SetAttributes(target, attributes & ~FileAttributes.ReadOnly);

			}
			else
			{

				var directory = Path.GetDirectoryName(target);
				if (!String.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

			}

			using (var fs = new FileStream(save.Stage(path), FileMode.OpenOrCreate, FileAccess.Write))
			{

				fs.SetLength(0);
				using var sw = new StreamWriter(fs, encoding);
				sw.Write(text);

			}

			save.Commit();
		}

		protected string Describe() => this._section.Length == 0
			? $"Key {this._key} (before the first section) in {this._path}"
			: $"Key {this._key} in section [{this._section}] of {this._path}";
	}
}
