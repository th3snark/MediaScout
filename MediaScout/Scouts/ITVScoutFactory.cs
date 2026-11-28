namespace MediaScout.Scouts
{
    public interface ITVScoutFactory
    {
        TVScout Create(MediaScoutMessage.Message message);
    }
}
