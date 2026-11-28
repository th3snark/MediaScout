using System.ComponentModel;

namespace MediaScout.Enums
{
    public enum TVShowPosterType
    {
        [Description("poster")]
        Poster,

        [Description("fanart")]
        Backdrop,

        [Description("series")]
        Banner,

        [Description("season")]
        SeasonPoster,

        [Description("fanart")]
        SeasonBackdrop,

        [Description("season")]
        SeasonBanner,
    }
}
