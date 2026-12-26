using Avalonia.Controls;
using Avalonia.Input;
using StudyStash.App.ViewModels;

namespace StudyStash.App.Views;

public partial class WinLibrary : UserControl
{
    public WinLibrary()
    {
        InitializeComponent();
        // Below 900 px a page draws its margins in, and a class's Canvas lists show one column, not two; below 760 the
        // sidebar folds away.
        SizeChanged += (_, e) =>
        {
            if (DataContext is LibraryModel m) m.FitTo(e.NewSize.Width);
        };
    }
}
