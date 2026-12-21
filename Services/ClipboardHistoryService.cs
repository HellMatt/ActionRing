using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using ActionRing.Models;

namespace ActionRing.Services
{
    public class ClipboardHistoryService : IDisposable
    {
        private const int MaxEntries = 6;
        private readonly DispatcherTimer _timer;
        private readonly List<string> _history = new List<string>();
        private string _lastSeen = "";

        public ClipboardHistoryService()
        {
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(900)
            };
            _timer.Tick += (_, _) => PollClipboard();
        }

        public void Start() => _timer.Start();

        private void PollClipboard()
        {
            try
            {
                if (!Clipboard.ContainsText()) return;
                string txt = Clipboard.GetText();
                if (string.IsNullOrWhiteSpace(txt) || txt == _lastSeen) return;

                _lastSeen = txt;
                _history.RemoveAll(x => x == txt);
                _history.Insert(0, txt);
                if (_history.Count > MaxEntries)
                    _history.RemoveRange(MaxEntries, _history.Count - MaxEntries);
            }
            catch
            {
            }
        }

        public List<string> GetEntries() => _history.ToList();

        public ActionItem BuildDynamicSubRing(string title = "Presse-papiers")
        {
            var items = new List<ActionItem>();
            var entries = GetEntries();

            if (entries.Count == 0)
            {
                items.Add(new ActionItem
                {
                    Label = "Historique vide",
                    Icon = "\u2205",
                    ActionType = "none"
                });
            }
            else
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    string raw = entries[i];
                    string preview = raw.Replace("\r", " ").Replace("\n", " ").Trim();
                    if (preview.Length > 26)
                        preview = preview.Substring(0, 26) + "\u2026";

                    items.Add(new ActionItem
                    {
                        Label = $"{i + 1}. {preview}",
                        Icon = (i + 1).ToString(),
                        ActionType = "text",
                        Value = raw
                    });
                }
            }

            ConfigService.NormalizeSlots(items, 5);
            return new ActionItem
            {
                Label = title,
                Icon = "\ud83d\udccb",
                ActionType = "subring",
                SubBubbleCount = Math.Clamp(Math.Max(1, entries.Count), 1, 6),
                SubSlots = items
            };
        }

        public void Dispose() => _timer.Stop();
    }
}