using System.Threading.Tasks;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for managing and retrieving context-aware system prompts
    /// for the AI assistant based on hero class and draft phase.
    /// </summary>
    public interface IPromptService
    {
        /// <summary>
        /// Gets the appropriate system prompt for the given hero class and pick phase.
        /// Uses a fallback chain if exact match not found.
        /// </summary>
        /// <param name="heroClass">The hero class (MAGE, DRUID, etc.)</param>
        /// <param name="pickPhase">The pick phase (legendary_choice, foundation, refinement, completion)</param>
        /// <returns>The system prompt to use</returns>
        string GetSystemPrompt(string heroClass, string pickPhase);
        
        /// <summary>
        /// Async version for future enhancements (e.g., loading from external sources)
        /// </summary>
        Task<string> GetSystemPromptAsync(string heroClass, string pickPhase);
        
        /// <summary>
        /// Reloads prompts from disk/config. Useful for hot reload scenarios.
        /// </summary>
        void ReloadPrompts();
        
        /// <summary>
        /// Indicates whether the service has successfully loaded prompts
        /// </summary>
        bool IsInitialized { get; }
        
        /// <summary>
        /// Gets statistics about prompt usage for monitoring
        /// </summary>
        PromptUsageStats GetUsageStats();
    }
    
    /// <summary>
    /// Statistics about prompt usage
    /// </summary>
    public class PromptUsageStats
    {
        public int TotalRequests { get; set; }
        public int CacheHits { get; set; }
        public int FallbacksUsed { get; set; }
        public double CacheHitRate => TotalRequests > 0 ? (double)CacheHits / TotalRequests : 0;
    }
}