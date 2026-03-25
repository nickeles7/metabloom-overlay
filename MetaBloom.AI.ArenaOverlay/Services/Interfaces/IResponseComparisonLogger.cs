using System;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for logging and comparing initial vs re-analysis responses
    /// </summary>
    public interface IResponseComparisonLogger
    {
        /// <summary>
        /// Log an initial Claude response for a turn
        /// </summary>
        void LogInitialResponse(int pickNumber, string heroClass, string[] cardNames, 
            string recommendation, string response, double[] scores);
        
        /// <summary>
        /// Log a re-analysis response for the current turn
        /// </summary>
        void LogReAnalysisResponse(int pickNumber, string heroClass, string[] cardNames,
            string originalRecommendation, string newRecommendation, string response);
        
        /// <summary>
        /// Mark the end of a turn
        /// </summary>
        void EndTurn(int pickNumber);
        
        /// <summary>
        /// Mark the start of a new draft
        /// </summary>
        void StartNewDraft(string heroClass);
        
        /// <summary>
        /// Flush any pending logs
        /// </summary>
        void Flush();
    }
}