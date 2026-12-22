using System.Diagnostics;

namespace PLimit.Utils
{
    public class PriorityProcess
    {
        public void HighPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessPriorityClass.High, pid, isStartUp);

        public void AboveNormalPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessPriorityClass.AboveNormal, pid, isStartUp);

        public void RealTimePriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessPriorityClass.RealTime, pid, isStartUp);

        public void NormalPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessPriorityClass.Normal, pid, isStartUp);

        public void BelowNormalPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessPriorityClass.BelowNormal, pid, isStartUp);

        public void IdlePriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            string pid = "",
            bool isStartUp = false) =>
            SetPriority(from, processesListBox, label, searchBox, ProcessPriorityClass.Idle, pid, isStartUp);

        /// <summary>
        /// Enables or disables dynamic priority boost for every accessible thread
        /// in the selected process.
        /// </summary>
        public void SetThreadPriorityBoost(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            bool enable,
            string pid = "",
            bool isStartUp = false) =>
            ProcessTarget.ApplySetting(from, processesListBox, label, searchBox, pid, isStartUp,
                StoreSettings.SettingType.Wdptb, SettingState.FromBoolean(enable),
                process => process.SetBoost(enable));

        private static void SetPriority(
            Form from,
            DoubleBufferedListView processesListBox,
            Label label,
            TextBox searchBox,
            ProcessPriorityClass priority,
            string pid,
            bool isStartUp) =>
            ProcessTarget.ApplySetting(from, processesListBox, label, searchBox, pid, isStartUp,
                StoreSettings.SettingType.Priority, priority.ToString(),
                process => process.Priority = priority);
    }
}
