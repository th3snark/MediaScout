namespace MediaScout.Services
{
    public class SearchResultsDecision
    {
        public DecisionType Decision = DecisionType.Continue;
        public object[]? Results = null;
        public string? SearchTerm = null;
        public string? SearchYear = null;
        public string? SearchIdOrSlug = null;
        public bool SelectedHasMultipleTitles = false;
        public string? SelectedID = null;
        public string? SelectedName = null;
    }
}
