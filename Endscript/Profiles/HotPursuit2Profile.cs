using System.IO;
using Endscript.Core;
using System.Collections.Generic;
using Nikki.Core;



namespace Endscript.Profiles
{
	public class HotPursuit2Profile : BaseProfile
	{
		public override GameINT GameINT => GameINT.HotPursuit2;
		public override string GameSTR => GameINT.HotPursuit2.ToString();
		public override string Directory { get; }

		/// <summary>
		/// PS2: the data is the PlayStation 2 version's.
		/// </summary>
		public override string Build => GameBuilds.PS2;
		public static string MainHashList { get; set; }
		public static string CustomHashList { get; set; }

		internal override (string Main, string Custom, string Attrib) HashLists => (MainHashList, CustomHashList, null);

		public HotPursuit2Profile(string directory) : base() { this.Directory = directory; }

		public override void LoadHashList()
		{
			Map.ReloadBinKeys();
			Loader.LoadBinKeys(new string[] { MainHashList, CustomHashList });
		}
		public override void SaveHashList()
		{
			System.IO.Directory.CreateDirectory(Path.GetDirectoryName(CustomHashList));

			using var save = new SaveTransaction(this.Directory, temporary: false); // keys files are not game files
			var target = save.Stage(CustomHashList);

			if (File.Exists(MainHashList))
			{

				var lines = File.ReadAllLines(MainHashList);
				var set = new HashSet<string>(lines.Length);

				foreach (var line in lines)
				{

					if (line.StartsWith("//") || line.StartsWith("#")) continue;
					else set.Add(line);

				}

				using var sw = new StreamWriter(File.Open(target, FileMode.Create));

				foreach (var label in Map.BinKeys.Values)
				{

					if (!set.Contains(label)) sw.WriteLine(label);

				}

			}
			else
			{

				System.IO.Directory.CreateDirectory(Path.GetDirectoryName(CustomHashList));
				using var sw = new StreamWriter(File.Open(target, FileMode.Create));
				foreach (var label in Map.BinKeys.Values) sw.WriteLine(label);
			}

			save.Commit();
		}
	}
}
