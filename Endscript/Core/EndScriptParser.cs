using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Endscript.Enums;
using Endscript.Commands;
using Endscript.Profiles;
using Endscript.Exceptions;
using Endscript.Interfaces;
using CoreExtensions.Text;



namespace Endscript.Core
{
	public class EndScriptParser
	{
		private readonly string _filename;
		private string _xml_description = String.Empty;
		private const string VERSN2 = "[VERSN2]";
		private const string VERSN3 = "[VERSN3]";

		public string CurrentFile { get; private set; } = String.Empty;
		public string CurrentLine { get; private set; } = String.Empty;
		public int CurrentIndex { get; private set; } = -1;

		/// <summary>
		/// Called when a 'version' command says the script was made for a newer version or for another fork of
		/// Binary. It gets the reason, followed by a note that the script may not be applied completely, and
		/// returns true to continue reading the script, or false to stop with an
		/// <see cref="EndscriptCancelledException"/>. Each reason is asked once per parser. When no handler is set,
		/// such a script is refused with an error.
		/// </summary>
		public Func<string, bool> VersionMismatchHandler { get; set; }

		private readonly HashSet<string> _accepted_mismatches = new HashSet<string>();

		/// <summary>
		/// Directory of the launcher endscript passed.
		/// </summary>
		public string Directory => Path.GetDirectoryName(this._filename);

		/// <summary>
		/// XML description menu as a string value.
		/// </summary>
		public string XMLDescription => this._xml_description;
		
		public EndScriptParser(string filename)
		{
			this._filename = filename;
		}

		public BaseCommand[] Read()
		{
			return this.RecursiveRead(this._filename).ToArray();
		}

		private List<BaseCommand> RecursiveRead(string filename)
		{
            // Always expect Version 2 endscript to be passed
            var ext = Path.GetExtension(filename).ToLower();
			int ver = 0;

			if (ext == ".endxml") // Assume the file is version 3 and skip first line version check
                ver = 3;
            else if (ext == ".endscript") // assume is version 2
                ver = 2;

			if (!File.Exists(filename))
			{

				throw new FileNotFoundException($"File with path {filename} does not exist");

			}

			using (var sr = new StreamReader(filename))
			{

				switch (ver)
				{
					case 3: // .endxml
                        this._xml_description = sr.ReadToEnd();
                        return null;
					case 2: // .endscript
                        // No need to do anything, we continue to read below
                        break;
					case 0:
					default:
                        var read = sr.ReadLine();
                        if (read == VERSN3)
                        {

                            this._xml_description = sr.ReadToEnd();
                            return null;

                        }
                        else if (read != VERSN2)
                        {

                            throw new InvalidVersionException(2);

                        }
						break;
                }
				

			}

			var relative = filename.Substring(this.Directory.Length + 1);
			this.CurrentFile = relative;
			var lines = File.ReadAllLines(filename);
			var list = new List<BaseCommand>(lines.Length);

            // Start with line 1 b/c line 0 is VERSN line (if not .endscript)
            for (int i = (ver == 2 ? 0 : 1); i < lines.Length; ++i)
			{

				var line = lines[i];
				line = line.Trim();

				if (String.IsNullOrWhiteSpace(line) || line.StartsWith("//") || line.StartsWith('#')) continue;
				if (line.StartsWith('{') || line.StartsWith('}')) continue;

				this.CurrentLine = line;
				this.CurrentIndex = i + 1;

				var splits = EndArguments.Split(line);
				if (!Enum.TryParse(splits[0], out eCommandType type)) type = eCommandType.invalid;

				// Flatten all endscripts into one by merging them together via append commands
				if (type == eCommandType.append)
				{

					if (splits.Length != 2)
					{

						throw new InvalidArgsNumberException(splits.Length, 2);

					}

					var path = Path.Combine(this.Directory, splits[1]);
					var addon = this.RecursiveRead(path);
					if (addon != null) list.AddRange(addon);
					continue;

				}

				// Get command type, try preparing
				var command = CreateCommand(type);
				command.Prepare(splits);

				// A script for a newer version or another fork: ask before reading the rest of it
				if (command is VersionCommand version && version.Mismatch != null && !this._accepted_mismatches.Contains(version.Mismatch))
				{

					var message = version.Mismatch + Environment.NewLine + Environment.NewLine +
						"The endscript may use commands or options this version does not know, " +
						"so it may not get applied completely.";

					if (this.VersionMismatchHandler is null) throw new Exception(message);
					if (!this.VersionMismatchHandler(message)) throw new EndscriptCancelledException("Endscript was not applied: " + version.Mismatch);

					this._accepted_mismatches.Add(version.Mismatch);

				}

				// If command is correct, add it to list
				command.Filename = relative;
				command.Line = line;
				command.Index = i + 1;
				list.Add(command);

			}

			return list;
		}
	
