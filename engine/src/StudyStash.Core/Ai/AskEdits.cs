using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using StudyStash.Core.Rich;

namespace StudyStash.Core.Ai;

/// <summary>A change to a lecture that was asked for in its chat, worked out and not saved yet: its notes as they'd be (null: as
/// they are), the <see cref="Notes.Fingerprint"/> of the ones it was worked out from, and its new title (null: the one it has).</summary>
public sealed record AskEdit(string? Notes, string BasedOn, string? Title);

/// <summary>
/// Changing a lecture's notes or title from its chat ("he's the COO, not the CEO: fix that", "add a section on…"). The
/// question is asked as always, and the AI only says whether it's a change that's wanted; then it's asked again with the
/// whole notes and gives the change as pieces of text to replace, so everything it doesn't mention stays exactly as it is.
/// A question that changes nothing costs no more than it did.
/// </summary>
public static partial class AskEdits
{
    /// <summary>The AI that works a change out: how many characters it takes at once, and the call itself.</summary>
    public sealed record Editor(int Room, LibraryReader.AskChatFn Write);

    public const string Instructions =
        "You can also change this recording's notes and its title. Return change: true only when the new message asks you to change them "
        + "(fix, add, remove, reword, shorten, rename), and then leave answer empty: you'll be given the whole notes next. "
        + "Return change: false for a question, even one about a mistake. Never say you can't edit the notes, whatever was said earlier in the conversation.\n";

    /// <summary>The reply's JSON shape when a change may be asked for: "change" comes first, so it's known before any answer is.</summary>
    public static JsonObject Schema(JsonObject plain)
    {
        var schema = (JsonObject)plain.DeepClone();
        var properties = new JsonObject { ["change"] = new JsonObject { ["type"] = "boolean" } };
        foreach (var (name, shape) in (JsonObject)plain["properties"]!) properties[name] = shape!.DeepClone();
        schema["properties"] = properties;
        schema["required"] = new JsonArray([(JsonNode)"change", .. ((JsonArray)plain["required"]!).Select(n => n!.DeepClone())]);
        return schema;
    }

    [GeneratedRegex("\"change\"\\s*:\\s*true")]
    private static partial Regex ChangeKey();

    /// <summary>Whether a reply still being written has said it's a change that's wanted: nothing of it is shown then.</summary>
    public static bool Wanted(string raw) => ChangeKey().IsMatch(raw);

    static readonly JsonObject EditSchema = (JsonObject)JsonNode.Parse("""
        {"type":"object","properties":{
          "edits":{"type":"array","items":{"type":"object","properties":{"find":{"type":"string"},"replace":{"type":"string"},"all":{"type":"boolean"}},"required":["find","replace","all"]}},
          "title":{"type":"string"},
          "answer":{"type":"string"}},
         "required":["edits","title","answer"]}
        """)!;

    /// <summary>Works out the change <paramref name="request"/> asks for in <paramref name="notes"/>
    /// (<paramref name="basedOn"/>: the fingerprint of the ones kept). An edit that doesn't fit the notes is sent back once, saying why; none of a change is used unless all of it fits.
    /// The answer says what was changed, or why nothing was (the edit is then null).</summary>
    public static async Task<(string Answer, AskEdit? Edit)> WorkOutAsync(Editor editor, string request, string title, string notes, string basedOn,
        IReadOnlyList<AskTurn> earlier, IReadOnlyList<string> sources, Func<string, JsonObject?> parse)
    {
        // Diagrams are a line each while it works, as in the student's own editor: their source can't be broken.
        var folded = NoteEdit.Begin(notes);
        string asked = Prompt(request, title, folded.Text, earlier, sources, editor.Room);
        if (asked.Length > editor.Room)
            return ("These notes are too long for this AI to change in one go, so nothing was changed. Pick another AI under the ask bar and ask again.", null);
        string problem = "";
        for (int attempt = 0; attempt < 2; attempt++)
        {
            string text = await editor.Write(problem.Length == 0 ? asked : $"{asked}\n\nYour last reply couldn't be used, and nothing was changed: {problem} Return the whole change again.", EditSchema);
            JsonObject? reply;
            try
            {
                reply = parse(text);
            }
            catch (System.Text.Json.JsonException)
            {
                problem = "it wasn't the JSON asked for.";
                continue;
            }
            string answer = Py.Strip(MathText.RepairJsonEscapes(Py.AsString(reply?["answer"]) ?? ""));
            string named = Py.Strip(Py.AsString(reply?["title"]) ?? "").ReplaceLineEndings(" ");
            string? newTitle = named.Length is > 0 and <= 200 && named != title ? named : null;
            (string changed, problem) = Apply(folded.Text, reply?["edits"] as JsonArray ?? []);
            if (problem.Length > 0) continue;
            string? newNotes = changed == folded.Text ? null : folded.End(changed);
            if (newNotes is null && newTitle is null)
                return (reply?["edits"] is JsonArray { Count: > 0 } || answer.Length == 0 ? "There was nothing to change: the notes and title stay as they are." : answer, null);
            return (answer.Length > 0 ? answer : "Done.", new AskEdit(newNotes, basedOn, newTitle));
        }
        return ("I couldn't work that change out, so nothing was changed. Try saying which words to change, and to what.", null);
    }

