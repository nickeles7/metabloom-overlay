using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for handling re-analysis requests when user wants Claude to reconsider
    /// </summary>
    public interface IReAnalysisService
    {
        /// <summary>
        /// Performs a re-analysis of the current card options with deeper thinking
        /// </summary>
        /// <param name="context">Context containing original analysis and card data</param>
        /// <returns>Task representing the async operation</returns>
        Task PerformReAnalysisAsync(ReAnalysisContext context);
        
        /// <summary>
        /// Cancels any ongoing re-analysis
        /// </summary>
        void CancelReAnalysis();
    }
}