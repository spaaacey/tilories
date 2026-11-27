using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Tilories.Logic;

namespace Tilories
{
    public class SettingForm : Form
    {
        private const int SavedTab = 0;
        private const int IgnoredTab = 1;

        private readonly IPlacementStore _store;
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly DataGridView _grid = new DataGridView();
        private readonly ListBox _ignoredList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        private readonly TextBox _addBox = new TextBox { Dock = DockStyle.Fill };
        private readonly NumericUpDown _defaultDelay = new NumericUpDown
        {
            Minimum = 0,
            Maximum = 60000,
            Increment = 50,
            AutoSize = true,
        };

        public SettingForm(IPlacementStore store)
        {
            _store = store;
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = $"{App.Name} Settings";
            Icon = Resources.AppIcon;
            StartPosition = FormStartPosition.CenterScreen;
            Font = SystemFonts.MessageBoxFont;
            ClientSize = LogicalToDeviceUnits(new Size(760, 480));
            MinimumSize = LogicalToDeviceUnits(new Size(560, 360));

            var savedPage = new TabPage("Saved apps") { Padding = new Padding(8) };
            savedPage.Controls.Add(BuildSavedTab());
            var ignoredPage = new TabPage("Ignored apps") { Padding = new Padding(8) };
            ignoredPage.Controls.Add(BuildIgnoredTab());
            _tabs.TabPages.Add(savedPage);
            _tabs.TabPages.Add(ignoredPage);

            Controls.Add(_tabs);
            Controls.Add(BuildFooter());

            _defaultDelay.Value = Math.Min(_defaultDelay.Maximum, Math.Max(0, _store.DefaultRestoreDelayMs));
            _defaultDelay.ValueChanged += (s, e) => _store.DefaultRestoreDelayMs = (int)_defaultDelay.Value;

            RefreshAll();
            _store.Changed += OnStoreChanged;
        }

        public void ShowFront(bool ignoredTab = false)
        {
            _tabs.SelectedIndex = ignoredTab ? IgnoredTab : SavedTab;
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }

            Activate();
            if (ignoredTab)
            {
                _addBox.Focus();
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _store.Changed -= OnStoreChanged;
            base.OnFormClosed(e);
        }

