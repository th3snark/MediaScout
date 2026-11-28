namespace MediaScout
{
    /// <summary>What the user chose in a Change Poster / Backdrop / Banner dialog.</summary>
    public enum ImageWindowDecisionbType
    {
        PosterSelected,
        DownloadAll,
        LocalPosterSelected,
        Cancel,
    }

    /// <summary>What the user chose when asked to help find a match for a title.</summary>
    public enum DecisionType
    {
        Continue,
        Cancel,
        Skip,
        SearchAgain,
    }
}
