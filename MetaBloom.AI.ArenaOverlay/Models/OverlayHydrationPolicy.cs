using System;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    /// <summary>
    /// Configuration policy for overlay hydration behavior
    /// </summary>
    public class OverlayHydrationPolicy
    {
        /// <summary>
        /// Whether to enable replay of last ScoresCalculated event for score hydration
        /// </summary>
        public bool ReplayForScores { get; set; } = true;

        /// <summary>
        /// Maximum age of cached scores before they're considered stale (in seconds)
        /// </summary>
        public int MaxScoreAgeSeconds { get; set; } = 300; // 5 minutes

        /// <summary>
        /// Whether to show skeleton states when data is unavailable
        /// </summary>
        public bool ShowSkeletonStates { get; set; } = true;

        /// <summary>
        /// Whether to validate options hash before rendering cached scores
        /// </summary>
        public bool ValidateOptionsHash { get; set; } = true;

        /// <summary>
        /// Whether to enable detailed hydration logging
        /// </summary>
        public bool EnableDetailedLogging { get; set; } = false;

        /// <summary>
        /// Whether to automatically hydrate overlays on scene changes
        /// </summary>
        public bool HydrateOnSceneChange { get; set; } = true;

        /// <summary>
        /// Whether to hydrate overlays when reopened
        /// </summary>
        public bool HydrateOnReopen { get; set; } = true;

        /// <summary>
        /// Timeout for hydration operations (in milliseconds)
        /// </summary>
        public int HydrationTimeoutMs { get; set; } = 1000;
    }
}