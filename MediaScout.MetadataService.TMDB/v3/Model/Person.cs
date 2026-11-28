using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Person
    {
        public int Id { get; set; }
        public string? CreditId { get; set; }
        public string? Name { get; set; }
        public int? Gender { get; set; }
        public string? ProfilePath { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Person)}: {Id}, {Name}"; }
        }
    }
}
