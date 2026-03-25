namespace MetaBloom.AI.ArenaOverlay.Models
{
    /// <summary>
    /// Metadata for a card including win rates and other statistics
    /// </summary>
    public class CardMetadata
    {
        public string CardName { get; set; }
        public string DeckWinrate { get; set; }  // Format: "59.2%"
        public string PlayedWinrate { get; set; } // Format: "57.1%"
        public int ManaCost { get; set; }
        public string Rarity { get; set; }
        
        // For future expansion
        public string CardClass { get; set; }
        public string CardType { get; set; }
        
        public CardMetadata()
        {
            DeckWinrate = "N/A";
            PlayedWinrate = "N/A";
        }
    }
}