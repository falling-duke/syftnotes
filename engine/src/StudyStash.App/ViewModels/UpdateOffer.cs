using CommunityToolkit.Mvvm.ComponentModel;
using StudyStash.App.Services;
using StudyStash.App.ViewModels.Kit;

namespace StudyStash.App.ViewModels;

/// <summary>A new version this copy can install, and how far it is. <paramref name="Move"/>: only the last step of an
/// update, at the version the student has.</summary>
public sealed record NewVersion(string Version, bool Move, UpdateStage Stage)
{
    /// <summary>What <paramref name="updates"/> has found, or null while there's nothing newer.</summary>
    public static NewVersion? From(AppUpdates updates) =>
        updates.Found is { } release ? new(string.Join('.', release.Version), updates.FoundIsMove, updates.Stage) : null;
}

/// <summary>
/// The new version, wherever it's offered: the card at the foot of the sidebar, and the menu bar's row. There's nothing
/// to see until one is out, and nothing installs until <see cref="Press"/>.
/// </summary>
public sealed partial class UpdateOffer : ObservableObject
{
    /// <param name="install">Installs it: what happened, as <see cref="AppUpdates.NowAsync"/> says.</param>
    public UpdateOffer(Func<Task<string>>? install = null)
    {
        Press = new AsyncAction(async _ =>
            install is not null && await install() is AppUpdates.CheckFailed
                ? Outcome.Failed(new Failure(FailureKind.Offline, NoticeWords.UpdateNowLine(AppUpdates.CheckFailed)))
                : Outcome.Done);
        Press.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Text));
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOut), nameof(CanPress), nameof(Title), nameof(Text), nameof(Action), nameof(Row))]
    public partial NewVersion? Found { get; set; }

    public bool IsOut => Found is not null;
    /// <summary>Not pressed yet, or it didn't install: the button is there.</summary>
    public bool CanPress => Found?.Stage == UpdateStage.Offered;
    public AsyncAction Press { get; }

    public string Title => Words.Title;
    /// <summary>What pressing it does, or why the last press didn't work.</summary>
    public string Text => Press.Say ?? Words.Text;
    /// <summary>The card's button.</summary>
    public string Action => Words.Action;
    /// <summary>The menu bar's row.</summary>
    public string Row => Found is { Move: false } found ? $"Update to {found.Version}" : "Finish updating";

    (string Title, string Text, string Action) Words
    {
        get
        {
            if (Found is not { } found) return ("", "", "");
            if (CanPress) return found.Move ? NoticeWords.MoveReady() : NoticeWords.UpdateReady(found.Version);
            var (title, text) = found.Stage == UpdateStage.Waiting ? NoticeWords.UpdateWaits(found.Version) : NoticeWords.Updating(found.Version);
            return (title, text, "");
        }
    }
}
