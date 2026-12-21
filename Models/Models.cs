using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ActionRing.Models
{
    public class AppConfig
    {
        public int BubbleCount { get; set; } = 8;
        public double RingRadius { get; set; } = 112;
        public double BubbleSize { get; set; } = 68;
        public double CenterButtonSize { get; set; } = 48;

        // Ergonomie & rapidite
        // "HoldRelease" (Maintien + glissement / flick) ou "Click" (Clic classique)
        public string TriggerMode { get; set; } = "HoldRelease";
        // Zone d'annulation supplementaire autour du bouton central (px)
        public double DeadZoneRadius { get; set; } = 28;
        public bool EnableWheelPagination { get; set; } = true;

        // Dispositions specifiques quand BubbleCount vaut 2, 3 ou 4
        public string Layout2Bubbles { get; set; } = "Horizontal";
        public string Layout3Bubbles { get; set; } = "Up";
        public string Layout4Bubbles { get; set; } = "Diamond";

        // "Mouse" ou "Key"
        public string TriggerType { get; set; } = "Mouse";
        public string TriggerMouseButton { get; set; } = "XButton1";
        public int TriggerKeyVk { get; set; } = 0x20;
        public bool TriggerCtrl { get; set; } = true;
        public bool TriggerAlt { get; set; } = true;
        public bool TriggerShift { get; set; } = false;

        public bool ShowLabelsOnOverlay { get; set; } = true;
        public bool EnableAutoProfiles { get; set; } = true;
        public bool StartWithWindows { get; set; } = false;
        public bool PauseInFullscreen { get; set; } = true;
        // Theme de la fenetre de configuration : "dark" (anthracite doux) ou "light"
        public string UiTheme { get; set; } = "dark";

        public AppearanceConfig Appearance { get; set; } = new AppearanceConfig();
        public List<RingProfile> Profiles { get; set; } = new List<RingProfile>();
    }

    public class AppearanceConfig
    {
        public string ThemeId { get; set; } = "";
        public string GlassMode { get; set; } = "none";
        public double GlassBlurRadius { get; set; } = 16;
        public double GlassRefractionStrength { get; set; } = 0.62;
        public double GlassTintOpacity { get; set; } = 0.16;
        public double GlassChromaticAberration { get; set; } = 1.6;
        public string GlassHighlightColor { get; set; } = "#FFFFFF";

        public string BubbleColor { get; set; } = "#EAEAEA";
        public string BubbleHoverColor { get; set; } = "#FFFFFF";
        public string BubbleBorderColor { get; set; } = "#D0D0D0";
        public string BubbleTextColor { get; set; } = "#181818";
        public string CenterColor { get; set; } = "#8C1D28";
        public string CenterHoverColor { get; set; } = "#B32635";
        public string CenterIconColor { get; set; } = "#FFFFFF";
        public string LabelBgColor { get; set; } = "#E6161616";
        public string LabelTextColor { get; set; } = "#F5F5F5";
        public double Opacity { get; set; } = 0.96;
        public bool ShowBorder { get; set; } = true;
        public bool Use3DStyle { get; set; } = false;
        public double BorderThickness { get; set; } = 1.0;
        public double IconFontSize { get; set; } = 24;

        [JsonIgnore]
        public bool IsGlassEnabled =>
            string.Equals(GlassMode, "soft", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(GlassMode, "frosted", StringComparison.OrdinalIgnoreCase);

        public AppearanceConfig Clone()
        {
            return new AppearanceConfig
            {
                ThemeId = this.ThemeId,
                GlassMode = this.GlassMode,
                GlassBlurRadius = this.GlassBlurRadius,
                GlassRefractionStrength = this.GlassRefractionStrength,
                GlassTintOpacity = this.GlassTintOpacity,
                GlassChromaticAberration = this.GlassChromaticAberration,
                GlassHighlightColor = this.GlassHighlightColor,
                BubbleColor = this.BubbleColor,
                BubbleHoverColor = this.BubbleHoverColor,
                BubbleBorderColor = this.BubbleBorderColor,
                BubbleTextColor = this.BubbleTextColor,
                CenterColor = this.CenterColor,
                CenterHoverColor = this.CenterHoverColor,
                CenterIconColor = this.CenterIconColor,
                LabelBgColor = this.LabelBgColor,
                LabelTextColor = this.LabelTextColor,
                Opacity = this.Opacity,
                ShowBorder = this.ShowBorder,
                BorderThickness = this.BorderThickness,
                IconFontSize = this.IconFontSize
            };
        }
    }

    public class RingProfile
    {
        public string Id { get; set; } = "global";
        public string Name { get; set; } = "Global (d\u00e9faut)";
        public List<string> ProcessNames { get; set; } = new List<string>();
        public bool Enabled { get; set; } = true;
        public List<ActionItem> Slots { get; set; } = new List<ActionItem>();
    }

    public class ActionItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Label { get; set; } = "Vide";
        public string Icon { get; set; } = "+";
        public string Category { get; set; } = "UTILITAIRES";
        public string ActionType { get; set; } = "none";
        public string Value { get; set; } = "";
        public string Arguments { get; set; } = "";
        public string SourcePlugin { get; set; } = "";

        public string IconImagePath { get; set; } = "";
        public bool IconClipCircle { get; set; } = false;
        public double IconImageScale { get; set; } = 0.64;

        public int SubBubbleCount { get; set; } = 0;
        public List<ActionItem> SubSlots { get; set; } = new List<ActionItem>();

        [JsonIgnore]
        public bool IsEmpty => string.IsNullOrWhiteSpace(ActionType) || ActionType == "none";

        [JsonIgnore]
        public bool IsSubRing => string.Equals(ActionType, "subring", StringComparison.OrdinalIgnoreCase);

        [JsonIgnore]
        public bool HasImageIcon => !string.IsNullOrWhiteSpace(IconImagePath);

        public ActionItem Clone()
        {
            return CloneInternal(0);
        }

        private ActionItem CloneInternal(int depth)
        {
            var copy = new ActionItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Label = this.Label,
                Icon = this.Icon,
                Category = this.Category,
                ActionType = this.ActionType,
                Value = this.Value,
                Arguments = this.Arguments,
                SourcePlugin = this.SourcePlugin,
                IconImagePath = this.IconImagePath ?? "",
                IconClipCircle = this.IconClipCircle,
                IconImageScale = this.IconImageScale <= 0 ? 0.64 : this.IconImageScale,
                SubBubbleCount = this.SubBubbleCount,
                SubSlots = new List<ActionItem>()
            };

            if (depth < 5 && this.SubSlots != null)
            {
                foreach (var sub in this.SubSlots)
                    copy.SubSlots.Add(sub != null ? sub.CloneInternal(depth + 1) : CreateEmpty());
            }

            return copy;
        }

        public static ActionItem CreateEmpty()
        {
            return new ActionItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Label = "Vide",
                Icon = "\u00b7",
                Category = "",
                ActionType = "none",
                Value = "",
                Arguments = "",
                IconImagePath = "",
                IconClipCircle = false,
                IconImageScale = 0.64,
                SubBubbleCount = 0,
                SubSlots = new List<ActionItem>()
            };
        }
    }

    public class PluginDefinition
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Version { get; set; } = "1.0";
        public string Description { get; set; } = "";
        public string Author { get; set; } = "";
        public List<string> ProcessNames { get; set; } = new List<string>();
        public bool Enabled { get; set; } = true;
        public List<ActionItem> Actions { get; set; } = new List<ActionItem>();

        [JsonIgnore]
        public string FilePath { get; set; } = "";
    }
}