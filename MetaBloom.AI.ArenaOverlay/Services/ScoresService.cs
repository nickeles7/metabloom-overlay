using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service implementation for managing and retrieving card scores
    /// </summary>
    public class ScoresService : IScoresService, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly ILogger<ScoresService> _logger;
        private readonly List<IDisposable> _subscriptions = new();

        // Score storage - keyed by options hash
        private readonly Dictionary<string, Scores> _scoreCache = new();
        private Scores _lastScores;
        private string _lastOptionsHash;

        public ScoresService(
            IEventBus eventBus,
            ILogger<ScoresService> logger)
        {
            _eventBus = eventBus;
            _logger = logger;

            // Subscribe to score events
            _subscriptions.Add(_eventBus.Subscribe<ScoreDataReadyEvent>(OnScoreDataReady));
            _subscriptions.Add(_eventBus.Subscribe<DraftExitedEvent>(OnDraftExited));

            _logger.LogInformation("ScoresService initialized");
        }

        public Scores GetLatestScoresFor(CurrentOptions options)
        {
            if (options == null)
                return null;

            var hash = ComputeOptionsHash(options);
            
            if (_scoreCache.TryGetValue(hash, out var scores))
            {
                _logger.LogDebug("Found cached scores for hash: {Hash}", hash);
                return scores;
            }

            _logger.LogDebug("No cached scores found for hash: {Hash}", hash);
            return null;
        }

        public bool TryGetLastScores(out Scores scores)
        {
            scores = _lastScores;
            return scores != null;
        }

        public string ComputeOptionsHash(CurrentOptions options)
        {
            if (options?.CardNames == null || options.CardNames.Count == 0)
                return "empty";

            return ComputeOptionsHash(options.CardNames);
        }

        public string ComputeOptionsHash(List<string> cardNames)
        {
            if (cardNames == null || cardNames.Count == 0)
                return "empty";

            // Sort names to ensure consistent hashing
            var sortedNames = string.Join("|", cardNames.OrderBy(n => n));
            
            using (var sha256 = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(sortedNames);
                var hash = sha256.ComputeHash(bytes);
                return Convert.ToBase64String(hash).Substring(0, 8);
            }
        }

        public void StoreScores(CurrentOptions options, Scores scores)
        {
            if (options == null || scores == null)
                return;

            var hash = ComputeOptionsHash(options);
            StoreScores(hash, scores);
        }

        public void StoreScores(string optionsHash, Scores scores)
        {
            if (string.IsNullOrEmpty(optionsHash) || scores == null)
                return;

            // SINGLE SOURCE OF TRUTH: Clear previous turn's scores when new options arrive
            // This prevents accumulation of historical states
            if (_lastOptionsHash != optionsHash)
            {
                _logger.LogDebug("New options detected (hash: {NewHash}), clearing previous turn data (hash: {OldHash})",
                    optionsHash, _lastOptionsHash);
                _scoreCache.Clear();
            }

            scores.OptionsHash = optionsHash;
            _scoreCache[optionsHash] = scores;
            _lastScores = scores;
            _lastOptionsHash = optionsHash;

            _logger.LogInformation("Stored scores for hash: {Hash}, Recommended: {Card} (Index: {Index})",
                optionsHash, scores.RecommendedCard, scores.RecommendedIndex);

            // With single source of truth, we should only have 1 entry at a time
            // but keep a safety check just in case
            if (_scoreCache.Count > 1)
            {
                _logger.LogWarning("Score cache has {Count} entries when it should only have 1", _scoreCache.Count);
            }
        }

        public void ClearScores()
        {
            _scoreCache.Clear();
            _lastScores = null;
            _lastOptionsHash = null;
            _logger.LogInformation("Cleared all score cache");
        }

        public Scores GetScoresByHash(string optionsHash)
        {
            if (string.IsNullOrEmpty(optionsHash))
                return null;

            return _scoreCache.TryGetValue(optionsHash, out var scores) ? scores : null;
        }

        public bool HasScoresForHash(string optionsHash)
        {
            return !string.IsNullOrEmpty(optionsHash) && _scoreCache.ContainsKey(optionsHash);
        }

        private void OnScoreDataReady(ScoreDataReadyEvent evt)
        {
            try
            {
                if (evt.Scores == null || evt.CardNames == null)
                    return;

                // Create Scores object from the event
                var scores = new Scores
                {
                    CardScores = evt.Scores,
                    RecommendedIndex = evt.RecommendedIndex,
                    EnhancedCardData = evt.EnhancedCards,
                    PickPhase = evt.PickPhase,
                    DeckAnalysis = evt.DeckAnalysis,
                    CalculatedAt = DateTime.Now
                };

                // Find recommended card name
                if (evt.RecommendedIndex >= 0 && evt.RecommendedIndex < evt.CardNames.Count)
                {
                    scores.RecommendedCard = evt.CardNames[evt.RecommendedIndex];
                }

                // Compute hash and store
                var hash = ComputeOptionsHash(evt.CardNames);
                StoreScores(hash, scores);

                _logger.LogInformation("Processed ScoreDataReady event - Hash: {Hash}, Cards: [{Cards}]",
                    hash, string.Join(", ", evt.CardNames));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle score data ready event");
            }
        }

        private void OnDraftExited(DraftExitedEvent evt)
        {
            _logger.LogInformation("Draft exited, clearing score cache");
            ClearScores();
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