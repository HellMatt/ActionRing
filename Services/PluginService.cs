using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using ActionRing.Models;

namespace ActionRing.Services
{
    public class PluginService
    {
        public string PluginsDirectory { get; }
        public List<PluginDefinition> Plugins { get; private set; } = new List<PluginDefinition>();

        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public PluginService()
        {
            PluginsDirectory = Path.Combine(AppContext.BaseDirectory, "plugins");
        }

        public List<PluginDefinition> LoadAll()
        {
            Directory.CreateDirectory(PluginsDirectory);
            EnsureDefaultPluginsIfEmpty();

            var loaded = new List<PluginDefinition>();
            foreach (string file in Directory.GetFiles(PluginsDirectory, "*.json").OrderBy(f => f))
            {
                try
                {
                    string json = File.ReadAllText(file);
                    var plugin = JsonSerializer.Deserialize<PluginDefinition>(json, JsonOpts);
                    if (plugin != null && !string.IsNullOrWhiteSpace(plugin.Id))
                    {
                        plugin.FilePath = file;
                        if (plugin.Actions == null) plugin.Actions = new List<ActionItem>();
                        if (plugin.ProcessNames == null) plugin.ProcessNames = new List<string>();
                        foreach (var a in plugin.Actions)
                        {
                            a.SourcePlugin = plugin.Name;
                            if (string.IsNullOrWhiteSpace(a.Category))
                                a.Category = plugin.Name.ToUpperInvariant();
                        }
                        loaded.Add(plugin);
                    }
                }
                catch
                {
                }
            }

            Plugins = loaded;
            return Plugins;
        }

        public void SavePlugin(PluginDefinition plugin)
        {
            Directory.CreateDirectory(PluginsDirectory);
            if (string.IsNullOrWhiteSpace(plugin.FilePath))
            {
                string safeName = string.Join("_", plugin.Id.Split(Path.GetInvalidFileNameChars()));
                plugin.FilePath = Path.Combine(PluginsDirectory, safeName + ".json");
            }
            string json = JsonSerializer.Serialize(plugin, JsonOpts);
            File.WriteAllText(plugin.FilePath, json);
        }

