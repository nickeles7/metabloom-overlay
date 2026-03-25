using System.Collections.Generic;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    /// <summary>
    /// Configuration for the prompt service
    /// </summary>
    public class PromptConfiguration
    {
        /// <summary>
        /// Path to the SystemPrompts directory
        /// </summary>
        public string PromptsPath { get; set; } = "SystemPrompts";
        
        /// <summary>
        /// Whether to use embedded resources instead of file system
        /// </summary>
        public bool UseEmbeddedResources { get; set; } = false;
        
        /// <summary>
        /// Enable hot reload of prompts when files change
        /// </summary>
        public bool EnableHotReload { get; set; } = true;
        
        /// <summary>
        /// How long to cache prompts in memory (minutes)
        /// </summary>
        public int CacheDurationMinutes { get; set; } = 60;
        
        /// <summary>
        /// Map of class name aliases (e.g., "DH" -> "DEMON_HUNTER")
        /// </summary>
        public Dictionary<string, string> ClassAliases { get; set; } = new Dictionary<string, string>
        {
            ["DH"] = "DEMON_HUNTER",
            ["DK"] = "DEATH_KNIGHT"
        };
        
        /// <summary>
        /// Enable debug logging for prompt selection
        /// </summary>
        public bool EnableDebugLogging { get; set; } = true;
        
        /// <summary>
        /// Default/fallback prompt if all else fails
        /// </summary>
        public string DefaultPrompt { get; set; } = "You are a Hearthstone Arena expert assistant. Provide concise, strategic advice for card picks. Focus on value, synergy, and mana curve. Keep responses under 60 words.";
    }
}