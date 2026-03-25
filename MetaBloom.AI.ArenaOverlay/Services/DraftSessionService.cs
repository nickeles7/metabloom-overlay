using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service implementation for managing draft session state
    /// </summary>
    public class DraftSessionService : IDraftSessionService, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly ICoverageService _coverageService;
        private readonly ISessionPersistence _persistence;
        private readonly IMindVisionService _mindVisionService;
        private readonly ILogger<DraftSessionService> _logger;
        private readonly List<IDisposable> _subscriptions = new();
        private Timer _autoSaveTimer;
        private bool _isDirty = false;
        private readonly object _sessionLock = new object();

        // Session state
        private CurrentPick _currentPick;
        private CurrentOptions _currentOptions;
        private readonly List<string> _pickedCards = new();
        private string _heroClass;
        private int _pickNumber;
        private string _sessionId;
        private bool _currentOptionsStale = false;  // Tracks if current hydration is stale after a pick
        
        // Persistence state
        private DraftSession _activeSession;
        private CardsDetectedEvent _lastCardsDetected;
        private readonly Dictionary<string, double> _lastScores = new();

        public DraftSessionService(
            IEventBus eventBus,
            ICoverageService coverageService,
            ISessionPersistence persistence,
            IMindVisionService mindVisionService,
            ILogger<DraftSessionService> logger)
        {
            _eventBus = eventBus;
            _coverageService = coverageService;
            _persistence = persistence;
            _mindVisionService = mindVisionService;
            _logger = logger;

            // Subscribe to events
            _subscriptions.Add(_eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected));
            _subscriptions.Add(_eventBus.Subscribe<UserPickedCardEvent>(OnUserPicked));
            _subscriptions.Add(_eventBus.Subscribe<DraftExitedEvent>(OnDraftExited));
            _subscriptions.Add(_eventBus.Subscribe<ScoresCalculatedEvent>(OnScoresCalculated));

            // Don't auto-restore on startup - wait for proper context validation
            // Generate new session ID for now
            _sessionId = GenerateSessionId();
            
            // Start auto-save timer (30 seconds)
            _autoSaveTimer = new Timer(AutoSave, null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
            
            _logger.LogInformation("DraftSessionService initialized with session ID: {SessionId}", _sessionId);
        }

        public bool TryGetCurrentPick(out CurrentPick pick)
        {
            pick = _currentPick;
            return pick != null;
        }

        public CurrentOptions GetCurrentOptions()
        {
            // Don't return stale options (after user has picked)
            if (_currentOptionsStale)
            {
                _logger.LogDebug("Current options are stale (user has picked), returning null");
                return null;
            }
            return _currentOptions;
        }

        public PickedCards GetPickedCards()
        {
            return new PickedCards { Cards = new List<string>(_pickedCards) };
        }

        public DeckSnapshot GetCurrentDeck()
        {
            var snapshot = new DeckSnapshot
            {
                Cards = new List<string>(_pickedCards),
                HeroClass = _heroClass,
                SnapshotTime = DateTime.Now
            };

            // Calculate mana curve
            var manaCurve = new Dictionary<int, int>();
            foreach (var card in _pickedCards)
            {
                var manaCost = _coverageService.GetCardManaCost(card);
                var bucketKey = Math.Min(manaCost, 7); // 7+ goes in bucket 7
                
                if (!manaCurve.ContainsKey(bucketKey))
                    manaCurve[bucketKey] = 0;
                manaCurve[bucketKey]++;
            }
            snapshot.ManaCurve = manaCurve;

            return snapshot;
        }

        public CoverageMetrics GetCoverageMetrics()
        {
            if (string.IsNullOrEmpty(_heroClass))
            {
                _logger.LogWarning("GetCoverageMetrics called but no hero class set");
                return new CoverageMetrics();
            }

            var coverage = _coverageService.GetCoverage(_heroClass);
            var metrics = new CoverageMetrics
            {
                HeroClass = _heroClass,
                TotalCards = _pickedCards.Count,
                CalculatedAt = DateTime.Now
            };

            foreach (var kvp in coverage)
            {
                var category = kvp.Value;
                metrics.Categories[category.Id] = new CategoryMetric
                {
                    Id = category.Id,
                    Title = category.Title,
                    Count = category.Count,
                    Status = category.Status,
                    Cards = category.Cards.Select(c => c.Name).ToList()
                };
            }

            return metrics;
        }

        public string GetHeroClass()
        {
            return _heroClass;
        }

        public int GetPickNumber()
        {
            return _pickNumber;
        }

        public void UpdateCurrentOptions(List<string> cardNames, int pickNumber, string heroClass)
        {
            _pickNumber = pickNumber;
            _heroClass = heroClass;

            _currentOptions = new CurrentOptions
            {
                CardNames = new List<string>(cardNames),
                PickNumber = pickNumber,
                Timestamp = DateTime.Now,
                OptionsHash = ComputeOptionsHash(cardNames)
            };

            _currentPick = new CurrentPick
            {
                PickNumber = pickNumber,
                HeroClass = heroClass,
                Options = new List<string>(cardNames),
                Timestamp = DateTime.Now
            };

            _logger.LogInformation("Updated current options: Pick #{PickNumber}, Hash: {Hash}, Cards: [{Cards}]",
                pickNumber, _currentOptions.OptionsHash, string.Join(", ", cardNames));
        }

        public void RecordCardPick(string cardName)
        {
            if (string.IsNullOrEmpty(cardName))
                return;

            _pickedCards.Add(cardName);
            
            // Update coverage tracking
            if (!string.IsNullOrEmpty(_heroClass))
            {
                _coverageService.AddCard(cardName, _heroClass);
            }

            _logger.LogInformation("Recorded card pick: {CardName} (Total: {Count})", 
                cardName, _pickedCards.Count);
        }

        public void ClearSession()
        {
            lock (_sessionLock)
            {
                _currentPick = null;
                _currentOptions = null;
                _currentOptionsStale = false;  // Reset stale flag
                _pickedCards.Clear();
                _heroClass = null;
                _pickNumber = 0;
                _sessionId = GenerateSessionId();
                _lastCardsDetected = null;
                _lastScores.Clear();
                _activeSession = null;
                _isDirty = false;
                
                _coverageService.ClearCoverage();
                _persistence.DeleteActive();

                _logger.LogInformation("Session cleared, new session ID: {SessionId}", _sessionId);
            }
        }

        public string GetSessionId()
        {
            return _sessionId;
        }

        private void OnCardsDetected(CardsDetectedEvent evt)
        {
            try
            {
                lock (_sessionLock)
                {
                    // Clear stale flag - we have fresh options now
                    _currentOptionsStale = false;
                    _logger.LogDebug("New cards detected - clearing stale flag for pick #{PickNumber}", evt.PickNumber);
                    
                    // Cache for late subscribers
                    _lastCardsDetected = evt;
                    
                    // Update current options
                    UpdateCurrentOptions(evt.CardOptions, evt.PickNumber, evt.DeckClass);

                    // Sync picked cards with the actual deck from the event
                    if (evt.Payload?.CurrentDeck != null)
                    {
                        _pickedCards.Clear();
                        _pickedCards.AddRange(evt.Payload.CurrentDeck);
                        
                        _logger.LogInformation("Synced picked cards from event: {Count} cards", 
                            _pickedCards.Count);
                    }
                    
                    // Update session
                    if (_activeSession == null)
                    {
                        _activeSession = new DraftSession
                        {
                            SessionId = _sessionId,
                            HeroClass = evt.DeckClass,
                            StartTime = DateTime.Now,
                            IsActive = true
                        };
                    }
                    
                    _activeSession.CurrentPick = evt.PickNumber;
                    _activeSession.CurrentOptions = new List<string>(evt.CardOptions);
                    _activeSession.CurrentDeck = new List<string>(_pickedCards);
                    _activeSession.EnhancedCardData = evt.Payload;
                    
                    // Store for late subscribers
                    _activeSession.LastCardsDetected = new CardsDetectedEventData
                    {
                        CardOptions = evt.CardOptions,
                        PickNumber = evt.PickNumber,
                        DeckClass = evt.DeckClass,
                        EnhancedPayload = evt.Payload,
                        Timestamp = DateTime.Now
                    };
                    
                    // Mark as dirty for auto-save
                    _isDirty = true;
                    
                    // Save immediately on cards detected
                    SaveSessionInternal();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle cards detected event");
            }
        }

        private void OnUserPicked(UserPickedCardEvent evt)
        {
            try
            {
                lock (_sessionLock)
                {
                    // Mark current hydration as stale since user has picked
                    _currentOptionsStale = true;
                    _logger.LogDebug("User picked {CardName} - marking current options as stale", evt.CardName);
                    
                    // Record the pick
                    RecordCardPick(evt.CardName);
                    
                    // Add to pick chronicle
                    if (_activeSession != null && _currentOptions != null)
                    {
                        var pickRecord = new PickRecord
                        {
                            PickNumber = _pickNumber,
                            Options = new List<string>(_currentOptions.CardNames),
                            Chosen = evt.CardName,
                            Timestamp = DateTime.Now,
                            DeckSnapshot = new List<string>(_pickedCards),
                            Scores = new Dictionary<string, double>(_lastScores)
                        };
                        
                        _activeSession.PickHistory.Add(pickRecord);
                        _logger.LogInformation("Added pick #{PickNumber} to chronicle: {Card}",
                            _pickNumber, evt.CardName);
                        
                        // Mark dirty and save
                        _isDirty = true;
                        SaveSessionInternal();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle user picked event");
            }
        }
        
        private void OnScoresCalculated(ScoresCalculatedEvent evt)
        {
            try
            {
                lock (_sessionLock)
                {
                    // Cache scores for pick chronicle
                    _lastScores.Clear();
                    if (evt.Scores != null)
                    {
                        foreach (var kvp in evt.Scores)
                        {
                            _lastScores[kvp.Key] = kvp.Value;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle scores calculated event");
            }
        }

        private void OnDraftExited(DraftExitedEvent evt)
        {
            _logger.LogInformation("Draft exited, archiving session");
            
            lock (_sessionLock)
            {
                if (_activeSession != null)
                {
                    _activeSession.IsActive = false;
                    _persistence.Archive(_activeSession);
                }
                
                ClearSession();
            }
        }

        private string ComputeOptionsHash(List<string> cardNames)
        {
            if (cardNames == null || cardNames.Count == 0)
                return "empty";

            // Sort names to ensure consistent hashing
            var sortedNames = string.Join("|", cardNames.OrderBy(n => n));
            
            using (var sha256 = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(sortedNames);
                var hash = sha256.ComputeHash(bytes);
                return Convert.ToBase64String(hash).Substring(0, 8); // Short hash for logging
            }
        }

        private string GenerateSessionId()
        {
            return $"draft_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString().Substring(0, 8)}";
        }

        // New persistence methods
        
        public CardsDetectedEvent GetLastCardsDetected()
        {
            lock (_sessionLock)
            {
                return _lastCardsDetected;
            }
        }
        
        public bool TryGetLastCardsDetected(out CardsDetectedEvent evt)
        {
            lock (_sessionLock)
            {
                evt = _lastCardsDetected;
                return evt != null;
            }
        }
        
        public List<PickRecord> GetPickChronicle()
        {
            lock (_sessionLock)
            {
                return _activeSession?.PickHistory ?? new List<PickRecord>();
            }
        }
        
        public bool HasActiveSession()
        {
            lock (_sessionLock)
            {
                return _activeSession != null && _activeSession.IsActive;
            }
        }
        
        public void SaveSession()
        {
            lock (_sessionLock)
            {
                SaveSessionInternal();
            }
        }
        
        public bool RestoreSession()
        {
            try
            {
                var session = _persistence.Load();
                if (session != null && session.IsActive && !session.IsExpired())
                {
                    lock (_sessionLock)
                    {
                        _activeSession = session;
                        _sessionId = session.SessionId;
                        _heroClass = session.HeroClass;
                        _pickNumber = session.CurrentPick;
                        
                        // Restore deck
                        _pickedCards.Clear();
                        if (session.CurrentDeck != null)
                        {
                            _pickedCards.AddRange(session.CurrentDeck);
                        }
                        
                        // Restore current options
                        if (session.CurrentOptions != null && session.CurrentOptions.Count > 0)
                        {
                            _currentOptions = new CurrentOptions
                            {
                                CardNames = session.CurrentOptions,
                                PickNumber = session.CurrentPick,
                                Timestamp = session.LastActivity
                            };
                        }
                        
                        // Restore last cards detected for late subscribers
                        if (session.LastCardsDetected != null)
                        {
                            _lastCardsDetected = new CardsDetectedEvent(
                                new CardPayload
                                {
                                    CardNames = session.LastCardsDetected.CardOptions,
                                    PickNumber = session.LastCardsDetected.PickNumber,
                                    DeckClass = session.LastCardsDetected.DeckClass,
                                    CurrentDeck = session.CurrentDeck
                                });
                        }
                        
                        _logger.LogInformation("Session restored: {SessionId}, Pick {Pick}/30",
                            _sessionId, _pickNumber);
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to restore session");
            }
            
            return false;
        }
        
        /// <summary>
        /// Restores session only if we're in a valid draft context
        /// This prevents eager restoration when app starts before Hearthstone or during hero selection
        /// </summary>
        public bool RestoreIfValidContext()
        {
            try
            {
                // Only restore if we're actually in a draft
                if (!_mindVisionService.IsInArenaDraft())
                {
                    _logger.LogDebug("Not in arena draft, skipping session restoration");
                    return false;
                }
                
                // Check if saved session exists and matches current context
                var session = _persistence.Load();
                if (session == null || !session.IsActive || session.IsExpired())
                {
                    _logger.LogDebug("No valid session to restore");
                    return false;
                }
                
                // Validate hero class matches if we're in card selection
                if (_mindVisionService.IsInArenaCardSelection())
                {
                    var currentHeroClass = GetCurrentHeroClassFromMindVision();
                    if (!string.IsNullOrEmpty(currentHeroClass) && 
                        !string.IsNullOrEmpty(session.HeroClass) &&
                        session.HeroClass != currentHeroClass)
                    {
                        _logger.LogWarning("Session hero class {SessionHero} doesn't match current {CurrentHero}, not restoring",
                            session.HeroClass, currentHeroClass);
                        return false;
                    }
                }
                
                // Context is valid, restore the session
                _logger.LogInformation("Valid draft context detected, restoring session");
                return RestoreSession();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to restore session with context validation");
                return false;
            }
        }
        
        private string GetCurrentHeroClassFromMindVision()
        {
            // This would need to be implemented based on how MindVision exposes hero class
            // For now, return null to allow restoration without hero validation
            return null;
        }
        
        private void SaveSessionInternal()
        {
            if (_activeSession != null && _isDirty)
            {
                try
                {
                    _persistence.Save(_activeSession);
                    _isDirty = false;
                    _logger.LogDebug("Session saved to disk");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to save session");
                }
            }
        }
        
        private void AutoSave(object state)
        {
            lock (_sessionLock)
            {
                if (_isDirty)
                {
                    SaveSessionInternal();
                }
            }
        }
        
        public void Dispose()
        {
            // Save before disposing
            lock (_sessionLock)
            {
                SaveSessionInternal();
            }
            
            _autoSaveTimer?.Dispose();
            
            foreach (var subscription in _subscriptions)
            {
                subscription?.Dispose();
            }
            _subscriptions.Clear();
        }
    }
}