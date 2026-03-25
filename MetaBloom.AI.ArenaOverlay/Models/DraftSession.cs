using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    /// <summary>
    /// Represents a complete draft session with persistence support
    /// </summary>
    public class DraftSession
    {
        /// <summary>
        /// Unique identifier for this draft session
        /// </summary>
        [JsonProperty("session_id")]
        public string SessionId { get; set; }

        /// <summary>
        /// Selected hero class for this draft
        /// </summary>
        [JsonProperty("hero_class")]
        public string HeroClass { get; set; }

        /// <summary>
        /// When the draft started
        /// </summary>
        [JsonProperty("start_time")]
        public DateTime StartTime { get; set; }

        /// <summary>
        /// Last activity timestamp for expiry checking
        /// </summary>
        [JsonProperty("last_activity")]
        public DateTime LastActivity { get; set; }

        /// <summary>
        /// Current pick number (1-30)
        /// </summary>
        [JsonProperty("current_pick")]
        public int CurrentPick { get; set; }

        /// <summary>
        /// Whether the draft is still active
        /// </summary>
        [JsonProperty("is_active")]
        public bool IsActive { get; set; }

        /// <summary>
        /// Complete chronicle of all picks made
        /// </summary>
        [JsonProperty("pick_history")]
        public List<PickRecord> PickHistory { get; set; }

        /// <summary>
        /// Current 3 card options being offered
        /// </summary>
        [JsonProperty("current_options")]
        public List<string> CurrentOptions { get; set; }

        /// <summary>
        /// All cards picked so far
        /// </summary>
        [JsonProperty("current_deck")]
        public List<string> CurrentDeck { get; set; }

        /// <summary>
        /// Enhanced card data for the current options
        /// </summary>
        [JsonProperty("enhanced_card_data")]
        public object EnhancedCardData { get; set; }

        /// <summary>
        /// Cached last CardsDetectedEvent for late subscribers
        /// </summary>
        [JsonProperty("last_cards_detected")]
        public CardsDetectedEventData LastCardsDetected { get; set; }
        
        /// <summary>
        /// Conversation ID for chat continuity
        /// </summary>
        [JsonProperty("conversation_id")]
        public string ConversationId { get; set; }
        
        /// <summary>
        /// Chat conversation history for this session
        /// </summary>
        [JsonProperty("conversation_history")]
        public List<ConversationMessage> ConversationHistory { get; set; }
        
        /// <summary>
        /// Last AI response for display on dashboard reopen
        /// </summary>
        [JsonProperty("last_ai_response")]
        public string LastAiResponse { get; set; }

        public DraftSession()
        {
            PickHistory = new List<PickRecord>();
            CurrentOptions = new List<string>();
            CurrentDeck = new List<string>();
            ConversationHistory = new List<ConversationMessage>();
            ConversationId = Guid.NewGuid().ToString();
            StartTime = DateTime.Now;
            LastActivity = DateTime.Now;
            IsActive = true;
        }

        /// <summary>
        /// Checks if the session has expired (older than 24 hours)
        /// </summary>
        public bool IsExpired()
        {
            return DateTime.Now - LastActivity > TimeSpan.FromHours(24);
        }

        /// <summary>
        /// Updates the last activity timestamp
        /// </summary>
        public void Touch()
        {
            LastActivity = DateTime.Now;
        }
    }

    /// <summary>
    /// Represents a single pick in the draft chronicle
    /// </summary>
    public class PickRecord
    {
        /// <summary>
        /// Pick number in sequence (1-30)
        /// </summary>
        [JsonProperty("pick_number")]
        public int PickNumber { get; set; }

        /// <summary>
        /// The 3 cards that were offered
        /// </summary>
        [JsonProperty("options")]
        public List<string> Options { get; set; }

        /// <summary>
        /// The card that was chosen
        /// </summary>
        [JsonProperty("chosen")]
        public string Chosen { get; set; }

        /// <summary>
        /// When the pick was made
        /// </summary>
        [JsonProperty("timestamp")]
        public DateTime Timestamp { get; set; }

        /// <summary>
        /// Deck state after this pick
        /// </summary>
        [JsonProperty("deck_snapshot")]
        public List<string> DeckSnapshot { get; set; }

        /// <summary>
        /// Card scores if available
        /// </summary>
        [JsonProperty("scores")]
        public Dictionary<string, double> Scores { get; set; }

        public PickRecord()
        {
            Options = new List<string>();
            DeckSnapshot = new List<string>();
            Scores = new Dictionary<string, double>();
            Timestamp = DateTime.Now;
        }
    }

    /// <summary>
    /// Represents a single conversation message
    /// </summary>
    public class ConversationMessage
    {
        [JsonProperty("role")]
        public string Role { get; set; }
        
        [JsonProperty("content")]
        public string Content { get; set; }
        
        [JsonProperty("timestamp")]
        public DateTime Timestamp { get; set; }
    }
    
    /// <summary>
    /// Serializable version of CardsDetectedEvent for persistence
    /// </summary>
    public class CardsDetectedEventData
    {
        [JsonProperty("card_options")]
        public List<string> CardOptions { get; set; }

        [JsonProperty("pick_number")]
        public int PickNumber { get; set; }

        [JsonProperty("deck_class")]
        public string DeckClass { get; set; }

        [JsonProperty("timestamp")]
        public DateTime Timestamp { get; set; }

        [JsonProperty("enhanced_payload")]
        public object EnhancedPayload { get; set; }

        public CardsDetectedEventData()
        {
            CardOptions = new List<string>();
            Timestamp = DateTime.Now;
        }
    }
}