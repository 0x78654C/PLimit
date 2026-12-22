namespace PLimit.Utils
{
    public class Affinity
    {

        public Affinity() { }

        internal static void PopulateMenu(ToolStripMenuItem menu, int pid, EventHandler onCoreClick, ProcessSnapshot? snapshot = null)
        {
            // Clear() removes items without disposing their handles and event handlers.
            while (menu.DropDownItems.Count > 0)
            {
                var item = menu.DropDownItems[0];
                item.Dispose();
            }
            menu.Tag = null;

            ulong mask, available;
            try
            {
                (mask, available) = WindowsAutomationProcess.ReadAffinity(pid, snapshot);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException or NotSupportedException)
            {
                menu.DropDownItems.Add(new ToolStripMenuItem($"Affinity unavailable ({ex.Message})")
                {
                    Enabled = false
                });
                return;
            }

            menu.Tag = snapshot?.Identity is { } identity ? identity : pid;
            for (int core = 0; core < IntPtr.Size * 8; core++)
            {
                if ((available & (1UL << core)) == 0) continue;
                var item = new ToolStripMenuItem($"Core {core}")
                {
                    CheckOnClick = true,
                    Checked = (mask & (1UL << core)) != 0,
                    Tag = core,
                    BackColor = DarkTheme.Surface,
                    ForeColor = DarkTheme.TextPrimary
                };
                item.Click += onCoreClick;
                menu.DropDownItems.Add(item);
            }
        }

        /// <summary>
        /// Set affinity for a process based on the checked cores in the context menu. 
        /// Core items carry their zero-based index. The parent menu identifies the process at opening time.
        /// After changing affinity, it refreshes the process list and re-applies any search filter.
        /// </summary>
        /// <param name="from"></param>
        /// <param name="processesListBox"></param>
        /// <param name="afinityToolStripMenuItem"></param>
        /// <param name="label"></param>
        /// <param name="searchBox"></param>
        /// <param name="sender"></param>
        public void SetAffinity(Form from, DoubleBufferedListView processesListBox, ToolStripMenuItem? afinityToolStripMenuItem, Label label, TextBox searchBox, object? sender, string mask = "", string pidId = "", bool isStartUp = false)
        {
            long newMask = 0;
            if (string.IsNullOrWhiteSpace(pidId))
            {
                if (afinityToolStripMenuItem?.Tag == null) return;
                foreach (var item in afinityToolStripMenuItem.DropDownItems.OfType<ToolStripMenuItem>())
                    if (item.Tag is int core && item.Checked)
                        newMask |= 1L << core;

                if (newMask == 0)
                {
                    if (sender is ToolStripMenuItem clicked) clicked.Checked = true;
                    return;
                }

                if (processesListBox.SelectedItems.Count == 0 ||
                    processesListBox.SelectedItems[0].Tag is not ProcessSnapshot selected ||
                    !(afinityToolStripMenuItem.Tag.Equals(selected.Identity) || afinityToolStripMenuItem.Tag.Equals(selected.ProcessId)))
                {
                    RestoreCheckedState(sender);
                    return;
                }
            }
            else if (!long.TryParse(mask, out newMask) || newMask == 0)
            {
                return;
            }

            if (!ProcessTarget.ApplySetting(from, processesListBox, label, searchBox, pidId, isStartUp,
                    StoreSettings.SettingType.Affinity, newMask.ToString(),
                    process => process.Affinity = unchecked((ulong)newMask)))
                RestoreCheckedState(sender);
        }

        private static void RestoreCheckedState(object? sender)
        {
            if (sender is ToolStripMenuItem clicked)
                clicked.Checked = !clicked.Checked;
        }
    }
}
