using Avalonia;
using Avalonia.Controls;

namespace StudyStash.App.Controls;

/// <summary>A row with something at each end (what's recording, and its buttons; a month's name, and its filters): its
/// first child on the left, its last on the right. With no room for both, the last goes under the first, so nothing runs
/// off the edge of a small window.</summary>
public sealed class EndsRow : Panel
{
    /// <summary>The least room between the two, side by side.</summary>
    public double Gap { get; set; } = 12;

    /// <summary>The room between them, one under the other.</summary>
    public double LineGap { get; set; } = 10;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var c in Children) c.Measure(Size.Infinity);
        double wide = Children.Sum(c => c.DesiredSize.Width) + Gap;
        if (Children.Count < 2 || wide <= availableSize.Width)
            return new Size(wide, Children.Select(c => c.DesiredSize.Height).DefaultIfEmpty().Max());
        foreach (var c in Children) c.Measure(availableSize.WithHeight(double.PositiveInfinity));
        return new Size(Math.Min(availableSize.Width, Children.Max(c => c.DesiredSize.Width)), Children.Sum(c => c.DesiredSize.Height) + LineGap);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count == 0) return finalSize;
        Control first = Children[0], last = Children[^1];
        if (first == last) first.Arrange(new Rect(finalSize));
        else if (first.DesiredSize.Width + last.DesiredSize.Width + Gap <= finalSize.Width + 0.5)
        {
            first.Arrange(new Rect(0, 0, first.DesiredSize.Width, finalSize.Height));
            last.Arrange(new Rect(finalSize.Width - last.DesiredSize.Width, 0, last.DesiredSize.Width, finalSize.Height));
        }
        else
        {
            first.Arrange(new Rect(0, 0, finalSize.Width, first.DesiredSize.Height));
            last.Arrange(new Rect(0, first.DesiredSize.Height + LineGap, Math.Min(last.DesiredSize.Width, finalSize.Width), last.DesiredSize.Height));
        }
        return finalSize;
    }
}
