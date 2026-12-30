# How the installer works

`Install.cmd` starts `Install.ps1` in the Windows PowerShell that comes with Windows. It reads the lists of files in the pk3 archives in `main`, `mainta` and `maintt`, checks that everything needed is there, and lets `Builder.cs` put the packs together in `BrutalCoop`. `Textures.cs` enlarges, sharpens and recolours the original textures; `patches` holds our own drawings of pockets and insignia that go on top.

Options: `-GameDir "D:\Games\MOHAA"`, `-NoShortcuts`, `-Quiet` (asks nothing).

`bin` holds the built engine. It is in the release, not in the repository: run `build-engine.cmd` to make it.

## Data format

One text file for each pack, Latin-1, one instruction on a line:

| Line | Meaning |
|---|---|
| `P path` | the pack to make |
| `S size crc label path` | a file the player has, found by its size and CRC-32; numbered from 0 |
| `F size crc path` | starts a file of the pack; size and CRC-32 are checked, `-` where they depend on the player's files |
| `C source offset length` | copy a part of a source |
| `T text` | our own text, with `\n`, `\r`, `\t`, `\xNN` and `\\` as escapes |
| `D source offset base64` | our own values, stored as the difference from a source |
| `W seconds path` | the beginning of a sound, faded out |
| `R recipe width height source second patches colour name` | a texture made by `Textures.cs`: from a source, a finer picture of it or `-`, a drawing from `patches` or `-`, the colour or `-`, and the name the recipe goes by |
