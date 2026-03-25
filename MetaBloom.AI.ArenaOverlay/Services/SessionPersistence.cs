using System;
using System.IO;
using System.Linq;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// JSON-based session persistence implementation with atomic writes
    /// </summary>
    public class JsonSessionPersistence : ISessionPersistence
    {
        private readonly ILogger<JsonSessionPersistence> _logger;
        private readonly string _basePath;
        private readonly string _activeSessionPath;
        private readonly string _archivePath;
        private readonly object _fileLock = new object();

        public JsonSessionPersistence(ILogger<JsonSessionPersistence> logger)
        {
            _logger = logger;
            
            // Set up paths in %APPDATA%
            var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _basePath = Path.Combine(appDataPath, "MetaBloom", "DraftSessions");
            _activeSessionPath = Path.Combine(_basePath, "active_session.json");
            _archivePath = Path.Combine(_basePath, "session_archive");

            // Ensure directories exist
            Directory.CreateDirectory(_basePath);
            Directory.CreateDirectory(_archivePath);

            _logger.LogInformation("JsonSessionPersistence initialized. Path: {Path}", _basePath);
        }

        public void Save(DraftSession session)
        {
            if (session == null)
            {
                _logger.LogWarning("Attempted to save null session");
                return;
            }

            lock (_fileLock)
            {
                try
                {
                    var startTime = DateTime.Now;
                    
                    // Update last activity
                    session.Touch();
                    
                    // Serialize to JSON with indentation for readability
                    var json = JsonConvert.SerializeObject(session, Formatting.Indented);
                    
                    // Atomic write: write to temp file then rename
                    var tempPath = $"{_activeSessionPath}.tmp";
                    File.WriteAllText(tempPath, json);
                    
                    // Delete existing file if it exists
                    if (File.Exists(_activeSessionPath))
                    {
                        File.Delete(_activeSessionPath);
                    }
                    
                    // Rename temp file to actual file (atomic operation)
                    File.Move(tempPath, _activeSessionPath);
                    
                    var elapsed = (DateTime.Now - startTime).TotalMilliseconds;
                    _logger.LogDebug("Session saved in {Elapsed}ms. Size: {Size} bytes", 
                        elapsed, new FileInfo(_activeSessionPath).Length);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to save session");
                    throw;
                }
            }
        }

        public DraftSession Load()
        {
            lock (_fileLock)
            {
                try
                {
                    if (!File.Exists(_activeSessionPath))
                    {
                        _logger.LogDebug("No active session file found");
                        return null;
                    }

                    var startTime = DateTime.Now;
                    var json = File.ReadAllText(_activeSessionPath);
                    var session = JsonConvert.DeserializeObject<DraftSession>(json);
                    
                    var elapsed = (DateTime.Now - startTime).TotalMilliseconds;
                    _logger.LogInformation("Session loaded in {Elapsed}ms. SessionId: {SessionId}, Pick: {Pick}/30", 
                        elapsed, session?.SessionId, session?.CurrentPick);

                    // Check if session is expired
                    if (session != null && session.IsExpired())
                    {
                        _logger.LogWarning("Loaded session is expired, archiving");
                        Archive(session);
                        return null;
                    }

                    return session;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to load session");
                    
                    // If file is corrupted, archive it
                    try
                    {
                        var backupPath = Path.Combine(_archivePath, 
                            $"corrupted_{DateTime.Now:yyyyMMdd_HHmmss}.json");
                        File.Move(_activeSessionPath, backupPath);
                        _logger.LogWarning("Moved corrupted session to {Path}", backupPath);
                    }
                    catch { }
                    
                    return null;
                }
            }
        }

        public void Archive(DraftSession session)
        {
            if (session == null) return;

            lock (_fileLock)
            {
                try
                {
                    // Mark as inactive
                    session.IsActive = false;
                    
                    // Create archive filename
                    var archiveFile = Path.Combine(_archivePath, 
                        $"session_{session.SessionId}_{DateTime.Now:yyyyMMdd_HHmmss}.json");
                    
                    // Save to archive
                    var json = JsonConvert.SerializeObject(session, Formatting.Indented);
                    File.WriteAllText(archiveFile, json);
                    
                    // Delete active session
                    DeleteActive();
                    
                    _logger.LogInformation("Session archived to {Path}", archiveFile);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to archive session");
                }
            }
        }

        public void DeleteActive()
        {
            lock (_fileLock)
            {
                try
                {
                    if (File.Exists(_activeSessionPath))
                    {
                        File.Delete(_activeSessionPath);
                        _logger.LogDebug("Active session file deleted");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to delete active session");
                }
            }
        }

        public bool Exists()
        {
            lock (_fileLock)
            {
                return File.Exists(_activeSessionPath);
            }
        }

        public void CleanupExpiredSessions()
        {
            try
            {
                // Clean up archive files older than 7 days
                var cutoffDate = DateTime.Now.AddDays(-7);
                var archiveFiles = Directory.GetFiles(_archivePath, "*.json");
                
                foreach (var file in archiveFiles)
                {
                    var fileInfo = new FileInfo(file);
                    if (fileInfo.CreationTime < cutoffDate)
                    {
                        try
                        {
                            File.Delete(file);
                            _logger.LogDebug("Deleted old archive: {File}", fileInfo.Name);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Failed to delete old archive: {File}", file);
                        }
                    }
                }
                
                // Check if active session is expired
                var activeSession = Load();
                if (activeSession != null && activeSession.IsExpired())
                {
                    Archive(activeSession);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to cleanup expired sessions");
            }
        }
    }
}