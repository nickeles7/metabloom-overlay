using System;
using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Events
{
    /// <summary>
    /// Event fired when hero options are detected during arena draft
    /// </summary>
    public class HeroOptionsDetectedEvent
    {
        public List<string> HeroOptions { get; set; }
        public Dictionary<string, double> HeroWinrates { get; set; }
        public DateTime Timestamp { get; set; }

        public HeroOptionsDetectedEvent(List<string> heroOptions, Dictionary<string, double> heroWinrates = null)
        {
            HeroOptions = heroOptions ?? new List<string>();
            HeroWinrates = heroWinrates ?? new Dictionary<string, double>();
            Timestamp = DateTime.Now;
        }
    }

    /// <summary>
    /// Event fired when deck metadata has been cached and is ready for use
    /// </summary>
    public class DeckMetadataCachedEvent
    {
        public DateTime Timestamp { get; set; }

        public DeckMetadataCachedEvent()
        {
            Timestamp = DateTime.Now;
        }
    }

    /// <summary>
    /// Event fired when new arena cards are detected
    /// </summary>
    public class CardsDetectedEvent
    {
        public List<string> CardOptions { get; set; }
        public int PickNumber { get; set; }
        public string DeckClass { get; set; }
        public CardPayload Payload { get; set; }

        public CardsDetectedEvent(CardPayload payload)
        {
            Payload = payload;
            CardOptions = payload.CardNames;
            PickNumber = payload.PickNumber;
            DeckClass = payload.DeckClass;
        }
    }

    /// <summary>
    /// Event fired when card scores are calculated
    /// </summary>
    public class ScoresCalculatedEvent
    {
        public Dictionary<string, double> Scores { get; set; }
        public string RecommendedCard { get; set; }
        public int RecommendedIndex { get; set; }

        public ScoresCalculatedEvent(Dictionary<string, double> scores)
        {
            Scores = scores;
            
            // Find the highest score
            double maxScore = double.MinValue;
            int index = 0;
            foreach (var kvp in scores)
            {
                if (kvp.Value > maxScore)
                {
                    maxScore = kvp.Value;
                    RecommendedCard = kvp.Key;
                    RecommendedIndex = index;
                }
                index++;
            }
        }
    }

    /// <summary>
    /// Event fired when AI generates a response chunk
    /// </summary>
    public class AiResponseChunkEvent
    {
        public string Chunk { get; set; }
        public bool IsComplete { get; set; }

        public AiResponseChunkEvent(string chunk, bool isComplete = false)
        {
            Chunk = chunk;
            IsComplete = isComplete;
        }
    }

    /// <summary>
    /// Event fired to highlight a card in the UI
    /// </summary>
    public class HighlightCardEvent
    {
        public int CardIndex { get; set; }
        public double Score { get; set; }
        public bool ShowGlow { get; set; }

        public HighlightCardEvent(int cardIndex, double score, bool showGlow = true)
        {
            CardIndex = cardIndex;
            Score = score;
            ShowGlow = showGlow;
        }
    }

    /// <summary>
    /// Event fired when user picks a card
    /// </summary>
    public class UserPickedCardEvent
    {
        public string CardName { get; set; }
        public int CardIndex { get; set; }

        public UserPickedCardEvent(string cardName, int cardIndex)
        {
            CardName = cardName;
            CardIndex = cardIndex;
        }
    }

    /// <summary>
    /// Event fired when score data is ready (scores + win rates)
    /// </summary>
    public class ScoreDataReadyEvent
    {
        public Dictionary<string, double> Scores { get; set; }
        public Dictionary<string, CardMetadata> WinRates { get; set; }
        public int RecommendedIndex { get; set; }
        public List<string> CardNames { get; set; }
        
        // Enhanced data from Python scorer (for re-analysis)
        public List<object> EnhancedCards { get; set; }
        public string PickPhase { get; set; }
        public object DeckAnalysis { get; set; }

        public ScoreDataReadyEvent()
        {
            Scores = new Dictionary<string, double>();
            WinRates = new Dictionary<string, CardMetadata>();
            CardNames = new List<string>();
            RecommendedIndex = -1;
            EnhancedCards = new List<object>();
        }
    }
    
    /// <summary>
    /// Event fired when the draft mode is exited (either completed or abandoned)
    /// </summary>
    public class DraftExitedEvent
    {
        /// <summary>
        /// Total number of cards picked before exit
        /// </summary>
        public int TotalPicks { get; set; }
        
        /// <summary>
        /// Whether the draft was completed (30 picks) or abandoned
        /// </summary>
        public bool Completed { get; set; }
        
        /// <summary>
        /// Timestamp when the draft was exited
        /// </summary>
        public DateTime ExitedAt { get; set; }
        
        public DraftExitedEvent()
        {
            ExitedAt = DateTime.Now;
        }
        
        public DraftExitedEvent(int totalPicks, bool completed)
        {
            TotalPicks = totalPicks;
            Completed = completed;
            ExitedAt = DateTime.Now;
        }
    }

    /// <summary>
    /// Event fired when user requests a re-analysis of current card options
    /// </summary>
    public class ReAnalysisRequestedEvent
    {
        /// <summary>
        /// Context containing all necessary data for re-analysis
        /// </summary>
        public ReAnalysisContext Context { get; set; }
        
        /// <summary>
        /// Timestamp of the request
        /// </summary>
        public DateTime RequestedAt { get; set; }
        
        public ReAnalysisRequestedEvent(ReAnalysisContext context)
        {
            Context = context ?? throw new ArgumentNullException(nameof(context));
            RequestedAt = DateTime.Now;
        }
    }
    
    /// <summary>
    /// Event fired when re-analysis is complete
    /// </summary>
    public class ReAnalysisCompleteEvent
    {
        /// <summary>
        /// The new analysis response
        /// </summary>
        public string Response { get; set; }
        
        /// <summary>
        /// New recommended card index (0-2)
        /// </summary>
        public int RecommendedIndex { get; set; }
        
        /// <summary>
        /// Whether the recommendation changed from original
        /// </summary>
        public bool RecommendationChanged { get; set; }
        
        /// <summary>
        /// Time taken for re-analysis
        /// </summary>
        public TimeSpan Duration { get; set; }
        
        public ReAnalysisCompleteEvent(string response, int recommendedIndex)
        {
            Response = response;
            RecommendedIndex = recommendedIndex;
        }
    }

    /// <summary>
    /// Event fired when mouse hovers over a coverage category
    /// </summary>
    public class CategoryHoveredEvent
    {
        /// <summary>
        /// The category identifier (e.g., "earlyRemoval", "twoDrop")
        /// </summary>
        public string CategoryId { get; set; }
        
        /// <summary>
        /// List of card names in this category
        /// </summary>
        public List<string> CardNames { get; set; }
        
        /// <summary>
        /// The display title of the category
        /// </summary>
        public string CategoryTitle { get; set; }
        
        public CategoryHoveredEvent(string categoryId, List<string> cardNames, string categoryTitle)
        {
            CategoryId = categoryId ?? throw new ArgumentNullException(nameof(categoryId));
            CardNames = cardNames ?? new List<string>();
            CategoryTitle = categoryTitle;
        }
    }
    
    /// <summary>
    /// Event fired when mouse leaves a coverage category
    /// </summary>
    public class CategoryUnhoveredEvent
    {
        /// <summary>
        /// The category identifier that was unhovered
        /// </summary>
        public string CategoryId { get; set; }
        
        public CategoryUnhoveredEvent(string categoryId)
        {
            CategoryId = categoryId ?? throw new ArgumentNullException(nameof(categoryId));
        }
    }

    /// <summary>
    /// Event fired when Hearthstone is detected after not being available
    /// </summary>
    public class HearthstoneDetectedEvent
    {
        /// <summary>
        /// The window handle of the detected Hearthstone instance
        /// </summary>
        public IntPtr WindowHandle { get; set; }
        
        /// <summary>
        /// Timestamp when Hearthstone was detected
        /// </summary>
        public DateTime Timestamp { get; set; }
        
        public HearthstoneDetectedEvent(IntPtr windowHandle)
        {
            WindowHandle = windowHandle;
            Timestamp = DateTime.Now;
        }
    }

    /// <summary>
    /// Event fired when MindVision is properly initialized and ready for use
    /// </summary>
    public class MindVisionReadyEvent
    {
        /// <summary>
        /// Whether MindVision is ready (true) or not ready (false)
        /// </summary>
        public bool IsReady { get; set; }
        
        /// <summary>
        /// Timestamp when MindVision became ready
        /// </summary>
        public DateTime Timestamp { get; set; }
        
        public MindVisionReadyEvent(bool isReady = true)
        {
            IsReady = isReady;
            Timestamp = DateTime.Now;
        }
    }
}