using Avalonia;
using Avalonia.Controls;

namespace StudyStash.App.Controls;

/// <summary>A row with something at each end (what's recording, and its buttons; a page's title, and its buttons): its
/// first child on the left, its last on the right. With no room for both, the last goes under the first, so nothing runs
/// off the edge of a small window.</summary>
public sealed class EndsRow : Panel
{
    public static readonly StyledProperty<Control?> WholeProperty = AvaloniaProperty.Register<EndsRow, Control?>(nameof(Whole));

    public static readonly StyledProperty<bool> StackedProperty = AvaloniaProperty.Register<EndsRow, bool>(nameof(Stacked));

    static EndsRow() => AffectsMeasure<EndsRow>(WholeProperty, StackedProperty);

    /// <summary>The part of the first child that never wraps to make room for the last (Home's date), when the rest of it
    /// may (the sentence under it, a folder's long name). Not given, it's all of the first child.</summary>
    public Control? Whole
    {
        get => GetValue(WholeProperty);
        set => SetValue(WholeProperty, value);
    }

    /// <summary>The last goes under the first even with room for both (a narrow page).</summary>
    public bool Stacked
    {
        get => GetValue(StackedProperty);
        set => SetValue(StackedProperty, value);
    }

    /// <summary>The least room between the two, side by side.</summary>
    public double Gap { get; set; } = 12;

    /// <summary>The room between them, one under the other.</summary>
    public double LineGap { get; set; } = 10;

    /// <summary>How it was measured: the last is under the first.</summary>
    bool under;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var c in Children) c.Measure(Size.Infinity);
        if (Children.Count < 2) return Children.Count == 0 ? default : Children[0].DesiredSize;
        Control first = Children[0], last = Children[^1];
        double beside = availableSize.Width - last.DesiredSize.Width - Gap;
        under = Stacked || (Whole ?? first).DesiredSize.Width > beside;
        if (under)
        {
            foreach (var c in Children) c.Measure(availableSize.WithHeight(double.PositiveInfinity));
            return new Size(Math.Min(availableSize.Width, Children.Max(c => c.DesiredSize.Width)), Children.Sum(c => c.DesiredSize.Height) + LineGap);
        }
        if (first.DesiredSize.Width > beside) first.Measure(new Size(beside, double.PositiveInfinity));
        return new Size(first.DesiredSize.Width + Gap + last.DesiredSize.Width, Math.Max(first.DesiredSize.Height, last.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count == 0) return finalSize;
        Control first = Children[0], last = Children[^1];
        if (first == last) first.Arrange(new Rect(finalSize));
        else if (!under)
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
