using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace StudyStash.App.Views;

public partial class DueCalendar : UserControl
{
    public DueCalendar() => InitializeComponent();

    /// <summary>A pick in one of the calendar's menus closes the menu it was in.</summary>
    void OnPicked(object? sender, RoutedEventArgs e) => Menus.Close(sender as Control);
}

/// <summary>The app's own menus are flyouts with rows in them: a pick closes the one it was made in.</summary>
public static class Menus
{
    /// <summary>On a flyout: it's drawn in the window its button is in, not in a small window of its own (which didn't
    /// always come up), and a click outside it both closes it and does what was clicked: with one day's "2 more" open in
    /// Due's calendar, the click on another day's only closed the first.</summary>
    public static readonly AttachedProperty<bool> InWindowProperty =
        AvaloniaProperty.RegisterAttached<PopupFlyoutBase, bool>("InWindow", typeof(Menus));

    static Menus() => InWindowProperty.Changed.AddClassHandler<PopupFlyoutBase>((flyout, _) =>
    {
        flyout.Popup.ShouldUseOverlayLayer = flyout.OverlayDismissEventPassThrough = GetInWindow(flyout);
        if (flyout is Flyout menu) menu.FlyoutPresenterClasses.Set("inwindow", GetInWindow(flyout));
    });

    public static bool GetInWindow(PopupFlyoutBase flyout) => flyout.GetValue(InWindowProperty);

    public static void SetInWindow(PopupFlyoutBase flyout, bool value) => flyout.SetValue(InWindowProperty, value);

    /// <summary>Closes the menu <paramref name="row"/> is in, once its click is over. A row's Click comes before its
    /// command, and closing the menu there took the row out of the window: its command, bound through the window
    /// (a class in Due's calendar, a folder in Home's notes menu), came back empty and the pick did nothing.</summary>
    public static void Close(Control? row)
    {
        if (row?.FindAncestorOfType<FlyoutPresenter>()?.Parent is Popup popup)
            Avalonia.Threading.Dispatcher.UIThread.Post(() => popup.IsOpen = false);
    }
}
