using System;



namespace Endscript.Exceptions
{
	/// <summary>
	/// A command was done, and has a warning to show.
	/// </summary>
	public class EndscriptWarningException : Exception
	{
		public EndscriptWarningException(string message) : base($"Warning: {message}") { }
	}
}
