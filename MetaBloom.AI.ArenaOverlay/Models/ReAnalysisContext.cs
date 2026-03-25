using System.Collections.Generic;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    /// <summary>
    /// Context data for requesting a re-analysis of current card options
    /// </summary>
    public class ReAnalysisContext
    {
        /// <summary>
        /// The original enhanced payload with scores
        /// </summary>
        public EnhancedCardPayload OriginalPayload { get; set; }
        
        /// <summary>
        /// The card name that was originally recommended
        /// </summary>
        public string OriginalRecommendation { get; set; }
        
        /// <summary>
        /// The index of the originally recommended card (0-2)
        /// </summary>
        public int OriginalRecommendedIndex { get; set; }
        
        /// <summary>
        /// The original Claude response text
        /// </summary>
        public string OriginalResponse { get; set; }
        
        /// <summary>
        /// Current scores from Python scorer
        /// </summary>
        public Dictionary<string, double> CurrentScores { get; set; }
        
        /// <summary>
        /// Whether this is the first re-analysis for this pick
        /// </summary>
        public bool IsFirstReAnalysis { get; set; } = true;
        
        /// <summary>
        /// Any additional context or user preferences
        /// </summary>
        public Dictionary<string, object> AdditionalContext { get; set; }
    }
}