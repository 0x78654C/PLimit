namespace PLimit.Utils;

/// <summary>Remember the viewport separately from the selected process across a list rebuild.</summary>
internal readonly record struct ListViewScroll(int TopIndex, ProcessIdentity? Top, ProcessIdentity? Selected, int? SelectedOffset)
{
    public static ListViewScroll Capture(ListView list)
    {
        if (!list.IsHandleCreated || list.Items.Count == 0) return default;

        var top = list.View is View.Details or View.List ? list.TopItem : null;
        var selected = list.SelectedItems.Count == 0 ? null : list.SelectedItems[0];
        int? offset = top != null && selected != null && selected.Index >= top.Index
            && selected.Bounds.Top < list.ClientSize.Height ? selected.Index - top.Index : null;
        return new(top?.Index ?? 0, IdentityOf(top), IdentityOf(selected), offset);
    }

    public void Restore(ListView list)
    {
        if (!list.IsHandleCreated || list.Items.Count == 0 || this == default) return;

        int top = TopIndex;
        foreach (ListViewItem item in list.Items)
        {
            if (IdentityOf(item) is not { } identity) continue;
            if (identity == Top)
            {
                top = item.Index;
                if (!Selected.HasValue) break;
            }
            if (identity != Selected) continue;

            item.Selected = true;
            item.Focused = true;
            if (SelectedOffset.HasValue)
            {
                top = item.Index - SelectedOffset.Value;
                break;
            }
        }

        if (list.View is View.Details or View.List)
            list.TopItem = list.Items[Math.Clamp(top, 0, list.Items.Count - 1)];
    }

    private static ProcessIdentity? IdentityOf(ListViewItem? item) => (item?.Tag as ProcessSnapshot)?.Identity;
}
