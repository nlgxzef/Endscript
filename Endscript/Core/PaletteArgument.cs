using System;
using Endscript.Exceptions;
using Nikki.Reflection.Enum;
using Nikki.Support.Shared.Class;



namespace Endscript.Core
{
	/// <summary>
	/// The optional "fix_palette" argument of the commands that import .dds textures. The game stores the palettes
	/// of 4 and 8 bit textures as blue, green, red, alpha, and DDS files store them as red, green, blue, alpha;
	/// older versions copied the palette as it is. With the argument, red and blue are swapped on import. Without
	/// it, textures import as they always did, so older endscripts keep working.
	/// </summary>
	internal static class PaletteArgument
	{
		/// <summary>
		/// The argument, written after the command's last argument.
		/// </summary>
		public const string Keyword = "fix_palette";

		/// <summary>
		/// Reads the optional argument at the end of a command.
		/// </summary>
		/// <param name="splits">Arguments of the command, with the command first.</param>
		/// <param name="count">Number of arguments without the optional one.</param>
		/// <returns>True if the argument is given.</returns>
		public static bool Read(string[] splits, int count)
		{
			if (splits.Length == count) return false;

			if (splits.Length == count + 1)
			{

				if (String.Equals(splits[count], Keyword, StringComparison.OrdinalIgnoreCase)) return true;
				throw new Exception($"Unknown argument {splits[count]}: the only one allowed after the path is {Keyword}");

			}

			throw new InvalidArgsNumberException(splits.Length, count);
		}

		/// <summary>
		/// Swaps red and blue in the palette of a texture just imported, when the argument is given.
		/// </summary>
		/// <param name="tpk"><see cref="TPKBlock"/> with the texture.</param>
		/// <param name="key">Hash of the texture.</param>
		/// <param name="fix">True if the argument is given.</param>
		public static void Apply(TPKBlock tpk, uint key, bool fix)
		{
			if (fix) tpk.FindTexture(key, KeyType.BINKEY)?.FixPaletteColors();
		}
	}
}
