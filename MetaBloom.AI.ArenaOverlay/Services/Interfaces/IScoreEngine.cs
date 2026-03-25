using System.Collections.Generic;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Interface for card scoring engines (Python subprocess, C# implementation, etc.)
    /// </summary>
    public interface IScoreEngine
    {
        /// <summary>
        /// Calculate scores for the given card options
        /// </summary>
        /// <param name="cardOptions">The 3 card choices</param>
        /// <param name="context">Current draft context (deck, class, pick number)</param>
        /// <returns>Dictionary of card name to score</returns>
        Task<ScoreResult> CalculateScoresAsync(List<string> cardOptions, DraftContext context);
    }

    /// <summary>
    /// Result from score calculation
    /// </summary>
    public class ScoreResult
    {
        public Dictionary<string, double> Scores { get; set; }
        public string RecommendedCard { get; set; }
        public int RecommendedIndex { get; set; }
        public string EngineVersion { get; set; }
        public long CalculationTimeMs { get; set; }
        
        // NEW: Enhanced data from Python scorer
        public List<object> EnhancedCards { get; set; }  // Using object to avoid circular dependency
        public List<object> DeckMetadata { get; set; }  // Metadata for all cards in current deck
        public string PickPhase { get; set; }
        public object DeckAnalysis { get; set; }  // Using object to avoid circular dependency
        public Dictionary<string, object> DebugInfo { get; set; }  // Scoring math breakdown

        public ScoreResult()
        {
            Scores = new Dictionary<string, double>();
            DebugInfo = new Dictionary<string, object>();
        }
    }

    /// <summary>
    /// Context for the current draft state
    /// </summary>
    public class DraftContext
    {
        public string HeroClass { get; set; }
        public int PickNumber { get; set; }
        public List<string> CurrentDeck { get; set; }
        public Dictionary<int, int> ManaCurve { get; set; }
        public string DraftMode { get; set; } // ARENA_DRAFT, ARENA_DRAFT_UNDERGROUND, etc.

        public DraftContext()
        {
            CurrentDeck = new List<string>();
            ManaCurve = new Dictionary<int, int>();
        }
    }
}