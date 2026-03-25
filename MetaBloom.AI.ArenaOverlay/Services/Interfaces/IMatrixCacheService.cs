using System;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for caching and persisting information matrices across draft sessions
    /// </summary>
    public interface IMatrixCacheService
    {
        /// <summary>
        /// Store a new matrix state, replacing any existing cache
        /// </summary>
        void StoreMatrix(EnhancedCardPayload payload);
        
        /// <summary>
        /// Retrieve the current cached matrix state
        /// </summary>
        EnhancedCardPayload GetCachedMatrix();
        
        /// <summary>
        /// Persist current matrix to disk for draft re-entry
        /// </summary>
        void PersistToDisk();
        
        /// <summary>
        /// Restore matrix from disk cache if available and valid
        /// </summary>
        bool TryRestoreFromDisk(string heroClass, int pickNumber);
        
        /// <summary>
        /// Clear in-memory cache (keeps disk cache)
        /// </summary>
        void ClearMemoryCache();
        
        /// <summary>
        /// Clear both memory and disk cache
        /// </summary>
        void ClearAllCache();
        
        /// <summary>
        /// Check if we have a valid cached matrix
        /// </summary>
        bool HasValidCache { get; }
        
        /// <summary>
        /// Check if cache is stale (pick number mismatch)
        /// </summary>
        bool IsCacheStale(int currentPickNumber);
        
        /// <summary>
        /// Last time the cache was updated
        /// </summary>
        DateTime? LastUpdated { get; }
        
        /// <summary>
        /// Hero class of cached matrix
        /// </summary>
        string CachedHeroClass { get; }
        
        /// <summary>
        /// Pick number of cached matrix
        /// </summary>
        int CachedPickNumber { get; }
    }
}