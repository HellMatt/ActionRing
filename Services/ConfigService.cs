using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using ActionRing.Models;

namespace ActionRing.Services
{
    public class ConfigService
    {
        public const int MaxSlotsPerRing = 24;
        public const int PageSize = 12;

        public string ConfigPath { get; }
        public AppConfig Config { get; private set; } = new AppConfig();

        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public ConfigService()
        {
            ConfigPath = Path.Combine(AppContext.BaseDirectory, "config.json");
        }

        public AppConfig Load()
        {
            bool existed = File.Exists(ConfigPath);
            try
            {
                if (existed)
                {
                    string json = File.ReadAllText(ConfigPath);
                    var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOpts);
                    if (loaded != null)
                        Config = loaded;
                }
            }
            catch
            {
                existed = false;
                Config = new AppConfig();
            }

            if (Config.Appearance == null)
                Config.Appearance = ThemeService.CreatePreset("light");
            else if (string.IsNullOrWhiteSpace(Config.Appearance.ThemeId))
            {
                if (!existed)
                    ThemeService.ApplyPreset(Config.Appearance, "light");
                else
                    Config.Appearance.ThemeId = "custom";
            }

            if (string.IsNullOrWhiteSpace(Config.Appearance.GlassMode))
                Config.Appearance.GlassMode = "none";
            if (string.IsNullOrWhiteSpace(Config.Appearance.GlassHighlightColor))
                Config.Appearance.GlassHighlightColor = "#FFFFFF";

            if (string.IsNullOrWhiteSpace(Config.TriggerMode))
                Config.TriggerMode = "HoldRelease";
            Config.DeadZoneRadius = Math.Clamp(Config.DeadZoneRadius, 0, 80);

            if (Config.Profiles == null)
                Config.Profiles = new List<RingProfile>();

            EnsureGlobalProfile();
            foreach (var p in Config.Profiles)
                NormalizeSlots(p);

            Config.BubbleCount = Math.Clamp(Config.BubbleCount, 1, 12);

            if (!string.Equals(Config.Layout2Bubbles, "Horizontal", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Config.Layout2Bubbles, "Vertical", StringComparison.OrdinalIgnoreCase))
                Config.Layout2Bubbles = "Horizontal";

            if (!string.Equals(Config.Layout3Bubbles, "Up", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Config.Layout3Bubbles, "Down", StringComparison.OrdinalIgnoreCase))
                Config.Layout3Bubbles = "Up";

            if (!string.Equals(Config.Layout4Bubbles, "Diamond", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Config.Layout4Bubbles, "Square", StringComparison.OrdinalIgnoreCase))
                Config.Layout4Bubbles = "Diamond";

            return Config;
        }

        public void Save()
        {
            try
            {
                Config.BubbleCount = Math.Clamp(Config.BubbleCount, 1, 12);
                Config.DeadZoneRadius = Math.Clamp(Config.DeadZoneRadius, 0, 80);
                foreach (var p in Config.Profiles)
                    NormalizeSlots(p);

                string json = JsonSerializer.Serialize(Config, JsonOpts);
                File.WriteAllText(ConfigPath, json);
            }
            catch
            {
            }
        }

        public void EnsureGlobalProfile()
        {
            var global = Config.Profiles.FirstOrDefault(p => p.Id == "global");
            if (global == null)
            {
                global = new RingProfile
                {
                    Id = "global",
                    Name = "Global (d\u00e9faut)",
                    Enabled = true,
                    Slots = new List<ActionItem>
                    {
                        new ActionItem { Label = "Lecture/Pause", Icon = "\u25b6", Category = "M\u00c9DIA ET VOLUME", ActionType = "media", Value = "MEDIA_PLAY_PAUSE" },
                        new ActionItem { Label = "Terminal", Icon = ">_", Category = "OUVRIR", ActionType = "system", Value = "terminal" },
                        new ActionItem { Label = "Param\u00e8tres Windows", Icon = "\u2699", Category = "OUVRIR", ActionType = "system", Value = "settings" },
                        new ActionItem { Label = "Verrouiller le poste", Icon = "\ud83d\udd12", Category = "SYST\u00c8ME", ActionType = "system", Value = "lock" },
                        new ActionItem { Label = "Bureau Windows", Icon = "\ud83d\udda5", Category = "OUVRIR", ActionType = "system", Value = "desktop" },
                        new ActionItem { Label = "Capture d'\u00e9cran", Icon = "\ud83d\udcf7", Category = "UTILITAIRES", ActionType = "system", Value = "screenshot" },
                        new ActionItem { Label = "\u00c9mojis", Icon = "\ud83d\ude0a", Category = "UTILITAIRES", ActionType = "system", Value = "emoji" },
                        new ActionItem { Label = "Explorateur Windows", Icon = "\ud83d\udcc1", Category = "OUVRIR", ActionType = "system", Value = "explorer" }
                    }
                };
                Config.Profiles.Insert(0, global);
            }
            NormalizeSlots(global);
        }

