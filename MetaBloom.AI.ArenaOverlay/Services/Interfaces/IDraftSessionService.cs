using System;
using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Models;

using MetaBloom.AI.ArenaOverlay.Events;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service for managing draft session state with read-only getters for hydration
    /// </summary>
    public interface IDraftSessionService
    {
        /// <summary>
        /// Tries to get the current pick information
        /// </summary>
        /// <param name="pick">The current pick information if available</param>
        /// <returns>True if pick data is available, false otherwise</returns>
        bool TryGetCurrentPick(out CurrentPick pick);

        /// <summary>
        /// Gets the current card options (3 cards being offered)
        /// </summary>
        /// <returns>Current options or null if not in a pick</returns>
        CurrentOptions GetCurrentOptions();

        /// <summary>
        /// Gets the list of cards picked so far in the draft
        /// </summary>
        /// <returns>List of picked card names</returns>
        PickedCards GetPickedCards();

        /// <summary>
        /// Gets a snapshot of the current deck
        /// </summary>
        /// <returns>Current deck snapshot</returns>
        DeckSnapshot GetCurrentDeck();

        /// <summary>
        /// Gets coverage metrics for the current deck
        /// </summary>
        /// <returns>Coverage metrics</returns>
        CoverageMetrics GetCoverageMetrics();

        /// <summary>
        /// Gets the current hero class
        /// </summary>
        /// <returns>Hero class name or null if not set</returns>
        string GetHeroClass();

        /// <summary>
        /// Gets the current pick number (1-30)
        /// </summary>
        /// <returns>Pick number or 0 if not in draft</returns>
        int GetPickNumber();

        /// <summary>
        /// Updates the session with detected card options
        /// </summary>
        void UpdateCurrentOptions(List<string> cardNames, int pickNumber, string heroClass);

        /// <summary>
        /// Records a card pick
        /// </summary>
        void RecordCardPick(string cardName);

        /// <summary>
        /// Clears the session for a new draft
        /// </summary>
        void ClearSession();

        /// <summary>
        /// Gets a unique session identifier for the current draft
        /// </summary>
        string GetSessionId();

        // New persistence methods for late subscribers

        /// <summary>
        /// Gets the last CardsDetectedEvent for late subscribers (e.g., ChatDashboardViewModel)
        /// </summary>
        /// <returns>The last cards detected event or null</returns>
        CardsDetectedEvent GetLastCardsDetected();

        /// <summary>
        /// Tries to get the last CardsDetectedEvent safely
        /// </summary>
        /// <param name="evt">The event if available</param>
        /// <returns>True if event exists</returns>
        bool TryGetLastCardsDetected(out CardsDetectedEvent evt);

        /// <summary>
        /// Gets the complete pick chronicle for the current draft
        /// </summary>
        /// <returns>List of all picks made</returns>
        List<PickRecord> GetPickChronicle();

        /// <summary>
        /// Gets whether there's an active session (for recovery checking)
        /// </summary>
        /// <returns>True if draft is active</returns>
        bool HasActiveSession();

        /// <summary>
        /// Forces a save to disk (for testing)
        /// </summary>
        void SaveSession();

        /// <summary>
        /// Restores session from disk if available
        /// </summary>
        /// <returns>True if session was restored</returns>
        bool RestoreSession();
        
        /// <summary>
        /// Restores session only if we're in a valid draft context.
        /// This prevents eager restoration when app starts before Hearthstone or during hero selection.
        /// </summary>
        /// <returns>True if session was restored</returns>
        bool RestoreIfValidContext();
    }

    /// <summary>
    /// Represents the current pick state
    /// </summary>
    public class CurrentPick
    {
        public int PickNumber { get; set; }
        public string HeroClass { get; set; }
        public List<string> Options { get; set; }
        public DateTime Timestamp { get; set; }
    }

    /// <summary>
    /// Represents the current card options being offered
    /// </summary>
    public class CurrentOptions
    {
        public List<string> CardNames { get; set; }
        public List<int> CardIds { get; set; }
        public int PickNumber { get; set; }
        public string OptionsHash { get; set; }
        public DateTime Timestamp { get; set; }

        public CurrentOptions()
        {
            CardNames = new List<string>();
            CardIds = new List<int>();
        }
    }

    /// <summary>
    /// Represents cards picked so far
    /// </summary>
    public class PickedCards
    {
        public List<string> Cards { get; set; }
        public int Count => Cards?.Count ?? 0;

        public PickedCards()
        {
            Cards = new List<string>();
        }
    }

    /// <summary>
    /// Represents a snapshot of the current deck
    /// </summary>
    public class DeckSnapshot
    {
        public List<string> Cards { get; set; }
        public string HeroClass { get; set; }
        public Dictionary<int, int> ManaCurve { get; set; }
        public int TotalCards => Cards?.Count ?? 0;
        public DateTime SnapshotTime { get; set; }

        public DeckSnapshot()
        {
            Cards = new List<string>();
            ManaCurve = new Dictionary<int, int>();
            SnapshotTime = DateTime.Now;
        }
    }

    /// <summary>
    /// Represents coverage metrics for the deck
    /// </summary>
    public class CoverageMetrics
    {
        public Dictionary<string, CategoryMetric> Categories { get; set; }
        public string HeroClass { get; set; }
        public int TotalCards { get; set; }
        public DateTime CalculatedAt { get; set; }

        public CoverageMetrics()
        {
            Categories = new Dictionary<string, CategoryMetric>();
            CalculatedAt = DateTime.Now;
        }
    }

    /// <summary>
    /// Metric for a single coverage category
    /// </summary>
    public class CategoryMetric
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public int Count { get; set; }
        public CoverageStatus Status { get; set; }
        public List<string> Cards { get; set; }

        public CategoryMetric()
        {
            Cards = new List<string>();
        }
    }
}