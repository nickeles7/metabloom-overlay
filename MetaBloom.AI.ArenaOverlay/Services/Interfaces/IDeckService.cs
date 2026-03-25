using System;
using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for managing deck state and tracking
    /// </summary>
    public interface IDeckService
    {
        /// <summary>
        /// Gets a snapshot of the current deck
        /// </summary>
        /// <returns>Current deck snapshot</returns>
        DeckSnapshot GetCurrentDeck();

        /// <summary>
        /// Adds a card to the current deck
        /// </summary>
        /// <param name="cardName">Name of the card to add</param>
        void AddCardToDeck(string cardName);

        /// <summary>
        /// Removes a card from the deck (for undo scenarios)
        /// </summary>
        /// <param name="cardName">Name of the card to remove</param>
        /// <returns>True if card was removed, false if not found</returns>
        bool RemoveCardFromDeck(string cardName);

        /// <summary>
        /// Sets the deck from a list of cards (for hydration)
        /// </summary>
        /// <param name="cards">List of card names</param>
        /// <param name="heroClass">Hero class for the deck</param>
        void SetDeck(List<string> cards, string heroClass);

        /// <summary>
        /// Clears the deck for a new draft
        /// </summary>
        void ClearDeck();

        /// <summary>
        /// Gets the mana curve of the current deck
        /// </summary>
        /// <returns>Dictionary where key is mana cost and value is count</returns>
        Dictionary<int, int> GetManaCurve();

        /// <summary>
        /// Gets deck statistics
        /// </summary>
        /// <returns>Deck statistics</returns>
        DeckStatistics GetDeckStatistics();
    }

    /// <summary>
    /// Represents deck statistics
    /// </summary>
    public class DeckStatistics
    {
        public int TotalCards { get; set; }
        public double AverageManaCost { get; set; }
        public int MinionsCount { get; set; }
        public int SpellsCount { get; set; }
        public int WeaponsCount { get; set; }
        public Dictionary<string, int> RarityCounts { get; set; }
        public DateTime CalculatedAt { get; set; }

        public DeckStatistics()
        {
            RarityCounts = new Dictionary<string, int>();
            CalculatedAt = DateTime.Now;
        }
    }
}