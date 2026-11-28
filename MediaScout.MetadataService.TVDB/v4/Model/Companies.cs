using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    public class Companies
    {
        public IEnumerable<Company>? Studio { get; set; }
        public IEnumerable<Company>? Network { get; set; }
        public IEnumerable<Company>? Production { get; set; }
        public IEnumerable<Company>? Distributor { get; set; }

        [JsonPropertyName("special_effects")]
        public IEnumerable<Company>? SpecialEffects { get; set; }
    }
}
