using MediaScout.GUITypes;
using MediaScout.Models;

namespace MediaScout.Messages
{
    // Published by TVShowListViewModel/MovieListViewModel's Strip commands so they can reach
    // MainWindow-owned concerns (the transcript, the AvalonDock transcript pane, the change-
    // notification events every other still-unmigrated region subscribes to) without holding a
    // MainWindow reference. MainWindow's handlers for these simply replay the exact same calls
    // Strip made directly before this move - see the Strip migration phase plan history.
    public sealed record TranscriptLineMessage(string Text, MediaScoutMessage.MessageType Type, TranscriptContext? Context = null);

    public sealed record ActivateTranscriptPanelMessage;

    public sealed record TVShowChangedMessage(TVShow TVShow, bool IsRemoved);

    public sealed record SeasonChangedMessage(Season Season, bool IsRemoved);

    public sealed record EpisodeChangedMessage(Episode Episode, bool IsRemoved);

    public sealed record MovieChangedMessage(Movie Movie, bool IsRemoved);

    public sealed record MovieFileChangedMessage(MovieFile MovieFile, bool IsRemoved);

    public sealed record ActorThumbChangedMessage(Person Person);
}
