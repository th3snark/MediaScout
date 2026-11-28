using System.IO;

namespace MediaScout.Models.XML
{
    public class PosterXML
    {
        #region Properties

        public string? PosterUri { get; set; }

        public string? FileName
        {
            get { return Path.GetFileName(PosterUri); }
        }

        public string? ThumbUri { get; set; }

        public string? Resolution { get; set; }

        public string? Language { get; set; }

        public double Score { get; set; }

        public bool IncludesText { get; set; }

        #endregion
    }
}
