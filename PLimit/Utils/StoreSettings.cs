namespace PLimit.Utils
{
    public class StoreSettings
    {
        public StoreSettings() { }

        // Legacy files can contain duplicates. The last entry is the one enforcement uses.
        internal static IReadOnlyDictionary<string, ProcessData> LoadByName(string path)
        {
            var settings = new Dictionary<string, ProcessData>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return settings;

            foreach (var item in Json.JsonManage.ReadJsonFromFile<ProcessData[]>(path))
            {
                if (item == null) continue;
                string name = AutomationSettings.NormalizeName(item.ProcessName);
                if (name.Length > 0) settings[name] = item;
            }
            return settings;
        }

        private static bool Matches(ProcessData? item, string name) =>
            item != null && string.Equals(AutomationSettings.NormalizeName(item.ProcessName), name, StringComparison.OrdinalIgnoreCase);

        internal void SaveAppliedSetting(IWin32Window owner, SettingType settingType, string processName, string value)
        {
            try
            {
                UpdateSetting(settingType, processName, value);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or ArgumentException)
            {
                MessageBox.Show(owner,
                    $"The process setting was applied, but could not be saved: {ex.Message}",
                    "Process Settings", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Updates the specified setting for a process in the configuration file. If the process does not exist, it is added
        /// with the provided setting.
        /// </summary>
        /// <remarks>If the process specified by processName does not exist in the configuration, it is created and the
        /// setting is applied. The configuration file is updated on disk after the change.</remarks>
        /// <param name="settingType">The type of setting to update. Must be a valid value of the SettingType enumeration.</param>
        /// <param name="processName">The name of the process for which the setting is being updated. Cannot be null.</param>
        /// <param name="value">The value to assign to the specified setting for the process.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown if settingType is not a valid value of the SettingType enumeration.</exception>
        public void UpdateSetting(SettingType settingType, string processName, string value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(processName);
            ArgumentNullException.ThrowIfNull(value);
            string name = AutomationSettings.NormalizeName(processName);
            ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(processName));

            Json.JsonManage.UpdateJsonFileParameter<List<ProcessData>>(GlobalVars.LogFilePath, data =>
            {
                data.RemoveAll(static item => item is null);
                var processData = data.LastOrDefault(d => Matches(d, name));

                if (processData == null)
                {
                    processData = new ProcessData
                    {
                        ProcessName = processName
                    };

                    data.Add(processData);
                }

                switch (settingType)
                {
                    case SettingType.Boosted:
                        processData.Boosted = NormalizeEnabledState(value, settingType);
                        if (processData.Wdptb != null) processData.Wdptb = processData.Boosted;
                        break;

                    case SettingType.IOPriority:
                        processData.IOProperty = value;
                        break;

                    case SettingType.Priority:
                        processData.Property = value;
                        break;

                    case SettingType.Affinity:
                        processData.Affinity = value;
                        break;

                    case SettingType.Efficiency:
                        processData.Efficiency = NormalizeEnabledState(value, settingType);
                        break;

                    case SettingType.Wdptb:
                        processData.Wdptb = NormalizeEnabledState(value, settingType);
                        if (processData.Boosted != null) processData.Boosted = processData.Wdptb;
                        break;

                    default:
                        throw new ArgumentOutOfRangeException(nameof(settingType), settingType, null);
                }
            });
        }

        /// <summary>
        /// Retrieves the specified setting value for a given process name.
        /// </summary>
        /// <param name="processName">The name of the process for which to retrieve the setting. Cannot be null.</param>
        /// <param name="settingType">The type of setting to retrieve for the specified process.</param>
        /// <returns>The value of the requested setting as a string, or an empty string if the process is not found. Returns null
        /// if the specified setting type is not recognized.</returns>
        public string? GetSetting(string processName, SettingType settingType)
        {
            var settings = LoadByName(GlobalVars.LogFilePath);
            if (!settings.TryGetValue(AutomationSettings.NormalizeName(processName), out var processData))
                return string.Empty;

            return settingType switch
            {
                SettingType.ProcessName => processData.ProcessName,
                SettingType.Boosted => processData.Boosted,
                SettingType.IOPriority => processData.IOProperty,
                SettingType.Priority => processData.Property,
                SettingType.Affinity => processData.Affinity,
                SettingType.Efficiency => processData.Efficiency,
                SettingType.Wdptb => processData.Wdptb,
                _ => null
            };
        }

        private static string NormalizeEnabledState(string value, SettingType settingType)
        {
            if (SettingState.TryParse(value, out bool enabled))
                return SettingState.FromBoolean(enabled);

            throw new ArgumentException(
                $"'{value}' is not a valid enabled/disabled value for {settingType}.",
                nameof(value));
        }

        /// <summary>
        /// Deletes all settings associated with the specified process name from the log file.
        /// </summary>
        /// <remarks>If no settings exist for the specified process name, the method performs no action.
        /// This operation is not reversible.</remarks>
        /// <param name="processName">The name of the process whose settings should be deleted. Cannot be null or empty.</param>
        public void DeleteSetting(string processName)
            => DeleteSetting(GlobalVars.LogFilePath, processName);

        internal static bool DeleteSetting(string path, string processName)
        {
            string name = AutomationSettings.NormalizeName(processName);
            ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(processName));
            return Json.JsonManage.DeleteJsonData<ProcessData>(path, data =>
                data.Where(item => Matches(item, name))) > 0;
        }

        /// <summary>
        /// Specifies the types of process settings that can be configured or queried.
        /// </summary>
        /// <remarks>This enumeration is used to identify individual process settings, such as process
        /// name, priority, or CPU affinity, when managing or retrieving process configuration values. The meaning and
        /// valid usage of each value depend on the context in which the enumeration is used.</remarks>
        public enum SettingType
        {
            ProcessName,
            Boosted,
            IOPriority,
            Priority,
            Affinity,
            Efficiency,
            Wdptb
        }

    }
}
