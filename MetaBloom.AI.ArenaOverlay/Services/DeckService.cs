using System;
using System.Collections.Generic;
using System.Linq;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service implementation for managing deck state and tracking
    /// </summary>
    public class DeckService : IDeckService, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly ICoverageService _coverageService;
        private readonly ILogger<DeckService> _logger;
        private readonly List<IDisposable> _subscriptions = new();

        // Deck state
        private readonly List<string> _currentDeck = new();
        private string _heroClass;

        public DeckService(
            IEventBus eventBus,
            ICoverageService coverageService,
            ILogger<DeckService> logger)
        {
            _eventBus = eventBus;
            _coverageService = coverageService;
            _logger = logger;

            // Subscribe to events
            _subscriptions.Add(_eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected));
            _subscriptions.Add(_eventBus.Subscribe<UserPickedCardEvent>(OnUserPicked));
            _subscriptions.Add(_eventBus.Subscribe<DraftExitedEvent>(OnDraftExited));

            _logger.LogInformation("DeckService initialized");
        }

        public DeckSnapshot GetCurrentDeck()
        {
            var snapshot = new DeckSnapshot
            {
                Cards = new List<string>(_currentDeck),
                HeroClass = _heroClass,
                SnapshotTime = DateTime.Now
            };

            // Calculate mana curve
            snapshot.ManaCurve = GetManaCurve();

            return snapshot;
        }

        public void AddCardToDeck(string cardName)
        {
            if (string.IsNullOrEmpty(cardName))
                return;

            _currentDeck.Add(cardName);
            _logger.LogDebug("Added card to deck: {CardName} (Total: {Count})", 
                cardName, _currentDeck.Count);
        }

        public bool RemoveCardFromDeck(string cardName)
        {
            if (string.IsNullOrEmpty(cardName))
                return false;

            var removed = _currentDeck.Remove(cardName);
            if (removed)
            {
                _logger.LogDebug("Removed card from deck: {CardName} (Total: {Count})", 
                    cardName, _currentDeck.Count);
            }
            return removed;
        }

        public void SetDeck(List<string> cards, string heroClass)
        {
            _currentDeck.Clear();
            if (cards != null)
            {
                _currentDeck.AddRange(cards);
            }
            _heroClass = heroClass;

            _logger.LogInformation("Set deck with {Count} cards for {HeroClass}", 
                _currentDeck.Count, heroClass);
        }

        public void ClearDeck()
        {
            _currentDeck.Clear();
            _heroClass = null;
            _logger.LogInformation("Deck cleared");
        }

        public Dictionary<int, int> GetManaCurve()
        {
            var manaCurve = new Dictionary<int, int>();
            
            // Initialize buckets 0-7
            for (int i = 0; i <= 7; i++)
            {
                manaCurve[i] = 0;
            }

            foreach (var card in _currentDeck)
            {
                var manaCost = _coverageService.GetCardManaCost(card);
                var bucketKey = Math.Min(manaCost, 7); // 7+ goes in bucket 7
                manaCurve[bucketKey]++;
            }

            return manaCurve;
        }

        public DeckStatistics GetDeckStatistics()
        {
            var stats = new DeckStatistics
            {
                TotalCards = _currentDeck.Count,
                CalculatedAt = DateTime.Now
            };

            if (_currentDeck.Count == 0)
            {
                stats.AverageManaCost = 0;
                return stats;
            }

            // Calculate average mana cost
            var totalMana = 0;
            var rarityCounts = new Dictionary<string, int>
            {
                ["LEGENDARY"] = 0,
                ["EPIC"] = 0,
                ["RARE"] = 0,
                ["COMMON"] = 0
            };

            foreach (var card in _currentDeck)
            {
                var manaCost = _coverageService.GetCardManaCost(card);
                totalMana += manaCost;

                var rarity = _coverageService.GetCardRarity(card)?.ToUpper() ?? "COMMON";
                if (rarityCounts.ContainsKey(rarity))
                {
                    rarityCounts[rarity]++;
                }
            }

            stats.AverageManaCost = Math.Round((double)totalMana / _currentDeck.Count, 2);
            stats.RarityCounts = rarityCounts;

            // TODO: Add minion/spell/weapon counting when card type data is available
            stats.MinionsCount = 0;
            stats.SpellsCount = 0;
            stats.WeaponsCount = 0;

            return stats;
        }

        private void OnCardsDetected(CardsDetectedEvent evt)
        {
            try
            {
                // Sync deck with the event payload
                if (evt.Payload?.CurrentDeck != null)
                {
                    SetDeck(evt.Payload.CurrentDeck, evt.DeckClass);
                    _logger.LogInformation("Synced deck from CardsDetected: {Count} cards", 
                        _currentDeck.Count);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle cards detected event");
            }
        }

        private void OnUserPicked(UserPickedCardEvent evt)
        {
            // Note: Actual deck update happens in OnCardsDetected
            // This is just for logging
            _logger.LogDebug("User picked card: {CardName}", evt.CardName);
        }

        private void OnDraftExited(DraftExitedEvent evt)
        {
            _logger.LogInformation("Draft exited, clearing deck");
            ClearDeck();
        }

        public void Dispose()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription?.Dispose();
            }
            _subscriptions.Clear();
        }
    }
}