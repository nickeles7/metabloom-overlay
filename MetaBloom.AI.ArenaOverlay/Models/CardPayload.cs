using System;
using System.Collections.Generic;
using System.Linq;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    public class CardPayload
    {
        public List<string> CardNames { get; set; } = new List<string>();
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string DeckClass { get; set; } = "";
        public int PickNumber { get; set; }
        public List<string> CurrentDeck { get; set; } = new List<string>();
        public Dictionary<int, int> ManaCurve { get; set; } = new Dictionary<int, int>();
        
        // For deduplication
        public string GetHash() => 
            $"{DeckClass}_{PickNumber}_{string.Join(",", CardNames.OrderBy(x => x))}";
    }
}
