namespace Endscript.Enums
{
	/// <summary>
	/// Where files are written before they replace the actual files.
	/// </summary>
	public enum eTempLocation : int
	{
		/// <summary>
		/// A temporary folder in the game directory.
		/// </summary>
		Game = 0,

		/// <summary>
		/// A temporary folder in the directory of the launcher.
		/// </summary>
		Launcher = 1,

		/// <summary>
		/// A folder chosen by the user.
		/// </summary>
		Custom = 2,
	}
}
