namespace PLimit.Utils
{
    public class Utils
    {
        internal static void RefreshAfterAction(Form form, DoubleBufferedListView list, Label count, TextBox search)
        {
            form.BeginInvoke(() =>
            {
                var utils = new Utils();
                utils.RefreshProcessList(form, list, count);
                // MainForm reapplies the filter when its asynchronous capture completes.
                if (form is not MainForm)
                    utils.SearchProcess(search, list);
            });
        }

        public void SearchProcess(TextBox searchProcessTxt, DoubleBufferedListView processesListBox,  bool isMessage = true)
        {
            if (searchProcessTxt.Text.Length == 0)
                return;
            var searchProcess = new ProcessesManage();
            var search = searchProcessTxt.Text;
            searchProcess.SearchProcess(processesListBox, search, isMessage);
        }

        /// <summary>
        /// Refresh process list method.
        /// </summary>
        public void RefreshProcessList(Form form, DoubleBufferedListView processesListBox, Label countProcessesLbl)
        {
            if (form is MainForm mainForm)
            {
                mainForm.RequestProcessRefresh();
                return;
            }

            form.Invoke(delegate
            {
                var getProcesses = new ProcessesManage();
                getProcesses.GetProcesses(ref processesListBox);
                countProcessesLbl.Text = $"Processes running: {processesListBox.Items.Count}";
            });
        }
    }
}
