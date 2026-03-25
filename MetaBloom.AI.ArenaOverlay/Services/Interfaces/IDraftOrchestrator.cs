using System;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Orchestrates the draft process, coordinating between score calculation and AI recommendations
    /// </summary>
    public interface IDraftOrchestrator : IDisposable
    {
        /// <summary>
        /// Process a new draft turn when cards are detected
        /// </summary>
        Task ProcessTurnAsync(CardPayload cards);

        /// <summary>
        /// Get the current draft context
        /// </summary>
        DraftContext GetCurrentContext();

        /// <summary>
        /// Cancel any ongoing processing
        /// </summary>
        void CancelCurrentProcessing();

        /// <summary>
        /// Clear draft history (for new arena run)
        /// </summary>
        void ResetDraft();
    }
}