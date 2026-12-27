using StudyStash.App.Platform;
using StudyStash.App.Services;

namespace StudyStash.App.Tests;

/// <summary>When a call is asked about, and when it's over (<see cref="CallRules"/>), fed what holds the microphone every
/// 4 seconds, as <see cref="CallWatch"/> does.</summary>
public class CallRulesTests
{
    static readonly DateTimeOffset T0 = new(2026, 11, 9, 10, 0, 0, TimeSpan.Zero);
    static readonly MicUser Zoom = new("Zoom", false), Discord = new("Discord", false), Chrome = new("Chrome", true);

    /// <summary>Feeds the same reading every 4 seconds from <paramref name="from"/> to before <paramref name="to"/>, and
    /// says when each change came.</summary>
    static List<(double At, CallChange Change)> Feed(CallRules rules, double from, double to, MicUser[] holding, bool recording = false, MicUser[]? playing = null)
    {
        var seen = new List<(double, CallChange)>();
        for (double t = from; t < to; t += 4)
            if (rules.See(holding, recording, T0.AddSeconds(t), playing) is var c and not CallChange.None) seen.Add((t, c));
        return seen;
    }

    [Fact]
    public void A_call_is_asked_about_once_after_15_seconds_and_ends_20_seconds_after_it_lets_go()
    {
        var rules = new CallRules();
        // Zoom's microphone test: 8 seconds, then let go. Nothing, and the call that follows counts from its own start.
        Assert.Empty(Feed(rules, 0, 8, [Zoom]));
        Assert.Empty(Feed(rules, 8, 12, []));
        Assert.Equal([(28d, CallChange.Ask)], Feed(rules, 12, 40, [Zoom]));
        // Muted, or a breakout room: let go for 12 seconds and back. Still the same call: not asked again, not ended.
        Assert.Empty(Feed(rules, 40, 52, []));
        Assert.Empty(Feed(rules, 52, 200, [Zoom]));
        Assert.Equal(Zoom, rules.Call);
        // Hung up: over once it has let go for 20 seconds.
        Assert.Equal([(220d, CallChange.Ended)], Feed(rules, 200, 240, []));
        Assert.Null(rules.Call);
    }

    [Fact]
    public void A_browser_waits_a_minute_and_nothing_is_asked_while_recording()
    {
        var rules = new CallRules();
        Assert.Equal([(60d, CallChange.Ask)], Feed(rules, 0, 64, [Chrome]));
        Assert.Equal([(84d, CallChange.Ended)], Feed(rules, 64, 88, []));
        // A call that starts while Syft Notes records isn't asked about, even once the recording stops.
        Assert.Empty(Feed(rules, 100, 120, [Zoom], recording: true));
        Assert.Empty(Feed(rules, 120, 300, [Zoom]));
    }

    [Fact]
    public void Muted_with_the_others_still_talking_the_call_goes_on_and_one_that_comes_back_can_end_again()
    {
        var rules = new CallRules();
        // Sound alone (music, a video) never starts one.
        Assert.Empty(Feed(rules, 0, 60, [], playing: [Discord]));
        Assert.Equal([(76d, CallChange.Ask)], Feed(rules, 60, 80, [Discord]));
        // Muted for minutes: Discord lets go of the microphone but still plays everyone else.
        Assert.Empty(Feed(rules, 80, 400, [], recording: true, playing: [Discord]));
        Assert.Equal(Discord, rules.Sure);
        // Dropped off long enough to count as over, then back in: not asked about again, and its end is said again.
        Assert.Equal([(420d, CallChange.Ended)], Feed(rules, 400, 440, [], recording: true));
        Assert.Empty(Feed(rules, 440, 500, [Discord], recording: true));
        Assert.Equal([(520d, CallChange.Ended)], Feed(rules, 500, 540, [], recording: true));
        // A browser's sound could be anything, so it doesn't keep its call going.
        Assert.Equal([(660d, CallChange.Ask)], Feed(rules, 600, 664, [Chrome]));
        Assert.Equal([(684d, CallChange.Ended)], Feed(rules, 664, 700, [], playing: [Chrome]));
    }

    [Fact]
    public void A_call_app_takes_over_from_a_browser_and_one_late_look_doesnt_end_a_call()
    {
        var rules = new CallRules();
        // A tab had the microphone first, and Not now was said to it: the Zoom call that follows is still asked about.
        Assert.Equal([(60d, CallChange.Ask)], Feed(rules, 0, 100, [Chrome]));
        Assert.Equal([(116d, CallChange.Ask)], Feed(rules, 100, 140, [Chrome, Zoom]));
        // The tab closing isn't the end of it.
        Assert.Empty(Feed(rules, 140, 200, [Zoom]));
        Assert.Equal(Zoom, rules.Call);
        // The computer slept for five minutes, and the first look after it misses Zoom: still the same call.
        Assert.Empty(Feed(rules, 500, 504, []));
        Assert.Empty(Feed(rules, 504, 600, [Zoom]));
        Assert.Equal(Zoom, rules.Call);
    }
}
