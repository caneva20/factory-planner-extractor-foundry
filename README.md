# Factory Planner extractor for FOUNDRY

[FOUNDRY](https://store.steampowered.com/app/983870/FOUNDRY/) mod that exports the game's items, machines, recipes, and icons for [Factory Planner](https://github.com/caneva20/factory-planner). It reads the game as loaded, including other mods.

## Install

1. Download `FactoryPlannerExtractor.zip` from the [latest release](https://github.com/caneva20/factory-planner-extractor-foundry/releases/latest).
2. In Steam, right-click FOUNDRY, then choose **Manage**, then **Browse local files**.
3. Open the `Mods` folder and extract the zip there. You should end up with `Mods/FactoryPlannerExtractor/FactoryPlannerExtractor.dll`.
4. Start FOUNDRY and wait for the main menu. The mod exports the game data during startup.
5. Open Factory Planner. FOUNDRY appears in the game list.

After a game update or a mod change, the mod exports again on the next FOUNDRY start.

## Settings

Mod settings, in game:

| Setting | Default | Use |
|---|---|---|
| Export on startup | on | Turn off to stop exporting. |
| Export even when up to date | off | Export on every start. |
| Variant name | blank | Blank names the variant `Vanilla` or `Experimental` from the game's branch. Set a name for a mod set, for example `Modded`. Each variant keeps its own definition. |
| Output folder | blank | Override the automatic folder. |

Changes apply at the next start.

## Troubleshooting

- **FOUNDRY does not appear in Factory Planner.** Open `Player.log` and search for `FactoryPlannerExtractor`. The mod logs what it exported or why it failed.
  - Windows: `%USERPROFILE%\AppData\LocalLow\Channel 3 Entertainment\Foundry\Player.log`
  - Linux (Proton): `<Steam library>/steamapps/compatdata/983870/pfx/drive_c/users/steamuser/AppData/LocalLow/Channel 3 Entertainment/Foundry/Player.log`
- **The game asks about an error in the previous session.** Choose **Continue**. **Disable Mods** turns the mod off.
- **Flatpak Steam on Linux.** The sandbox may hide the output folder. Set **Output folder** to a path the sandbox can write.

## Known gaps

- Power generation is not exported. Generator output depends on fuel managers and residuals that the templates do not describe as recipes.
- Xeno Power Cores, which speed up Endless Miners, are not exported as modules. The game computes their effect in native code, and the power draw they add is not in the templates.
- Other miners, pumps, and the fracking tower depend on the world's deposits, so they are not exported.
- FOUNDRY has no machine clock, so `machineClock` is never used.

## Output

The mod writes to Factory Planner's `local-sources/factory-planner-extractor-foundry/` folder:

| OS | Folder |
|---|---|
| Windows | `%APPDATA%\FactoryPlanner\local-sources\` |
| Linux (Proton) | `$XDG_CONFIG_HOME/FactoryPlanner/local-sources/`, by default `~/.config/FactoryPlanner/local-sources/` |

Under Proton the mod reaches the Linux folder through the `Z:` drive.

```
index.json
export-state.json
foundry/<game version>/<variant>.json
foundry/<game version>/icons/<variant>/{items,machines,recipes}/<id>.png
```

- `export-state.json` holds a stamp of the game build, language, variant, and every enabled mod's files. The mod exports again when the stamp changes or when the definition or its index entry is missing.
- Each export replaces only its own game version and variant in `index.json` and raises `revision` when the definition changes.
- Each export writes `extractor.version`, the release version from `src/FoundryExtractor/Core/ExtractorInfo.cs`, so Factory Planner can show when an update exists.
- Names follow the game's display language.
- The version is named `Update N (<game version>)` from a table in `src/FoundryExtractor/Core/GameVersions.cs`. A version the table does not list keeps its plain number. Add a row when a new update changes the version prefix.

## Development

Built from the [extractor template](https://github.com/caneva20/factory-planner-extractor-template). Needs the .NET SDK and a FOUNDRY install. The mod compiles against the game's assemblies, which are not in this repository.

```sh
export FOUNDRY_DIR=/path/to/FOUNDRY
dotnet build src/FoundryExtractor      # out/FactoryPlannerExtractor/
scripts/package.sh                     # out/FactoryPlannerExtractor.zip
dotnet test tests/FoundryExtractor.Tests   # runs without the game
```

To publish a release, move `Unreleased` in [CHANGELOG.md](CHANGELOG.md) under the new version, set `ExtractorInfo.Version` to the tag's version (without the `v`), build the zip, then attach it: `gh release create <tag> out/FactoryPlannerExtractor.zip --notes "$(scripts/release-notes.sh <tag>)"`. Update the catalog `version` in Factory Planner's `default-source/index.json` afterwards.

### Mapping

| Definition | Source |
|---|---|
| `items` | `ItemTemplate` and `ElementTemplate`, so fluids are items |
| `machines` | `BuildableObjectTemplate` of type `Producer`, `AutoProducer`, `ModularEntityProducer`, or `EndlessMiner` |
| `machines[].speed` | The type's recipe time modifier |
| `machines[].power` | `energyConsumptionKW`, the game's maximum consumption, in watts of the `electricity` power item (unit `W`) |
| `machines[].name` | The item that places the building |
| `recipes` | `CraftingRecipe`, with `timeMs / 1000` as `duration`, plus one input-less recipe per Endless Miner (`endlessMiner_ticksPerItem / 60` seconds for one `endlessMiner_outputTemplateIdentifier`) |
| `recipes[].machineIds` | Machines whose recipe tags intersect the recipe's tags, plus fixed-recipe producers |
| `icon` | The game's icon, rendered to PNG and shrunk to fit 64 KiB |

- A building is one machine. Its speed is the primary family's, and a family with another speed gets an entry in `familySpeeds`.
- Output chance is written as `chance` and the file lists `outputChance` in `requiredFeatures`. Factory Planner plans with the expected amount. An input chance, or an item whose entries have different chances, is multiplied into the amount.
- The file lists `power` in `requiredFeatures` when a machine draws power. Buildings that draw 0 kW have no `power`.
- Recipes no machine can craft, and recipes with no output, are skipped and logged.
- IDs are lowercase slugs of the game's identifiers.

## Credits

`art/card.jpg` is cropped from `key_art_1.jpg` in the [FOUNDRY press kit](https://presskit.foundry-game.com/) by Channel 3 Entertainment, used under the press kit's permission. Factory Planner shows it on the FOUNDRY card.
