using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ActionRing.Models;
using ActionRing.Services;

namespace ActionRing.Views
{
    public partial class PluginEditorDialog : Window
    {
        private readonly PluginDefinition _plugin;
        private readonly IconService _iconService;
        private readonly List<ActionItem> _actions;

        public PluginEditorDialog(PluginDefinition plugin, IconService iconService)
        {
            InitializeComponent();
            _plugin = plugin;
            _iconService = iconService;
            _actions = (plugin.Actions ?? new List<ActionItem>()).Select(a => a.Clone()).ToList();

            TxtHeader.Text = $"Plugin : {plugin.Name} (v{plugin.Version})";
            TxtProcesses.Text = string.Join(", ", plugin.ProcessNames ?? new List<string>());
            RefreshList();
        }

        private void RefreshList(int selectIdx = -1)
        {
            LstActions.Items.Clear();
            foreach (var a in _actions)
            {
                LstActions.Items.Add(new ListBoxItem
                {
                    Content = $"{a.Icon}   {a.Label}   [{a.ActionType}: {a.Value}]",
                    Tag = a
                });
            }
            if (selectIdx >= 0 && selectIdx < LstActions.Items.Count)
                LstActions.SelectedIndex = selectIdx;
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var draft = new ActionItem { Label = "Nouvelle action", Icon = "\u26a1", ActionType = "hotkey", Value = "CTRL+S" };
            var dlg = new ActionSlotEditDialog(draft, _iconService) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                _actions.Add(dlg.ResultItem);
                RefreshList(_actions.Count - 1);
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            int idx = LstActions.SelectedIndex;
            if (idx < 0 || idx >= _actions.Count) return;

            var dlg = new ActionSlotEditDialog(_actions[idx], _iconService) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                _actions[idx] = dlg.ResultItem;
                RefreshList(idx);
            }
        }

        private void LstActions_MouseDoubleClick(object sender, MouseButtonEventArgs e) => BtnEdit_Click(sender, e);

        private void BtnUp_Click(object sender, RoutedEventArgs e)
        {
            int idx = LstActions.SelectedIndex;
            if (idx <= 0) return;
            var tmp = _actions[idx - 1];
            _actions[idx - 1] = _actions[idx];
            _actions[idx] = tmp;
            RefreshList(idx - 1);
        }

        private void BtnDown_Click(object sender, RoutedEventArgs e)
        {
            int idx = LstActions.SelectedIndex;
            if (idx < 0 || idx >= _actions.Count - 1) return;
            var tmp = _actions[idx + 1];
            _actions[idx + 1] = _actions[idx];
            _actions[idx] = tmp;
            RefreshList(idx + 1);
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            int idx = LstActions.SelectedIndex;
            if (idx < 0 || idx >= _actions.Count) return;
            _actions.RemoveAt(idx);
            RefreshList(Math.Min(idx, _actions.Count - 1));
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            _plugin.ProcessNames = TxtProcesses.Text
                .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();
            _plugin.Actions = _actions;
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}