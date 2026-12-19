using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Endscript.Exceptions;
using Nikki.Core;
using Nikki.Reflection.Enum;



namespace Endscript.Core
{
	/// <summary>
	/// Properties of an open file, as the editor shows them and 'update_file' sets them. They last until the file is
	/// closed. Tabs put the groups and names in their order in a property grid, which sorts them; they are not drawn.
	/// </summary>
	public class FileProperties
	{
		private const string GroupFile = "\t\t\tFile";
		private const string GroupGame = "\t\tGame";
		private const string GroupFormat = "\tFormat";

		/// <summary>
		/// The file these are the properties of.
		/// </summary>
		[Browsable(false)]
		public SynchronizedDatabase File { get; }

		private protected FileProperties(SynchronizedDatabase file) => this.File = file;

		/// <summary>
		/// Gets the properties of an open file.
		/// </summary>
		public static FileProperties Of(SynchronizedDatabase file)
		{
			if (file is null) return null;
			return file.Database.CanBeEncrypted ? new EncryptableFileProperties(file) : new FileProperties(file);
		}

		// The file as it is now; it changes with every save
		private FileInfo Info => new FileInfo(SaveRedirect.Read(this.File.FullPath));

		/// <summary>
		/// Name of the file, from the folder of the game.
		/// </summary>
		[Category(GroupFile), DisplayName("\t\t\tFileName")]
		public string FileName => this.File.Filename;

		/// <summary>
		/// Full path of the file.
		/// </summary>
		[Category(GroupFile), DisplayName("\t\tFullPath")]
		public string FullPath => this.File.FullPath;

		/// <summary>
		/// Size of the file on disk.
		/// </summary>
		[Category(GroupFile), DisplayName("\tSize")]
		public string Size => this.Info is { Exists: true } info ? $"{info.Length:N0} bytes" : "Not saved yet";

		/// <summary>
		/// When the file on disk was last written.
		/// </summary>
		[Category(GroupFile)]
		public string DateModified => this.Info is { Exists: true } info ? info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss") : "Not saved yet";

		/// <summary>
		/// Game of the file.
		/// </summary>
		[Category(GroupGame), DisplayName("\tGame")]
		public string Game => this.File.Database.GameSTR;

		/// <summary>
		/// Build of the game the file is opened for.
		/// </summary>
		[Category(GroupGame)]
		public string Build => this.File.Build;

		/// <summary>
		/// Compression the file had when it was opened.
		/// </summary>
		[Category(GroupFormat), DisplayName("\tOriginalCompression")]
		public string OriginalCompression => this.File.Database.OriginalCompression.ToString();

		/// <summary>
		/// Compression to save the file with.
		/// </summary>
		[Category(GroupFormat), TypeConverter(typeof(CompressionConverter))]
		public FileCompression SaveCompression
		{
			get => this.File.Database.SaveCompression;
			set => this.File.Database.SaveCompression = value;
		}

		// Tell the property grid what the default is, as it differs by file
		private bool ShouldSerializeSaveCompression() => this.SaveCompression != this.File.Database.DefaultCompression;
		private void ResetSaveCompression() => this.SaveCompression = this.File.Database.DefaultCompression;

		/// <summary>
		/// Sets a property by its name, as 'update_file' does.
		/// </summary>
		/// <param name="name">Name of the property.</param>
		/// <param name="value">Value to set.</param>
		public void SetValue(string name, string value)
		{
			var properties = TypeDescriptor.GetProperties(this, new Attribute[] { BrowsableAttribute.Yes }).Cast<PropertyDescriptor>().ToList();
			var property = properties.Find(_ => _.Name == name);

			if (property is null) throw new LookupFailException($"Files of {this.Game} have no property named {name}");

			if (property.IsReadOnly)
			{

				var writable = String.Join(", ", properties.Where(_ => !_.IsReadOnly).Select(_ => _.Name));
				throw new Exception($"Property {name} of files is read only; the ones that can be set are {writable}");

			}

			if (property.PropertyType == typeof(bool))
			{

				if (!Boolean.TryParse(value, out var flag)) throw new Exception($"{value} is not a value of {name}; use True or False");
				property.SetValue(this, flag);

			}
			else
			{

				// Names only: Enum.Parse would also take any number
				var options = this.File.Database.SaveCompressions;
				var index = options.ToList().FindIndex(_ => String.Equals(_.ToString(), value, StringComparison.OrdinalIgnoreCase));
				if (index == -1) throw new Exception($"{value} is not a value of {name} in files of {this.Game}; use one of {String.Join(", ", options)}");
				property.SetValue(this, options[index]);

			}
		}

		// Lists the compressions of the file's game
		private class CompressionConverter : EnumConverter
		{
			public CompressionConverter(Type type) : base(type) { }

			public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context) =>
				context?.Instance is FileProperties file
					? new StandardValuesCollection(file.File.Database.SaveCompressions.ToArray())
					: base.GetStandardValues(context);
		}
	}

	/// <summary>
	/// Properties of an open file of a game that can have encrypted files.
	/// </summary>
	public class EncryptableFileProperties : FileProperties
	{
		private const string GroupEncryption = "Encryption";

		internal EncryptableFileProperties(SynchronizedDatabase file) : base(file) { }

		/// <summary>
		/// True if the file was encrypted when it was opened.
		/// </summary>
		[Category(GroupEncryption), DisplayName("\tOriginallyEncrypted")]
		public bool OriginallyEncrypted => this.File.Database.OriginallyEncrypted;

		/// <summary>
		/// True to save the file encrypted.
		/// </summary>
		[Category(GroupEncryption)]
		public bool SaveEncrypted
		{
			get => this.File.Database.SaveEncrypted;
			set => this.File.Database.SaveEncrypted = value;
		}

		private bool ShouldSerializeSaveEncrypted() => this.SaveEncrypted != this.File.Database.DefaultEncrypted;
		private void ResetSaveEncrypted() => this.SaveEncrypted = this.File.Database.DefaultEncrypted;
	}
}
