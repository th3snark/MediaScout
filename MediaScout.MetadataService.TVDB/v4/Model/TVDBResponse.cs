namespace MediaScout.MetadataService.TVDB.v4.Model
{
    public class TVDBResponse<TData>
    {
        public string? Status { get; set; }
        public TData? Data { get; set; }
        public Links? Links { get; set; }
    }
}
