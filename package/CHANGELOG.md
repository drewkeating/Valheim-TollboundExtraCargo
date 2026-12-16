# Changelog

## 1.1.0
- A name that Tollbound already tiers can now be moved: put it in another tier's list and it takes that tier's toll, portal ceiling and loss behaviour. If a name is in several lists, the first list in the file wins. (Before, names Tollbound already tiered were skipped.)
- New `[Protected] Protected items` list: item prefab names that are never destroyed by an in-transit loss roll, whatever their tier. Works on Tollbound's own items too. Server-controlled, empty by default.
- New `[Protected] Unprotected items` list, the opposite: names that can be destroyed by a loss roll whatever their tier, at that tier's loss rate. If a name is in both lists, protection wins. Server-controlled, empty by default.
- Config changes apply live: the mod watches its config file and rebuilds Tollbound's cargo tables about a second after it changes, with no game or server restart. (Edits in the in-game config menu already applied live.)

## 1.0.0
- First release.
- Adds the items you list to a Tollbound tier, treated exactly like that tier's own ore. One list per tier: `Black Forest cargo` (default `BGP_SilicaOre`), `Swamp cargo`, `Mountain cargo`, `Plains cargo`, `Mistlands cargo` (empty) and `Ashlands cargo` (default `Gold, GoldOre`).
- The lists are server-controlled, admin-only settings.
