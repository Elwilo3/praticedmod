# Get To Work Practice Mod

Practice tricky sections of *Get To Work* with saved checkpoints, noclip, slow motion, and adjustable ball physics.

**For practice only.** Remove the plugin before submitting a speedrun.

## Install

1. Install BepInEx 5 x64 in the *Get To Work* game folder. Launch the game once, then close it.
2. Download [PracticeMod.dll](files/PracticeMod.dll) using GitHub's **Download raw file** button.
3. Put the DLL in `Get To Work/BepInEx/plugins/`, replacing any previous copy.
4. Start the game and press **Tab** to open Practice Mod.

To uninstall, close the game and remove `BepInEx/plugins/PracticeMod.dll`. Your settings and checkpoints will stay in place.

## Practice a section

Press **C** at the start of the section. This saves and selects your Temp Checkpoint. Press **O** to try again from that spot. Each press of **C** updates the same checkpoint, even after you rename or move it.

For a route with several starting points, open **Checkpoints** and choose **New Checkpoint** at each spot. Organize them into folders and choose whether to restore the saved camera view or wait for input after teleporting.

Open **Practice** to set your flight speed, adjust slow motion, or experiment with gravity, friction, and other physics settings.

## Default controls

Change keyboard and controller bindings in **Settings**.

| Key | Action |
| --- | --- |
| Tab | Open or close the menu |
| C | Save or update the Temp Checkpoint |
| O | Teleport to the selected checkpoint |
| N | Toggle noclip |
| Space / Left Ctrl | Fly up / down |
| Left Shift | Fly faster |
| P | Toggle slow motion |
| K | Toggle physics overrides |

## Saved files

Settings and bindings are in `BepInEx/config/com.palmblom.practicemod.cfg`. Checkpoints are in `BepInEx/config/PracticeMod/checkpoints-v2.json`. The previous save is kept alongside it as a `.bak` file.

## Build from source

Use a .NET SDK with C# 10 support or newer and a local copy of *Get To Work* with BepInEx 5 installed. The project targets .NET Framework 4.7.2. The build reads the game and BepInEx assemblies from your installation.

From the repository root in PowerShell, set the path to the folder containing `Get To Work_Data` and `BepInEx`, then build.

```powershell
$env:GTW_GAME_DIR = 'C:\Program Files (x86)\Steam\steamapps\common\Get To Work'
dotnet build -c Release
```

The output is `bin/Release/PracticeMod.dll`. To install your build, close the game and run `dotnet build -c Release -p:DeployToGame=true`.

## Credits and license

Created by finn_the_leech, with contributions from definitelyzck. Licensed under [GPL-3.0](LICENSE).
