using System.Collections.Generic;

namespace MediaScout.Helpers
{
    /// <summary>What one command-line argument asks MediaScout to do.</summary>
    public enum StartupAction
    {
        Maximize,
        ShowMovies,
        ShowTVSeries,
        /// <summary>"/Tab:" followed by a tab that does not exist.</summary>
        ShowUnknownTab,
        Pause,
        Cancel,
        CancelAll,
        /// <summary>Not a switch MediaScout knows.</summary>
        Unrecognised,
    }

    /// <summary>Reads the switches MediaScout is started with, or that a second copy hands to the running one.</summary>
    public static class CommandLine
    {
        /// <summary>One action per argument, in the order given.</summary>
        public static IEnumerable<StartupAction> Parse(IEnumerable<string> args)
        {
            foreach (string arg in args)
            {
                // Switches without a value (/Maximized, /Pause) carry no colon, so the whole argument is the switch.
                int colon = arg.LastIndexOf(':');
                string switchName = colon < 0 ? arg : arg[..colon];
                string value = colon < 0 ? string.Empty : arg[(colon + 1)..];

                yield return switchName switch
                {
                    "/Maximized" => StartupAction.Maximize,
                    "/Tab" => value switch
                    {
                        "Movies" => StartupAction.ShowMovies,
                        "TVSeries" => StartupAction.ShowTVSeries,
                        _ => StartupAction.ShowUnknownTab,
                    },
                    "/Pause" => StartupAction.Pause,
                    "/Cancel" => StartupAction.Cancel,
                    "/CancelAll" => StartupAction.CancelAll,
                    _ => StartupAction.Unrecognised,
                };
            }
        }
    }
}
