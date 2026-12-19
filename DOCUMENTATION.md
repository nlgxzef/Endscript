# Endscript Documentation

Endscript is the scripting language of Binary and Binarius. A mod ships an endscript that tells the editor what to
change in the game files: collections, strings, textures, careers, files, folders and INI settings. This document
lists every command, with its format and an example.

It follows the format of the original command list MaxHwoy posted on the Binary Discord server, extended with the
commands added in Binarius.

---

## Contents

- [Versions](#versions)
- [Script basics](#script-basics)
- [Command reference](#command-reference)
  - [Script control](#script-control): `version`, `append`, `watermark`, `stop_errors`, `infobox`
  - [Choices and conditions](#choices-and-conditions): `checkbox`, `combobox`, `if`, `end`
  - [Collections](#collections): `add_collection`, `copy_collection`, `remove_collection`, `update_collection`,
    `increase_collection`, `decrease_collection`, `static`, `move_collection_up`, `move_collection_down`,
    `move_collection_first`, `move_collection_last`, `import`, `import_all`, `missing_performance_configs`
  - [Careers](#careers): `add_incareer`, `copy_incareer`, `remove_incareer`, `update_incareer`
  - [Car parts](#car-parts): `add_inparts`, `copy_inparts`, `remove_inparts`, `update_inparts`, `move_inparts`,
    `reverse_inparts`, `sort_inparts`, `replace_inparts`, `clear_inparts`, `add_attribute_inparts`,
    `remove_attribute_inparts`, `update_attribute_inparts`, `move_attribute_inparts`, `reverse_attribute_inparts`,
    `sort_attribute_inparts`, `add_custom_attribute_inparts`, `update_custom_attribute_inparts`
  - [Strings](#strings): `add_string`, `update_string`, `add_or_update_string`, `remove_string`
  - [Textures](#textures): `add_texture`, `copy_texture`, `remove_texture`, `replace_texture`, `update_texture`,
    `add_or_replace_texture`, `bind_textures`
  - [Game files](#game-files): `new`, `delete`, `discard`, `update_file`, `unpack_stream`, `pack_stream`
  - [Files and folders](#files-and-folders): `create_file`, `create_folder`, `erase_file`, `erase_folder`,
    `move_file`, `move_folder`
  - [INI files](#ini-files): `add_ini`, `update_ini`, `add_or_update_ini`, `remove_ini`
  - [Game helpers](#game-helpers): `speedreflect`, `unlock_memory`
- [If checks](#if-checks)
- [The version command in Binarius and Binercover](#the-version-command-in-binarius-and-binercover)
- [Saving without write permission](#saving-without-write-permission)
- [Scripts and loose files](#scripts-and-loose-files)
- [Converting legacy scripts](#converting-legacy-scripts)
- [Changes by version](#changes-by-version)

---

## Versions

Each command lists the first version that understands it. A script that uses a command must be run with that
version or newer, and should say so with the [`version`](#version) command.

| Version | Added |
|---|---|
| Binary v2.1.0 | The original command set |
| Binary v2.2.0 | `speedreflect`, `stop_errors`, `unlock_memory`; the `incareer_exists` and `incareer_value_equals` checks |
| Binary v2.4.0 | `add_or_replace_texture`, `add_or_update_string` |
| Binary v2.5.5 | `unpack_stream`, `pack_stream` |
| Binary v2.8.3 | `import_all` |
| Binarius v2.11 | `infobox`, `move_folder`, `move_collection_up`, `move_collection_down`, `move_collection_first`, `move_collection_last`, `add_or_update_ini`, `add_ini`, `update_ini`, `increase_collection`, `decrease_collection`, `discard`, the `_inparts` car parts commands; the `ini_exists` and `ini_equals` checks; the fork name in `version` |
| Binarius v2.11.1 | The `fix_palette` argument of `add_texture`, `replace_texture`, `add_or_replace_texture` and `bind_textures` |
| Binarius v2.12 | [Field paths](#field-paths) longer than `[node] [subpart]` in `update_collection`, `increase_collection`, `decrease_collection`, `update_incareer`, and the `collection_value_equals` and `incareer_value_equals` checks; the `Animations` and `TexturePages` of texture packs, with the `Name`, `BinKey`, `FramesPerSecond` and `TimeBase` of animations; `remove_ini`; `missing_performance_configs`; the `inparts_exists`, `inparts_value_equals`, `attribute_inparts_exists`, `attribute_inparts_value_equals`, `custom_attribute_inparts_exists` and `custom_attribute_inparts_value_equals` checks; an empty or missing path in `create_folder` |
| Binarius v2.13 | `update_file` |

Binarius continues Binary's version numbers, so `version 2.11` is refused by Binary, which is older. Binarius
v2.11 asks before running a script made for a newer version or another fork.

---

## Script basics

### File format

- An endscript is a text file with one command per line. A `.end` file must start with the line `[VERSN2]`. A file
  with the `.endscript` extension can leave it out.
- A file starting with `[VERSN3]`, or with the `.endxml` extension, is a description page for the mod launcher,
  not a list of commands.
- Lines starting with `//` or `#` are comments. Blank lines and lines starting with `{` or `}` are ignored.
- Arguments are separated by spaces. Put an argument that contains spaces in double quotes:
  `"Street racing legend"`. `""` is an empty argument.
- In text arguments, a quote can be escaped with a backslash: `"say \"hello world\" now"` is the argument
  `say "hello world" now`. To end a text argument with a backslash, double it: `"Read me\\"`. Backslashes
  anywhere else stay as they are. Text arguments are:
  - the texts and labels of `add_string` and `add_or_update_string`, and the value of `update_string`;
  - the descriptions and options of `checkbox` and `combobox`, and their option lines;
  - the text of `infobox` and `watermark`;
  - the value of `update_collection`, `update_incareer`, `update_texture`, `static`, `update_inparts` and
    `update_attribute_inparts`, the values of `add_attribute_inparts` and the custom attribute commands, and the
    texts of `replace_inparts`;
  - the comment of the INI commands;
  - the value of `if collection_value_equals`, `string_value_equals`, `texture_value_equals`,
    `incareer_value_equals`, `inparts_value_equals` and `attribute_inparts_value_equals`, and the values of
    `if custom_attribute_inparts_value_equals`.

  File names, paths, INI values and every other argument have no escapes, so a path like `"My Mods\"` is read as
  it always was. This works the same in every script, whatever its `version`. The editor writes escapes only where a
  value can't be written without them.

### Names used in the formats

| Name | Meaning |
|---|---|
| `[filename]` | A game file loaded by the launcher, relative to the game folder, for example `GLOBAL\GLOBALB.LZC`. Letter case does not matter. |
| `[manager]` | A manager in that file, as shown in the editor tree: `CarTypeInfos`, `Materials`, `STRBlocks`, `TPKBlocks`, `GCareers`... |
| `[collection]` | A collection in that manager, by its CollectionName. |
| `[node] [subpart]` | A group and a sub-part of a collection, as shown under it in the editor tree. Used to reach fields that are not at the top level. |
| `[path...]` | The names that lead to a field that is not at the top level: nothing for a top-level field, `[node] [subpart]` for a field of a sub-part, or the names shown in the editor's property grid above the field, such as `Layers [003]` for the fourth item of a list. A list item can be written `[003]`, `[3]` or `3`. A path can start with `[node] [subpart]` and go on into the sub-part. See [Field paths](#field-paths). |
| `[property]` | A field name, as shown in the editor's property grid. |
| `[pathtype]` | `relative` (to the folder of the endscript) or `absolute` (to the game folder). Despite the name, an `absolute` path is still written relative to the game folder. |
| `[type]` (import and file types) | `negate`, `synchronize` or `override`. What each one does depends on the command and is explained there. |

Paths to files shipped with the mod (textures, exported collections) are relative to the folder of the endscript.
Paths of INI files are relative to the game folder.

### Blocks

`checkbox`, `combobox` and `if` start a block. The block contains an option line for each choice, followed by
the commands for that choice, and ends with `end`:

```
checkbox "Show the M3 GTR as an Alpina?"
enabled
update_collection GLOBAL\GLOBALB.LZC CarTypeInfos BMWM3GTRE46 ManufacturerName ALPINA
disabled
end
```

Blocks can be nested. Write every option line, even when that choice needs no commands (as `disabled` above): if
the user's choice (or the result of an `if`) leads to an option that is missing, the script stops with *Missing
optional command*.

### Editor prompt

Most collection, career, string and texture commands can also be typed into the command prompt of the editor, and
run on the files that are open. Commands that need a mod folder, a user choice, or file system access work only in
endscripts. Each command below says where it can be used.

---

## Command reference

### Script control

=======================================================
#### `version`
- **Required Version:** Binary v2.1.0. The fork name argument needs Binarius v2.11.
- **Usage:** states the editor version the script was made for, and optionally the fork of Binary it was made for.
  If the running editor is older, or is a different fork, Binarius asks whether to continue, giving the reason;
  Binary and older Binarius versions refuse the script. See
  [The version command in Binarius and Binercover](#the-version-command-in-binarius-and-binercover).
- **Format:** `version [#.#.#.#] (forkname)`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `version 2.11 binarius`

=======================================================
#### `append`
- **Required Version:** Binary v2.1.0
- **Usage:** reads another endscript and runs its commands in place of this line, as if they were written here.
  The path is relative to the folder of the current endscript.
- **Format:** `append [path]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `append scripts\cars.end`

=======================================================
#### `watermark`
- **Required Version:** Binary v2.1.0
- **Usage:** does nothing, like a comment, whatever its arguments: Binarius no longer writes a watermark into the
  files it saves. Endscripts that have this command still run, and files saved with a watermark by older versions
  still load.
- **Format:** `watermark [text]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `watermark "My Car Pack v1.0"`

=======================================================
#### `stop_errors`
- **Required Version:** Binary v2.2.0
- **Usage:** `true` stops collecting errors and warnings: commands after it that fail are skipped without being reported.
  `false` turns error reporting back on.
- **Format:** `stop_errors [true/false]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `stop_errors true`

=======================================================
#### `infobox`
- **Required Version:** Binarius v2.11
- **Usage:** pauses the script and shows a message to the user, who continues with OK.
- **Format:** `infobox [text]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `infobox "This mod replaces the stock M3 GTR. Back up your files first."`

### Choices and conditions

=======================================================
#### `checkbox`
- **Required Version:** Binary v2.1.0
- **Usage:** asks the user a yes/no question. The commands after `enabled` run when the box is ticked, the commands
  after `disabled` when it is not. Ends with `end`.
- **Format:** `checkbox [description]`, then `enabled`, `disabled` and `end` lines
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:**
  ```
  checkbox "Make all cars skinnable?"
  enabled
  static GLOBAL\GLOBALB.LZC CarTypeInfos IsSkinnable True
  disabled
  end
  ```

=======================================================
#### `combobox`
- **Required Version:** Binary v2.1.0
- **Usage:** lets the user pick one of several options from a list. Each option name is followed by its own
  commands; the last argument is the description shown to the user. Ends with `end`. An option with more than one
  word is wrapped in quotes, both in the `combobox` line and in its option line.
- **Format:** `combobox [option1] [option2] ... [description]`, then one line per option and `end`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:**
  ```
  combobox "Normal price" "Half price" Free "Choose the price of the new car"
  "Normal price"
  "Half price"
  update_collection GLOBAL\GLOBALB.BUN CarTypeInfos MYCAR Cost 17500
  Free
  update_collection GLOBAL\GLOBALB.BUN CarTypeInfos MYCAR Cost 0
  end
  ```
  The first option is selected when the list opens.

=======================================================
#### `if`
- **Required Version:** Binary v2.1.0 (each check has its own version, see [If checks](#if-checks))
- **Usage:** runs the commands after `do` when the check is true, and the commands after `else` when it is false.
  Ends with `end`.
- **Format:** `if [check] [arguments]`, then `do`, `else` and `end` lines
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:**
  ```
  if collection_exists GLOBAL\GLOBALB.LZC CarTypeInfos BMWM3GTRE46
  do
  update_collection GLOBAL\GLOBALB.LZC CarTypeInfos BMWM3GTRE46 ManufacturerName BMW
  else
  infobox "The M3 GTR is missing, so it was not changed."
  end
  ```

=======================================================
#### `end`
- **Required Version:** Binary v2.1.0
- **Usage:** closes a `checkbox`, `combobox` or `if` block.
- **Format:** `end`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `end`

### Collections

=======================================================
#### `add_collection`
- **Required Version:** Binary v2.1.0
- **Usage:** adds a new collection with default values to a manager.
- **Format:** `add_collection [filename] [manager] [collection]`
- **Note:** `ClassAccelerationCurves` and `PhysicsExtremas` (Underground 2) have a fixed size, so `add_collection`,
  `copy_collection` and `remove_collection` refuse them. A car that has no `PerformanceConfigs` collection when
  saving gets a copy of a random racer car's, and the warning after saving names that car.
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `add_collection GLOBAL\GLOBALB.LZC Materials MY_CHROME`

=======================================================
#### `copy_collection`
- **Required Version:** Binary v2.1.0
- **Usage:** copies a collection under a new name.
- **Format:** `copy_collection [filename] [manager] [from] [to]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `copy_collection GLOBAL\GLOBALB.LZC CarTypeInfos BMWM3GTRE46 MYCAR`

=======================================================
#### `remove_collection`
- **Required Version:** Binary v2.1.0
- **Usage:** removes a collection.
- **Format:** `remove_collection [filename] [manager] [collection]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `remove_collection GLOBAL\GLOBALB.LZC Materials MY_CHROME`

=======================================================
#### `update_collection`
- **Required Version:** Binary v2.1.0
- **Usage:** sets a field of a collection. With no path it sets a top-level field; with `[node] [subpart]` a field
  inside a sub-part; with a longer [path](#field-paths) any field the editor's property grid can change, such as a
  field of a list item. Setting `CollectionName` renames the collection.
- **Format:** `update_collection [filename] [manager] [collection] ([path...]) [property] [value]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Examples:**
  - `update_collection GLOBAL\GLOBALB.LZC CarTypeInfos MYCAR ManufacturerName BMW`
  - `update_collection GLOBAL\GLOBALB.BUN CarTypeInfos PEUGOT Engine ENGINE IdleRPM 900`
  - `update_collection GLOBAL\GLOBALB.LZC SkinRegions KOE_CCX_STK_06 Skins [000] Transforms [000] Rotation 90`
  - `update_collection GLOBAL\GLOBALB.LZC EventSequence AmberTraffic_Frag_seq CARP Children [001] TimedActions [000] Time 2.5`

#### Field paths
The editor writes the path of every field you change in its property grid, so the easiest way to get a path is to
change the field in the editor and copy the line from the command prompt. *Script Node* writes a line for every
field of a collection, list items included. When the lines don't fit in the command box, the editor offers to save
them to an `.endscript` file instead. The rules:

- A path walks down from the collection through the names shown in the property grid, one name per argument.
- List items are shown as `[000]`, `[001]`... and can be written `[000]`, `[0]` or `0`. A list's `Count` sets its
  number of items, as in the grid.
- Items of the `Animations` and `TexturePages` of a texture pack, and the `FrameTextures` of an animation, can also be
  written by name: an animation by its `Name`, a frame by its `Name`, a texture page by its `TextureName`, or any
  of them by its key in hexadecimal (`0x001CC8F9`). A name cut short in the file is also found by its full name,
  which the key is the hash of. A name that more than one item of the list has is an error; use the item's
  position then.
- Fields of collections and sub-parts follow the same rules as before: only the fields scripts could always change.
  Fields of other items, such as event sequence entries, can be changed where the property grid lets you change
  them. Read-only fields can't be changed.
- Increasing or decreasing a field inside a list (`increase_collection ... Layers 0 GradientLength 1.5`) works the
  same way.
- A path that names an item or field that doesn't exist is an error, and nothing is changed.
- `increase_collection`, `decrease_collection`, `update_incareer`, `if collection_value_equals` and
  `if incareer_value_equals` take the same paths.

=======================================================
#### `increase_collection`
- **Required Version:** Binarius v2.11
- **Usage:** adds an amount to a number field of a collection, at the top level or inside a sub-part. Works only on
  number fields (whole and decimal numbers). A negative amount lowers the value. The amount uses `.` as the decimal
  separator. A whole-number field needs a whole amount, and the result must fit the field's type (for example
  0..255 for a byte); otherwise the command fails and the field is not changed.
- **Format:** `increase_collection [filename] [manager] [collection] ([path...]) [property] [amount]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Examples:**
  - `increase_collection GLOBAL\GLOBALB.BUN CarTypeInfos PEUGOT Cost 1000`
  - `increase_collection GLOBAL\GLOBALB.BUN CarTypeInfos PEUGOT Engine ENGINE IdleRPM -50.5`

=======================================================
#### `decrease_collection`
- **Required Version:** Binarius v2.11
- **Usage:** takes an amount from a number field of a collection. Same rules as `increase_collection`; a negative
  amount raises the value.
- **Format:** `decrease_collection [filename] [manager] [collection] ([path...]) [property] [amount]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `decrease_collection GLOBAL\GLOBALB.BUN CarTypeInfos PEUGOT HeadlightFOV 0.25`

=======================================================
#### `static`
- **Required Version:** Binary v2.1.0
- **Usage:** sets a top-level field to the same value in every collection of a manager. Only fields marked as static
  in the editor can be set this way.
- **Format:** `static [filename] [manager] [property] [value]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `static GLOBAL\GLOBALB.LZC CarTypeInfos IsSkinnable True`

=======================================================
#### `missing_performance_configs`
- **Required Version:** Binarius v2.12
- **Usage:** NFSU2 only. Changes the editor's setting of what cars without a PerformanceConfig table of their own get
  when files are saved (Options > Games > Cars without PerformanceConfigs). It holds from then on, for every file and in later
  sessions, as if it was chosen in Options. Before Binarius v2.13 it only held while the file stayed loaded and left
  the setting as it was.
  - `random_car`: a copy of a random racer car's table;
  - `default_car`: a copy of the default car's table (`FOCUS`);
  - `empty`: one setup with all stock parts, like any traffic car;
  - `roll_over`: the racer cars' tables in turn, from the first racer, starting over after the last one, like the old
    NFSU2 Unlimiter;
  - `ignore`: nothing; only the tables there are get saved, like Binarius before v2.12. This is the default since
    Binarius v2.13; in v2.12 it was `random_car`. The game gives tables to cars by position, in the order of
    CarTypeInfos, so adding, copying, importing or renaming a PerformanceConfig to a car fails while a car before it
    has none. Add them in car order, or use another mode, which fills the gaps when saving.

  A car that can't get a copy gets the empty table, except with `ignore`. Fails if the file is not loaded or has no
  PerformanceConfigs.
- **Format:** `missing_performance_configs [filename] [random_car/default_car/empty/roll_over/ignore]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `missing_performance_configs GLOBAL\GLOBALB.LZC roll_over`

=======================================================
#### `move_collection_up`
- **Required Version:** Binarius v2.11
- **Usage:** moves a collection one place up in its manager. The order is the order in which the game reads them.
- **Format:** `move_collection_up [filename] [manager] [collection]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `move_collection_up GLOBAL\GLOBALB.LZC CarTypeInfos MYCAR`

=======================================================
#### `move_collection_down`
- **Required Version:** Binarius v2.11
- **Usage:** moves a collection one place down in its manager.
- **Format:** `move_collection_down [filename] [manager] [collection]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `move_collection_down GLOBAL\GLOBALB.LZC CarTypeInfos MYCAR`

=======================================================
#### `move_collection_first`
- **Required Version:** Binarius v2.11
- **Usage:** moves a collection to the top of its manager.
- **Format:** `move_collection_first [filename] [manager] [collection]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `move_collection_first GLOBAL\GLOBALB.LZC CarTypeInfos MYCAR`

=======================================================
#### `move_collection_last`
- **Required Version:** Binarius v2.11
- **Usage:** moves a collection to the bottom of its manager.
- **Format:** `move_collection_last [filename] [manager] [collection]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `move_collection_last GLOBAL\GLOBALB.LZC CarTypeInfos MYCAR`

=======================================================
#### `import`
- **Required Version:** Binary v2.1.0
- **Usage:** imports a collection exported from the editor (a `.bin` file shipped with the mod) into a manager. If
  a collection with the same name exists, `negate` keeps the existing one, while `synchronize` and `override`
  replace it with the imported one. A new name is always added, except to `ClassAccelerationCurves` and
  `PhysicsExtremas` (Underground 2), which have a fixed size. The commands after an `import` edit the imported
  collection (before Binarius v2.11 they edited the replaced one, so their changes were lost).
  A CarTypeInfo exported without serialization (the plain game record) has no car skins. In Underground 1 and 2,
  importing one over an existing car keeps that car's skins.
- **Format:** `import [type] [filename] [manager] [path]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `import override GLOBAL\GLOBALB.LZC CarTypeInfos cars\MYCAR.bin`

=======================================================
#### `import_all`
- **Required Version:** Binary v2.8.3
- **Usage:** imports every exported collection in a folder into a manager, with the same rules as `import`.
- **Format:** `import_all [type] [filename] [manager] [folder]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `import_all synchronize GLOBAL\GLOBALB.LZC DBModelParts cars\parts`

### Careers

A career command reaches a collection inside a career: `[gcareer]` is the career collection and `[root]` is the
list it is in, for example `GCareerRaces`, `GCareerStages`, `GShowcases`, `PartUnlockables` or `WorldShops`.

=======================================================
#### `add_incareer`
- **Required Version:** Binary v2.1.0
- **Usage:** adds a new collection to a list of a career.
- **Format:** `add_incareer [filename] [manager] [gcareer] [root] [collection]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `add_incareer GLOBAL\GLOBALB.BUN GCareers Main GCareerRaces S2_SPON_STREET_NEW`

=======================================================
#### `copy_incareer`
- **Required Version:** Binary v2.1.0
- **Usage:** copies a collection of a career list under a new name.
- **Format:** `copy_incareer [filename] [manager] [gcareer] [root] [from] [to]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `copy_incareer GLOBAL\GLOBALB.BUN GCareers Main GCareerRaces S2_SPON_STREET_1 S2_SPON_STREET_NEW`

=======================================================
#### `remove_incareer`
- **Required Version:** Binary v2.1.0
- **Usage:** removes a collection from a career list.
- **Format:** `remove_incareer [filename] [manager] [gcareer] [root] [collection]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `remove_incareer GLOBAL\GLOBALB.BUN GCareers Main GCareerRaces S2_SPON_STREET_NEW`

=======================================================
#### `update_incareer`
- **Required Version:** Binary v2.1.0
- **Usage:** sets a field of a collection in a career list, at the top level, inside a sub-part or at a
  [path](#field-paths).
- **Format:** `update_incareer [filename] [manager] [gcareer] [root] [collection] ([path...]) [property] [value]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `update_incareer GLOBAL\GLOBALB.BUN GCareers Main GCareerRaces S2_SPON_STREET_NEW IsSUVRace True`

### Car parts

These commands edit the parts of a `DBModelParts` collection (`[model]`), as the Car Parts Editor does. Every change
made in the Car Parts Editor is written as one of these commands when the editor closes.

- `[part]` is the part's name: its `PartLabel` in Underground 1, Underground 2 and Most Wanted, and in Carbon,
  ProStreet and Undercover the name built from its `PART_NAME_SELECTOR`, `PART_NAME_OFFSETS`, `BRAND_NAME` and
  `PART_NAME_BASE_HASH` attributes, the way the game builds it. A part can also be given by its position, counting
  from 0: `#0`, `#1`... The editor writes the position only for a part whose name another part has too. A part is
  found by the name it has at that line, so a line that changes its name attributes changes how the next lines find
  it.
- `[attribute]` is the attribute's label, like `PART_NAME_OFFSETS`, or its key in hexadecimal, like `0xBB318B8F`. A
  custom attribute is given by its name.
- Values are written as in the editor's property grid. Text values can have escaped quotes.

=======================================================
#### `add_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** adds a part with a name at the end. In Underground 1, Underground 2 and Most Wanted the name is its
  `PartLabel`; in Carbon, ProStreet and Undercover it is a `PART_NAME_BASE_HASH` attribute, which names a part
  without `PART_NAME_SELECTOR`. Gives an error if a part has that name already.
- **Format:** `add_inparts [filename] [manager] [model] [part]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `add_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY`

=======================================================
#### `copy_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** copies a part, with all its attributes, right after it, as *Copy Part* does. The copy has the same name,
  so it is found by its position, one after the part's.
- **Format:** `copy_inparts [filename] [manager] [model] [part]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `copy_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT00_BODY`

=======================================================
#### `remove_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** removes a part.
- **Format:** `remove_inparts [filename] [manager] [model] [part]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `remove_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO #12`

=======================================================
#### `update_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** changes a field of a part, like `CarPartGroupID` in Underground 1, Underground 2 and Most Wanted. A field
  in a group of fields, like `LodStruct` in Underground 2 and Most Wanted, is given after the group's name. Carbon,
  ProStreet and Undercover parts have only attributes.
- **Format:** `update_inparts [filename] [manager] [model] [part] ([struct]) [property] [value]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `update_inparts GLOBAL\GLOBALB.BUN DBModelParts 350Z 350Z_KIT01_BODY LodStruct Concatenator _KIT01`

=======================================================
#### `move_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** moves a part one up or down, or to the first or last place.
- **Format:** `move_inparts [filename] [manager] [model] [part] [up/down/first/last]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `move_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY first`

=======================================================
#### `reverse_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** reverses the order of the parts.
- **Format:** `reverse_inparts [filename] [manager] [model]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `reverse_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO`

=======================================================
#### `sort_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** sorts the parts by name, as *Sort Parts By Name* does.
- **Format:** `sort_inparts [filename] [manager] [model]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `sort_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO`

=======================================================
#### `replace_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** finds and replaces text in all parts, as the parts editor's *Find and Replace* does. `label` changes only
  the labels, `all` every name and text of the parts and their attributes. `case` matches letter case, `nocase`
  doesn't. The text to find is a regular expression, as in the editor.
- **Format:** `replace_inparts [filename] [manager] [model] [all/label] [case/nocase] [find] [replace]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `replace_inparts GLOBAL\GLOBALB.LZC DBModelParts MYCAR all case 911TURBO MYCAR`

=======================================================
#### `clear_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** removes all parts. Put it before the lines *Script Node* writes for a `DBModelParts` collection to rebuild
  a collection that already has parts.
- **Format:** `clear_inparts [filename] [manager] [model]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `clear_inparts GLOBAL\GLOBALB.LZC DBModelParts MYCAR`

=======================================================
#### `add_attribute_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** adds an attribute to a part, with its values or its default ones. A part that has it already keeps it,
  with the values given if there are any, so a script can give a part an attribute whether it had it or not. The
  values depend on the kind of attribute:

  | Kind | Values |
  |---|---|
  | Boolean, integer, floating, key | one value |
  | String | the text |
  | TwoString | one or two texts; a second one left out doesn't exist |
  | Color | red, green, blue and alpha, from 0 to 255 |
  | Part ID | the part ID, like `BODY`, and its level |
  | Model table | none: set its fields with `update_attribute_inparts` |

  A string that doesn't exist is set with `update_attribute_inparts`, as `ValueExists False`. For an attribute the
  game doesn't know, use `add_custom_attribute_inparts`.
- **Format:** `add_attribute_inparts [filename] [manager] [model] [part] [attribute] ([value]...)`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `add_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY KITNUMBER 5`

=======================================================
#### `remove_attribute_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** removes an attribute, custom ones included, from a part.
- **Format:** `remove_attribute_inparts [filename] [manager] [model] [part] [attribute]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `remove_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY STOCK`

=======================================================
#### `update_attribute_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** changes a value of an attribute, like `Value`, `Value1` or `Value1Exists`, as named in the property
  grid. Changing `Type` makes it another attribute, found by the new label after that line. Custom attributes are
  changed with `update_custom_attribute_inparts`.
- **Format:** `update_attribute_inparts [filename] [manager] [model] [part] [attribute] [property] [value]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `update_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY PART_NAME_OFFSETS Value1 KIT05`

=======================================================
#### `move_attribute_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** moves an attribute of a part one up or down, or to the first or last place.
- **Format:** `move_attribute_inparts [filename] [manager] [model] [part] [attribute] [up/down/first/last]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `move_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY KITNUMBER last`

=======================================================
#### `reverse_attribute_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** reverses the order of the attributes of a part.
- **Format:** `reverse_attribute_inparts [filename] [manager] [model] [part]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `reverse_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY`

=======================================================
#### `sort_attribute_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** sorts the attributes of a part by key, as *Sort Attributes By Key* does.
- **Format:** `sort_attribute_inparts [filename] [manager] [model] [part]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `sort_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY`

=======================================================
#### `add_custom_attribute_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** adds a custom attribute with a name, a type and optionally its value. A part that already has a custom
  attribute with that name gets its type and value replaced. The value depends on the type:

  | Type | Value |
  |---|---|
  | `Boolean` | `True` or `False` |
  | `Integer` | a whole number |
  | `Floating` | a number |
  | `Key` | a name, or a hash like `0x1A2B3C4D` |
  | `String` | the text, or nothing for no string |
  | `TwoString` | up to two texts; the ones left out don't exist |
  | `Color` | red, green, blue and alpha, from 0 to 255 |

  Underground 1 has no `TwoString` custom attributes.
- **Format:** `add_custom_attribute_inparts [filename] [manager] [model] [part] [name] [type] ([value]...)`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `add_custom_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY MY_COLOR Color 255 128 0 255`

=======================================================
#### `update_custom_attribute_inparts`
- **Required Version:** Binarius v2.11
- **Usage:** changes the value of a custom attribute, as in `add_custom_attribute_inparts` for its type.
- **Format:** `update_custom_attribute_inparts [filename] [manager] [model] [part] [name] ([value]...)`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `update_custom_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY MY_TEXT "Hello"`

In the editor:

- *Copy Attribute* (Alt+C) and *Paste Attribute* (Alt+V) in the Car Parts Editor copy an attribute over another
  part, also of another car of the same game: pasting replaces the values of the same attribute, or adds it.
- *Script Part* and *Script Attribute* in the Car Parts Editor write the commands that add the selected part with all
  its attributes, or give its part the selected attribute with its values.
- *Script Node* on a `DBModelParts` collection also writes the commands that add every part of the collection, in
  order, to a collection without parts (for example a new one, or after `clear_inparts`). A part that has an attribute more than once (some Carbon hoods have
  `CARBONFIBRE` twice) gets it once, and a comment line says so.
- Copying a `DBModelParts` collection offers to replace the old name with the new one in its parts, which writes a
  `replace_inparts` line.

### Strings

A `[key]` is the string's hash in hexadecimal (`0x1A2B3C4D`). Commands that find an existing string
(`update_string`, `remove_string`) also accept its label, which is hashed. Commands that add a string
(`add_string`, `add_or_update_string`) take a hexadecimal key or the keyword `AUTO`, which makes the key the hash of
the given label.

*Script Node* on a string block writes an `add_string` line for every string, or `add_or_update_string` with *Use
add_or_update commands where possible in Script Node* on in the settings. A string with a line break gets a comment
line instead, since a script line can't hold it.

#### Characters in strings

Write the text as it should appear in the game, and save the script as UTF-8. Binarius v2.11 packs it with the
file's character set, the way the games do.

| Game | Character set used |
|---|---|
| Underground 1, Underground 2, Most Wanted | The one inside the string block. |
| Carbon, ProStreet, Undercover | The one in the file (`<Language>_Global.bin`, ProStreet's `<Language>_Global_DLC.bin`). Other files use the one of `<Language>_Global.bin` in the same folder, or if there is none, the retail one built into Binarius. Undercover's `<Language>_Supplement.bin` uses Global's, as the game does. |

The language comes from the start of the file name, like `English_` in `English_Frontend.bin`. A Carbon, ProStreet
or Undercover file without that and without a set of its own can only be given ASCII text. Character sets and fonts
are never changed, so a character has to be in the language's set (and the game's font) to be used.

A character that can't be encoded is an error in every game, in every script whatever its `version`, and in the
editor: the string keeps the text it had, and `add_string` adds nothing. The error names the characters, like
`Ж U+0416`, and is written to `EndError.log`.

- Old scripts that typed packed bytes as symbols get this error for the symbols that aren't in the language's set.
  Write them as the real text instead. `é` and other letters that are in the set work in old scripts too.
- `string_value_equals` compares with the real text, so old scripts that compared with those symbols have to
  compare with the real text too.
- `stop_errors true` hides these errors. The string still isn't changed.
- `U+FFFD` in a message usually means the script was saved as ANSI instead of UTF-8.
- `import synchronize` of an Underground 1, Underground 2 or Most Wanted string block replaces the character set.
  It is refused if a string that stays can't be written with the new one.

=======================================================
#### `add_string`
- **Required Version:** Binary v2.1.0
- **Usage:** adds a string to a string block. Use `AUTO` as the key to hash it from the label.
- **Format:** `add_string [filename] [manager] [strblock] [key/AUTO] [label] [text]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Examples:**
  - `add_string LANGUAGES\English_Global.bin STRBlocks Global AUTO CAR_NAME_MYCAR "My Car"`
  - `add_string LANGUAGES\English_Global.bin STRBlocks Global 0x1A2B3C4D CAR_NAME_MYCAR "My Car"`

=======================================================
#### `update_string`
- **Required Version:** Binary v2.1.0
- **Usage:** sets a field of a string, such as its text or label.
- **Format:** `update_string [filename] [manager] [strblock] [key] [property] [value]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `update_string LANGUAGES\English_Global.bin STRBlocks Global CAR_NAME_MYCAR Text "My Better Car"`

=======================================================
#### `add_or_update_string`
- **Required Version:** Binary v2.4.0
- **Usage:** adds a string, or, if one with the same key already exists, changes its text. The label is only used
  for a new string: an existing one keeps its label, even if it's different. Use `AUTO` as the key to hash it from
  the label. Any other key has to be hexadecimal and not 0. Before Binarius v2.11, an existing string was looked up
  by the label instead, which failed or changed another string when the label didn't match the key.
- **Format:** `add_or_update_string [filename] [manager] [strblock] [key/AUTO] [label] [text]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `add_or_update_string LANGUAGES\English_Global.bin STRBlocks Global AUTO CAR_NAME_MYCAR "My Car"`

=======================================================
#### `remove_string`
- **Required Version:** Binary v2.1.0
- **Usage:** removes a string.
- **Format:** `remove_string [filename] [manager] [strblock] [key]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `remove_string LANGUAGES\English_Global.bin STRBlocks Global CAR_NAME_MYCAR`

### Textures

A texture `[key]` is the texture's hash in hexadecimal, or its name, which is hashed. Texture files are `.dds`
files shipped with the mod, relative to the folder of the endscript.

The commands that import `.dds` files take an optional last argument, `fix_palette` (Binarius v2.11.1). The game stores
the palettes of 4 and 8 bit textures as blue, green, red, alpha, and `.dds` files store them as red, green, blue,
alpha. Without the argument the palette is copied as it is, as it always was, so `.dds` files made for older
versions keep their colors. With it, red and blue are swapped, for `.dds` files with the right colors, such as ones
made by other tools or exported by Binarius with the "Fix colors of 4/8 bit textures" setting. Other textures are not
affected.

=======================================================
#### `add_texture`
- **Required Version:** Binary v2.1.0
- **Usage:** adds a texture from a `.dds` file to a texture pack.
- **Format:** `add_texture [filename] [manager] [tpkblock] [texname] [path] (fix_palette)`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Examples:**
  - `add_texture CARS\MYCAR\TEXTURES.BIN TPKBlocks MYCAR_TEXTURES MYCAR_BADGING textures\MYCAR_BADGING.dds`
  - `add_texture CARS\MYCAR\TEXTURES.BIN TPKBlocks MYCAR_TEXTURES MYCAR_DECAL textures\MYCAR_DECAL.dds fix_palette`

=======================================================
#### `copy_texture`
- **Required Version:** Binary v2.1.0
- **Usage:** copies a texture in the same pack under a new name.
- **Format:** `copy_texture [filename] [manager] [tpkblock] [from] [to]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `copy_texture CARS\MYCAR\TEXTURES.BIN TPKBlocks MYCAR_TEXTURES MYCAR_BADGING MYCAR_BADGING_ALT`

=======================================================
#### `remove_texture`
- **Required Version:** Binary v2.1.0
- **Usage:** removes a texture from a pack.
- **Format:** `remove_texture [filename] [manager] [tpkblock] [key]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `remove_texture CARS\MYCAR\TEXTURES.BIN TPKBlocks MYCAR_TEXTURES MYCAR_BADGING_ALT`

=======================================================
#### `replace_texture`
- **Required Version:** Binary v2.1.0
- **Usage:** replaces the image of an existing texture with a `.dds` file and keeps its name.
- **Format:** `replace_texture [filename] [manager] [tpkblock] [key] [path] (fix_palette)`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `replace_texture CARS\MYCAR\TEXTURES.BIN TPKBlocks MYCAR_TEXTURES MYCAR_BADGING textures\new_badging.dds`

=======================================================
#### `update_texture`
- **Required Version:** Binary v2.1.0
- **Usage:** sets a field of a texture.
- **Format:** `update_texture [filename] [manager] [tpkblock] [key] [property] [value]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `update_texture CARS\MYCAR\TEXTURES.BIN TPKBlocks MYCAR_TEXTURES MYCAR_BADGING CollectionName MYCAR_LOGO`

=======================================================
#### `add_or_replace_texture`
- **Required Version:** Binary v2.4.0
- **Usage:** adds a texture from a `.dds` file, or replaces the image of the texture if it already exists. The first
  name finds the existing texture, by its CollectionName or its BinKey in hexadecimal. The second name is the
  CollectionName the texture gets when it is new.
- **Format:** `add_or_replace_texture [filename] [manager] [tpkblock] [CollectionName/BinKey (if exists)] [CollectionName (if new)] [path] (fix_palette)`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Examples:**
  - `add_or_replace_texture CARS\MYCAR\TEXTURES.BIN TPKBlocks MYCAR_TEXTURES MYCAR_BADGING MYCAR_BADGING textures\MYCAR_BADGING.dds`
  - `add_or_replace_texture CARS\MYCAR\TEXTURES.BIN TPKBlocks MYCAR_TEXTURES 0x1A2B3C4D MYCAR_BADGING textures\MYCAR_BADGING.dds`

=======================================================
#### `bind_textures`
- **Required Version:** Binary v2.1.0
- **Usage:** adds every `.dds` file in a folder to a texture pack, named after the file. For textures that already
  exist, `negate` keeps them, `synchronize` replaces their image, and `override` removes and adds them again.
- **Format:** `bind_textures [type] [filename] [manager] [tpkblock] [folder] (fix_palette)`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `bind_textures synchronize CARS\MYCAR\TEXTURES.BIN TPKBlocks MYCAR_TEXTURES textures`

#### Scripting a texture pack
*Script Node* on a texture pack asks what to script:

- **Block Only** writes, in the command prompt, the lines that set the fields of the texture pack, its animations
  (with their frames) and its texture pages with `update_collection`. No texture is written or exported.
- **Block and All Textures** also scripts every texture. With *Also export the textures* ticked, it saves an
  `.endscript` file and a folder named after it with every texture as a `.dds` file, since texture commands read
  files and run only in scripts; each texture is added with `add_texture` and its fields set with `update_texture`.
  With the box not ticked, nothing is exported: the prompt gets only the `update_texture` lines of every texture,
  which change textures that are there already where the lines are run.

With *Use add_or_update commands where possible in Script Node* on in the settings, exported textures are written
with `add_or_replace_texture`, so the script also runs where the textures exist already. While *Fix colors of 4/8
bit textures* is on, the `.dds` files are written with fixed colors and the lines get `fix_palette`.

The Texture Editor, the Animation Editor and the Texture Page Editor have *Script* items that write lines to the
command prompt (when the Texture Editor is closed), except for exported textures:

- *Textures > Script Texture* and *Script All Textures* write the `update_texture` lines of the selected texture or
  of every texture. With *Also export as .dds files* ticked, they save an `.endscript` file and a folder beside it with
  the textures instead, as *Script Node* does, with the lines that add the textures from those files; the paths are
  relative to the folder of the script.
- *Animations > Script Animation* writes the lines that set every field and frame of the selected animation;
  *Script All Animations* writes the list of animations as it is, starting with its `Count`.
- *Pages > Script Page* and *Script All Pages* do the same for texture pages.

Animations, frames and texture pages are found by name where the editor writes lines for them
(`Animations SPIN FramesPerSecond 24`, `TexturePages PAGE_TEX U1 0.75`), and by position (`[002]`) when their name
is empty, shared with another item of the list, or can't be told from a position or `Count`. A line that renames an
item finds it by its old name. The lines of one item set an item that must exist where they are run. The lines of a
whole list (*Script Node*, *Script All Animations*, *Script All Pages*) make the list as it is, so they replace the
animations, frames or pages that are there: after its `Count`, they set the name of every item by position, then
the other fields of each item by its name. Frames have no field but their name, so they stay by position.

Texture lines (`update_texture`, and the key of `add_or_replace_texture`) find a texture by its full name, which its
key is the hash of, and by its key in hexadecimal when the full name is not known.

The `...` button of `Animations`, `TexturePages` and `FrameTextures` in the editor's property grid opens the
Animation Editor (at the animation, for its frames) or the Texture Page Editor; the lines for the changes made there
go to the command prompt when it is closed.

- A texture whose name was cut short in the file is written with its full name, which its key is the hash of; saving
  the texture pack cuts the name short again. If the full name is not known (not in the key lists), the texture is
  left out and a comment line says so.
- Textures come back as a `.dds` import makes them, as when you export and import them in the Texture Editor: what the
  `.dds` file doesn't hold, like the original header of NFS World textures, is not kept.

### Game files

=======================================================
#### `new`
- **Required Version:** Binary v2.1.0
- **Usage:** adds a game file to the files being edited, for example one created by `unpack_stream`.
  - `negate`: if the file does not exist, create it and load it; otherwise, load it entirely into memory.
  - `override`: create a new file whether it exists or not, and load it into memory.
  - `synchronize`: if the file does not exist, create it and load it; otherwise, erase all collections the editor
    loads from it, keep everything the editor does not touch, and load it into memory.
- **Format:** `new [type] [filename]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `new negate TRACKS\MYSTREAMDATA\STREAML4RA_0x1234.BIN`

In the editor, *Create Empty File...* in the tree's context menu puts a `new negate` line in the prompt for you
to name the file and run. An empty file is opened with a warning, and has nothing in it until something is added.

=======================================================
#### `delete`
- **Required Version:** Binary v2.1.0
- **Usage:** saves a game file and stops editing it. Used to finish a file added with `new`, for example before
  `pack_stream`. A warning given while saving, like too many unique car part attribute tables, is listed with the
  errors of the script, but the file is still saved and closed, and the script goes on.
- **Format:** `delete [filename]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `delete TRACKS\MYSTREAMDATA\STREAML4RA_0x1234.BIN`

=======================================================
#### `discard`
- **Required Version:** Binarius v2.11
- **Usage:** stops editing a game file without saving it. Changes made to it since it was last saved are lost, and
  the file on disk stays as it is. Gives an error if the file is not open.
- **Format:** `discard [filename]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `discard TRACKS\MYSTREAMDATA\STREAML4RA_0x1234.BIN`

=======================================================
#### `update_file`
- **Required Version:** Binarius v2.13
- **Usage:** sets a property of an open game file, as the editor's property grid shows them when the file itself is
  selected. They are used when the file is saved, and last until it is closed:
  - `SaveCompression`: compression to save the file with. `Uncompressed` is the default, also for files that were
    compressed, except in World, whose files keep the compression they were opened with. The others are `JDLZ`, `HUFF`, `RAWW` and `COMP` (only `JDLZ` and `COMP` in Underground 1,
    only `COMP` in Hot Pursuit 2), `RFPK` in Undercover, and `InPlace` in World.
  - `SaveEncrypted`: `True` or `False`, only in World, whose language files are encrypted. Files stay as they were opened
    unless it is set. Only files that start with strings or textures can be encrypted.

  A file can't be both compressed and encrypted. The games only decompress the files they expect to be compressed,
  usually the `.LZC` ones, so others should stay uncompressed. The other properties are read only.
- **Format:** `update_file [filename] [property] [value]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Examples:**
  - `update_file GLOBAL\INGAMEB.LZC SaveCompression JDLZ`
  - `update_file LANGUAGES\ENGLISH_GLOBAL.BIN SaveEncrypted True`

=======================================================
#### `unpack_stream`
- **Required Version:** Binary v2.5.5
- **Usage:** unpacks stream file and saves all its contents into a folder specified. stream data can later be
  accessed via `new` and `delete` commands.
- **Format:** `unpack_stream [LXRY] [STREAMLXRY] [unpack_path]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `unpack_stream TRACKS\L4RA.BUN TRACKS\STREAML4RA.BUN TRACKS\MYSTREAMDATA`

=======================================================
#### `pack_stream`
- **Required Version:** Binary v2.5.5
- **Usage:** packs the contents of a folder made by `unpack_stream` back into the stream file, and updates the
  location file.
- **Format:** `pack_stream [LXRY] [STREAMLXRY] [source_path]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** yes
- **Example:** `pack_stream TRACKS\L4RA.BUN TRACKS\STREAML4RA.BUN TRACKS\MYSTREAMDATA`

A typical stream edit:

```
unpack_stream TRACKS\L4RA.BUN TRACKS\STREAML4RA.BUN TRACKS\MYSTREAMDATA
new negate TRACKS\MYSTREAMDATA\STREAML4RA_0x1234.BIN
add_texture TRACKS\MYSTREAMDATA\STREAML4RA_0x1234.BIN TPKBlocks TRACK_TEXTURES MY_BILLBOARD textures\MY_BILLBOARD.dds
delete TRACKS\MYSTREAMDATA\STREAML4RA_0x1234.BIN
pack_stream TRACKS\L4RA.BUN TRACKS\STREAML4RA.BUN TRACKS\MYSTREAMDATA
```

### Files and folders

`[type]` decides what happens to a file that already exists: `negate` leaves it alone, while `synchronize` and
`override` replace it.

=======================================================
#### `create_file`
- **Required Version:** Binary v2.1.0
- **Usage:** creates an empty file, and its folders when missing.
- **Format:** `create_file [type] [pathtype] [path]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `create_file negate absolute scripts\MyMod.ini`

=======================================================
#### `create_folder`
- **Required Version:** Binary v2.1.0
- **Usage:** creates a folder, with every missing folder of its path. An empty path (`""`) or no path at all is
  the game folder, next to the game's executable, with `absolute`, or the script's folder with `relative`; it is
  created if it doesn't exist (for example the output folder while saving to another folder). A leading `\` or `/`
  stays in that folder instead of going to the root of the drive. The optional path needs Binarius v2.12.
- **Format:** `create_folder [pathtype] [path]` or `create_folder [pathtype]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `create_folder absolute CARS\MYCAR\TEXTURES`

=======================================================
#### `erase_file`
- **Required Version:** Binary v2.1.0
- **Usage:** deletes a file.
- **Format:** `erase_file [pathtype] [path]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `erase_file absolute scripts\OldMod.asi`

=======================================================
#### `erase_folder`
- **Required Version:** Binary v2.1.0
- **Usage:** deletes a folder with everything in it.
- **Format:** `erase_folder [pathtype] [path]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `erase_folder absolute TRACKS\MYSTREAMDATA`

=======================================================
#### `move_file`
- **Required Version:** Binary v2.1.0
- **Usage:** copies a file to another place, creating the folders when missing. The source stays where it is.
  Read-only and hidden files at the destination are overwritten too.
- **Format:** `move_file [type] [pathfromtype] [pathtotype] [pathfrom] [pathto]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `move_file override relative absolute files\GEOMETRY.BIN CARS\MYCAR\GEOMETRY.BIN`

=======================================================
#### `move_folder`
- **Required Version:** Binarius v2.11
- **Usage:** copies a folder with all its files and subfolders to another place. With `negate`, files that already
  exist at the destination are kept; otherwise they are overwritten, including read-only and hidden ones.
- **Format:** `move_folder [type] [pathfromtype] [pathtotype] [pathfrom] [pathto]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `move_folder override relative absolute files\CARS\MYCAR CARS\MYCAR`

### INI files

The INI commands edit settings files of the game folder, such as the settings of an `.asi` mod, and keep the rest of
the file as it is: comments, blank lines, order, spacing and line endings.

- `[path]` is relative to the game folder.
- `[section]` is written as `Section` or `[Section]`. Use `""` or `[]` for keys placed before the first section.
- Section and key names ignore letter case.
- `[comment]` is optional. If it starts with `//`, `;` or `#`, it is written as is; otherwise `// ` is put in front
  of it. It is placed after the value. Without a comment, a key that is updated keeps the comment it has.

=======================================================
#### `add_ini`
- **Required Version:** Binarius v2.11
- **Usage:** adds a key to an INI file, creating the file, its folders and the section when missing. Fails if the
  key already exists in that section.
- **Format:** `add_ini [path] [section] [key] [value] ([comment])`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Examples:**
  - `add_ini scripts\MyMod.ini Main EnableFeature 1`
  - `add_ini scripts\MyMod.ini Main MaxSpeed 300 "added by My Car Pack"` writes `MaxSpeed = 300 // added by My Car Pack`

=======================================================
#### `update_ini`
- **Required Version:** Binarius v2.11
- **Usage:** changes the value of an existing key. Fails if the file, the section or the key does not exist, and
  never creates anything.
- **Format:** `update_ini [path] [section] [key] [value] ([comment])`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Examples:**
  - `update_ini scripts\MyMod.ini Main EnableFeature 0`
  - `update_ini scripts\MyMod.ini [Main] MaxSpeed 320 "; raised for the new cars"`

=======================================================
#### `add_or_update_ini`
- **Required Version:** Binarius v2.11
- **Usage:** changes the value of a key, or adds it (creating the file, folders and section) when it is missing.
- **Format:** `add_or_update_ini [path] [section] [key] [value] ([comment])`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Examples:**
  - `add_or_update_ini scripts\MyMod.ini Main EnableFeature 1`
  - `add_or_update_ini scripts\MyMod.ini "" Version 2 "#file format version"`

=======================================================
#### `remove_ini`
- **Required Version:** Binarius v2.12
- **Usage:** with a key, removes the key (its whole line, with its inline comment) from the section; the section stays,
  even when it gets empty. Without a key, removes the whole section: its header and every line below it up to the
  next section. Comments right above the section's header, after a blank line, go with it; comments right above the
  next section's header, after a blank line, stay with that section. `""` or `[]` as the section removes the keys
  placed before the first section, and keeps the comments there. A key or section listed more than once is removed
  everywhere. Fails if the file, the section or the key does not exist; use [`if ini_exists`](#if-checks) to remove
  a key only when it is there.
- **Format:** `remove_ini [path] [section] ([key])`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Examples:**
  - `remove_ini scripts\MyMod.ini Main OldOption` removes the key `OldOption` of section `[Main]`
  - `remove_ini scripts\MyMod.ini [Legacy]` removes the section `[Legacy]` with its keys

### Game helpers

=======================================================
#### `speedreflect`
- **Required Version:** Binary v2.2.0
- **Usage:** copies `SpeedReflect.asi` from the editor's folder into the game. `auto` writes it as
  `scripts\SpeedReflect.asi`. Otherwise the argument is the path of the file to write, relative to the game folder,
  and its folders are created when missing: `GLOBAL\WhyScriptsInGlobalLol` writes the file `WhyScriptsInGlobalLol`
  into `GLOBAL`.
- **Format:** `speedreflect [auto/path]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Examples:**
  - `speedreflect auto`
  - `speedreflect GLOBAL\WhyScriptsInGlobalLol`

=======================================================
#### `unlock_memory`
- **Required Version:** Binary v2.2.0
- **Usage:** unlocks the memory limits of a game memory file, so larger files can be loaded. `all` unlocks the
  memory files in the `GLOBAL` folder; otherwise give one file, relative to the game folder.
- **Format:** `unlock_memory [all/path]`
- **Used in Endscripts:** yes
- **Used in Editor Prompt:** no
- **Example:** `unlock_memory all`

=======================================================

---

## If checks

These are the checks an [`if`](#if) block can use. Each check line is followed by `do`, `else` and `end` lines.
A check that cannot be evaluated (for example a file that was never loaded) counts as false.

| Check | Format | Required Version |
|---|---|---|
| `collection_exists` | `if collection_exists [filename] [manager] [collection]` | Binary v2.1.0 |
| `collection_value_equals` | `if collection_value_equals [filename] [manager] [collection] ([path...]) [property] [value]` | Binary v2.1.0 |
| `string_exists` | `if string_exists [filename] [manager] [strblock] [key]` | Binary v2.1.0 |
| `string_value_equals` | `if string_value_equals [filename] [manager] [strblock] [key] [property] [value]` | Binary v2.1.0 |
| `texture_exists` | `if texture_exists [filename] [manager] [tpkblock] [key]` | Binary v2.1.0 |
| `texture_value_equals` | `if texture_value_equals [filename] [manager] [tpkblock] [key] [property] [value]` | Binary v2.1.0 |
| `file_exists` | `if file_exists [pathtype] [path]` | Binary v2.1.0 |
| `directory_exists` | `if directory_exists [pathtype] [path]` | Binary v2.1.0 |
| `incareer_exists` | `if incareer_exists [filename] [manager] [gcareer] [root] [collection]` | Binary v2.2.0 |
| `incareer_value_equals` | `if incareer_value_equals [filename] [manager] [gcareer] [root] [collection] ([path...]) [property] [value]` | Binary v2.2.0 |
| `ini_exists` | `if ini_exists [path] [section] [key]` | Binarius v2.11 |
| `ini_equals` | `if ini_equals [path] [section] [key] [value]` | Binarius v2.11 |
| `inparts_exists` | `if inparts_exists [filename] [manager] [model] [part]` | Binarius v2.12 |
| `inparts_value_equals` | `if inparts_value_equals [filename] [manager] [model] [part] ([struct]) [property] [value]` | Binarius v2.12 |
| `attribute_inparts_exists` | `if attribute_inparts_exists [filename] [manager] [model] [part] [attribute]` | Binarius v2.12 |
| `attribute_inparts_value_equals` | `if attribute_inparts_value_equals [filename] [manager] [model] [part] [attribute] [property] [value]` | Binarius v2.12 |
| `custom_attribute_inparts_exists` | `if custom_attribute_inparts_exists [filename] [manager] [model] [part] [name]` | Binarius v2.12 |
| `custom_attribute_inparts_value_equals` | `if custom_attribute_inparts_value_equals [filename] [manager] [model] [part] [name] ([value]...)` | Binarius v2.12 |

`string_value_equals` compares `Text` with the decoded text (see [characters in strings](#characters-in-strings)).

The car parts checks name the model, parts, fields and attributes as the [car parts commands](#car-parts) do: a part
by its name or `#index`, an attribute by its label, its key in hexadecimal or, for a custom attribute, its name.
A model, part or attribute that does not exist makes the check false.
- `inparts_exists` is true when the model has the part. `inparts_value_equals` compares a field of the part, or of a
  group of fields like `LodStruct`, as `update_inparts` names it.
- `attribute_inparts_exists` is true when the part has the attribute, default or custom.
  `custom_attribute_inparts_exists` is true only for a custom attribute of that name, so a default attribute with
  the same label doesn't count.
- `attribute_inparts_value_equals` compares a field of the attribute, as `update_attribute_inparts` names it
  (`Value`, `Red`, `ID`...).
- `custom_attribute_inparts_value_equals` is true when the custom attribute has exactly the values given, as
  `update_custom_attribute_inparts` takes them: the same number of values (none for a `String` with no string),
  each the same text.
- Values are compared as text, as the editor shows them, and letter case counts.

`ini_exists` is true when the key exists in that section of the INI file. A missing file counts as false.
`ini_equals` is true when the key exists and its value, without the inline comment and surrounding spaces, is exactly
the given value (letter case counts). The INI path, section and key work as in the [INI commands](#ini-files).

Examples:

```
if file_exists absolute scripts\SpeedReflect.asi
do
infobox "SpeedReflect is already installed."
else
speedreflect auto
end

if ini_exists scripts\MyMod.ini Main EnableFeature
do
update_ini scripts\MyMod.ini Main EnableFeature 1
else
add_ini scripts\MyMod.ini Main EnableFeature 1 "added by My Car Pack"
end

if ini_equals scripts\MyMod.ini Main Version 2
do
else
infobox "This mod needs version 2 of MyMod."
end

if custom_attribute_inparts_exists GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY MY_ATTRIBUTE
do
update_custom_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY MY_ATTRIBUTE 1
else
add_custom_attribute_inparts GLOBAL\GLOBALB.LZC DBModelParts 911TURBO 911TURBO_KIT05_BODY MY_ATTRIBUTE Integer 1
end
```

---

## The version command in Binarius and Binercover

Binary's `version` command took one argument: `version 2.5.5`. Two forks of Binary, Binarius and Binercover,
continue Binary's version numbers, so a version number alone does not say which fork a script was made for.

Binercover added an optional second argument with the fork's name, and Binarius v2.11 adopts it:

```
version [#.#.#.#] (forkname)
```

How Binarius v2.11 treats a `version` line (examples with Binarius v2.11):

| Line | Result |
|---|---|
| `version 2.5.5` | Runs: a script made for an older version. |
| `version 2.11` or `version 2.11 binarius` | Runs. The fork name is not case-sensitive. |
| `version 2.12` | Asks first: *The endscript was made for version 2.12, which is newer than this Binarius (2.11.0.0).* |
| `version 2.5.5 binercover` (or any other fork name) | Asks first: *The endscript says it was made for binercover, not Binarius.* |
| `version 3.0 binercover` | Asks first, giving both reasons. |

When Binarius asks, the question gives the exact reason and warns that *the endscript may use commands or options
this version does not know, so it may not get applied completely*, then offers **Continue** or **Cancel** (Cancel is
the default). The question comes as soon as the `version` line is read, before the rest of the script, and nothing
is changed if you cancel. If you continue, commands this version does not know are reported as errors when the
script runs, and the rest is applied. An appended script with the same reason is not asked about again. In CLI mode
the question is asked in the console (`yes` or `no`).

Before Binarius v2.11, these scripts were refused without a question. The original Binary refuses a `version` line
with a fork name, because it does not expect a second argument.

Mods that use Binarius-only commands should name the fork and the version, so users of other forks and older
versions are told why the script may not work, instead of meeting an error on the first unknown command:

```
[VERSN2]
version 2.11 binarius
```

---

## Saving without write permission

When a launcher is loaded and Binarius cannot write to its game folder, Binarius v2.11 asks the user to run it as
administrator or to save to a folder on the Desktop named after the launcher. Scripts need no changes for that:

- Everything a script writes in the game folder goes to the same path in the Desktop folder. The game folder is
  left as it is.
- Everything read from the game folder, including `if` checks, takes the file in the Desktop folder when it
  exists there, and the one in the game folder otherwise. An `update_ini` after a `move_file` finds that file.
- `erase_file` and `erase_folder` cannot delete from the game folder. They list what to delete in
  `_Binarius Desktop Save.txt` in the Desktop folder, and the rest of the script sees it as deleted.
- `relative` paths inside the game folder work the same way. Paths outside of it are written where they are.
- A Desktop folder of that name is used again for the same game. If it holds other files, or belongs to another
  game, `(2)` is added to the name.

---

## Scripts and loose files

Since Binarius v2.13 the editor can open files without a launcher (Main > Open Loose File), even of several games.
Commands then name them by their full paths, in quotes if they have spaces:
`update_file "C:\MY FILES\INGAMEB.LZC" SaveCompression JDLZ`.

While all open files are from the same game and build, and in the same game folder, paths from the game folder work
too, so a script made for a launcher runs as it is. Otherwise:

- such paths are not found, and commands that need the game folder (`unlock_memory`, `speedreflect`, `pack_stream`,
  `unpack_stream`, and `absolute` paths that are not full ones) stop with an error;
- `new` can't tell which game its file is from and stops with an error, unless the open files are at least of the
  same game and build.

---

## Converting legacy scripts

Binarius has a converter for scripts written for older versions: **Scripting > Convert Legacy Endscript...** in the
editor, with a launcher loaded, and **Tools > Convert Legacy Endscript...** in the start window, without one.

1. Pick the old script.
2. In the options window:
   - In the start window, pick the game the script is for. The editor uses the game of the loaded launcher.
   - Tick the conversions to run (both are ticked by default):
     - **Convert Old Underground 1/2 CarTypeInfo**: the CarTypeInfo fields of Underground 1 and 2 before Binarius
       v2.11 (see [Old Underground CarTypeInfo fields](#old-underground-cartypeinfo-fields)). Only for Underground 1
       and Underground 2.
     - **Convert Old Endscript fields to Binarius 2.12**: the fields Binarius 2.12 renamed or reads differently, in
       every game (see [Fields changed in Binarius 2.12](#fields-changed-in-binarius-212)).
   - **Keep mistakes from legacy Binary/Nikki (exact old result)**: see below.
   - If the script pulls in other scripts with [`append`](#append), nested ones included, choose what to do with
     them (see [Appended scripts](#appended-scripts) below).
3. Choose where to save the converted script. The original is never overwritten.

A report (`<name>_report.txt`) is written next to the converted script, listing every line that was changed or
needs a look, in every file converted. Lines the converter does not handle are copied as they are, so converting a
script twice changes nothing (except with **Keep mistakes** on texture fields, see below).

By default the converter writes what the script meant. Some old fields were read and written at the wrong place, or
also wrote their value into other fields; **Keep mistakes** converts to the exact result the old editor gave
instead.

### Old Underground CarTypeInfo fields

Binarius v2.11 rewrote the CarTypeInfo collections of Need for Speed: Underground (UG1) and Underground 2 (UG2) to
follow the game's own structures. Many fields have new groups, sub-parts and names: for example `BASE_ENGINE` is now
`Engine ENGINE`, the upgrade levels are named `_STREET`, `_PRO` and `_EXTREME`, and the gear ratios are
`GearRatioR`, `GearRatioN` and `GearRatio1..6`. Scripts written for the old fields will not work as they are.

What the converter does:

- Converts `update_collection`, `static` and `if collection_value_equals` lines on `CarTypeInfos`. Every other line,
  and lines already in the new format, are copied as they are, so converting a script twice changes nothing.
- Rewrites renamed fields with their new group, sub-part and name. When a field moves between the top level and a
  sub-part, the number of arguments changes accordingly (6 or 8 for `update_collection`).
- Converts values where the type changed: the old `Unknown01` float becomes `HUD_INFO.Style`, an integer with the
  same bits, and UG1's old `Unknown3` becomes `IsSUV` (0 is `False`, anything else `True`).
- Comments out commands on fields that no longer exist: padding the game never reads, fields the old editor never
  saved, and fields that are read-only now (`WheelNumber`, `NumPlayerCameras`, `NumAICameras`). The line is kept as
  `// [CarTypeInfo converter] removed, <reason>: <original line>`. An `if` on such a field is left as is and listed
  for review.
- Lists fields it does not know.

Some old fields also wrote their value into other parts of the record by mistake, sometimes scaled (for example the
old UG2 `TOP_ENGINE` torque also went into the Junkman upgrade, divided by 3). Those parts are separate fields now.
By default only the field the script meant is set. With **Keep mistakes**, those copies are written too, which gives
exactly the result the old editor gave.

### Fields changed in Binarius 2.12

Binarius 2.12 named fields that were unknown and fixed fields that were read at the wrong place. The converter
handles `update_collection`, `increase_collection`, `decrease_collection`, `static`, `update_incareer`,
`update_texture` and the `collection_value_equals`, `incareer_value_equals` and `texture_value_equals` checks, with
any [field path](#field-paths). Lines it comments out start with `// [Field converter] removed`.

Renamed fields:

| Game | Where | Old field | New field |
|---|---|---|---|
| UG1 | `Tracks` | `Unknown0xA8`, `Unknown0xAC`, `Unknown0xB0`, `Unknown0xB4` | `AIStartingRouteForward1..4`, `AIStartingRouteReverse1..4`: each old value is split into two (low 16 bits first). A check or an amount on them is listed for review |
| UG1 | `GCareerRaces` | `Unknown0x12C`, `Unknown0x138`, `Unknown0x13C`, `Unknown0x140`, `Unknown0x144`, `Unknown0x148` | `AIBoostScale`, `PlayerStartPosition`, `DriftOpponentScoreMultiplierEasy`, `...Medium`, `...Hard`, `AIDifficultyModifier` |
| UG1 | `GCareerRaces` `Opponents` | `CatchUpMayb`, `UnknownInt2` | `PerformanceMatch`, `PersonalityType` (a byte now: the upper 24 bits were padding and are dropped) |
| UG1 | `CarTypeInfos` `EngineAudio` | `Unknown3E` | `EngineRotationForPOV2` |
| UG2 | `GCareerStages` | `Unknown0x04`, `Unknown0x37`, `Unknown0x41`, `Unknown0x42` | `StarRatingPurse`, `MaxSUVEventsShownOnMap`, `MaxHiddenEventsInPile`, `AIPerformanceRaceCount` |
| UG2 | `GCareerStages` | `Unknown0x44`, `Unknown0x48` (decimal numbers) | `AIPerformanceMatchStart`, `AIPerformanceMatchEnd` (whole numbers). A value that is not whole is listed for review; with **Keep mistakes**, the value is the float's bits, as the old editor wrote them |
| UG2 | `GCareerStages` | `Unknown0x43` | Listed for review: it is the high byte of `AIPerformanceRaceCount` now |
| UG2 | `GCareerRaces` | `UnknownDragValue` | `OpponentStrength` |
| UG2 | `GShowcases` | `Unknown0x34` | `RequirementType` |
| PS, UC | `SkinRegions` `Liveries` | `Unknown1`, `Unknown2` | `PlacementStartIndex`, `PlacementEndIndex` |
| PS, UC | `VinylMetaData` | `UnknownFloat` | `AspectRatio` |
| UC | `Collisions` | `UnknownX`, `UnknownY`, `UnknownZ`, `UnknownW` | `RenderPivotX`, `RenderPivotY`, `RenderPivotZ`, `RenderPivotW` |
| UC | `Collisions` shape lists | `UnknownFloat` | `Radius` |

Fields read at the wrong place:

- **Textures of UG1, UG2, MW and Carbon:** the old editor read and wrote `ScrollTimestep`, `ScrollSpeedS`,
  `ScrollSpeedT`, `OffsetS`, `OffsetT`, `ScaleS` and `ScaleT` 2 bytes too late, and these games have no
  `MipmapBiasType`. By default the fields keep their names and lines on `MipmapBiasType` or `MipmapBiasInt` are
  commented out. With **Keep mistakes**, each field moves to the one the old editor really wrote (`ScrollTimestep`
  becomes `ScrollSpeedS`, ..., `ScaleS` becomes `ScaleT`), `ScaleT` is commented out (it went to padding) and
  `MipmapBiasType` is listed for review (it went to the low byte of `ScrollTimestep`). Convert a script this way only
  once.
- **UG2 career races unlocked by `ReqVarRacesWon`:** the old editor wrote `ReqRegRacesWon` where the game reads the
  sponsor races and `ReqSponRacesWon` where it reads the regular ones. By default nothing changes; with **Keep
  mistakes**, lines on these fields are listed for review, to swap them by hand on such races.

### Appended scripts

When the script appends other scripts, the converter follows its `append` lines, and those of the appended scripts,
and the options window asks:

- **One file:** everything goes into the converted script. Each `append` line is kept as a comment,
  `// [Endscript converter] appended below: <original line>`, followed by the converted lines of the appended
  script and `// [Endscript converter] end of <file>`. The `[VERSN2]` line of an appended script is commented out
  too. A script appended twice is placed twice, as Endscript runs it twice.
- **Separate files:** every appended script is converted and saved next to it as `<name>_converted` with its own
  extension (`_converted2` and so on if that name is one of the scripts converted). The `append` lines of the converted
  scripts point at the converted files. Binarius asks before overwriting converted files that exist already. A script
  appended more than once is converted once.
- **This file only:** only the script picked is converted, and the scripts it appends are listed in the report, to be
  converted on their own.

Paths are handled the way Endscript reads them: an `append` path is relative to the folder of the script the launcher
runs, also inside appended scripts. The paths the converter writes are relative to the folder of the converted
script, so they still work when it is saved in another folder.

An `append` that can't be followed is kept and listed for review: a file that does not exist, a description page
(`.endxml` or `[VERSN3]`) and a file without the `[VERSN2]` line. When the converted script is saved in another
folder, its path is rewritten to point at the same file. An `append` of a script that is already being appended
above it (a cycle, which Endscript would follow without end) is listed for review: in one file it is commented out,
in separate files it points at the converted file, as in the original.

---

## Changes by version

**Binary v2.1.0:** `add_collection`, `add_incareer`, `add_string`, `add_texture`, `append`, `bind_textures`,
`checkbox`, `combobox`, `copy_collection`, `copy_incareer`, `copy_texture`, `create_file`, `create_folder`,
`delete`, `end`, `erase_file`, `erase_folder`, `if`, `import`, `move_file`, `new`, `remove_collection`,
`remove_incareer`, `remove_string`, `remove_texture`, `replace_texture`, `static`, `update_collection`,
`update_incareer`, `update_string`, `update_texture`, `version`, `watermark`.

**Binary v2.2.0:** `speedreflect`, `stop_errors`, `unlock_memory`; `if incareer_exists`, `if incareer_value_equals`.

**Binary v2.4.0:** `add_or_replace_texture`, `add_or_update_string`.

**Binary v2.5.5:** `unpack_stream`, `pack_stream`.

**Binary v2.8.3:** `import_all`.

**Binarius v2.11:**
- New commands: `infobox`, `move_folder`, `move_collection_up`, `move_collection_down`, `move_collection_first`,
  `move_collection_last`, `add_or_update_ini`, `add_ini`, `update_ini`, `increase_collection`,
  `decrease_collection`.
- New checks: `if ini_exists`, `if ini_equals`.
- `version` accepts a fork name, and a script for a newer version or another fork asks whether to continue
  instead of being refused.
- `delete` reports warnings given while saving.
- File and INI commands work when saving to the Desktop, if the game folder cannot be written to.
- `import` and `import_all` work for the managers added in v2.11, and for `SkinRegions`.
- `add_or_update_string` replaces by key instead of by label, and refuses invalid keys.
- Commands after `import` and `import_all` edit the imported collections. A plain CarTypeInfo import keeps the
  car's skins.
- `ClassAccelerationCurves` and `PhysicsExtremas` cannot be added to, copied in or removed from.
- Strings are encoded and decoded with each language's character set in Carbon, ProStreet and Undercover too.
  Characters that can't be encoded are errors in every game and every script, and leave the string as it was.
- `import` works for exported Underground 1, Underground 2 and Most Wanted string blocks. Exported string blocks keep
  custom keys: if the label doesn't give the key, the key is exported in its place.
- The old Underground CarTypeInfo script converter.
- New command: `discard`.
- New car parts commands: `add_inparts`, `copy_inparts`, `remove_inparts`, `update_inparts`, `move_inparts`,
  `reverse_inparts`, `sort_inparts`, `replace_inparts`, `clear_inparts`, `add_attribute_inparts`,
  `remove_attribute_inparts`, `update_attribute_inparts`, `move_attribute_inparts`, `reverse_attribute_inparts`,
  `sort_attribute_inparts`, `add_custom_attribute_inparts`, `update_custom_attribute_inparts`.
- `add_texture`, `replace_texture`, `add_or_replace_texture` and `bind_textures` take an optional `fix_palette` argument
  that swaps red and blue in the palettes of 4 and 8 bit `.dds` textures.
- Quotes can be escaped in text arguments (strings, descriptions, options, messages and values), in every script.

**Binarius v2.12:**
- New command: `remove_ini`, which removes a key or a whole section of an INI file.
- New command: [`missing_performance_configs`](#missing_performance_configs), which sets what NFSU2 cars without a
  PerformanceConfig table get when the file is saved, while the file stays loaded.
- `watermark` does nothing, like a comment, whatever its arguments: Binarius no longer writes a watermark into the
  files it saves.
- New checks: `if inparts_exists`, `if inparts_value_equals`, `if attribute_inparts_exists`,
  `if attribute_inparts_value_equals`, `if custom_attribute_inparts_exists`,
  `if custom_attribute_inparts_value_equals`.
- *Script Node* on a texture pack can script the block alone, or its textures without exporting them; the
  Texture, Animation and Texture Page editors can script their textures, animations and pages.
- [Field paths](#field-paths) can name the animations, frames and texture pages of a texture pack instead of giving
  their positions, and the editor writes them by name.
- `create_folder` takes an empty or missing path for the game folder (or the script's folder with `relative`), and
  a path starting with `\` or `/` stays in that folder.

**Binarius v2.13:**
- New command: [`update_file`](#update_file), which sets the compression and encryption a game file is saved with.
- NFS World files stay compressed or encrypted as they were opened. Encrypted language files were saved unencrypted
  before.
- [`missing_performance_configs`](#missing_performance_configs) changes the editor's setting, which stays, instead of
  holding only while the file stays loaded.
