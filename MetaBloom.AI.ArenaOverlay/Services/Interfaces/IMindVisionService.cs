using System;
using System.Collections.Generic;
using HackF5.UnitySpy.HearthstoneLib;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Centralized service for all MindVision memory reading operations.
    /// Provides a single instance to prevent conflicts and reduce memory usage.
    /// </summary>
    public interface IMindVisionService
    {
        #region Scene Detection
        
        /// <summary>
        /// Gets the current Hearthstone scene mode
        /// </summary>
        SceneModeEnum? GetCurrentScene();
        
        /// <summary>
        /// Checks if the game is currently in any arena draft mode
        /// </summary>
        bool IsInArenaDraft();
        
        /// <summary>
        /// Checks if the game is specifically in arena card selection (not hero selection)
        /// </summary>
        bool IsInArenaCardSelection();
        
        /// <summary>
        /// Checks if the game is in arena hero selection
        /// </summary>
        bool IsInArenaHeroSelection();
        
        /// <summary>
        /// Validates if we're in a valid arena card draft (scene + step + pick number)
        /// </summary>
        bool IsInValidArenaCardDraft();
        
        #endregion
        
        #region Arena-Specific
        
        /// <summary>
        /// Gets the current draft step type (hero, card, hero power)
        /// </summary>
        DraftSlotType? GetDraftStep();
        
        /// <summary>
        /// Gets the current draft slot/pick number (1-35)
        /// </summary>
        int? GetCurrentDraftSlot();
        
        /// <summary>
        /// Gets the current arena card options
        /// </summary>
        List<ArenaCardOption> GetArenaCardOptions();
        
        /// <summary>
        /// Gets the current arena hero options
        /// </summary>
        List<string> GetArenaHeroOptions();
        
        /// <summary>
        /// Gets the current arena deck
        /// </summary>
        IDeck GetArenaDeck();
        
        /// <summary>
        /// Gets the number of cards in the current arena draft deck
        /// </summary>
        /// <returns>Tuple of (card count, hero card ID)</returns>
        Tuple<int, string> GetNumberOfCardsInArenaDraftDeck();
        
        #endregion
        
        #region Match Information
        
        /// <summary>
        /// Gets current match information
        /// </summary>
        IMatchInfo GetMatchInfo();
        
        /// <summary>
        /// Gets the currently selected deck ID
        /// </summary>
        long? GetSelectedDeckId();
        
        /// <summary>
        /// Gets the active deck for a given deck ID
        /// </summary>
        IDeck GetActiveDeck(long deckId);
        
        #endregion
        
        #region Events
        
        /// <summary>
        /// Fired when the scene changes
        /// </summary>
        event EventHandler<SceneChangedEventArgs> SceneChanged;
        
        /// <summary>
        /// Fired when draft state changes (entering/exiting draft, hero->card transition)
        /// </summary>
        event EventHandler<DraftStateChangedEventArgs> DraftStateChanged;
        
        #endregion
        
        #region Monitoring Control
        
        /// <summary>
        /// Starts monitoring for scene changes
        /// </summary>
        void StartSceneMonitoring();
        
        /// <summary>
        /// Stops monitoring for scene changes
        /// </summary>
        void StopSceneMonitoring();
        
        /// <summary>
        /// Gets whether scene monitoring is currently active
        /// </summary>
        bool IsMonitoringActive { get; }
        
        /// <summary>
        /// Gets the underlying MindVision instance for legacy integrations
        /// This should only be used during migration to consolidated service
        /// </summary>
        MindVision GetMindVisionInstance();
        
        /// <summary>
        /// Resets the MindVision instance to force recreation on next use.
        /// This is needed when Hearthstone launches after the overlay has already started.
        /// </summary>
        void ResetMindVision();
        
        #endregion
    }
    
    #region Event Args
    
    public class SceneChangedEventArgs : EventArgs
    {
        public SceneModeEnum? OldScene { get; set; }
        public SceneModeEnum? NewScene { get; set; }
        public DateTime ChangedAt { get; set; }
        
        public SceneChangedEventArgs(SceneModeEnum? oldScene, SceneModeEnum? newScene)
        {
            OldScene = oldScene;
            NewScene = newScene;
            ChangedAt = DateTime.Now;
        }
    }
    
    public class DraftStateChangedEventArgs : EventArgs
    {
        public bool IsInDraft { get; set; }
        public DraftSlotType? CurrentStep { get; set; }
        public int? PickNumber { get; set; }
        public DateTime ChangedAt { get; set; }
        
        public DraftStateChangedEventArgs(bool isInDraft, DraftSlotType? step, int? pickNumber)
        {
            IsInDraft = isInDraft;
            CurrentStep = step;
            PickNumber = pickNumber;
            ChangedAt = DateTime.Now;
        }
    }
    
    #endregion
}