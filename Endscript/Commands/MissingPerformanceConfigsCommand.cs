using System;
using System.Linq;
using Nikki.Support.Underground2.Framework;
using Endscript.Core;
using Endscript.Enums;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;



namespace Endscript.Commands
{
	/// <summary>
	/// Command of type 'missing_performance_configs [filename] [random_car/default_car/empty/roll_over/ignore]'.
	/// Sets the editor's setting of what NFSU2 cars without a PerformanceConfig table get when files are saved:
	/// <see cref="PerformanceConfigManager.MissingTables"/>, which <see cref="SettingChanged"/> lets the editor keep.
	/// </summary>
	public class MissingPerformanceConfigsCommand : BaseCommand, ISingleParsable
	{
		private string _filename;
		private string _mode;

		public override eCommandType Type => eCommandType.missing_performance_configs;

		/// <summary>
		/// Called with the new value after the command changed the setting, so that the editor can store it as its own.
		/// </summary>
		public static Action<PerformanceConfigManager.MissingTableMode> SettingChanged { get; set; }

		public override void Prepare(string[] splits)
		{
			if (splits.Length != 3) throw new InvalidArgsNumberException(splits.Length, 3);

			this._filename = splits[1].ToUpperInvariant();
			this._mode = splits[2];
		}

		public override void Execute(CollectionMap map) => this.Apply(map.Profile);

		public void SingleExecution(BaseProfile profile) => this.Apply(profile);

		private void Apply(BaseProfile profile)
		{
			var mode = ParseMode(this._mode);
			var sdb = profile[this._filename];

			if (sdb is null)
			{

				throw new LookupFailException($"File {this._filename} was never loaded");

			}

			if (sdb.Database.GetManager("PerformanceConfigs") is not PerformanceConfigManager manager)
			{

				throw new LookupFailException($"File {this._filename} has no NFSU2 PerformanceConfigs");

			}

			// The setting is the editor's: it holds for every file from now on, this one included
			manager.SessionMissingTables = null;
			PerformanceConfigManager.MissingTables = mode;
			SettingChanged?.Invoke(mode);
		}

		// random_car, default_car, empty, roll_over; the names of the setting (RandomCar...) work too
		private static PerformanceConfigManager.MissingTableMode ParseMode(string value)
		{
			var name = value.Replace("_", String.Empty);

			if (name.Length > 0 && !name.All(Char.IsDigit) &&
				Enum.TryParse(name, true, out PerformanceConfigManager.MissingTableMode mode) && Enum.IsDefined(mode))
			{

				return mode;

			}

			throw new Exception($"Invalid parameter {value} passed to 'missing_performance_configs' command: use random_car, default_car, empty, roll_over or ignore");
		}
	}
}
