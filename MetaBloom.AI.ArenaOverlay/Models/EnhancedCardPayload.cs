using System;
using System.Collections.Generic;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    /// <summary>
    /// Enhanced payload that includes both original card data and score results.
    /// Used for AI service calls to provide full context without tight coupling.
    /// </summary>
    public class EnhancedCardPayload : CardPayload
    {
        // Score-related data (from ScoreResult)
        public Dictionary<string, double> Scores { get; set; } = new Dictionary<string, double>();
        public string RecommendedCard { get; set; }
        public int RecommendedIndex { get; set; }
        
        // NEW: Enhanced data from Python scorer
        public List<object> EnhancedCards { get; set; }
        public string PickPhase { get; set; }
        public object DeckAnalysis { get; set; }
        public Dictionary<string, object> DebugInfo { get; set; }  // Scoring math breakdown
        
        // Optional metadata for AI context
        public Dictionary<string, object> Metadata { get; set; } = new Dictionary<string, object>();
        
        // Information matrices for structured reasoning
        public Dictionary<string, object> InformationMatrices { get; set; } = new Dictionary<string, object>();
        
        /// <summary>
        /// Creates an EnhancedCardPayload from a base CardPayload
        /// </summary>
        public static EnhancedCardPayload FromCardPayload(CardPayload payload)
        {
            return new EnhancedCardPayload
            {
                CardNames = payload.CardNames,
                Timestamp = payload.Timestamp,
                DeckClass = payload.DeckClass,
                PickNumber = payload.PickNumber,
                CurrentDeck = payload.CurrentDeck,
                ManaCurve = payload.ManaCurve
            };
        }
    }
}