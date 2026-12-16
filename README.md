# TollboundExtraCargo

Lets items from other mods cross [Tollbound](https://valheim.hexium.gg/mods/RAGEmedia/Tollbound) biome portals.

Tollbound refuses any non-teleportable item it has no cargo tier for. This mod adds the items you list to a Tollbound tier of your choice, and they then behave exactly like that tier's own ore: its toll, its portal ceiling, and its in-transit loss chance until that tier's boss is dead. By default Silica Ore is carried like Copper and Tin (**Black Forest**, the Elder) and Bloodgold and Petrified Tissue like Flametal (**Ashlands**, Fader). Ordinary portals still refuse them.

## Config (`scooby_drew902.valheim.tollboundextracargo.cfg`)
- One list per Tollbound tier under `[Tiers]`: `Black Forest cargo` (default `BGP_SilicaOre`), `Swamp cargo`, `Mountain cargo`, `Plains cargo`, `Mistlands cargo` (all empty by default) and `Ashlands cargo` (default `Gold, GoldOre`, Bloodgold and Petrified Tissue). Item prefab names, comma separated. Tollbound's `Tollbound\item-report.md` lists the exact names.
- `[Protected] Protected items` (empty by default): item prefab names that are never destroyed by an in-transit loss roll, whatever their tier. It works on Tollbound's own items too.
- `[Protected] Unprotected items` (empty by default): the opposite. Item prefab names that can be destroyed by a loss roll, whatever their tier, at that tier's loss rate until its boss is dead. A tier with a loss rate of 0 (Mistlands by default) still loses nothing. If a name is in both lists, protection wins.

The settings are server-controlled. On a server that has this mod, the server's list replaces each player's own and only admins can change it. Without the mod on the server, each player's own lists apply.

## Notes
- Items must already exist in the game. All six Tollbound tiers are supported. Mistlands cargo is never lost in transit (as in Tollbound itself).
- A name that Tollbound already tiers is **moved** to the tier whose list you put it in (for example, `MechanicalSpring` in `Mistlands cargo` takes it from Ashlands to Mistlands). If a name is in several lists, the first list in the file wins.
- Toll price and loss rate come from Tollbound's own `[Tier - ...]` settings for the tier you pick.
- **Changes apply live, no restart.** Edit the config in the in-game menu or by hand while the game or server runs: the mod re-reads the file about a second after it changes and rebuilds Tollbound's cargo tables. On a server, admin changes reach connected players through the normal config sync. A player connected to a server keeps the server's values and does not reload their own file.
- It reaches Tollbound's internals by reflection and does nothing (with a log warning) if they change.
- Players who don't have the mod are refused these items at biome portals.

## License
GPL-3.0.
