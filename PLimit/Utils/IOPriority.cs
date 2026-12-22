namespace PLimit.Utils
{
    public class IOPriority
    {
        public void IOVeryLowPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessesManage.IO_PRIORITY_HINT.VeryLow, pid, isStartUp);

        public void IOLowPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessesManage.IO_PRIORITY_HINT.Low, pid, isStartUp);

        public void IONormalPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessesManage.IO_PRIORITY_HINT.Normal, pid, isStartUp);

        public void IOHighPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessesManage.IO_PRIORITY_HINT.High, pid, isStartUp);

        private static void SetPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            ProcessesManage.IO_PRIORITY_HINT priority,
            string pid,
            bool isStartUp) =>
            ProcessTarget.ApplySetting(from, processesListBox, label, searchBox, pid, isStartUp,
                StoreSettings.SettingType.IOPriority, priority.ToString(),
                process => process.SetIoPriority(priority));
    }
}
