using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;

namespace TollboundExtraCargo
{
    // Gives items from other mods a Tollbound cargo tier, so they behave exactly like that tier's own
    // items (toll, ceiling and in-transit loss rolls). Tollbound refuses any non-teleportable item it
    // has no tier for; this adds the listed items to its cargo registry right after it is built.
    // Reaches Tollbound's internals by reflection and does nothing (with a log warning) if they change.
    [BepInPlugin(PluginGuid, "Tollbound Extra Cargo", "1.1.0")]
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

        private static ConfigEntry<string> _protected, _unprotected;
        private FileSystemWatcher _watcher;
        private volatile bool _fileChanged;
        private float _reloadAt;
        private System.Reflection.MethodInfo _build;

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
                    + "A name that Tollbound already tiers is moved to this tier. If a name is in more than one list, the first list in the file wins. Server-controlled: on a server that has this mod, the server's list replaces yours and only admins can change it.",
                    null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
            }
            _protected = Config.Bind("Protected", "Protected items", "", new ConfigDescription(
                "Prefab names, comma separated, that are never destroyed by an in-transit loss roll, whatever their tier. Applies to Tollbound's own items too. Empty by default. Server-controlled: on a server that has this mod, the server's list replaces yours and only admins can change it.",
                null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
            _unprotected = Config.Bind("Protected", "Unprotected items", "", new ConfigDescription(
                "Prefab names, comma separated, that CAN be destroyed by an in-transit loss roll, whatever their tier (until that tier's boss is dead, at that tier's loss rate). A tier with a loss rate of 0 still loses nothing. If a name is also in Protected items, protection wins. Empty by default. Server-controlled: on a server that has this mod, the server's list replaces yours and only admins can change it.",
                null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
            if (build == null) { Logger.LogWarning("Tollbound's CargoRegistry.Build was not found; extra cargo is NOT added."); return; }
            _harmony = new Harmony(PluginGuid);
            _harmony.Patch(build, postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterBuild)));
            // The server's list arrives after joining, long after Tollbound built its tables at game start:
            // rebuild them (our postfix re-adds the now-current list) whenever the config is synchronized or changed.
            SynchronizationManager.OnConfigurationSynchronized += (s, e) => Rebuild(build);
            foreach (TierSetting t in Tiers) t.Entry.SettingChanged += (s, e) => Rebuild(build);
            _protected.SettingChanged += (s, e) => Rebuild(build);
            _unprotected.SettingChanged += (s, e) => Rebuild(build);
            _build = build;
            StartWatcher();
            Logger.LogInfo("Tollbound Extra Cargo 1.1.0 loaded.");
        }

        // Live editing: when the config file changes on disk (by hand, on the server or in single player), re-read it and
        // rebuild Tollbound's tables. The watcher only raises a flag; the reload runs on the main thread in Update.
        // A client connected to a server does not reload its own file, because the server's synced values apply there.
        private void StartWatcher()
        {
            try
            {
                string path = Config.ConfigFilePath;
                _watcher = new FileSystemWatcher(Path.GetDirectoryName(path), Path.GetFileName(path))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                    EnableRaisingEvents = true
                };
                FileSystemEventHandler h = (s, e) => { _fileChanged = true; };
                _watcher.Changed += h; _watcher.Created += h; _watcher.Renamed += (s, e) => { _fileChanged = true; };
            }
            catch (Exception e) { Logger.LogWarning("Could not watch the config file; edits need a restart or the in-game config menu: " + e.Message); }
        }

        private void Update()
        {
            if (!_fileChanged) return;
            if (_reloadAt == 0f) _reloadAt = Time.realtimeSinceStartup + 1f; // let the editor finish writing
            if (Time.realtimeSinceStartup < _reloadAt) return;
            _fileChanged = false; _reloadAt = 0f;
            try
            {
                if (ZNet.instance != null && !ZNet.instance.IsServer()) return;
                Config.Reload(); // changed entries raise SettingChanged, which rebuilds Tollbound's tables
                if (IsBuilt()) _build.Invoke(null, null); // also covers an edit that changed nothing we saw
                Logger.LogInfo("Config file changed on disk; reloaded and rebuilt Tollbound's cargo tables.");
            }
            catch (Exception e) { Logger.LogWarning("Could not reload the config: " + e.Message); }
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
                var done = new HashSet<string>();
                foreach (TierSetting t in Tiers) AddTier(tierOf, lossy, tierType, t, done);
                var exposed = new List<string>();
                foreach (string raw in _unprotected.Value.Split(','))
                {
                    string name = raw.Trim();
                    if (name.Length > 0 && lossy.Add(name)) exposed.Add(name);
                }
                if (_unprotected.Value.Trim().Length > 0)
                    Instance.Logger.LogInfo("Made lossable in transit: " + (exposed.Count == 0 ? "(nothing was protected)" : string.Join(", ", exposed.ToArray())));
                var safe = new List<string>();
                foreach (string raw in _protected.Value.Split(','))
                {
                    string name = raw.Trim();
                    if (name.Length > 0 && lossy.Remove(name)) safe.Add(name);
                }
                if (_protected.Value.Trim().Length > 0)
                    Instance.Logger.LogInfo("Protected from in-transit loss: " + (safe.Count == 0 ? "(nothing was lossy)" : string.Join(", ", safe.ToArray())));
            }
            catch (Exception e)
            {
                Instance.Logger.LogWarning("Could not add extra cargo to Tollbound: " + e.Message);
            }
        }

        private static void AddTier(IDictionary tierOf, HashSet<string> lossy, Type tierType, TierSetting t, HashSet<string> done)
        {
            object tier = Enum.Parse(tierType, t.Enum);
            var added = new List<string>();
            foreach (string raw in t.Entry.Value.Split(','))
            {
                string name = raw.Trim();
                if (name.Length == 0 || !done.Add(name)) continue;
                bool moved = tierOf.Contains(name) && !Equals(tierOf[name], tier);
                tierOf[name] = tier;
                // Behave exactly like the tier's own cargo: lossy tiers can lose it, Mistlands never does.
                if (t.Lossy) lossy.Add(name); else lossy.Remove(name);
                added.Add(moved ? name + " (moved)" : name);
            }
            if (added.Count > 0 || t.Entry.Value.Trim().Length > 0)
                Instance.Logger.LogInfo("Added to Tollbound's " + t.Enum + " cargo: " + (added.Count == 0 ? "(nothing)" : string.Join(", ", added.ToArray())));
        }

        private void OnDestroy()
        {
            if (_watcher != null) { _watcher.EnableRaisingEvents = false; _watcher.Dispose(); }
            if (_harmony != null) _harmony.UnpatchSelf();
        }
    }
}
