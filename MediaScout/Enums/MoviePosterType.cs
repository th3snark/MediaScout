using System.ComponentModel;

namespace MediaScout.Enums
{
    public enum MoviePosterType
    {
        [Description("poster")]
        Poster,

        [Description("backdrop")]
        Backdrop,

        [Description("poster")]
        FilePoster,

        [Description("backdrop")]
        FileBackdrop,
    }
}
