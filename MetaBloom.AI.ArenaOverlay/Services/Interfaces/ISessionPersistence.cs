using System;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Interface for persisting draft sessions to disk
    /// </summary>
    public interface ISessionPersistence
    {
        /// <summary>
        /// Saves the draft session to disk
        /// </summary>
        /// <param name="session">The session to save</param>
        void Save(DraftSession session);

        /// <summary>
        /// Loads the active draft session from disk
        /// </summary>
        /// <returns>The loaded session or null if none exists</returns>
        DraftSession Load();

        /// <summary>
        /// Archives a completed session
        /// </summary>
        /// <param name="session">The session to archive</param>
        void Archive(DraftSession session);

        /// <summary>
        /// Deletes the active session file
        /// </summary>
        void DeleteActive();

        /// <summary>
        /// Checks if an active session exists on disk
        /// </summary>
        /// <returns>True if active session exists</returns>
        bool Exists();

        /// <summary>
        /// Cleans up expired sessions older than 24 hours
        /// </summary>
        void CleanupExpiredSessions();
    }
}