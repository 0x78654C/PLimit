using System.ComponentModel;
using System.Diagnostics;

namespace PLimit.Utils;

/// <summary>A selected process instance, captured before any dialog or change to the list.</summary>
internal readonly record struct ProcessTarget(ProcessIdentity Identity, string ProcessName)
{
    internal static bool TryResolve(DoubleBufferedListView list, string pid, out ProcessTarget target, bool silent = false)
    {
        target = default;
        bool selected = string.IsNullOrWhiteSpace(pid);
        var item = selected
            ? list.SelectedItems.Cast<ListViewItem>().FirstOrDefault()
            : list.Items.Cast<ListViewItem>().FirstOrDefault(row => row.SubItems.Count >= 2 && row.SubItems[1].Text == pid);

        if (item?.Tag is ProcessSnapshot { Identity: { } identity } snapshot && identity.Pid > 0)
        {
            target = new(identity, snapshot.Name);
            return true;
        }

        // Compatibility for callers of ReadSettings that supply their own untagged rows.
        // Never reconstruct a missing creation time from a newer process for a captured row.
        if (!selected && item != null && item.Tag == null && int.TryParse(pid, out int id) && id > 0)
        {
            try
            {
                using var process = Process.GetProcessById(id);
                if (string.Equals(process.ProcessName, item.Text, StringComparison.OrdinalIgnoreCase))
                {
                    target = new(new(id, process.StartTime.ToFileTimeUtc()), process.ProcessName);
                    return true;
                }
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException or NotSupportedException) { }
        }

        if (!silent)
            MessageBox.Show(list, "The selected process could not be verified. Refresh the process list and try again.",
                "Process Limiter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    internal bool TryApply(Action<WindowsAutomationProcess> apply, bool silent = false, bool terminate = false)
    {
        try
        {
            using var process = WindowsAutomationProcess.OpenForAction(this, terminate);
            apply(process);
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException
            or NotSupportedException or InvalidDataException or OverflowException)
        {
            if (!silent)
                MessageBox.Show($"Unable to update {ProcessName} (PID {Identity.Pid}). {ex.Message}",
                    "Process Limiter", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    internal static bool ApplySetting(Form form, DoubleBufferedListView list, Label count, TextBox search,
        string pid, bool isStartUp, StoreSettings.SettingType setting, string value,
        Action<WindowsAutomationProcess> apply)
    {
        if (!TryResolve(list, pid, out var target, isStartUp) || !target.TryApply(apply, isStartUp))
            return false;

        if (string.IsNullOrWhiteSpace(pid) && Properties.Settings.Default.isSaveingSettings)
            new StoreSettings().SaveAppliedSetting(form, setting, target.ProcessName, value);

        if (!isStartUp)
            Utils.RefreshAfterAction(form, list, count, search);
        return true;
    }
}
