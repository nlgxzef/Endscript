using System;
using System.Collections.Generic;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Exceptions;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'version [#.#.#.#] (forkname)'.
	/// A script made for a newer version, or for another fork of Binary, does not stop the parser by itself: the
	/// reason is put in <see cref="Mismatch"/>, and <see cref="EndScriptParser"/> asks whether to continue.
	/// </summary>
	public class VersionCommand : BaseCommand
	{
		/// <summary>
		/// Name of this fork, as written in the version command.
		/// </summary>
		public const string ForkName = "Binarius";

		private System.Version _version;
		private string _fork;

		public override eCommandType Type => eCommandType.version;

		/// <summary>
		/// Fork the script was made for, or null if it names none.
		/// </summary>
		public string ScriptFork => this._fork;

		/// <summary>
		/// Why the script may not work with this executable, or null if it matches.
		/// </summary>
		public string Mismatch { get; private set; }

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 2 && splits.Length != 3) throw new InvalidArgsNumberException(splits.Length, 2, 3);

			this.CheckValidVersion(splits[1]);
			this._fork = splits.Length == 3 ? splits[2] : null;

			var reasons = new List<string>();

			// Fork name idea taken from Binercover
			if (this._fork != null && !String.Equals(this._fork, ForkName, StringComparison.OrdinalIgnoreCase))
				reasons.Add($"The endscript says it was made for {this._fork}, not {ForkName}.");

			if (Version.Value != null && Version.Value.CompareTo(this._version) < 0)
				reasons.Add($"The endscript was made for version {this._version}, which is newer than this {ForkName} ({Version.Value}).");

			this.Mismatch = reasons.Count == 0 ? null : String.Join(Environment.NewLine, reasons);
		}

		public override void Execute(CollectionMap map)
		{
		}

		private void CheckValidVersion(string version)
		{
			try
			{

				this._version = new System.Version(version);

			}
			catch
			{

				throw new Exception($"Version stated is of invalid format");

			}
		}
	}
}