        private void OnStoreChanged(object sender, EventArgs e)
        {
            // Fires on any thread.
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action(RefreshAll));
            }
            catch (InvalidOperationException)
            {
                // handle went away
            }
        }

        // ---- Saved apps tab ----

        private Control BuildSavedTab()
        {
            _grid.Dock = DockStyle.Fill;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.MultiSelect = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            _grid.BackgroundColor = SystemColors.Window;
            _grid.BorderStyle = BorderStyle.FixedSingle;

            AddColumn("process", "Process", true);
            AddColumn("pos", "Position (L,T)", true);
            AddColumn("size", "Size (W×H)", true);
            AddColumn("state", "State", true);
            AddColumn("delay", "Restore delay (ms)", false);
            AddColumn("updated", "Last updated", true);
            _grid.Columns["updated"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _grid.CellEndEdit += OnDelayEdited;

            var forget = new Button { Text = "Forget", AutoSize = true };
            forget.Click += (s, e) => ForgetSelected(false);
            var ignore = new Button { Text = "Ignore", AutoSize = true };
            ignore.Click += (s, e) => ForgetSelected(true);
            var hint = new Label
            {
                Text = "Restore delay: blank = default.",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
            };

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
            };
            buttons.Controls.Add(forget);
            buttons.Controls.Add(ignore);
            buttons.Controls.Add(hint);

            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(_grid);
            panel.Controls.Add(buttons);
            return panel;
        }

        private void AddColumn(string name, string header, bool readOnly)
        {
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                ReadOnly = readOnly,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            });
        }

        private string SelectedProcess()
        {
            return _grid.CurrentRow?.Tag as string;
        }

        private void ForgetSelected(bool alsoIgnore)
        {
            var process = SelectedProcess();
            if (process == null)
            {
                return;
            }

            _store.Remove(process);
            if (alsoIgnore)
            {
                _store.Ignore(process);
            }
        }

        private void OnDelayEdited(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || _grid.Columns[e.ColumnIndex].Name != "delay")
            {
                return;
            }

            var row = _grid.Rows[e.RowIndex];
            var process = row.Tag as string;
            if (process != null
                && ProcessNameInput.TryParseDelay(Convert.ToString(row.Cells[e.ColumnIndex].Value), out var delay))
            {
                _store.SetRestoreDelay(process, delay);
            }

            // Re-render from the store (also reverts invalid input).
            RefreshSaved();
        }

        private void RefreshSaved()
        {
            var selected = SelectedProcess();
            _grid.SuspendLayout();
            _grid.Rows.Clear();
            foreach (var kv in _store.Apps.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                var p = kv.Value;
                var index = _grid.Rows.Add(
                    kv.Key,
                    $"{p.Rect.Left}, {p.Rect.Top}",
                    $"{p.Rect.Width} × {p.Rect.Height}",
                    p.State.ToString(),
                    p.RestoreDelayMs?.ToString() ?? "",
                    p.UpdatedAt.ToLocalTime().ToString("g"));
                _grid.Rows[index].Tag = kv.Key;
                if (kv.Key == selected)
                {
                    _grid.CurrentCell = _grid.Rows[index].Cells[0];
                }
            }

            _grid.ResumeLayout();
        }

        // ---- Ignored apps tab ----

        private Control BuildIgnoredTab()
        {
            var add = new Button { Text = "Add", AutoSize = true, Dock = DockStyle.Fill };
            add.Click += (s, e) => AddIgnored();
            _addBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    AddIgnored();
                }
            };

            var addRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 3,
                RowCount = 1,
            };
            addRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            addRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            addRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            addRow.Controls.Add(new Label { Text = "Process name:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            addRow.Controls.Add(_addBox, 1, 0);
            addRow.Controls.Add(add, 2, 0);

            var remove = new Button { Text = "Remove selected", AutoSize = true };
            remove.Click += (s, e) =>
            {
                if (_ignoredList.SelectedItem is string name)
                {
                    _store.Unignore(name);
                }
            };
            var removeRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
            removeRow.Controls.Add(remove);

            var builtIn = new Label
            {
                Text = "Always ignored (built-in):\r\n" + string.Join("\r\n", IgnoreRules.Descriptions.Select(d => "• " + d)),
                Dock = DockStyle.Bottom,
                AutoSize = true,
                Padding = new Padding(0, 8, 0, 0),
            };

            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(_ignoredList);
            panel.Controls.Add(removeRow);
            panel.Controls.Add(builtIn);
            panel.Controls.Add(addRow);
            return panel;
        }

        private void AddIgnored()
        {
            var name = ProcessNameInput.Normalize(_addBox.Text);
            if (name == null)
            {
                return;
            }

            _store.Ignore(name);
            _addBox.Clear();
        }

        private void RefreshIgnored()
        {
            var selected = _ignoredList.SelectedItem as string;
            _ignoredList.BeginUpdate();
            _ignoredList.Items.Clear();
            foreach (var p in _store.IgnoredProcesses)
            {
                _ignoredList.Items.Add(p);
            }

            if (selected != null && _ignoredList.Items.Contains(selected))
            {
                _ignoredList.SelectedItem = selected;
            }

            _ignoredList.EndUpdate();
        }

        // ---- Footer ----

        private Control BuildFooter()
        {
            var path = (_store as PlacementStore)?.Path;
            var folder = path == null ? null : Path.GetDirectoryName(path);

            var link = new LinkLabel
            {
                Text = path == null ? "(no file loaded)" : path + "  – Open folder",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
            };
            if (folder != null)
            {
                link.LinkClicked += (s, e) =>
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
            }
            else
            {
                link.Enabled = false;
            }

            var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";
            var about = new Label
            {
                Text = $"{App.Name} {version} – fork of caoyue/WindowResizer (MIT)",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
            };

            var delayRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Left };
            delayRow.Controls.Add(new Label
            {
                Text = "Default restore delay (ms):",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
            });
            delayRow.Controls.Add(_defaultDelay);

            var footer = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                ColumnCount = 1,
                Padding = new Padding(8),
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.Controls.Add(delayRow);
            footer.Controls.Add(link);
            footer.Controls.Add(about);
            return footer;
        }

        private void RefreshAll()
        {
            RefreshSaved();
            RefreshIgnored();
        }
    }
}
