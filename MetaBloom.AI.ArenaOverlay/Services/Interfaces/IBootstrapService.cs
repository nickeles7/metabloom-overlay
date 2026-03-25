namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service that orchestrates the application bootstrap and initialization sequence
    /// </summary>
    public interface IBootstrapService
    {
        /// <summary>
        /// Gets whether the bootstrap process is complete
        /// </summary>
        bool IsInitialized { get; }
        
        /// <summary>
        /// Starts the bootstrap service in listening mode with minimal resources
        /// </summary>
        void StartListening();
        
        /// <summary>
        /// Performs full initialization when Hearthstone is detected
        /// </summary>
        void InitializeFull();
    }
}