		public static eCommandType ExecuteSingleCommand(string line, BaseProfile profile)
		{
			if (String.IsNullOrWhiteSpace(line) || line.StartsWith("//") || line.StartsWith('#'))
			{

				return eCommandType.empty;

			}

			var splits = EndArguments.Split(line);

			if (!Enum.TryParse(splits[0], out eCommandType type))
			{

				throw new Exception($"Unrecognizable command named {splits[0]}");

			}

			var command = CreateCommand(type);
			
			if (command is ISingleParsable single)
			{

				command.Line = line;
				command.Prepare(splits);
				single.SingleExecution(profile);
				MarkModified(command, profile);
				return type;

			}
			else
			{

				throw new Exception($"Command of type {type} cannot be executed in a single-command mode");

			}

		}

		/// <summary>
		/// Marks the file a command has changed as modified. Commands name it first, or after their import type.
		/// </summary>
		internal static void MarkModified(BaseCommand command, BaseProfile profile)
		{
			switch (command.Type)
			{
				// These name files, but change nothing in the ones that are open
				case eCommandType.@new:
				case eCommandType.delete:
				case eCommandType.discard:
				case eCommandType.create_file:
				case eCommandType.erase_file:
				case eCommandType.move_file:
				case eCommandType.pack_stream:
				case eCommandType.unpack_stream:
				case eCommandType.unlock_memory:
					return;
			}

			if (String.IsNullOrWhiteSpace(command.Line)) return;

			var index = command.Type == eCommandType.import || command.Type == eCommandType.import_all ||
				command.Type == eCommandType.bind_textures ? 2 : 1;
			var splits = EndArguments.Split(command.Line);
			var file = splits.Length > index ? profile.Find(splits[index]) : null;

			if (!(file is null)) file.Modified = true;
		}