        private void EnsureDefaultPluginsIfEmpty()
        {
            if (Directory.GetFiles(PluginsDirectory, "*.json").Length > 0)
                return;

            SavePlugin(new PluginDefinition
            {
                Id = "outlook",
                Name = "Outlook",
                Version = "1.0",
                Description = "Actions rapides pour Microsoft Outlook",
                Author = "ActionRing",
                ProcessNames = new List<string> { "OUTLOOK", "olk" },
                Enabled = true,
                Actions = new List<ActionItem>
                {
                    new ActionItem { Label = "Nouveau mail", Icon = "✉", ActionType = "hotkey", Value = "CTRL+N" },
                    new ActionItem { Label = "Répondre", Icon = "↩", ActionType = "hotkey", Value = "CTRL+R" },
                    new ActionItem { Label = "Répondre à tous", Icon = "⮌", ActionType = "hotkey", Value = "CTRL+SHIFT+R" },
                    new ActionItem { Label = "Transférer", Icon = "↪", ActionType = "hotkey", Value = "CTRL+F" },
                    new ActionItem { Label = "Marquer non lu", Icon = "●", ActionType = "hotkey", Value = "CTRL+U" },
                    new ActionItem { Label = "Envoyer", Icon = "📤", ActionType = "hotkey", Value = "CTRL+ENTER" },
                    new ActionItem { Label = "Calendrier", Icon = "📅", ActionType = "hotkey", Value = "CTRL+2" },
                    new ActionItem { Label = "Courrier", Icon = "📥", ActionType = "hotkey", Value = "CTRL+1" }
                }
            });

            SavePlugin(new PluginDefinition
            {
                Id = "word",
                Name = "Word",
                Version = "1.0",
                Description = "Actions rapides pour Microsoft Word (FR)",
                Author = "ActionRing",
                ProcessNames = new List<string> { "WINWORD" },
                Enabled = true,
                Actions = new List<ActionItem>
                {
                    new ActionItem { Label = "Enregistrer", Icon = "💾", ActionType = "hotkey", Value = "CTRL+S" },
                    new ActionItem { Label = "Gras (FR)", Icon = "G", ActionType = "hotkey", Value = "CTRL+G" },
                    new ActionItem { Label = "Italique", Icon = "I", ActionType = "hotkey", Value = "CTRL+I" },
                    new ActionItem { Label = "Souligné", Icon = "S̲", ActionType = "hotkey", Value = "CTRL+U" },
                    new ActionItem { Label = "Copier", Icon = "📋", ActionType = "hotkey", Value = "CTRL+C" },
                    new ActionItem { Label = "Coller", Icon = "📄", ActionType = "hotkey", Value = "CTRL+V" },
                    new ActionItem { Label = "Annuler", Icon = "↶", ActionType = "hotkey", Value = "CTRL+Z" },
                    new ActionItem { Label = "Imprimer", Icon = "🖨", ActionType = "hotkey", Value = "CTRL+P" }
                }
            });

            SavePlugin(new PluginDefinition
            {
                Id = "excel",
                Name = "Excel",
                Version = "1.0",
                Description = "Actions rapides pour Microsoft Excel (FR)",
                Author = "ActionRing",
                ProcessNames = new List<string> { "EXCEL" },
                Enabled = true,
                Actions = new List<ActionItem>
                {
                    new ActionItem { Label = "Enregistrer", Icon = "💾", ActionType = "hotkey", Value = "CTRL+S" },
                    new ActionItem { Label = "Somme auto", Icon = "∑", ActionType = "hotkey", Value = "ALT+PLUS" },
                    new ActionItem { Label = "Filtre", Icon = "⛨", ActionType = "hotkey", Value = "CTRL+SHIFT+L" },
                    new ActionItem { Label = "Graphique", Icon = "📊", ActionType = "hotkey", Value = "F11" },
                    new ActionItem { Label = "Format cellule", Icon = "⊞", ActionType = "hotkey", Value = "CTRL+1" },
                    new ActionItem { Label = "Rechercher", Icon = "🔍", ActionType = "hotkey", Value = "CTRL+F" },
                    new ActionItem { Label = "Annuler", Icon = "↶", ActionType = "hotkey", Value = "CTRL+Z" },
                    new ActionItem { Label = "Gras (FR)", Icon = "G", ActionType = "hotkey", Value = "CTRL+G" }
                }
            });

            SavePlugin(new PluginDefinition
            {
                Id = "browsers",
                Name = "Navigateurs",
                Version = "1.0",
                Description = "Chrome, Edge, Firefox, Brave, Opera",
                Author = "ActionRing",
                ProcessNames = new List<string> { "chrome", "msedge", "firefox", "brave", "opera" },
                Enabled = true,
                Actions = new List<ActionItem>
                {
                    new ActionItem { Label = "Nouvel onglet", Icon = "+", ActionType = "hotkey", Value = "CTRL+T" },
                    new ActionItem { Label = "Fermer onglet", Icon = "✕", ActionType = "hotkey", Value = "CTRL+W" },
                    new ActionItem { Label = "Rouvrir onglet", Icon = "↺", ActionType = "hotkey", Value = "CTRL+SHIFT+T" },
                    new ActionItem { Label = "Actualiser", Icon = "⟳", ActionType = "hotkey", Value = "CTRL+R" },
                    new ActionItem { Label = "Historique", Icon = "🕒", ActionType = "hotkey", Value = "CTRL+H" },
                    new ActionItem { Label = "Téléchargements", Icon = "↓", ActionType = "hotkey", Value = "CTRL+J" },
                    new ActionItem { Label = "Nav. privée", Icon = "🕶", ActionType = "hotkey", Value = "CTRL+SHIFT+N" },
                    new ActionItem { Label = "Zoom 100%", Icon = "1:1", ActionType = "hotkey", Value = "CTRL+0" }
                }
            });

            SavePlugin(new PluginDefinition
            {
                Id = "photo_edit",
                Name = "Retouche photo",
                Version = "1.0",
                Description = "Photoshop, GIMP, Paint.NET, Krita, Affinity Photo",
                Author = "ActionRing",
                ProcessNames = new List<string> { "Photoshop", "GIMP", "gimp-2.10", "gimp-3", "PaintDotNet", "krita", "Photo", "lightroom", "mspaint" },
                Enabled = true,
                Actions = new List<ActionItem>
                {
                    new ActionItem { Label = "Annuler", Icon = "↶", ActionType = "hotkey", Value = "CTRL+Z" },
                    new ActionItem { Label = "Rétablir", Icon = "↷", ActionType = "hotkey", Value = "CTRL+SHIFT+Z" },
                    new ActionItem { Label = "Nouveau calque", Icon = "❐", ActionType = "hotkey", Value = "CTRL+SHIFT+N" },
                    new ActionItem { Label = "Zoom +", Icon = "⊕", ActionType = "hotkey", Value = "CTRL+PLUS" },
                    new ActionItem { Label = "Zoom -", Icon = "⊖", ActionType = "hotkey", Value = "CTRL+MINUS" },
                    new ActionItem { Label = "Zoom 100%", Icon = "1:1", ActionType = "hotkey", Value = "CTRL+1" },
                    new ActionItem { Label = "Enregistrer", Icon = "💾", ActionType = "hotkey", Value = "CTRL+S" },
                    new ActionItem { Label = "Tout désél.", Icon = "⬚", ActionType = "hotkey", Value = "CTRL+D" }
                }
            });
        }
    }
}