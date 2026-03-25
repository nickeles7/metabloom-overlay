using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for tracking deck coverage across different card categories
    /// </summary>
    public interface ICoverageService
    {
        /// <summary>
        /// Updates coverage tracking with a newly picked card
        /// </summary>
        void AddCard(string cardName, string heroClass);

        /// <summary>
        /// Removes a card from coverage tracking (for undo scenarios)
        /// </summary>
        void RemoveCard(string cardName, string heroClass);

        /// <summary>
        /// Gets current coverage data for display
        /// </summary>
        Dictionary<string, CoverageCategory> GetCoverage(string heroClass);

        /// <summary>
        /// Clears all coverage data for a new draft
        /// </summary>
        void ClearCoverage();

        /// <summary>
        /// Loads bucket mappings from all_cards.json
        /// </summary>
        void LoadCardBuckets();
        
        /// <summary>
        /// Gets the mana cost for a specific card
        /// </summary>
        int GetCardManaCost(string cardName);
        
        /// <summary>
        /// Gets card rarity for color coding
        /// </summary>
        string GetCardRarity(string cardName);
        
        /// <summary>
        /// Updates cached card metadata from enhanced card data
        /// </summary>
        void UpdateCardMetadata(string cardName, int manaCost, string rarity);
        
        /// <summary>
        /// Updates card bucket mappings from Lambda coverage data
        /// </summary>
        void UpdateCardBuckets(string cardName, List<string> buckets);
        
        /// <summary>
        /// Initializes coverage structure for a hero class if not exists
        /// </summary>
        void EnsureCoverageStructure(string heroClass);
    }

    /// <summary>
    /// Represents a coverage category with its cards
    /// </summary>
    public class CoverageCategory
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public List<CoverageCard> Cards { get; set; } = new List<CoverageCard>();
        public int Count => Cards.Count;
        public CoverageStatus Status { get; set; }
        public int Priority { get; set; } // For sorting
    }

    /// <summary>
    /// Represents a card in a coverage category
    /// </summary>
    public class CoverageCard
    {
        public string Name { get; set; }
        public int Mana { get; set; }
        public int Quantity { get; set; } = 1;
    }

    /// <summary>
    /// Coverage status for visual indicators
    /// </summary>
    public enum CoverageStatus
    {
        Empty,      // 0 cards - Red
        Weak,       // 1-2 cards - Yellow
        Good,       // 3-4 cards - Green
        Strong      // 5+ cards - Blue
    }
}