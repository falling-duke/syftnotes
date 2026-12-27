using CommunityToolkit.Mvvm.Messaging;
using StudyStash.App.Platform;
using StudyStash.App.Services.Kit;

namespace StudyStash.App.Services;

public enum CallChange
{
    None,
    /// <summary>A call has gone on long enough to ask about taking notes.</summary>
    Ask,
    /// <summary>The call asked about is over.</summary>
    Ended,
}

/// <summary>
/// When a call is worth asking about, from what holds the microphone every few seconds. A call app has to hold it for
/// <see cref="AskAfter"/> (a browser, which could be anything, for <see cref="BrowserAskAfter"/>) before it's asked
/// about, so a microphone test or a voice message doesn't set it off. Each call is asked about once, never while Syft
/// Notes records, and it's over once its app has let go of the microphone, and plays nothing, for
/// <see cref="EndedAfter"/> (from the first look that missed it, as looks can come late): muting, new headphones or a
/// breakout room isn't the end of it.
/// </summary>
public sealed class CallRules
{
    public static readonly TimeSpan AskAfter = TimeSpan.FromSeconds(15), BrowserAskAfter = TimeSpan.FromMinutes(1), EndedAfter = TimeSpan.FromSeconds(20);

    DateTimeOffset since;
    DateTimeOffset? missed;
    bool asked;

    /// <summary>The call on now (counted from when its app took the microphone), or null.</summary>
    public MicUser? Call { get; private set; }

    /// <summary>The call on now, once it has gone on long enough to be one (and not a microphone test); else null.</summary>
    public MicUser? Sure => asked ? Call : null;

    /// <summary>What <paramref name="holding"/> the microphone at <paramref name="now"/> means. <paramref name="quiet"/>:
    /// Syft Notes is recording (or isn't to ask), so a call that would be asked about now never is. <paramref name="playing"/>:
    /// the apps playing sound, which keeps a call that's muted going but never starts one.</summary>
    public CallChange See(IReadOnlyList<MicUser> holding, bool quiet, DateTimeOffset now, IReadOnlyList<MicUser>? playing = null)
    {
        if (Call is { } call)
        {
            // A browser could be playing anything (a video, once the call is over), so its sound doesn't count.
            if (holding.Contains(call) || asked && !call.Browser && playing?.Contains(call) == true) missed = null;
            // Let go before it was asked about: it starts again from nothing if it comes back.
            else if (!asked) Call = null;
            else if (now - (missed ??= now) >= EndedAfter)
            {
                Call = null;
                return CallChange.Ended;
            }
        }
        // A call app before a browser, also when the browser had the microphone first (a tab that was never a call).
        if (holding.Count > 0 && (Call is null || Call.Value.Browser && holding.Any(u => !u.Browser)))
        {
            Call = holding.OrderBy(u => u.Browser).First();
            since = now;
            missed = null;
            // Back on while its recording still runs (it was away a little too long): it's the same call, and its end counts.
            asked = quiet;
        }
        if (Call is not { } on || asked || now - since < (on.Browser ? BrowserAskAfter : AskAfter)) return CallChange.None;
        asked = true;
        return quiet ? CallChange.None : CallChange.Ask;
    }
}

/// <summary>
/// Notices a call on this computer (Zoom, Teams, Webex, Discord, or a browser holding the microphone), looking every
/// <see cref="Every"/> through <see cref="CallApps"/>, and says so on the app's messenger (<see cref="CallStarted"/>,
/// <see cref="CallEnded"/>) as <see cref="CallRules"/> decide. Whether Syft Notes is recording is the recorder's to say,
/// read at each look.
/// </summary>
public sealed class CallWatch(AppHost host, IMessenger messages, TimeProvider clock, AppStart start) : IDisposable
{
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(4);

    readonly CallRules rules = new();
    Poller? poll;
    string? trouble;

    /// <summary>The call on now, or null.</summary>
    public MicUser? Call => rules.Call;

    /// <summary>The call on now, once it's surely one (<see cref="CallRules.Sure"/>), or null.</summary>
    public MicUser? Sure => Asks ? rules.Sure : null;

    /// <summary>Starts looking (once; never where the computer can't tell, or in a self-test).</summary>
    public void Start()
    {
        if (poll is not null || !CallApps.Supported || Desktop.SystemChangesOff) return;
        host.OnACall = () => Sure is not null;
        poll = Poll.Every(Every, async _ =>
        {
            if (!Asks) return;
            try
            {
                var (holding, playing) = await Task.Run(() => (CallApps.Holding(), CallApps.Playing()));
                Look(holding, playing);
                trouble = null;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // One look that fails isn't the end of looking. Logged once, not every 4 seconds.
                if (trouble != e.Message) start.Log($"[calls] couldn't look for a call: {e}");
                trouble = e.Message;
            }
        }, clock: clock);
    }

    /// <summary>Settings → Recording's switch is on, on a computer that records and is set up: nothing is read otherwise.</summary>
    bool Asks => host.Settings is { AskAtCalls: true, SetupDone: true, Role: not AppRole.Library };

    void Look(IReadOnlyList<MicUser> holding, IReadOnlyList<MicUser> playing)
    {
        var call = rules.Call;
        switch (rules.See(holding, quiet: host.Recorder.Current is not null, clock.GetUtcNow(), playing))
        {
            case CallChange.Ask when rules.Call is { } on:
                start.Log($"[calls] a call in {on.App}: asking to take notes");
                messages.Send(new CallStarted(on));
                break;
            case CallChange.Ended when call is { } was:
                start.Log($"[calls] the call in {was.App} ended");
                messages.Send(new CallEnded(was));
                break;
        }
    }

    public void Dispose() => poll?.Dispose();
}
