using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using HackF5.UnitySpy.HearthstoneLib;
using HackF5.UnitySpy.HearthstoneLib.Detail.TurnTimer;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    public class DeckTrackingService : IDeckTrackingService
    {
        private readonly ILogger<DeckTrackingService> _logger;
        private readonly IMindVisionService _mindVisionService;
        private DispatcherTimer _updateTimer;
        private IMatchInfo _currentMatch;
        private IDeck _currentDeck;
        private bool _isInMatch;
        private List<string> _originalDeckList;
        private HashSet<string> _playedCards;

        public event EventHandler<MatchEventArgs> MatchStarted;
        public event EventHandler MatchEnded;

        public DeckTrackingService(ILogger<DeckTrackingService> logger, IMindVisionService mindVisionService)
        {
            _logger = logger;
            _mindVisionService = mindVisionService;
            _playedCards = new HashSet<string>();
            
            _logger.LogInformation("DeckTrackingService initialized with shared MindVisionService");
        }

        public void StartTracking()
        {
            if (_updateTimer != null)
            {
                _logger.LogWarning("Deck tracking already started");
                return;
            }

            _updateTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1) // Update every second
            };
            _updateTimer.Tick += OnUpdateTimerTick;
            _updateTimer.Start();

            _logger.LogInformation("Started deck tracking");
        }

        public void StopTracking()
        {
            _updateTimer?.Stop();
            _updateTimer = null;
            _logger.LogInformation("Stopped deck tracking");
        }

        private void OnUpdateTimerTick(object sender, EventArgs e)
        {
            try
            {
                // Try primary detection method first
                var matchInfo = _mindVisionService.GetMatchInfo();
                var selectedDeckId = _mindVisionService.GetSelectedDeckId();
                bool isInActualGame = false;
                
                // Log match info details
                if (matchInfo != null)
                {
                    _logger.LogDebug("DeckTrackingService - MatchInfo: GameType={GameType}, LocalPlayer={HasLocalPlayer}, SelectedDeckId={DeckId}",
                        matchInfo.GameType, matchInfo.LocalPlayer != null, selectedDeckId);
                    
                    // Primary detection: Check if we're in an actual game (not draft or menu)
                    isInActualGame = matchInfo.LocalPlayer != null && 
                                      (matchInfo.GameType == GameType.GT_ARENA || 
                                       matchInfo.GameType == GameType.GT_UNDERGROUND_ARENA ||
                                       matchInfo.GameType == GameType.GT_RANKED ||
                                       matchInfo.GameType == GameType.GT_CASUAL ||
                                       matchInfo.GameType == GameType.GT_VS_AI ||
                                       matchInfo.GameType == GameType.GT_VS_FRIEND) &&
                                      (selectedDeckId > 0 || matchInfo.GameType == GameType.GT_UNDERGROUND_ARENA); // Underground arena may not have selectedDeckId
                }
                else
                {
                    _logger.LogDebug("DeckTrackingService - MatchInfo is null, checking selected deck as fallback");
                    
                    // Fallback detection: Just check if we have a selected deck
                    // We can't check turn timer without match info, so just use deck selection
                    if (selectedDeckId > 0)
                    {
                        // We have a selected deck, might be in a game
                        isInActualGame = true;
                        _logger.LogInformation("DeckTrackingService - Selected deck detected, assuming in match (fallback method)");
                    }
                }
                
                _logger.LogDebug("DeckTrackingService - isInActualGame={IsInGame}, wasInMatch={WasInMatch}", isInActualGame, _isInMatch);
                
                if (isInActualGame)
                {
                    if (!_isInMatch)
                    {
                        // New match started
                        _isInMatch = true;
                        _currentMatch = matchInfo; // May be null if using fallback
                        _playedCards.Clear();
                        
                        // Get the deck being played
                        // For underground arena, try to get deck even without selectedDeckId
                        if (selectedDeckId.HasValue && selectedDeckId.Value > 0)
                        {
                            _currentDeck = _mindVisionService.GetActiveDeck(selectedDeckId.Value);
                        }
                        else if (matchInfo?.GameType == GameType.GT_UNDERGROUND_ARENA)
                        {
                            // Try to get arena deck without ID
                            _currentDeck = _mindVisionService.GetArenaDeck();
                            _logger.LogInformation("DeckTrackingService - Using GetArenaDeck() for Underground Arena");
                        }
                        
                        if (_currentDeck != null)
                        {
                            // Store original deck list (DeckList already contains string card IDs)
                            _originalDeckList = _currentDeck.DeckList.ToList();
                            
                            _logger.LogInformation($"Match started with deck: {_currentDeck.Name} ({_originalDeckList.Count} cards)");
                            _logger.LogInformation($"DeckTrackingService firing MatchStarted event - Using fallback: {matchInfo == null}");
                            
                            MatchStarted?.Invoke(this, new MatchEventArgs 
                            { 
                                MatchInfo = matchInfo ?? CreateFallbackMatchInfo(),
                                Deck = _currentDeck
                            });
                        }
                        else
                        {
                            _logger.LogWarning("DeckTrackingService - Match detected but no deck found");
                        }
                    }
                    
                    // Update deck state during match
                    UpdateDeckState();
                }
                else if (_isInMatch)
                {
                    // Match ended
                    _isInMatch = false;
                    _currentMatch = null;
                    _currentDeck = null;
                    _logger.LogInformation("Match ended - DeckTrackingService firing MatchEnded event");
                    
                    MatchEnded?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during deck tracking update");
            }
        }

        private void UpdateDeckState()
        {
            if (_currentDeck == null || _originalDeckList == null)
                return;

            try
            {
                // Get the current deck state from memory
                var deckId = _mindVisionService.GetSelectedDeckId();
                var currentDeckFromMemory = deckId.HasValue 
                    ? _mindVisionService.GetActiveDeck(deckId.Value)
                    : _mindVisionService.GetArenaDeck();
                
                if (currentDeckFromMemory != null)
                {
                    // Compare current deck with original to find played cards
                    var currentCards = currentDeckFromMemory.DeckList.ToList();
                    var originalCardsCopy = new List<string>(_originalDeckList);
                    
                    _playedCards.Clear();
                    
                    // Find which cards have been played by comparing counts
                    var checkedCards = new HashSet<string>();
                    foreach (var originalCard in _originalDeckList)
                    {
                        if (checkedCards.Contains(originalCard))
                            continue;
                            
                        checkedCards.Add(originalCard);
                        
                        var originalCount = _originalDeckList.Count(c => c == originalCard);
                        var currentCount = currentCards.Count(c => c == originalCard);
                        
                        if (currentCount < originalCount)
                        {
                            // This card has been played
                            for (int i = 0; i < originalCount - currentCount; i++)
                            {
                                _playedCards.Add(originalCard);
                            }
                        }
                    }
                    
                    _logger.LogDebug($"Current deck has {currentCards.Count} cards, {_playedCards.Count} cards have been played");
                }
                
                var remainingCards = new List<string>(_originalDeckList);
                foreach (var playedCard in _playedCards)
                {
                    remainingCards.Remove(playedCard);
                }
                
                _logger.LogDebug($"Deck state updated - {remainingCards.Count} cards remaining");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating deck state");
            }
        }

        public IDeck GetCurrentDeck() => _currentDeck;
        public IMatchInfo GetCurrentMatch() => _currentMatch;
        public bool IsInMatch() => _isInMatch;
        
        private IMatchInfo CreateFallbackMatchInfo()
        {
            // Create a minimal match info for fallback scenarios
            return new FallbackMatchInfo
            {
                GameType = GameType.GT_UNKNOWN,
                FormatType = GameFormat.FT_UNKNOWN,
                LocalPlayer = new FallbackPlayer { Name = "You" },
                OpposingPlayer = new FallbackPlayer { Name = "Opponent" }
            };
        }
    }
    
    // Minimal implementations for fallback scenario
    internal class FallbackMatchInfo : IMatchInfo
    {
        public GameType GameType { get; set; }
        public GameFormat FormatType { get; set; }
        public IPlayer LocalPlayer { get; set; }
        public IPlayer OpposingPlayer { get; set; }
        public int MissionId => 0;
        public int BoardDbId => 0;
        public int BrawlSeasonId => 0;
        public bool Spectator => false;
    }
    
    internal class FallbackPlayer : IPlayer
    {
        public string Name { get; set; }
        public int Id => 0;
        public int CardBackId => 0;
        public IRank Standard => null;
        public IRank Wild => null;
        public IRank Classic => null;
        public IRank Twist => null;
        public IAccount Account => null;
        public IBattleTag BattleTag => null;
    }
}