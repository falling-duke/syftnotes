using System.Text.Json.Nodes;
using StudyStash.Core.Ai;
using StudyStash.Library;

namespace StudyStash.Core.Tests;

/// <summary>Changing a lecture's notes and title from its chat: what's asked for is saved as a version Undo takes back, and
/// a change that doesn't fit, or comes too late, changes nothing and says so. The AI is a stand-in.</summary>
public class AskEditsTests
{
    const string Diagram = "```mermaid\nflowchart LR\nA-->B\n```";
    const string Notes = "## Introductions\n- Marc is the CEO.\n- ==ask Marc about training==\n\n" + Diagram + "\n\n## Plan\n- A second brain for the CEO.";

    sealed class Site : IAsyncDisposable
    {
        public TempDir Dir { get; } = new();
        public Store Store { get; private set; } = null!;
        public ScriptedAi Claude { get; } = new("claude", "Claude");
        TestSite site = null!;
        public AiRemote Remote => new("http://localhost", "pw", site.Client);

        /// <summary>What the AI says to a request to change the notes, one a try; the first question it always calls a change.</summary>
        public static async Task<Site> StartAsync(string notes, params string[] edits)
        {
            var s = new Site();
            var cfg = new Config(s.Dir["home"], s.Dir["pool"]) { PoolPassword = "pw", OllamaEnabled = true, Classes = [new ClassDef("Work")] };
            s.Store = new Store(cfg.DbPath, cfg.PoolDir);
            s.Store.Save(new Meeting("m1") { Title = "CEO Introduction", Date = "2026-12-21", Transcript = "[00:10] Marc runs operations." , PrivateNotes = "ask Marc about training" },
                new Classification("Work", 1, "folder", "CEO Introduction"), notes, "Claude");
            int tried = 0;
            s.Claude.Respond = prompt => [new AiEvent("final", prompt.Contains("Return JSON:\nedits:") ? edits[Math.Min(tried++, edits.Length - 1)]
                : """{"change":true,"answer":"","sources":[]}""")];
            var ai = new AiJobs(cfg.Home) { Providers = _ => s.Claude, Checks = new FakeChecks().Installed("claude").Build() };
            s.site = await TestSite.StartAsync(b => LibraryWeb.Build(b, cfg, s.Store, new Pipeline(cfg, s.Store, log: _ => { }), new LibraryWebOptions
            {
                ListModels = _ => Task.FromResult<List<(string, double)>?>(null), Tailscale = () => new TailscaleInfo(),
                Latest = _ => Task.FromResult<Release?>(null), Ai = ai,
            }));
            return s;
        }

        public async Task<AskReply> AskAsync(bool edit = true) => (await Remote.AskAsync(new AskRequest("he (marc) is the coo, not ceo. fix that")
        {
            Engine = "claude", Lecture = "m1", Edit = edit, Chat = "new", Place = new AskPlace("lecture", "m1", "Work"),
        }, _ => { }, CancellationToken.None))!;

        public async ValueTask DisposeAsync()
        {
            await site.DisposeAsync();
            Store.Dispose();
            Dir.Dispose();
        }
    }

    const string Fix = """{"edits":[{"find":"CEO","replace":"COO","all":true}],"title":"COO Introduction","answer":"Marc is the COO now, in the notes and the title."}""";

    [Fact]
    public async Task A_change_asked_for_in_the_chat_is_saved_and_can_be_undone()
    {
        await using var s = await Site.StartAsync(Notes, Fix);
        var reply = await s.AskAsync();

        Assert.True(reply.Changed);
        Assert.Equal("Marc is the COO now, in the notes and the title.\n\nThe title was “CEO Introduction”.", reply.Answer);
        var row = s.Store.Get("m1")!;
        Assert.Equal((Notes.Replace("CEO", "COO"), "COO Introduction"), (row.SummaryMd, row.LectureTitle)); // the diagram and the student's own line as they were
        Assert.Contains("[Diagram 1]", s.Claude.Prompts[^1]);
        var change = (await s.Remote.RewriteAsync("m1"))!.Change!;
        Assert.Equal((NotesChangeKind.Chat, true), (change.Kind, change.CanUndo));
        await s.Remote.UndoNotesAsync("m1", change.Id);
        Assert.Equal(Notes, s.Store.Get("m1")!.SummaryMd);
        Assert.Equal(reply.Answer, (await s.Remote.ChatAsync(reply.Chat!))!.Messages![1].Text);
    }

    [Fact]
    public async Task An_edit_that_doesnt_fit_is_tried_once_more_then_changes_nothing()
    {
        const string wrong = """{"edits":[{"find":"Marc is the boss","replace":"Marc is the COO","all":false}],"title":"COO Introduction","answer":"Done."}""";
        await using (var s = await Site.StartAsync(Notes, wrong, Fix))
        {
            Assert.True((await s.AskAsync()).Changed);
            Assert.Contains("the notes don't have \"Marc is the boss\"", s.Claude.Prompts[^1]);
        }
        await using var again = await Site.StartAsync(Notes, wrong);
        var reply = await again.AskAsync();
        Assert.False(reply.Changed);
        Assert.Contains("nothing was changed", reply.Answer);
        Assert.Equal((Notes, "CEO Introduction"), (again.Store.Get("m1")!.SummaryMd, again.Store.Get("m1")!.LectureTitle));
    }

    [Fact]
    public async Task Notes_changed_meanwhile_are_left_alone()
    {
        await using var s = await Site.StartAsync(Notes, Fix);
        var respond = s.Claude.Respond!;
        s.Claude.Respond = prompt =>
        {
            if (prompt.Contains("Return JSON:\nedits:")) s.Store.EditNotes("m1", "## My own\n- Marc.");
            return respond(prompt);
        };
        var reply = await s.AskAsync();
        Assert.False(reply.Changed);
        Assert.StartsWith("The notes changed while I was working", reply.Answer);
        Assert.Equal(("## My own\n- Marc.", "CEO Introduction"), (s.Store.Get("m1")!.SummaryMd, s.Store.Get("m1")!.LectureTitle));
    }

    [Fact]
    public async Task A_lecture_with_only_typed_notes_keeps_them()
    {
        await using var s = await Site.StartAsync("", """{"edits":[{"find":"","replace":"- Marc is the COO.","all":false}],"title":"","answer":"Added it."}""");
        Assert.True((await s.AskAsync()).Changed);
        Assert.Equal("==ask Marc about training==\n\n- Marc is the COO.", s.Store.Get("m1")!.SummaryMd);
    }

    [Fact]
    public async Task Only_a_chat_that_may_edit_is_told_it_can()
    {
        await using var s = await Site.StartAsync(Notes, Fix);
        Assert.False((await s.AskAsync(edit: false)).Changed);
        Assert.DoesNotContain("change: true", Assert.Single(s.Claude.Prompts));
        Assert.Equal(Notes, s.Store.Get("m1")!.SummaryMd);
    }

    [Fact]
    public void Words_there_twice_need_more_round_them()
    {
        var (notes, problem) = AskEdits.Apply("a cell\na cell", [new JsonObject { ["find"] = "cell", ["replace"] = "vein", ["all"] = false }]);
        Assert.Equal("a cell\na cell", notes);
        Assert.Contains("more than once", problem);
    }
}
