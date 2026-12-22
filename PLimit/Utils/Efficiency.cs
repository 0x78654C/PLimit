namespace PLimit.Utils
{
    public class Efficiency
    {
        public void EnableEfficiency(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetEfficiency(from, processesListBox, label, searchBox, true, pid, isStartUp);

        public void DisableEfficiency(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetEfficiency(from, processesListBox, label, searchBox, false, pid, isStartUp);

        private static void SetEfficiency(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            bool enabled,
            string pid,
            bool isStartUp) =>
            ProcessTarget.ApplySetting(from, processesListBox, label, searchBox, pid, isStartUp,
                StoreSettings.SettingType.Efficiency, SettingState.FromBoolean(enabled),
                process => process.SetEfficiency(enabled));
    }
}
