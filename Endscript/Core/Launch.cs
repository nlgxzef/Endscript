using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Endscript.Enums;
using Endscript.Helpers;
using Endscript.Exceptions;
using Nikki.Core;



namespace Endscript.Core
{
	public class Launch
	{
		[JsonIgnore()]
		public string ThisDir { get; set; }
		public eUsage UsageID => Enum.TryParse(this.Usage, out eUsage usage) ? usage : eUsage.Invalid;
		public GameINT GameID => Enum.TryParse(this.Game, out GameINT game) ? game : GameINT.None;
		/// <summary>
		/// Build of every game other than NFS World, and of a launcher that states none.
		/// </summary>
		public const string PcBuild = "PC";

		public string Usage { get; set; }
		public string Game { get; set; }

		/// <summary>
		/// Platform or build of the game: PC for most games; NFS World states its build (such as 1613), and
		/// NFS Carbon may state Arcade for GlobalVR's arcade release.
		/// </summary>
		public string Build { get; set; }
		public string Directory { get; set; }
		public string Endscript { get; set; }
		public List<string> Files { get; set; }
		public List<SubLoader> Links { get; set; }

		private static readonly JsonSerializerOptions options = new JsonSerializerOptions()
		{
			AllowTrailingCommas = true,
			IgnoreReadOnlyProperties = true,
			ReadCommentHandling = JsonCommentHandling.Skip,
			WriteIndented = true,
		};

		public Launch()
		{
			this.Usage = eUsage.User.ToString();
			this.Game = GameINT.None.ToString();
			this.Build = PcBuild;
			this.Directory = String.Empty;
			this.Endscript = String.Empty;
			this.Files = new List<string>();
			this.Links = new List<SubLoader>();
		}

		/// <summary>
		/// Checks that the launcher states a build its game has: one Nikki knows for NFS World, PC or Arcade for
		/// NFS Carbon (none means PC), PS2 for NFS Hot Pursuit 2 and PC for the other games (none means the game's
		/// default build; an NFS Hot Pursuit 2 launcher stating PC is read as PS2). A build stated in other letter case
		/// is corrected.
		/// </summary>
		/// <exception cref="ArgumentException">The game has no such build.</exception>
		public void CheckBuild()
		{
			if (this.GameID == GameINT.World)
			{

				if (String.IsNullOrWhiteSpace(this.Build) || this.Build == PcBuild)
				{

					var known = String.Join(", ", Nikki.Support.World.WorldBuild.Known);
					throw new ArgumentException($"The NFS World launcher states no build; supported builds: {known}.");

				}

				Nikki.Support.World.WorldBuild.Find(this.Build);

			}
			else if (String.IsNullOrWhiteSpace(this.Build))
			{

				this.Build = GameBuilds.Default(this.GameID);

			}
			else
			{

				var builds = GameBuilds.Of(this.GameID);
				var found = GameBuilds.Find(this.GameID, this.Build);

				// A game with one build that is not PC (NFS Hot Pursuit 2) takes PC, the old default, as that build
				if (found is null && builds.Count == 1 && String.Equals(this.Build.Trim(), PcBuild, StringComparison.OrdinalIgnoreCase))
				{

					found = builds[0];

				}

				if (found is null)
				{

					throw builds.Count == 1
						? new ArgumentException($"Game {this.Game} has only the {builds[0]} build, not {this.Build}.")
						: new ArgumentException($"Game {this.Game} has no build \"{this.Build}\"; supported builds: {String.Join(", ", builds)}.");

				}

				this.Build = found;

			}
		}

		public void CheckEndscript()
		{
			string path = Path.Combine(this.ThisDir, this.Endscript);
			if (!File.Exists(path))
			{

				throw new FileNotFoundException($"Endscript with path {path} could not be found");

			}
		}

		/// <summary>
		/// Lists the files of the launcher that are not in the game directory (nor in the folder saved to).
		/// </summary>
		/// <returns>The missing files, as the launcher names them.</returns>
		public List<string> GetMissingFiles()
		{
			var missing = new List<string>();

			foreach (var file in this.Files)
			{

				if (!SaveRedirect.FileExists(Path.Combine(this.Directory, file))) missing.Add(file);

			}

			return missing;
		}

		public void CheckFiles()
		{
			foreach (var file in this.Files)
			{

				string path = Path.Combine(this.Directory, file);

				if (!SaveRedirect.FileExists(path))
				{

					throw new FileNotFoundException($"File with path {path} could not be found");

				}

			}
		}

		public void LoadLinks()
		{
			foreach (var link in this.Links)
			{
				var path = link.PType == ePathType.Relative
					? Path.Combine(this.ThisDir, link.File)
					: Path.Combine(this.Directory, link.File);

				path = SaveRedirect.Read(path);

				switch (link.LType)
				{
					case eLoaderType.BinKeys:
						Loader.LoadBinKeys(new string[] { path });
						break;

					case eLoaderType.VltKeys:
						Loader.LoadVltKeys(new string[] { path });
						break;

					case eLoaderType.Attributes:
						Loader.LoadVaultAttributes(path);
						break;

					case eLoaderType.FeAttrib:
						Loader.LoadVaultFEAttribs(path);
						break;

					case eLoaderType.Labels:
						Loader.LoadLangLabels(path, this.GameID);
						break;

					default:
						throw new ArgumentException($"Invalid loading type named {link.LoadType}");
				}
			}
		}

		public static void Serialize(string filename, Launch launch)
		{
			using var save = new SaveTransaction();
			Serialize(filename, launch, save);
			save.Commit();
		}

		/// <summary>
		/// Writes a launcher as a part of a save operation.
		/// </summary>
		public static void Serialize(string filename, Launch launch, SaveTransaction save)
		{
			var settings = JsonSerializer.Serialize(launch, options);
			settings = settings.Replace(@"\\", @"\");

			using var sw = new StreamWriter(File.Open(save.Stage(filename), FileMode.Create));

            var ext = Path.GetExtension(filename).ToLower();

            if (ext != ".endlauncher") // .endlauncher is not required to have versioning
			{
                sw.WriteLine("[VERSN1]");
                sw.WriteLine();
            }
                
			sw.Write(settings);
			sw.WriteLine();
		}

		public static void Deserialize(string filename, out Launch launch)
		{
			var settings = File.ReadAllText(SaveRedirect.Read(filename));
			var ext = Path.GetExtension(filename).ToLower();

			if (ext != ".endlauncher") // .endlauncher is not required to have versioning
            {
                if (!settings.StartsWith("[VERSN1]"))
                {

                    throw new InvalidVersionException(1);

                }

                settings = settings[8..].Replace(@"\", @"\\");
            }
			else
			{
                settings = settings.Replace(@"\", @"\\");
            }

			launch = JsonSerializer.Deserialize<Launch>(settings, options);
		}
	}
}
