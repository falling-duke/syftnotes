using Avalonia;
using Avalonia.Controls;

namespace StudyStash.App.Controls;

/// <summary>
/// A scroll view that keeps its newest words in view while what's in it grows (an answer being written), unless the
/// student has scrolled up to read something earlier: then it stays where they put it until they scroll back down
/// to the end. Content that shrinks (a new answer starting) follows again.
/// </summary>
public static class FollowEnd
{
    public static readonly AttachedProperty<bool> IsOnProperty = AvaloniaProperty.RegisterAttached<ScrollViewer, bool>("IsOn", typeof(FollowEnd));

    /// <summary>On a list (a chat's turns): it follows no further than the top of the last one, so a long answer in a small
    /// chat is read from its question down, not from its last line.</summary>
    public static readonly AttachedProperty<bool> KeepsLastProperty = AvaloniaProperty.RegisterAttached<ScrollViewer, bool>("KeepsLast", typeof(FollowEnd));
    public static bool GetKeepsLast(ScrollViewer view) => view.GetValue(KeepsLastProperty);
    public static void SetKeepsLast(ScrollViewer view, bool on) => view.SetValue(KeepsLastProperty, on);

    /// <summary>Where following stops: the end, or the last one's top if that comes first.</summary>
    static double End(ScrollViewer view)
    {
        double end = Math.Max(0, view.Extent.Height - view.Viewport.Height);
        return GetKeepsLast(view) && view.Content is ItemsControl { ItemCount: > 0 } list && list.ContainerFromIndex(list.ItemCount - 1) is { } last
            ? Math.Min(end, last.Bounds.Top) : end;
    }

    /// <summary>The student has scrolled away from the end.</summary>
    static readonly AttachedProperty<bool> AwayProperty = AvaloniaProperty.RegisterAttached<ScrollViewer, bool>("Away", typeof(FollowEnd));

    /// <summary>How close to the end still counts as at the end (a pixel or two of rounding, a nudge).</summary>
    const double Slack = 4;

    static FollowEnd() => IsOnProperty.Changed.AddClassHandler<ScrollViewer>((view, e) =>
    {
        view.ScrollChanged -= Changed;
        if (e.NewValue is true) view.ScrollChanged += Changed;
    });

    /// <summary>Back to the end, and following it again however far up the student had scrolled: a question was just
    /// asked, and it and its answer are what they want to see.</summary>
    public static void ToEnd(ScrollViewer view)
    {
        view.SetValue(AwayProperty, false);
        double end = End(view);
        if (view.Offset.Y < end) view.Offset = new Vector(view.Offset.X, end);
    }

    public static bool GetIsOn(ScrollViewer view) => view.GetValue(IsOnProperty);
    public static void SetIsOn(ScrollViewer view, bool on) => view.SetValue(IsOnProperty, on);

    static void Changed(object? sender, ScrollChangedEventArgs e)
    {
        if (sender is not ScrollViewer view) return;
        double end = End(view);
        if (e.ExtentDelta.Y < 0) view.SetValue(AwayProperty, false);
        if (e.ExtentDelta.Y != 0 || e.ViewportDelta.Y != 0)
        {
            if (!view.GetValue(AwayProperty) && view.Offset.Y < end) view.Offset = new Vector(view.Offset.X, end);
        }
        else if (e.OffsetDelta.Y != 0) view.SetValue(AwayProperty, view.Offset.Y < end - Slack);
    }
}
