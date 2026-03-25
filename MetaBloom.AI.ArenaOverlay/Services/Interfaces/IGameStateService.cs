using System;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service that detects and tracks the current Hearthstone game state
    /// </summary>
    public interface IGameStateService
    {
        /// <summary>
        /// Gets the current game state
        /// </summary>
        GameState CurrentState { get; }
        
        /// <summary>
        /// Starts monitoring game state
        /// </summary>
        void StartMonitoring();
        
        /// <summary>
        /// Stops monitoring game state
        /// </summary>
        void StopMonitoring();
    }
}