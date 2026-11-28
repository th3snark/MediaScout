namespace MediaScout.Scouts
{
    public interface IMovieScoutFactory
    {
        MovieScout Create(MediaScoutMessage.Message message);
    }
}
