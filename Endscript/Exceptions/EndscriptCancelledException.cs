using System;



namespace Endscript.Exceptions
{
	/// <summary>
	/// Thrown when the user chose not to continue with an endscript, for example one made for a newer version.
	/// </summary>
	public class EndscriptCancelledException : Exception
	{
		public EndscriptCancelledException(string message) : base(message) { }
	}
}
