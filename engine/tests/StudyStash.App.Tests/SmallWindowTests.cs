using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.VisualTree;
using StudyStash.App.Views;

namespace StudyStash.App.Tests;

/// <summary>
/// The Windows library in a small window: a laptop at 150% has about 1250 × 640 points for it, a 1024 × 768 screen
/// about 990 × 700. The notes' "Rewrite notes" and the ask bar stay whole and inside the page: the bar fills the
/// width the page gives it, never cut off at its sides.
/// </summary>
public class SmallWindowTests
{
    static ViewModels.LibraryModel WithNotes()
    {
        var m = Demo.Library();
        m.Notes = AiDemo.NotesIdle();
        return m;
    }

    static Rect In(Visual v, Visual root) => new(v.TranslatePoint(new Point(0, 0), root)!.Value, v.Bounds.Size);

    [AvaloniaTheory]
    [InlineData(992, 696)]
    [InlineData(1248, 640)]
    [InlineData(1504, 784)]
    public void The_notes_page_keeps_its_buttons_and_ask_bar_whole(double width, double height)
    {
        try
        {
            ((App)Application.Current!).UseSkin(SkinKind.Win);
            var view = new WinLibrary { DataContext = WithNotes() };
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            window.UpdateLayout();

            var page = view.GetVisualDescendants().OfType<AskSplit>().Single(s => s.IsEffectivelyVisible);
            var bounds = In(page, view);
            var bar = view.GetVisualDescendants().OfType<WinAiAskBar>().Single();
            var barAt = In(bar, view);
            Assert.True(barAt.Left >= bounds.Left + 23.5 && barAt.Right <= bounds.Right - 23.5, $"{width}: the ask bar ({barAt}) runs past the page ({bounds})");
            Assert.True(barAt.Width >= 280, $"{width}: the ask bar is squeezed to {barAt.Width}");
            // Every part of the bar is inside it: the send button isn't cut off.
            foreach (var b in bar.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
                Assert.True(In(b, view).Right <= barAt.Right + 0.5, $"{width}: a button in the ask bar runs past it");

            var rewrite = view.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RewriteButton");
            Assert.True(rewrite.IsEffectivelyVisible);
            Assert.True(In(rewrite, view).Right <= bounds.Right + 0.5, $"{width}: Rewrite notes runs past the page");
            window.Close();
        }
        finally
        {
            ((App)Application.Current!).UseSkin(SkinKind.Mac);
        }
    }

    [AvaloniaTheory]
    [InlineData(SkinKind.Mac)]
    [InlineData(SkinKind.Win)]
    public void The_smallest_window_folds_the_sidebar_and_keeps_Stop_on_the_page(SkinKind skin)
    {
        try
        {
            ((App)Application.Current!).UseSkin(skin);
            var m = Demo.Semester(Demo.Page.Recording, recording: true);
            Control view = skin == SkinKind.Mac ? new MacLibrary { DataContext = m } : new WinLibrary { DataContext = m };
            var window = new Window { Width = 1280, Height = 800, Content = view };
            window.Show();
            window.UpdateLayout();
            Assert.True(m.ShowSidebar);

            window.Width = 600;
            window.Height = 560;
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.False(m.ShowSidebar);
            var stop = view.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "Stop" && b.IsEffectivelyVisible);
            Assert.True(In(stop, view).Right <= 600, "Stop runs off the window");

            // Its button still opens it here, and a bigger window has it back as it was.
            m.ToggleSidebarCommand.Execute(null);
            Assert.True(m.ShowSidebar);
            m.ToggleSidebarCommand.Execute(null);
            window.Width = 1280;
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.True(m.ShowSidebar);
            window.Close();
        }
        finally
        {
            ((App)Application.Current!).UseSkin(SkinKind.Mac);
        }
    }

    [AvaloniaTheory]
    [InlineData(SkinKind.Mac)]
    [InlineData(SkinKind.Win)]
    public void Homes_date_stays_on_one_line_clear_of_its_button(SkinKind skin)
    {
        try
        {
            ((App)Application.Current!).UseSkin(skin);
            var m = Demo.Semester(Demo.Page.Home);
            Control view = skin == SkinKind.Mac ? new MacLibrary { DataContext = m } : new WinLibrary { DataContext = m };
            var window = new Window { Width = 1300, Height = 700, Content = view };
            window.Show();
            var date = view.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "Title" && t.IsEffectivelyVisible);
            var buttons = view.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "Actions" && p.IsEffectivelyVisible);
            date.Text = "Wednesday, September 30"; // the longest a date gets
            for (int width = 1300; width >= 600; width -= 50)
            {
                window.Width = width;
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(date.TextLayout.TextLines.Count == 1, $"{width}: the date wraps");
                Assert.False(In(date, view).Intersects(In(buttons, view)), $"{width}: the button is over the date");
                Assert.True(In(buttons, view).Right <= width, $"{width}: the button runs off the window");
            }
            window.Close();
        }
        finally
        {
            ((App)Application.Current!).UseSkin(SkinKind.Mac);
        }
    }
}
