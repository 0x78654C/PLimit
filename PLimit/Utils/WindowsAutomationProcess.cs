using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PLimit.Utils;

/// <summary>Retains a native handle so every query, change and restoration targets the same process instance.</summary>
internal sealed class WindowsAutomationProcess : IAutomationProcess, IDisposable
{
    private readonly SafeProcessHandle _handle;
    private readonly bool _automatic;
    private long _lastCpu;
    private TimeSpan? _lastSample;
    public ProcessIdentity Identity { get; }
    public string Name { get; }
    public double? CpuPercent { get; private set; }
    public bool IsAlive => WaitForSingleObject(_handle, 0) == 258; // WAIT_TIMEOUT; exited handles are signaled.
    internal static bool SupportsAffinity => GetActiveProcessorGroupCount() == 1;

    private WindowsAutomationProcess(SafeProcessHandle handle, string name, int pid, bool automatic)
    {
        _handle = handle;
        _automatic = automatic;
        Name = name;
        Check(GetProcessTimes(handle, out long created, out _, out _, out _));
        Identity = new(pid, created);
    }

    // Validate the captured identity on the same handle that will perform the action.
    // In particular, a confirmation dialog can stay open long after the process exits.
    internal static WindowsAutomationProcess OpenForAction(ProcessTarget target, bool terminate = false)
    {
        const uint queryLimitedInformation = 0x1000, setInformation = 0x0200, terminateProcess = 0x0001;
        var handle = OpenProcess(queryLimitedInformation | (terminate ? terminateProcess : setInformation),
            false, target.Identity.Pid);
        try
        {
            Check(!handle.IsInvalid);
            var process = new WindowsAutomationProcess(handle, target.ProcessName, target.Identity.Pid, automatic: false);
            if (process.Identity != target.Identity)
                throw new InvalidOperationException("The selected process has exited. Refresh the process list.");
            return process;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    public static WindowsAutomationProcess? TryOpen(Process process, int sessionId)
    {
        SafeProcessHandle? handle = null;
        try
        {
            if (process.Id <= 4 || process.Id == Environment.ProcessId || process.SessionId != sessionId)
                return null;
            string name = process.ProcessName;
            if (ProtectedNames.Contains(name)) return null;
            long created = process.StartTime.ToUniversalTime().ToFileTimeUtc();
            handle = OpenProcess(0x101200, false, process.Id); // SYNCHRONIZE | SET_INFORMATION | QUERY_LIMITED_INFORMATION
            if (handle.IsInvalid || !IsProcessCritical(handle, out bool critical) || critical)
                return null;
            var result = new WindowsAutomationProcess(handle, name, process.Id, automatic: true);
            if (result.Identity.StartTime != created) return null;
            handle = null;
            return result;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        finally { handle?.Dispose(); }
    }

    private static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Registry", "Memory Compression", "Idle", "csrss", "smss", "wininit", "winlogon",
        "lsass", "services", "svchost", "dwm", "audiodg", "fontdrvhost", "MsMpEng"
    };

    public void ResetSample()
    {
        _lastSample = null;
        CpuPercent = null;
    }

    public void Sample(TimeSpan now)
    {
        CpuPercent = null;
        Check(GetProcessTimes(_handle, out _, out _, out long kernel, out long user));
        long cpu = kernel + user;
        double elapsed = _lastSample.HasValue ? (now - _lastSample.Value).TotalSeconds : 0;
        CpuPercent = elapsed > 0 && cpu >= _lastCpu
            ? Math.Clamp((cpu - _lastCpu) / 10000000.0 / elapsed / Environment.ProcessorCount * 100, 0, 100)
            : null;
        _lastCpu = cpu;
        _lastSample = now;
    }

    public ProcessPriorityClass Priority
    {
        get
        {
            uint priority = GetPriorityClass(_handle);
            Check(priority != 0);
            return (ProcessPriorityClass)priority;
        }
        set => Check(SetPriorityClass(_handle, (uint)value));
    }

    public ulong Affinity
    {
        get => GetAffinityMasks(_handle, _automatic).Mask;
        set
        {
            var available = GetAffinityMasks(_handle, _automatic).Available;
            if (value == 0 || (value & ~available) != 0)
                throw new InvalidDataException("CPU affinity includes unavailable processors.");
            Check(SetProcessAffinityMask(_handle, checked((nuint)value)));
        }
    }

    private static (ulong Mask, ulong Available) GetAffinityMasks(SafeProcessHandle handle, bool automatic)
    {
        if (automatic && !SupportsAffinity)
            throw new NotSupportedException("CPU affinity automation is unavailable across multiple processor groups.");
        Check(GetProcessAffinityMask(handle, out nuint mask, out nuint available));
        if (mask == 0 || available == 0)
            throw new NotSupportedException("Windows could not represent this process with a single affinity mask.");
        return (mask, available);
    }

    internal static (ulong Mask, ulong Available) ReadAffinity(int pid, ProcessSnapshot? snapshot)
    {
        using var handle = OpenProcess(0x1000, false, pid); // QUERY_LIMITED_INFORMATION
        Check(!handle.IsInvalid);
        if (snapshot != null)
        {
            Check(GetProcessTimes(handle, out long created, out _, out _, out _));
            if (snapshot.Identity != new ProcessIdentity(pid, created))
                throw new InvalidOperationException("The selected process could not be verified.");
        }
        return GetAffinityMasks(handle, automatic: false);
    }

    public void ApplySaved(ProcessData settings, bool applyPriority, bool applyAffinity, Action<string> report)
    {
        void Apply(string label, Action action)
        {
            try { action(); }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException
                or NotSupportedException or InvalidDataException or OverflowException)
            { report($"Saved {label}: {ex.Message}"); }
        }

        // Efficiency changes priority; apply it first so an explicit CPU priority wins consistently.
        bool hasPriority = Enum.TryParse<ProcessPriorityClass>(settings.Property, out var priority) && Enum.IsDefined(priority);
        if (SettingState.TryParse(settings.Efficiency, out bool efficiency))
            Apply("efficiency mode", () =>
            {
                var helper = new EfficiencyModeHelper();
                bool changePriority = applyPriority && !hasPriority;
                if (helper.IsEcoQosEnabled(_handle.DangerousGetHandle()) != efficiency
                    || (efficiency && changePriority && Priority != ProcessPriorityClass.Idle))
                    helper.SetEfficiencyMode(_handle.DangerousGetHandle(), efficiency, changePriority);
            });
        if (applyPriority && hasPriority)
            Apply("priority", () => { if (Priority != priority) Priority = priority; });
        if (applyAffinity && long.TryParse(settings.Affinity, out long affinity) && affinity != 0)
            Apply("affinity", () => { if (Affinity != unchecked((ulong)affinity)) Affinity = unchecked((ulong)affinity); });

        // Legacy Wdptb wins when old files contain conflicting values, matching the previous load order.
        if (SettingState.TryParse(settings.Wdptb, out bool boost) || SettingState.TryParse(settings.Boosted, out boost))
            Apply("dynamic boost", () =>
            {
                Check(GetProcessPriorityBoost(_handle, out bool disabled));
                if (disabled == boost) SetBoost(boost);
            });
        if (Enum.TryParse<ProcessesManage.IO_PRIORITY_HINT>(settings.IOProperty, out var io) && Enum.IsDefined(io))
            Apply("I/O priority", () =>
            {
                int status = NtQueryInformationProcess(_handle, 33, out int current, sizeof(int), out _);
                if (status != 0 || current != (int)io) SetIoPriority(io);
            });
    }

    internal void SetBoost(bool enabled) => Check(SetProcessPriorityBoost(_handle, !enabled));

    internal void SetEfficiency(bool enabled) =>
        new EfficiencyModeHelper().SetEfficiencyMode(_handle.DangerousGetHandle(), enabled, changePriority: true);

    internal void SetIoPriority(ProcessesManage.IO_PRIORITY_HINT priority)
    {
        if (priority >= ProcessesManage.IO_PRIORITY_HINT.High)
            ProcessesManage.EnablePrivilege("SeIncreaseBasePriorityPrivilege");
        int value = (int)priority;
        int status = NtSetInformationProcess(_handle, 33, ref value, sizeof(int));
        if (status != 0) throw new InvalidOperationException($"Windows rejected I/O priority (NTSTATUS 0x{status:X8}).");
    }

    internal void Terminate() => Check(TerminateProcess(_handle, uint.MaxValue));

    private static void Check(bool success)
    {
        if (!success) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void Dispose() => _handle.Dispose();

    [DllImport("kernel32.dll", SetLastError = true)] private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateProcess(SafeProcessHandle process, uint exitCode);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessTimes(SafeProcessHandle process, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool IsProcessCritical(SafeProcessHandle process, out bool critical);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint GetPriorityClass(SafeProcessHandle process);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetPriorityClass(SafeProcessHandle process, uint priority);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessAffinityMask(SafeProcessHandle process, out nuint mask, out nuint available);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetProcessAffinityMask(SafeProcessHandle process, nuint mask);
    [DllImport("kernel32.dll")] private static extern ushort GetActiveProcessorGroupCount();
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessPriorityBoost(SafeProcessHandle process, out bool disabled);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetProcessPriorityBoost(SafeProcessHandle process, bool disabled);
    [DllImport("ntdll.dll")] private static extern int NtSetInformationProcess(SafeProcessHandle process, int infoClass, ref int value, int size);
    [DllImport("ntdll.dll")] private static extern int NtQueryInformationProcess(SafeProcessHandle process, int infoClass, out int value, int size, out int returned);
}
