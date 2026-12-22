using System.Collections.Generic;
using ActionRing.Models;

namespace ActionRing.Services
{
    public static class ActionCatalog
    {
        public static Dictionary<string, List<ActionItem>> GetBuiltInCategories()
        {
            return new Dictionary<string, List<ActionItem>>
            {
                ["ACTIONS DYNAMIQUES & MACROS"] = new List<ActionItem>
                {
                    new ActionItem { Label = "Presse-papiers (6 derniers)", Icon = "\ud83d\udccb", Category = "ACTIONS DYNAMIQUES & MACROS", ActionType = "clipboard_ring", Value = "" },
                    new ActionItem { Label = "Macro / S\u00e9quence", Icon = "\u26a1", Category = "ACTIONS DYNAMIQUES & MACROS", ActionType = "macro", Value = "hotkey:CTRL+C\ndelay:120\nhotkey:CTRL+V" },
                    new ActionItem { Label = "Toujours au 1er plan", Icon = "\ud83d\udccc", Category = "ACTIONS DYNAMIQUES & MACROS", ActionType = "system", Value = "win_topmost" },
                    new ActionItem { Label = "Centrer la fen\u00eatre", Icon = "\u229e", Category = "ACTIONS DYNAMIQUES & MACROS", ActionType = "system", Value = "win_center" },
                    new ActionItem { Label = "Opacit\u00e9 fen\u00eatre (75%)", Icon = "\u25d1", Category = "ACTIONS DYNAMIQUES & MACROS", ActionType = "system", Value = "win_opacity" }
                },
                ["SOUS-ANNEAUX"] = new List<ActionItem>
                {
                    new ActionItem { Label = "Sous-anneau (dossier)", Icon = "◎", Category = "SOUS-ANNEAUX", ActionType = "subring", Value = "", SubBubbleCount = 0 }
                },
                ["MÉDIA ET VOLUME"] = new List<ActionItem>
                {
                    new ActionItem { Label = "Lecture/Pause", Icon = "▶", Category = "MÉDIA ET VOLUME", ActionType = "media", Value = "MEDIA_PLAY_PAUSE" },
                    new ActionItem { Label = "Piste suivante", Icon = "⏭", Category = "MÉDIA ET VOLUME", ActionType = "media", Value = "MEDIA_NEXT" },
                    new ActionItem { Label = "Piste précédente", Icon = "⏮", Category = "MÉDIA ET VOLUME", ActionType = "media", Value = "MEDIA_PREV" },
                    new ActionItem { Label = "Muet", Icon = "🔇", Category = "MÉDIA ET VOLUME", ActionType = "media", Value = "VOLUME_MUTE" },
                    new ActionItem { Label = "Volume +", Icon = "🔊", Category = "MÉDIA ET VOLUME", ActionType = "media", Value = "VOLUME_UP" },
                    new ActionItem { Label = "Volume -", Icon = "🔉", Category = "MÉDIA ET VOLUME", ActionType = "media", Value = "VOLUME_DOWN" }
                },
                ["OUVRIR"] = new List<ActionItem>
                {
                    new ActionItem { Label = "Ouvrir l'application", Icon = "⊞", Category = "OUVRIR", ActionType = "app", Value = "notepad.exe" },
                    new ActionItem { Label = "Terminal", Icon = ">_", Category = "OUVRIR", ActionType = "system", Value = "terminal" },
                    new ActionItem { Label = "Page Web", Icon = "🌐", Category = "OUVRIR", ActionType = "url", Value = "https://www.google.fr" },
                    new ActionItem { Label = "Explorateur Windows", Icon = "📁", Category = "OUVRIR", ActionType = "system", Value = "explorer" },
                    new ActionItem { Label = "Paramètres Windows", Icon = "⚙", Category = "OUVRIR", ActionType = "system", Value = "settings" },
                    new ActionItem { Label = "Bureau Windows", Icon = "🖥", Category = "OUVRIR", ActionType = "system", Value = "desktop" },
                    new ActionItem { Label = "Ouvrir le dossier", Icon = "📂", Category = "OUVRIR", ActionType = "folder", Value = "C:\\" },
                    new ActionItem { Label = "Ouvrir le fichier", Icon = "📄", Category = "OUVRIR", ActionType = "file", Value = "" }
                },
                ["NAVIGATION"] = new List<ActionItem>
                {
                    new ActionItem { Label = "Précédent", Icon = "←", Category = "NAVIGATION", ActionType = "hotkey", Value = "ALT+LEFT" },
                    new ActionItem { Label = "Suivant", Icon = "→", Category = "NAVIGATION", ActionType = "hotkey", Value = "ALT+RIGHT" },
                    new ActionItem { Label = "Alt + Tab", Icon = "⇄", Category = "NAVIGATION", ActionType = "hotkey", Value = "ALT+TAB" },
                    new ActionItem { Label = "Fermer la fenêtre", Icon = "✕", Category = "NAVIGATION", ActionType = "hotkey", Value = "ALT+F4" }
                },
                ["UTILITAIRES"] = new List<ActionItem>
                {
                    new ActionItem { Label = "Capture d'écran", Icon = "📷", Category = "UTILITAIRES", ActionType = "system", Value = "screenshot" },
                    new ActionItem { Label = "Émojis", Icon = "😊", Category = "UTILITAIRES", ActionType = "system", Value = "emoji" },
                    new ActionItem { Label = "Copier", Icon = "📋", Category = "UTILITAIRES", ActionType = "hotkey", Value = "CTRL+C" },
                    new ActionItem { Label = "Couper", Icon = "\u2702", Category = "UTILITAIRES", ActionType = "hotkey", Value = "CTRL+X" },
                    new ActionItem { Label = "Coller", Icon = "📥", Category = "UTILITAIRES", ActionType = "hotkey", Value = "CTRL+V" },
                    new ActionItem { Label = "Annuler", Icon = "↶", Category = "UTILITAIRES", ActionType = "hotkey", Value = "CTRL+Z" },
                    new ActionItem { Label = "Texte rapide", Icon = "T", Category = "UTILITAIRES", ActionType = "text", Value = "Bonjour," }
                },
                ["SYSTÈME"] = new List<ActionItem>
                {
                    new ActionItem { Label = "Verrouiller le poste", Icon = "🔒", Category = "SYSTÈME", ActionType = "system", Value = "lock" },
                    new ActionItem { Label = "Gestionnaire tâches", Icon = "📈", Category = "SYSTÈME", ActionType = "system", Value = "taskmgr" },
                    new ActionItem { Label = "Calculatrice", Icon = "±", Category = "SYSTÈME", ActionType = "app", Value = "calc.exe" },
                    new ActionItem { Label = "Script PowerShell", Icon = "PS", Category = "SYSTÈME", ActionType = "plugin_script", Value = "Write-Host 'Action exécutée'" }
                }
            };
        }
    }
}
