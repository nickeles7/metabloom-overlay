using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Interface for button-triggered AI pipelines
    /// </summary>
    public interface IPipeline
    {
        /// <summary>
        /// Unique identifier for this pipeline
        /// </summary>
        string Id { get; }

        /// <summary>
        /// Display name shown on button
        /// </summary>
        string DisplayName { get; }

        /// <summary>
        /// Icon or emoji for the button (optional)
        /// </summary>
        string Icon { get; }

        /// <summary>
        /// Execute the pipeline with the current draft context
        /// </summary>
        Task<PipelineResult> ExecuteAsync(DraftContext context, CardPayload currentCards = null);
    }

    /// <summary>
    /// Result from pipeline execution
    /// </summary>
    public class PipelineResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public object Data { get; set; }
        public PipelineResultType Type { get; set; }
    }

    public enum PipelineResultType
    {
        ChatMessage,
        Notification,
        DataUpdate,
        Error
    }
}