    static string Prompt(string request, string title, string notes, IReadOnlyList<AskTurn> earlier, IReadOnlyList<string> sources, int room)
    {
        var top = new StringBuilder("""
            You're changing someone's own notes, as they ask in the request below. Change only what they ask for, everywhere it applies (the title too, when it says the same thing), and leave every other word as it is.
            Return JSON:
            edits: a list of changes to the notes, made in order. Each has find (text copied exactly from the notes, with its Markdown, long enough to be in them only once), replace (what goes there instead; empty to take it out) and all (true to replace every place find is in the notes, else false). To add something, find the line it goes after and replace it with that line and the new text; an empty find adds replace at the end of the notes. An empty list when the notes don't change.
            title: the new title, or an empty string when it stays.
            answer: one or two plain sentences saying what you changed, as done. If you can't do it, make no edits and say why.
            Write in the style of the notes, in Markdown, with formulas in LaTeX between $ signs. In the JSON, write each backslash twice. Words between == marks are the person's own: keep the marks round them. A line like [Diagram 1] is a diagram: leave it as it is. What was said is in the transcript, which you can't change; add only what the request, the notes or the sources say.


            """);
        var end = new StringBuilder();
        if (earlier.Count > 0)
        {
            end.Append("The conversation so far, oldest first:\n\n");
            foreach (var turn in earlier) end.Append("Them: ").Append(turn.Question).Append("\nYou: ").Append(turn.Answer).Append("\n\n");
        }
        end.Append("Title: ").Append(title).Append("\n\nThe notes, between the lines of ~~~~:\n~~~~\n").Append(notes).Append("\n~~~~\n\nRequest: ").Append(request.Trim());
        // What the recording says about it, as much as there's room for: something to add is written from it.
        if (sources.Count > 0) top.Append("From the recording and its files:\n\n");
        foreach (string s in sources)
        {
            if (top.Length + end.Length + s.Length + 2 > room) break;
            top.Append(s).Append("\n\n");
        }
        return top.Append(end).ToString();
    }

    /// <summary>The notes with every edit made, or why one couldn't be.</summary>
    public static (string Notes, string Problem) Apply(string notes, JsonArray edits)
    {
        string now = notes;
        foreach (var edit in edits)
        {
            string find = (Py.AsString(edit?["find"]) ?? "").ReplaceLineEndings("\n");
            string replace = MathText.RepairJsonEscapes(Py.AsString(edit?["replace"]) ?? "").ReplaceLineEndings("\n");
            if (find.Trim().Length == 0)
            {
                if (replace.Trim().Length > 0) now = now.TrimEnd() + "\n\n" + replace.Trim('\n');
                continue;
            }
            if (!now.Contains(find, StringComparison.Ordinal)) find = MathText.RepairJsonEscapes(find);
            int at = now.IndexOf(find, StringComparison.Ordinal);
            if (at < 0) return (notes, $"the notes don't have \"{Py.Head(find, 200)}\" in them, word for word.");
            bool all = edit?["all"] is JsonValue v && v.TryGetValue(out bool every) && every;
            if (all) now = now.Replace(find, replace, StringComparison.Ordinal);
            else if (now.IndexOf(find, at + 1, StringComparison.Ordinal) >= 0)
                return (notes, $"\"{Py.Head(find, 200)}\" is in the notes more than once: copy more of the text round it, or set all to true.");
            else now = now[..at] + replace + now[(at + find.Length)..];
        }
        return now.Trim().Length == 0 ? (notes, "it would leave the notes empty.") : (now, "");
    }
}
