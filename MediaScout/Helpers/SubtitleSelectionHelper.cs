using System;
using System.Collections.Generic;
using System.Linq;
using MediaScout.Enums;
using MediaScout.MetadataService.OpenSubtitles.Model;

namespace MediaScout.Helpers
{
    // Pure ranking/filtering over OpenSubtitles search results - used by the opt-in auto-download path
    // in MovieScout/TVScout to pick one subtitle per (language, variant) pair without prompting, since
    // neither Scout has any UI to show a picker with (see AutoSelectSubtitle). Mirrors the "Result-
    // quality filtering" preference from the External Subtitle Download Support plan.
    public static class SubtitleSelectionHelper
    {
        public static Subtitle? SelectBestMatch(IEnumerable<Subtitle> candidates, SubtitleVariant variant, bool excludeMachineTranslated, double? localFrameRate = null)
        {
            IEnumerable<Subtitle> filtered = candidates.Where(s => s.Attributes?.Files is { Count: > 0 });

            if (excludeMachineTranslated)
            {
                // Treated as one combined "not human-authored" quality signal rather than two separate
                // settings - both are the same kind of concern for a user deciding whether to trust a
                // result.
                filtered = filtered.Where(s => !s.Attributes!.MachineTranslated && !s.Attributes!.AiTranslated);
            }

            // ForeignPartsOnly/HearingImpaired mark which flavor of the language a result actually is -
            // picking the "Full" variant from a forced-only or SDH-flagged result would silently hand
            // back the wrong kind of subtitle.
            filtered = variant switch
            {
                SubtitleVariant.Forced => filtered.Where(s => s.Attributes!.ForeignPartsOnly),
                SubtitleVariant.Sdh => filtered.Where(s => s.Attributes!.HearingImpaired),
                _ => filtered.Where(s => !s.Attributes!.ForeignPartsOnly && !s.Attributes!.HearingImpaired),
            };

            return filtered
               // A moviehash match is a guarantee of frame-accurate sync with this exact file, not a
               // heuristic - it always outranks the trust/quality signals below.
               .OrderByDescending(s => s.Attributes!.MovieHashMatch)
               .ThenByDescending(s => s.Attributes!.FromTrusted)
               .ThenByDescending(s => s.Attributes!.Hd)
               .ThenByDescending(s => IsFpsClose(s.Attributes!.Fps, localFrameRate))
               .ThenByDescending(s => s.Attributes!.DownloadCount)
               .FirstOrDefault();
        }

        // Turns a chosen result's own flags back into a SubtitleVariant for filename-building - needed
        // by the manual "Change Subtitle..." command, which (unlike the automatic path) doesn't already
        // know which variant it searched for since the user picks freely across all of them.
        public static SubtitleVariant DeriveVariant(SubtitleAttributes? attributes) =>
           attributes?.HearingImpaired == true ? SubtitleVariant.Sdh :
           attributes?.ForeignPartsOnly == true ? SubtitleVariant.Forced :
           SubtitleVariant.Full;

        // A subtitle authored for a different frame rate than the local file drifts out of sync over
        // the runtime even when the opening line lines up - only relevant as a tiebreak once no
        // candidate has a moviehash match. Either value being unknown (null/zero) is treated as
        // "don't penalize" rather than "not close", since most search results never carry an fps at
        // all.
        private static bool IsFpsClose(double? candidateFps, double? localFrameRate)
        {
            if (candidateFps is null or <= 0 || localFrameRate is null or <= 0) return true;

            return Math.Abs(candidateFps.Value - localFrameRate.Value) < 0.05;
        }
    }
}