		internal static BaseCommand CreateCommand(eCommandType type)
		{
			return type switch
			{
				eCommandType.add_collection => new AddCollectionCommand(),
				eCommandType.add_ini => new AddIniCommand(),
				eCommandType.add_incareer => new AddInCareerCommand(),
				eCommandType.add_or_replace_texture => new AddOrReplaceTextureCommand(),
				eCommandType.add_or_update_ini => new AddOrUpdateIniCommand(),
				eCommandType.add_or_update_string => new AddOrUpdateStringCommand(),
				eCommandType.add_string => new AddStringCommand(),
				eCommandType.add_texture => new AddTextureCommand(),
				eCommandType.bind_textures => new BindTexturesCommand(),
				eCommandType.checkbox => new CheckboxCommand(),
				eCommandType.combobox => new ComboboxCommand(),
				eCommandType.copy_collection => new CopyCollectionCommand(),
				eCommandType.copy_incareer => new CopyInCareerCommand(),
				eCommandType.copy_texture => new CopyTextureCommand(),
				eCommandType.decrease_collection => new DecreaseCollectionCommand(),
				eCommandType.create_file => new CreateFileCommand(),
				eCommandType.create_folder => new CreateFolderCommand(),
				eCommandType.delete => new DeleteCommand(),
				eCommandType.discard => new DiscardCommand(),
				eCommandType.add_inparts => new AddInPartsCommand(),
				eCommandType.copy_inparts => new CopyInPartsCommand(),
				eCommandType.remove_inparts => new RemoveInPartsCommand(),
				eCommandType.update_inparts => new UpdateInPartsCommand(),
				eCommandType.move_inparts => new MoveInPartsCommand(),
				eCommandType.reverse_inparts => new ReverseInPartsCommand(),
				eCommandType.sort_inparts => new SortInPartsCommand(),
				eCommandType.replace_inparts => new ReplaceInPartsCommand(),
				eCommandType.clear_inparts => new ClearInPartsCommand(),
				eCommandType.add_attribute_inparts => new AddAttributeInPartsCommand(),
				eCommandType.remove_attribute_inparts => new RemoveAttributeInPartsCommand(),
				eCommandType.update_attribute_inparts => new UpdateAttributeInPartsCommand(),
				eCommandType.move_attribute_inparts => new MoveAttributeInPartsCommand(),
				eCommandType.reverse_attribute_inparts => new ReverseAttributeInPartsCommand(),
				eCommandType.sort_attribute_inparts => new SortAttributeInPartsCommand(),
				eCommandType.add_custom_attribute_inparts => new AddCustomAttributeInPartsCommand(),
				eCommandType.update_custom_attribute_inparts => new UpdateCustomAttributeInPartsCommand(),
				eCommandType.end => new EndCommand(),
				eCommandType.erase_file => new EraseFileCommand(),
				eCommandType.erase_folder => new EraseFolderCommand(),
				eCommandType.@if => new IfStatementCommand(),
				eCommandType.import => new ImportCommand(),
				eCommandType.import_all => new ImportAllCommand(),
				eCommandType.increase_collection => new IncreaseCollectionCommand(),
				eCommandType.infobox => new InfoboxCommand(),
				eCommandType.move_collection_down => new MoveCollectionDownCommand(),
				eCommandType.move_collection_first => new MoveCollectionFirstCommand(),
				eCommandType.move_collection_last => new MoveCollectionLastCommand(),
				eCommandType.move_collection_up => new MoveCollectionUpCommand(),
				eCommandType.move_file => new MoveFileCommand(),
				eCommandType.missing_performance_configs => new MissingPerformanceConfigsCommand(),
				eCommandType.move_folder => new MoveFolderCommand(),
				eCommandType.@new => new NewCommand(),
				eCommandType.pack_stream => new PackStreamCommand(),
				eCommandType.remove_collection => new RemoveCollectionCommand(),
				eCommandType.remove_incareer => new RemoveInCareerCommand(),
				eCommandType.remove_string => new RemoveStringCommand(),
				eCommandType.remove_texture => new RemoveTextureCommand(),
				eCommandType.replace_texture => new ReplaceTextureCommand(),
				eCommandType.speedreflect => new SpeedReflectCommand(),
				eCommandType.@static => new StaticCommand(),
				eCommandType.stop_errors => new StopErrorsCommand(),
				eCommandType.unlock_memory => new UnlockMemoryCommand(),
				eCommandType.unpack_stream => new UnpackStreamCommand(),
				eCommandType.update_collection => new UpdateCollectionCommand(),
				eCommandType.update_file => new UpdateFileCommand(),
				eCommandType.update_incareer => new UpdateInCareerCommand(),
				eCommandType.update_ini => new UpdateIniCommand(),
				eCommandType.remove_ini => new RemoveIniCommand(),
				eCommandType.update_string => new UpdateStringCommand(),
				eCommandType.update_texture => new UpdateTextureCommand(),
				eCommandType.version => new VersionCommand(),
				eCommandType.watermark => new WatermarkCommand(),
				_ => new OptionalCommand()
			};
		}
	}
}