        public void SyncPluginProfiles(List<PluginDefinition> plugins)
        {
            bool changed = false;
            foreach (var plugin in plugins)
            {
                string profId = "plugin:" + plugin.Id;
                var existing = Config.Profiles.FirstOrDefault(p => p.Id == profId);
                if (existing == null)
                {
                    var profile = new RingProfile
                    {
                        Id = profId,
                        Name = plugin.Name,
                        ProcessNames = new List<string>(plugin.ProcessNames),
                        Enabled = plugin.Enabled,
                        Slots = new List<ActionItem>()
                    };

                    foreach (var act in plugin.Actions.Take(MaxSlotsPerRing))
                    {
                        var clone = act.Clone();
                        clone.SourcePlugin = plugin.Name;
                        clone.Category = plugin.Name.ToUpperInvariant();
                        profile.Slots.Add(clone);
                    }

                    NormalizeSlots(profile);
                    Config.Profiles.Add(profile);
                    changed = true;
                }
                else
                {
                    existing.Enabled = plugin.Enabled;
                    if (existing.ProcessNames == null || existing.ProcessNames.Count == 0)
                    {
                        existing.ProcessNames = new List<string>(plugin.ProcessNames);
                        changed = true;
                    }
                    NormalizeSlots(existing);
                }
            }

            if (changed) Save();
        }

        public RingProfile ResolveProfile(string processName, bool enableAutoSwitch)
        {
            EnsureGlobalProfile();
            if (enableAutoSwitch && !string.IsNullOrWhiteSpace(processName))
            {
                string cleanProc = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    ? processName.Substring(0, processName.Length - 4)
                    : processName;

                var match = Config.Profiles.FirstOrDefault(p =>
                    p.Id != "global" &&
                    p.Enabled &&
                    p.ProcessNames != null &&
                    p.ProcessNames.Any(pn => string.Equals(
                        pn.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? pn.Substring(0, pn.Length - 4) : pn,
                        cleanProc,
                        StringComparison.OrdinalIgnoreCase)));

                if (match != null) return match;
            }

            return Config.Profiles.First(p => p.Id == "global");
        }

        public static void NormalizeSlots(RingProfile profile)
        {
            if (profile.Slots == null)
                profile.Slots = new List<ActionItem>();

            NormalizeSlots(profile.Slots, 0);
        }

        public static void NormalizeSlots(List<ActionItem> slots, int depth = 0)
        {
            if (slots == null) return;

            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == null)
                    slots[i] = ActionItem.CreateEmpty();
            }

            while (slots.Count < MaxSlotsPerRing)
                slots.Add(ActionItem.CreateEmpty());

            if (slots.Count > MaxSlotsPerRing)
                slots.RemoveRange(MaxSlotsPerRing, slots.Count - MaxSlotsPerRing);

            if (depth >= 5) return;

            foreach (var item in slots)
            {
                if (item.IconImagePath == null) item.IconImagePath = "";
                if (item.IconImageScale <= 0) item.IconImageScale = 0.64;
                if (item.SubSlots == null) item.SubSlots = new List<ActionItem>();
                if (item.IsSubRing)
                    NormalizeSlots(item.SubSlots, depth + 1);
            }
        }
    }
}