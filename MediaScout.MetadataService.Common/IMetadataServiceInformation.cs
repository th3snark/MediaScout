namespace MediaScout.MetadataService.Common
{
    public interface IMetadataServiceInformation
    {
        string Name { get; }
        string Url { get; }
        string Version { get; }
    }
}
