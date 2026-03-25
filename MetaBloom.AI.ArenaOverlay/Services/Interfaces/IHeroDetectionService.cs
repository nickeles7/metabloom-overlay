using System;
using System.Collections.Generic;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for detecting hero selection during arena draft
    /// </summary>
    public interface IHeroDetectionService
    {
        /// <summary>
        /// Starts monitoring for hero selection screen
        /// </summary>
        void StartDetection();
        
        /// <summary>
        /// Stops monitoring for hero selection
        /// </summary>
        void StopDetection();
        
        /// <summary>
        /// Gets whether detection is currently active
        /// </summary>
        bool IsDetectionActive { get; }
        
        /// <summary>
        /// Gets the current hero options if on hero selection screen
        /// </summary>
        List<string> GetCurrentHeroOptions();
        
        /// <summary>
        /// Forces a check for hero options (used for manual refresh)
        /// </summary>
        void CheckForHeroOptions();
    }
}