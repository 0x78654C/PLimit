using PLimit.Utils;
using Xunit;

namespace PLimit.Tests;

public class ProcessSnapshotTests
{
    private static ProcessSnapshot Snapshot(string name = "notepad", int pid = 1234) => new(
        name,
        pid,
        "Normal",
        8,
        "Normal",
        "Enabled",
        "Disabled",
        false,
        "Enabled",
        "user");

    [Theory]
    [InlineData("note")]
    [InlineData("NOTEPAD")]
    [InlineData("1234")]
    [InlineData("23")]
    [InlineData("  note  ")]
    public void Matches_NameOrPid_ReturnsTrue(string query) =>
        Assert.True(Snapshot().Matches(query));

    [Fact]
    public void Matches_UnrelatedQuery_ReturnsFalse() =>
        Assert.False(Snapshot().Matches("explorer"));

    [Fact]
    public void Capture_StoresCreationTimeOnTheRow() => WindowsTest.WithProcess(process =>
    {
        var snapshot = Assert.Single(new ProcessesManage().CaptureProcesses(), p => p.ProcessId == process.Id);
        Assert.Equal(new ProcessIdentity(process.Id, process.StartTime.ToFileTimeUtc()), snapshot.Identity);
        Assert.Same(snapshot, snapshot.ToListViewItem().Tag);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReusedPid_RejectsActionBeforeInvokingIt(bool terminate) => WindowsTest.Run(() => WindowsTest.WithProcess(process =>
    {
        using var list = new DoubleBufferedListView();
        list.CreateControl();
        var stale = Snapshot(process.ProcessName, process.Id) with { StartTime = process.StartTime.ToFileTimeUtc() - 1 };
        list.Items.Add(stale.ToListViewItem()).Selected = true;
        Assert.True(ProcessTarget.TryResolve(list, "", out var target, silent: true));

        bool invoked = false;
        Assert.False(target.TryApply(_ => invoked = true, silent: true, terminate: terminate));
        Assert.False(invoked);
        Assert.False(process.HasExited);
    }));

    [Fact]
    public void MissingCreationTime_RefusesSelectedAndSavedActions() => WindowsTest.Run(() => WindowsTest.WithProcess(process =>
    {
        using var list = new DoubleBufferedListView();
        list.CreateControl();
        list.Items.Add(Snapshot(process.ProcessName, process.Id).ToListViewItem()).Selected = true;
        Assert.False(ProcessTarget.TryResolve(list, "", out _, silent: true));
        Assert.False(ProcessTarget.TryResolve(list, process.Id.ToString(), out _, silent: true));
    }));

    [Fact]
    public void SelectedInstance_ChangesPriorityAndBoostOnTheVerifiedHandle() => WindowsTest.Run(() => WindowsTest.WithProcess(process =>
    {
        using var list = new DoubleBufferedListView();
        list.CreateControl();
        var snapshot = Snapshot(process.ProcessName, process.Id) with { StartTime = process.StartTime.ToFileTimeUtc() };
        list.Items.Add(snapshot.ToListViewItem()).Selected = true;
        Assert.True(ProcessTarget.TryResolve(list, "", out var target, silent: true));
        list.Items.Clear();

        Assert.True(target.TryApply(p =>
        {
            p.Priority = System.Diagnostics.ProcessPriorityClass.BelowNormal;
            p.SetBoost(false);
        }, silent: true));
        process.Refresh();
        Assert.Equal(System.Diagnostics.ProcessPriorityClass.BelowNormal, process.PriorityClass);
        Assert.False(process.PriorityBoostEnabled);
    }));

    [Fact]
    public void Refresh_KeepsSelectedInstanceButDoesNotFollowReusedPid() => WindowsTest.Run(() =>
    {
        using var list = new DoubleBufferedListView { View = View.Details, MultiSelect = false };
        list.Columns.Add("Name");
        list.CreateControl();
        var manager = new ProcessesManage();
        var original = Snapshot() with { StartTime = 100 };
        var other = Snapshot(pid: 5678) with { StartTime = 150 };
        manager.DisplayProcesses(list, [original, other]);
        list.Items[0].Selected = true;

        manager.DisplayProcesses(list, [other, original with { Priority = "High" }]);
        Assert.True(list.Items[1].Selected);
        manager.DisplayProcesses(list, [other, original with { StartTime = 200 }]);
        Assert.Empty(list.SelectedItems);
    });

    [Fact]
    public void Refresh_AnchorsScrolledViewWithoutCreatingASelection() => WindowsTest.Run(() =>
    {
        using var list = new DoubleBufferedListView { View = View.Details, Height = 150 };
        list.Columns.Add("Name");
        list.CreateControl();
        var manager = new ProcessesManage();
        var rows = Enumerable.Range(1, 50).Select(id => Snapshot(pid: id) with { StartTime = id }).ToArray();
        manager.DisplayProcesses(list, rows);
        list.TopItem = list.Items[20];
        var anchor = list.TopItem!.Tag;
        Assert.True(list.TopItem.Index > 0);

        manager.DisplayProcesses(list, rows.Skip(5));

        Assert.Same(anchor, list.TopItem!.Tag);
        Assert.Empty(list.SelectedItems);
    });

    [Fact]
    public void ToListViewItem_MapsAllColumns()
    {
        var item = Snapshot().ToListViewItem();

        Assert.Equal(10, item.SubItems.Count);
        Assert.Equal("notepad", item.SubItems[0].Text);
        Assert.Equal("1234", item.SubItems[1].Text);
        Assert.Equal("No", item.SubItems[7].Text);
    }
}
