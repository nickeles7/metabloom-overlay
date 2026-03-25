using System;
using System.IO;
using System.Text.Json;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service for caching and persisting information matrices across draft sessions
    /// </summary>
    public class MatrixCacheService : IMatrixCacheService
    {
        private readonly ILogger<MatrixCacheService> _logger;
        private readonly string _cacheDirectory;
        private readonly string _cacheFilePath;
        private readonly TimeSpan _cacheExpiration = TimeSpan.FromHours(4); // Cache valid for 4 hours
        
        private EnhancedCardPayload _currentPayload;
        private DateTime? _lastUpdated;
        
        public bool HasValidCache => _currentPayload?.InformationMatrices != null;
        public DateTime? LastUpdated => _lastUpdated;
        public string CachedHeroClass => _currentPayload?.DeckClass;
        public int CachedPickNumber => _currentPayload?.PickNumber ?? 0;
        
        public MatrixCacheService(ILogger<MatrixCacheService> logger)
        {
            _logger = logger;
            
            // Set up cache directory in user's AppData
            var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _cacheDirectory = Path.Combine(appDataPath, "MetaBloom", "MatrixCache");
            _cacheFilePath = Path.Combine(_cacheDirectory, "matrix_cache.json");
            
            // Ensure directory exists
            try
            {
                Directory.CreateDirectory(_cacheDirectory);
                _logger.LogInformation("Matrix cache directory initialized at: {Path}", _cacheDirectory);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create cache directory");
            }
        }
        
        public void StoreMatrix(EnhancedCardPayload payload)
        {
            if (payload == null)
            {
                _logger.LogWarning("Attempted to store null payload");
                return;
            }
            
            // Clear previous cache if pick number changed (new matrices replace old)
            if (_currentPayload != null && _currentPayload.PickNumber != payload.PickNumber)
            {
                _logger.LogDebug("Pick number changed from {Old} to {New}, clearing old cache", 
                    _currentPayload.PickNumber, payload.PickNumber);
            }
            
            _currentPayload = payload;
            _lastUpdated = DateTime.Now;
            
            _logger.LogInformation("Stored matrix cache for {Hero} pick {Pick} with {MatrixCount} matrices",
                payload.DeckClass,
                payload.PickNumber,
                payload.InformationMatrices?.Count ?? 0);
            
            // Auto-persist to disk for warm cache
            PersistToDisk();
        }
        
        public EnhancedCardPayload GetCachedMatrix()
        {
            if (!HasValidCache)
            {
                _logger.LogDebug("No valid cache available");
                return null;
            }
            
            _logger.LogDebug("Retrieved cached matrix for {Hero} pick {Pick}",
                _currentPayload.DeckClass,
                _currentPayload.PickNumber);
            
            return _currentPayload;
        }
        
        public void PersistToDisk()
        {
            if (_currentPayload == null)
            {
                _logger.LogDebug("No payload to persist");
                return;
            }
            
            try
            {
                var cacheData = new MatrixCacheData
                {
                    Payload = _currentPayload,
                    Timestamp = _lastUpdated ?? DateTime.Now,
                    Version = "1.0"
                };
                
                var json = JsonSerializer.Serialize(cacheData, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });
                
                File.WriteAllText(_cacheFilePath, json);
                
                _logger.LogInformation("Persisted matrix cache to disk for {Hero} pick {Pick}",
                    _currentPayload.DeckClass,
                    _currentPayload.PickNumber);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to persist matrix cache to disk");
            }
        }
        
        public bool TryRestoreFromDisk(string heroClass, int pickNumber)
        {
            try
            {
                if (!File.Exists(_cacheFilePath))
                {
                    _logger.LogDebug("No cache file exists");
                    return false;
                }
                
                var json = File.ReadAllText(_cacheFilePath);
                var cacheData = JsonSerializer.Deserialize<MatrixCacheData>(json, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });
                
                if (cacheData == null || cacheData.Payload == null)
                {
                    _logger.LogDebug("Cache file is empty or invalid");
                    return false;
                }
                
                // Check if cache is expired
                var age = DateTime.Now - cacheData.Timestamp;
                if (age > _cacheExpiration)
                {
                    _logger.LogInformation("Cache expired (age: {Age}), not restoring", age);
                    return false;
                }
                
                // Check if cache matches current draft context
                if (!string.Equals(cacheData.Payload.DeckClass, heroClass, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogInformation("Cache hero class mismatch ({Cached} vs {Current}), not restoring",
                        cacheData.Payload.DeckClass, heroClass);
                    return false;
                }
                
                // Allow cache from same or previous pick (in case we're resuming)
                var pickDiff = pickNumber - cacheData.Payload.PickNumber;
                if (pickDiff < 0 || pickDiff > 2)  // Allow up to 2 picks ahead
                {
                    _logger.LogInformation("Cache pick number too different ({Cached} vs {Current}), not restoring",
                        cacheData.Payload.PickNumber, pickNumber);
                    return false;
                }
                
                // Restore the cache
                _currentPayload = cacheData.Payload;
                _lastUpdated = cacheData.Timestamp;
                
                _logger.LogInformation("Restored matrix cache from disk: {Hero} pick {Pick} (age: {Age})",
                    cacheData.Payload.DeckClass,
                    cacheData.Payload.PickNumber,
                    age);
                
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to restore matrix cache from disk");
                return false;
            }
        }
        
        public bool IsCacheStale(int currentPickNumber)
        {
            if (!HasValidCache)
                return true;
            
            // Cache is stale if we've moved past the cached pick
            return currentPickNumber > _currentPayload.PickNumber;
        }
        
        public void ClearMemoryCache()
        {
            _currentPayload = null;
            _lastUpdated = null;
            _logger.LogDebug("Cleared in-memory matrix cache");
        }
        
        public void ClearAllCache()
        {
            ClearMemoryCache();
            
            try
            {
                if (File.Exists(_cacheFilePath))
                {
                    File.Delete(_cacheFilePath);
                    _logger.LogInformation("Deleted disk cache file");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to delete cache file");
            }
        }
        
        /// <summary>
        /// Internal class for serializing cache data
        /// </summary>
        private class MatrixCacheData
        {
            public EnhancedCardPayload Payload { get; set; }
            public DateTime Timestamp { get; set; }
            public string Version { get; set; }
        }
    }
}