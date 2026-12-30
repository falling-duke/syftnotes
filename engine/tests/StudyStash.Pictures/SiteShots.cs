using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using StudyStash.App.Controls;
using StudyStash.App.Controls.Rich;
using StudyStash.App.Services;
using StudyStash.App.Tests;
using StudyStash.App.ViewModels;
using StudyStash.App.Views;
using StudyStash.Core;
using StudyStash.Core.Ai;
using StudyStash.Core.Rich;
using StudyStash.Core.Study;
using StudyStash.Core.Tests;

namespace StudyStash.App.Pictures;

/// <summary>
/// The website's pictures of the app (site/assets/img): what's on the laptop's screen in the page's room, one lecture and
/// one meeting from the recording to what comes of it. The app's own views draw them from made-up notes, in a small window,
/// so the words can be read on the laptop and on a phone; a bigger one where there's something bigger to show.
/// Written as WebP, straight into the folder <c>STUDYSTASH_SITE</c> names (nothing without it):
/// <code>STUDYSTASH_SITE=$PWD/site/assets/img dotnet test engine/tests/StudyStash.Pictures --filter SiteShots</code>
/// Draw them from the released version, not from what's on main: the site shows what people can download.
/// </summary>
public class SiteShots
{
    /// <summary>The laptop's screen is 16 by 10 and drawn 1600 pixels wide: this many points of the app, or that many of
    /// a bigger window.</summary>
    const double Pixels = 1600, Usual = 800, Bigger = 960;

    static string? Folder => Environment.GetEnvironmentVariable("STUDYSTASH_SITE") is { Length: > 0 } folder ? folder : null;

    [AvaloniaFact]
    public async Task The_sites_pictures()
    {
        if (Folder is null) return;
        Environment.SetEnvironmentVariable("STUDYSTASH_STILL", "1");
        Platform.Motion.Override = true;
        try
        {
            Recording();
            Notes();
            Drawing();
            OnTheExam();
            await Card();
            await FollowingUp();
            Asking();
        }
        finally
        {
            Platform.Motion.Override = null;
        }
    }

    // --- the pictures ------------------------------------------------------------------------------------------------

    /// <summary>Recording, in class and at work: the transcript as it grows, in three pictures.</summary>
    static void Recording()
    {
        foreach (bool work in new[] { false, true })
        {
            var said = work ? Planning : Lecturing;
            foreach (var (lines, n) in new[] { (4, 1), (6, 2), (8, 3) })
            {
                var heard = said[..lines];
                var m = Library(work);
                m.Recording = new RecorderModel { ClassName = Place(work), ClassDot = Dot(work), Elapsed = TimedText.Clock(heard[^1].End), Levels = Demo.PillWave };
                foreach (var l in heard) m.Recording.Lines.Add(new HeardLine { Time = TimedText.Clock(l.Start), Text = l.Text, Start = l.Start, Latest = l == heard[^1] });
                m.Note = Page(work, work ? "Website, Tue 10 Nov" : "MECH 210, Wed 14 Oct", "", live: m.Recording).Following();
                m.Note.ShowTranscript = true;
                var window = Stage(new MacLibrary { DataContext = m });
                ToTheEnd(window);
                Save($"{Name(work)}-record-{n}", window);
            }
        }
    }

    /// <summary>The notes of the meeting.</summary>
    static void Notes()
    {
        var window = Stage(new MacLibrary { DataContext = Written(true, "Launch planning", Launch) });
        Down(window, 212);
        Save("work-notes", window);
    }

