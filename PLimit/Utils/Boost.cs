namespace PLimit.Utils
{
    public class Boost
    {
        public Boost() { }


        /// <summary>
        /// Set boost for the selected process, then refresh the process list and search for the process again to update the boost status in the list.
        /// </summary>
        /// <param name="from"></param>
        /// <param name="processesListBox"></param>
        /// <param name="label"></param>
        /// <param name="searchBox"></param>
        public void SetBoost(Form from, DoubleBufferedListView processesListBox, Label label, TextBox searchBox, bool isEnable, string pid = "", bool isStartUP = false) =>
            ProcessTarget.ApplySetting(from, processesListBox, label, searchBox, pid, isStartUP,
                StoreSettings.SettingType.Boosted, SettingState.FromBoolean(isEnable),
                process => process.SetBoost(isEnable));
    }
}
