# TollboundExtraCargo

Lets items from other mods cross [Tollbound](https://thunderstore.io/c/valheim/p/RAGEmedia/Tollbound/) biome portals.

Tollbound refuses any non-teleportable item it has no cargo tier for. This mod adds the items you list to a Tollbound tier of your choice, and they then behave exactly like that tier's own ore: its toll, its portal ceiling, and its in-transit loss chance until that tier's boss is dead. By default Silica Ore is carried like Copper and Tin (**Black Forest**, the Elder) and Bloodgold and Petrified Tissue like Flametal (**Ashlands**, Fader). Ordinary portals still refuse them.

## Config (`scooby_drew902.valheim.tollboundextracargo.cfg`)
- One list per Tollbound tier under `[Tiers]`: `Black Forest cargo` (default `BGP_SilicaOre`), `Swamp cargo`, `Mountain cargo`, `Plains cargo`, `Mistlands cargo` (all empty by default) and `Ashlands cargo` (default `Gold, GoldOre`, Bloodgold and Petrified Tissue). Item prefab names, comma separated. Tollbound's `Tollbound\item-report.md` lists the exact names.

The setting is server-controlled. On a server that has this mod, the server's list replaces each player's own and only admins can change it. Without the mod on the server, each player's local list applies.

## Notes
- Items must already exist in the game. All six Tollbound tiers are supported. Mistlands cargo is never lost in transit (as in Tollbound itself). A name that already has a Tollbound tier is left alone.
- Toll price and loss rate come from Tollbound's own `[Tier - ...]` settings for the tier you pick.
- It reaches Tollbound's internals by reflection and does nothing (with a log warning) if they change.
- Players who don't have the mod are refused these items at biome portals.

## License
GPL-3.0.