    /// <summary>What's in a lecture's notes: a formula, and a drawing with its parts named (gears.svg, drawn by Claude to
    /// the app's own brief for one, <see cref="IllustrationDesign"/>).</summary>
    static void Drawing()
    {
        var m = Written(false, "Planetary gears", Lecture);
        m.Diagrams = new Figures();
        var window = Stage(new MacLibrary { DataContext = m }, Bigger);
        var figure = Find<SvgView>(window);
        for (var until = DateTime.UtcNow.AddSeconds(30); figure.Explorer is { Map: null } && DateTime.UtcNow < until;)
        {
            Thread.Sleep(5);
            Dispatcher.UIThread.RunJobs();
        }
        foreach (var bar in window.GetVisualDescendants().OfType<ScrollBar>().Where(b => b.Orientation == Orientation.Horizontal)) bar.Opacity = 0; // it goes by itself once nobody scrolls
        ScrollTo(window, figure, above: 138);
        Save("class-gears", window);
    }

    /// <summary>What the lecturer said is on the exam, over the notes.</summary>
    static void OnTheExam()
    {
        var m = Written(false, "Planetary gears", Lecture);
        foreach (var line in ExamTalk)
        {
            m.Note!.Transcript.Add(new HeardLine { Time = TimedText.Clock(line.Start), Text = line.Text, Start = line.Start });
            m.Note.Spoken.Add(line);
        }
        m.Note!.FlagExam();
        var window = Stage(new MacLibrary { DataContext = m });
        Down(window, 112);
        Save("class-exam", window);
    }

    /// <summary>Study: a card, turned over.</summary>
    static async Task Card()
    {
        var study = new StudyModel(new StudyShelf(), () => Today);
        study.Classes([("MECH 210", Skin.ClassDot(1)), ("MATH 221", Skin.ClassDot(5)), ("PHYS 151", Skin.ClassDot(8))]);
        await study.LoadAsync();
        await study.StartReviewCommand.ExecuteAsync(null);
        study.Session!.ShowBackCommand.Execute(null);
        var m = Library(false, inside: false);
        m.Study = study;
        Save("class-card", Stage(new MacLibrary { DataContext = m }, Bigger));
    }

    /// <summary>The email about a meeting, asked for in its chat.</summary>
    static async Task FollowingUp()
    {
        var m = Written(true, "Launch planning", Launch);
        m.Ask = new AiAskModel(new FakeAiLibrary { Overview = AiTestData.MixedOverview(), OnAsk = _ => new AskReply(Email, [], "claude", "Claude") { Chat = "c1" } })
        {
            LectureId = "v1", ClassName = Place(true), OpenSettings = () => { }, Place = new AskPlace("lecture", "v1", Place(true)),
        };
        m.Ask.NameScopes(Nouns.Meeting, Place(true));
        await m.Ask.Load();
        (m.Ask.Engine, m.Ask.Question) = ("claude", "/follow-up-email");
        await m.Ask.AskCommand.ExecuteAsync(null);
        Save("work-email", Stage(new MacLibrary { DataContext = m }, Bigger));
    }

