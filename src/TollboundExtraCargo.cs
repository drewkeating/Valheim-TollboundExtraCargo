using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;

namespace TollboundExtraCargo
{
    // Gives items from other mods a Tollbound cargo tier, so they behave exactly like that tier's own
    // items (toll, ceiling and in-transit loss rolls). Tollbound refuses any non-teleportable item it
    // has no tier for; this adds the listed items to its cargo registry right after it is built.
    // Reaches Tollbound's internals by reflection and does nothing (with a log warning) if they change.
    [BepInPlugin(PluginGuid, "Tollbound Extra Cargo", "1.0.0")]
    [BepInDependency("com.ragemedia.tollbound", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.VersionCheckOnly, VersionStrictness.None)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "scooby_drew902.valheim.tollboundextracargo";
        internal static Plugin Instance;
        private Harmony _harmony;

        // Tollbound's tiers in order: BiomeTier enum name, config label, what the tier's ore is, which boss ends its losses,
        // and the default list. Mistlands cargo is never lost in transit in Tollbound itself, so it is not added to the loss table.
        private sealed class TierSetting
        {
            public string Enum, Label, Like, Boss, Default;
            public bool Lossy;
            public ConfigEntry<string> Entry;
        }

        private static readonly TierSetting[] Tiers =
        {
            new TierSetting { Enum = "BlackForest", Label = "Black Forest", Like = "Copper and Tin", Boss = "the Elder", Default = "BGP_SilicaOre", Lossy = true },
            new TierSetting { Enum = "Swamp", Label = "Swamp", Like = "Iron", Boss = "Bonemass", Default = "", Lossy = true },
            new TierSetting { Enum = "Mountain", Label = "Mountain", Like = "Silver", Boss = "Moder", Default = "", Lossy = true },
            new TierSetting { Enum = "Plains", Label = "Plains", Like = "Black Metal", Boss = "Yagluth", Default = "", Lossy = true },
            new TierSetting { Enum = "Mistlands", Label = "Mistlands", Like = "Dvergr Extractors", Boss = "the Queen", Default = "", Lossy = false },
            new TierSetting { Enum = "Ashlands", Label = "Ashlands", Like = "Flametal", Boss = "Fader", Default = "Gold, GoldOre", Lossy = true },
        };

        private void Awake()
        {
            Instance = this;
            Type registry = AccessTools.TypeByName("Tollbound.Model.CargoRegistry");
            var build = registry == null ? null : AccessTools.Method(registry, "Build");
            foreach (TierSetting t in Tiers)
            {
                t.Entry = Config.Bind("Tiers", t.Label + " cargo", t.Default, new ConfigDescription(
                    "Prefab names, comma separated, treated exactly like " + t.Like + ": the " + t.Label + " tier, its toll, its portal ceiling" + (t.Lossy ? " and its in-transit loss rolls (until " + t.Boss + " is dead)" : "") + ". "
                    + (t.Default.Length > 0 ? "The default is the items Tollbound has no tier for. " : "Empty by default. ")
                    + "Names that already have a Tollbound tier are left alone. Server-controlled: on a server that has this mod, the server's list replaces yours and only admins can change it.",
                    null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
            }
            if (build == null) { Logger.LogWarning("Tollbound's CargoRegistry.Build was not found; extra cargo is NOT added."); return; }
            _harmony = new Harmony(PluginGuid);
            _harmony.Patch(build, postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterBuild)));
            // The server's list arrives after joining, long after Tollbound built its tables at game start:
            // rebuild them (our postfix re-adds the now-current list) whenever the config is synchronized or changed.
            SynchronizationManager.OnConfigurationSynchronized += (s, e) => Rebuild(build);
            foreach (TierSetting t in Tiers) t.Entry.SettingChanged += (s, e) => Rebuild(build);
            Logger.LogInfo("Tollbound Extra Cargo 1.0.0 loaded.");
        }

        private static void Rebuild(System.Reflection.MethodInfo build)
        {
            try { if (IsBuilt()) build.Invoke(null, null); }
            catch (Exception e) { Instance.Logger.LogWarning("Could not rebuild Tollbound's cargo tables: " + e.Message); }
        }

        private static bool IsBuilt()
        {
            var prop = AccessTools.Property(AccessTools.TypeByName("Tollbound.Model.CargoRegistry"), "IsBuilt");
            return prop != null && (bool)prop.GetValue(null, null);
        }

        private static void AfterBuild()
        {
            try
            {
                Type registry = AccessTools.TypeByName("Tollbound.Model.CargoRegistry");
                var tierOf = AccessTools.Field(registry, "TierOf").GetValue(null) as IDictionary;
                var lossy = AccessTools.Field(registry, "Destructible").GetValue(null) as HashSet<string>;
                if (tierOf == null || lossy == null) { Instance.Logger.LogWarning("Tollbound's cargo tables were not found; extra cargo is NOT added."); return; }
                Type tierType = AccessTools.TypeByName("Tollbound.Model.BiomeTier");
                foreach (TierSetting t in Tiers) AddTier(tierOf, lossy, tierType, t);
            }
            catch (Exception e)
            {
                Instance.Logger.LogWarning("Could not add extra cargo to Tollbound: " + e.Message);
            }
        }

        private static void AddTier(IDictionary tierOf, HashSet<string> lossy, Type tierType, TierSetting t)
        {
            object tier = Enum.Parse(tierType, t.Enum);
            var added = new List<string>();
            foreach (string raw in t.Entry.Value.Split(','))
            {
                string name = raw.Trim();
                if (name.Length == 0 || tierOf.Contains(name)) continue;
                tierOf[name] = tier;
                if (t.Lossy) lossy.Add(name);
                added.Add(name);
            }
            if (added.Count > 0 || t.Entry.Value.Trim().Length > 0)
                Instance.Logger.LogInfo("Added to Tollbound's " + t.Enum + " cargo: " + (added.Count == 0 ? "(nothing)" : string.Join(", ", added.ToArray())));
        }

        private void OnDestroy()
        {
            if (_harmony != null) _harmony.UnpatchSelf();
        }
    }
}
