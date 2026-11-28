namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    // GET /infos/user response data - account level and download quota.
    public class UserInfo
    {
        public int AllowedTranslations { get; set; }
        public int AllowedDownloads { get; set; }
        public string? Level { get; set; }
        public long UserId { get; set; }
        public bool ExtInstalled { get; set; }
        public bool Vip { get; set; }
        public int DownloadsCount { get; set; }
        public int RemainingDownloads { get; set; }
    }
}