    /// <summary>A question in the quick panel, over whatever's on the screen, and its answer from the meeting.</summary>
    static void Asking()
    {
        var model = new QuickModel { Query = "when does the website go live?", Answering = true, Answer = "Tuesday 17 November, in the morning. The old address keeps working until the new year." };
        model.Rows.Add(new QuickRow { Kind = QuickKind.Header, Title = "Sources", First = true });
        model.Rows.Add(new QuickRow { Kind = QuickKind.Source, Title = "Launch planning", Meta = "00:28", Selected = true });
        Save("work-ask", Stage(new Panel { Background = new SolidColorBrush(Color.Parse("#FFC943")), Children = { new MacQuick { DataContext = model, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 70, 0, 0) } } }));
    }

    // --- the lecture and the meeting -----------------------------------------------------------------------------------

    static readonly string Lecture = $$$"""
        ## Summary
        How one gear set turns a fast motor into a slow, strong output.

        ## Key points
        - Hold the **ring** still and turn the **sun**: the planets walk round it and carry the **carrier** with them.
        - The carrier turns slower than the sun, by one plus the ring's teeth over the sun's.

        $$
        \frac{\omega_{sun}}{\omega_{carrier}} = 1 + \frac{N_{ring}}{N_{sun}} = 1 + \frac{54}{18} = 4
        $$

        ```svg
        <!-- Syft Notes diagram, from 00:28 -->
        {{{File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "gears.svg")).Trim()}}}
        ```

        *A planetary gear set from the front.* (from 00:28)
        """;

    static readonly Spoken[] ExamTalk =
    [
        new(45, 60, "Hold the ring still and turn the sun, and the planets have to walk round it."),
        new(842, 850, "This will be on the exam: work out the ratio when the ring is held still."),
        new(1310, 1319, "You don't need to memorize the tooth shapes for the exam."),
        new(1984, 1992, "Make sure you know which way the planets turn."),
    ];

    static readonly Spoken[] Lecturing =
    [
        new(4, 12, "Okay, let's get going. Can everyone at the back hear me? Good."),
        new(13, 27, "So last time we had two gears side by side. Today it's one inside the other."),
        new(28, 44, "The sun's in the middle, three planets go round it, and the ring's on the outside with its teeth facing in."),
        new(45, 60, "Hold the ring still and turn the sun, and the planets have to walk round it."),
        new(61, 72, "They sit on the carrier, so the carrier turns too, only slower. That's your output."),
        new(73, 90, "How much slower? One plus the ring's teeth over the sun's. Let me write that one up here."),
        new(91, 104, "Fifty-four over eighteen is three, plus one is four. Four turns in, one turn out."),
        new(105, 118, "That's what's inside a cordless drill, and most automatic gearboxes."),
    ];

    const string Launch = """
        ## Summary
        The new website is ready to go out. The team set the day, split up what's left and agreed how to tell customers.

        ## Decisions
        - It goes live on Tuesday 17 November, in the morning.
        - The old address keeps working until the new year.

        ## Action items
        - [ ] Maya: send Dev the last page of copy, by Thursday
        - [ ] Dev: test the checkout on a phone, by Friday
        - [ ] Priya: write the email to customers, by Monday

        ## Open questions
        - Who answers support that morning?
        """;

    static readonly Spoken[] Planning =
    [
        new(6, 14, "Morning. Is everyone here? Priya's just getting a coffee."),
        new(15, 27, "Right, the website. I think it's ready, so today is about picking the day."),
        new(28, 41, "Tuesday the seventeenth works for me. Morning, so we've got the whole day if anything breaks."),
        new(42, 56, "Fine by me. Can we leave the old address up until the new year? People have it bookmarked."),
        new(57, 70, "Yes, that costs us nothing. Maya, are you still missing a page of copy?"),
        new(71, 82, "One page. Dev will have it by Thursday."),
        new(83, 97, "Then I'll test the checkout on a phone on Friday. That's the part I'm nervous about."),
        new(98, 112, "And I'll write the email to customers. Give me until Monday."),
    ];

    const string Email = """
        **Subject:** New website on Tuesday 17 November

        Hi all,

        We're putting the new website live on Tuesday 17 November, in the morning. The old address will keep working until the new year.

        - Maya sends Dev the last page of copy by Thursday
        - Dev tests the checkout on a phone by Friday
        - Priya writes the email to customers by Monday

        We still need someone to answer support that morning. Reply if you can do it.

        Thanks
        """;

    // --- the library they're in ------------------------------------------------------------------------------------------

    static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("Site", TimeSpan.FromHours(-4), "Site", "Site");
    static readonly DateTimeOffset Today = new(2026, 10, 14, 13, 34, 0, TimeSpan.FromHours(-4));

    static string Name(bool work) => work ? "work" : "class";
    static string Place(bool work) => work ? "Website" : "MECH 210";
    static IBrush Dot(bool work) => Skin.ClassDot(Folders(work)[0].Dot);
    static (string Name, int Dot, int Count)[] Folders(bool work) =>
        work ? [("Website", 5, 6), ("Clients", 1, 14), ("Team", 8, 9)] : [("MECH 210", 1, 9), ("MATH 221", 5, 11), ("CS 101", 0, 12), ("PHYS 151", 6, 7)];

    /// <summary>A student's library, or that of someone who uses it for work: no classes and no Canvas.</summary>
    static LibraryModel Library(bool work, bool inside = true)
    {
        var m = new LibraryModel { Status = "Library on this Mac", DrawChrome = true, Narrow = true, ForSchool = !work };
        if (!work) m.Classes.Add(new ClassItem { Name = "Due", IsDue = true, Count = 12 });
        foreach (var (name, dot, count) in Folders(work))
            m.Classes.Add(new ClassItem { Name = name, Dot = Skin.ClassDot(dot), Count = count, School = !work, Selected = inside && name == Place(work) });
        return m;
    }

    static NoteModel Page(bool work, string title, string notes, RecorderModel? live = null)
    {
        string when = work ? "Tuesday 10 November at 10:00 AM" : "Wednesday 14 October at 11:00 AM";
        return live is null
            ? new NoteModel { Id = "v1", ClassName = Place(work), Dot = Dot(work), Noun = work ? Nouns.Meeting : Nouns.Lecture, Title = title, When = when + (work ? ", 34 min" : ", 50 min"), Markdown = notes, OnRename = _ => Task.FromResult(true) }.Titled()
            : new NoteModel { Id = "rec-live", ClassName = Place(work), Dot = Dot(work), Noun = work ? Nouns.Meeting : Nouns.Lecture, Title = title, When = when, Live = true, Recorder = live, OnRename = _ => Task.FromResult(true) }.Titled();
    }

    /// <summary>The library open on notes that are written.</summary>
    static LibraryModel Written(bool work, string title, string notes)
    {
        var m = Library(work);
        m.Note = Page(work, title, notes);
        m.Notes = AiDemo.LectureNotes(notes, "Claude");
        m.Ask = AiDemo.AskIdle();
        m.Ask.NameScopes(work ? Nouns.Meeting : Nouns.Lecture, Place(work));
        return m;
    }

    /// <summary>A library with twelve cards due.</summary>
    sealed class StudyShelf : IStudyLibrary
    {
        static IEnumerable<ReviewCard> Cards(string cls, int count, string front, string back) => Enumerable.Range(0, count).Select(i => new ReviewCard
        {
            Id = $"{cls}{i}", Lecture = "v1", LectureTitle = "Planetary gears", At = 842, Class = cls, Front = front, Back = back, Due = Today.AddHours(-1),
        });

        public Task<ReviewState?> ReviewAsync(string? className = null, int limit = 100) => Task.FromResult<ReviewState?>(new(new ReviewCounts(12, 3, 48),
        [
            .. Cards("MECH 210", 7, "The ring is held still and the sun is driven. What's the gear ratio?", "1 + ring teeth ÷ sun teeth. With 54 and 18, it's 4."),
            .. Cards("MATH 221", 3, "What does an eigenvector do?", "Keeps its direction when the matrix acts on it."),
            .. Cards("PHYS 151", 2, "What is torque?", "Force times its distance from the axis."),
        ]));

        public Task<ExamsNow?> ExamsAsync() => Task.FromResult<ExamsNow?>(null);
        public Task<ExamPrepDoc?> PrepAsync(string id) => Task.FromResult<ExamPrepDoc?>(null);
        public Task<List<ReviewCard>?> LectureCardsAsync(string lecture) => Task.FromResult<List<ReviewCard>?>(null);
        public Task<MadeCards?> MakeCardsAsync(string lecture, bool more = false) => Task.FromResult<MadeCards?>(null);
        public Task<ReviewCard?> AddCardAsync(string lecture, string front, string back, double? at = null, string from = "own", string? className = null) => Task.FromResult<ReviewCard?>(null);
        public Task<ReviewCard?> GradeAsync(string card, Grade grade) => Task.FromResult<ReviewCard?>(null);
        public Task<ReviewCard?> EditCardAsync(string card, string front, string back) => Task.FromResult<ReviewCard?>(null);
        public Task<bool> DeleteCardAsync(string card) => Task.FromResult(false);
        public Task<List<ExamHint>?> ExamFlagsAsync(string lecture) => Task.FromResult<List<ExamHint>?>(null);
    }

    /// <summary>A lecture that can be asked about and has a transcript, so a figure's own buttons all show.</summary>
    sealed class Figures : IDiagramHost
    {
        public bool CanAsk => true;
        public void Ask(string question) { }
        public IReadOnlyList<Spoken> Transcript { get; } = [new(28, 44, "The sun's in the middle, three planets go round it, and the ring's on the outside with its teeth facing in.")];
        public void ShowTranscript(double seconds) { }
        public bool CanPlay => true;
        public void Play(double seconds) { }
    }

    // --- the stage ---------------------------------------------------------------------------------------------------

    /// <summary>The laptop's screen, <paramref name="wide"/> points of it, with <paramref name="content"/> on it. The
    /// app's window has round corners; what's behind them is the laptop's own black.</summary>
    static Window Stage(Control content, double wide = Usual)
    {
        Skin.UseTheme(ColourThemes.Default);
        ((App)Application.Current!).UseSkin(SkinKind.Mac);
        var window = new Window { Width = wide, Height = wide * 10 / 16, RequestedThemeVariant = ThemeVariant.Light, Background = new SolidColorBrush(Color.Parse("#16131D")), Content = content };
        Glass.SetBlurBackdrop(window, true);
        Look.Apply(window);
        window.SetRenderScaling(Pixels / wide);
        window.Show();
        Settle(window);
        return window;
    }

    static void Settle(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        DiagramsReady.Wait(window);
        Dispatcher.UIThread.RunJobs();
    }

    static T Find<T>(Window window) where T : Visual => window.GetVisualDescendants().OfType<T>().First();

    /// <summary>What scrolls the page (not the sidebar): the biggest thing on the window that can.</summary>
    static ScrollViewer Scroller(Window window) =>
        window.GetVisualDescendants().OfType<ScrollViewer>().Where(s => s.IsEffectivelyVisible && s.Bounds.Width > 300 && s.Extent.Height > s.Viewport.Height + 1).MaxBy(s => s.Bounds.Height)!;

    /// <summary>Scrolls the page down this many points, or to its end.</summary>
    static void Down(Window window, double by)
    {
        if (Scroller(window) is not { } page) return;
        page.Offset = new Vector(0, Math.Min(by, page.Extent.Height - page.Viewport.Height));
        Settle(window);
    }

    static void ToTheEnd(Window window) => Down(window, double.MaxValue);

    /// <summary>Scrolls the notes so <paramref name="what"/> starts <paramref name="above"/> points under their top.</summary>
    static void ScrollTo(Window window, Visual what, double above)
    {
        var page = Scroller(window);
        Down(window, Math.Max(0, page.Offset.Y + (what.TranslatePoint(default, page)?.Y ?? 0) - above));
    }

    /// <summary>Writes what the window shows as <c>&lt;name&gt;.webp</c>.</summary>
    static void Save(string name, Window window)
    {
        var whole = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("nothing rendered");
        using var from = whole.Lock();
        var colours = from.Format == PixelFormat.Rgba8888 ? SKColorType.Rgba8888 : SKColorType.Bgra8888;
        using var pixels = new SKBitmap();
        pixels.InstallPixels(new SKImageInfo(from.Size.Width, from.Size.Height, colours, SKAlphaType.Opaque), from.Address, from.RowBytes);
        using var picture = SKImage.FromBitmap(pixels);
        using var webp = picture.Encode(SKEncodedImageFormat.Webp, 86);
        Directory.CreateDirectory(Folder!);
        using (var file = File.Create(Path.Combine(Folder!, $"{name}.webp"))) webp.SaveTo(file);
        window.Close();
    }
}
