using System;
using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for managing and retrieving card scores with optional replay support
    /// </summary>
    public interface IScoresService
    {
        /// <summary>
        /// Gets the latest scores for the given card options
        /// </summary>
        /// <param name="options">The current card options</param>
        /// <returns>Scores if available, null otherwise</returns>
        Scores GetLatestScoresFor(CurrentOptions options);

        /// <summary>
        /// Tries to get the last calculated scores
        /// </summary>
        /// <param name="scores">The last scores if available</param>
        /// <returns>True if scores are available, false otherwise</returns>
        bool TryGetLastScores(out Scores scores);

        /// <summary>
        /// Computes a hash for the given options to validate reuse
        /// </summary>
        /// <param name="options">The card options to hash</param>
        /// <returns>Hash string for the options</returns>
        string ComputeOptionsHash(CurrentOptions options);

        /// <summary>
        /// Computes a hash from card names
        /// </summary>
        /// <param name="cardNames">List of card names</param>
        /// <returns>Hash string for the card names</returns>
        string ComputeOptionsHash(List<string> cardNames);

        /// <summary>
        /// Stores scores for the given options
        /// </summary>
        /// <param name="options">The card options</param>
        /// <param name="scores">The calculated scores</param>
        void StoreScores(CurrentOptions options, Scores scores);

        /// <summary>
        /// Stores scores with a hash key
        /// </summary>
        /// <param name="optionsHash">The options hash</param>
        /// <param name="scores">The calculated scores</param>
        void StoreScores(string optionsHash, Scores scores);

        /// <summary>
        /// Clears all stored scores
        /// </summary>
        void ClearScores();

        /// <summary>
        /// Gets scores by hash if available
        /// </summary>
        /// <param name="optionsHash">The options hash</param>
        /// <returns>Scores if found, null otherwise</returns>
        Scores GetScoresByHash(string optionsHash);

        /// <summary>
        /// Checks if scores exist for the given hash
        /// </summary>
        /// <param name="optionsHash">The options hash</param>
        /// <returns>True if scores exist, false otherwise</returns>
        bool HasScoresForHash(string optionsHash);
    }

    /// <summary>
    /// Represents calculated scores for card options
    /// </summary>
    public class Scores
    {
        public Dictionary<string, double> CardScores { get; set; }
        public string RecommendedCard { get; set; }
        public int RecommendedIndex { get; set; }
        public string OptionsHash { get; set; }
        public List<object> EnhancedCardData { get; set; }
        public string PickPhase { get; set; }
        public object DeckAnalysis { get; set; }
        public DateTime CalculatedAt { get; set; }

        public Scores()
        {
            CardScores = new Dictionary<string, double>();
            EnhancedCardData = new List<object>();
            CalculatedAt = DateTime.Now;
        }
    }
}