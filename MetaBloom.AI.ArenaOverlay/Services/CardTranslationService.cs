using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HackF5.UnitySpy.HearthstoneLib.Detail.CardTranslation;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service that wraps HSCardTranslator to provide card ID to name translation
    /// </summary>
    public class CardTranslationService : ICardTranslationService
    {
        private readonly ILogger<CardTranslationService> _logger;
        private HSCardTranslator _translator;
        private readonly object _lock = new object();

        public bool IsInitialized { get; private set; }

        public CardTranslationService(ILogger<CardTranslationService> logger)
        {
            _logger = logger;
        }

        public async Task InitializeAsync()
        {
            if (IsInitialized) 
            {
                _logger.LogDebug("Card translation service already initialized");
                return;
            }

            try
            {
                _logger.LogInformation("Initializing card translation service...");
                _translator = new HSCardTranslator();
                await _translator.InitializeAsync();
                IsInitialized = _translator.IsInitialized;
                
                if (IsInitialized)
                {
                    _logger.LogInformation("Card translation service initialized successfully");
                }
                else
                {
                    _logger.LogWarning("Card translation service initialized but translator not ready");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize card translation service");
                IsInitialized = false;
            }
        }

        public string TranslateCardId(string cardId)
        {
            if (!IsInitialized || string.IsNullOrEmpty(cardId))
            {
                return cardId;
            }

            try
            {
                lock (_lock)
                {
                    var translatedName = _translator.GetCardName(cardId);
                    
                    // Log only if different from original (successful translation)
                    if (translatedName != cardId)
                    {
                        _logger.LogDebug("Translated {CardId} to {CardName}", cardId, translatedName);
                    }
                    
                    return translatedName;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error translating card ID: {CardId}", cardId);
                return cardId;
            }
        }

        public List<string> TranslateCardIds(IEnumerable<string> cardIds)
        {
            if (!IsInitialized || cardIds == null)
            {
                return cardIds?.ToList() ?? new List<string>();
            }

            try
            {
                lock (_lock)
                {
                    var translated = new List<string>();
                    foreach (var cardId in cardIds)
                    {
                        translated.Add(_translator.GetCardName(cardId));
                    }
                    
                    _logger.LogDebug("Translated {Count} card IDs", translated.Count);
                    return translated;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error translating card IDs");
                return cardIds.ToList();
            }
        }

        public Dictionary<string, string> GetCardCache()
        {
            // For future statistics/export features
            // Could expose the translator's internal cache if needed
            return new Dictionary<string, string>();
        }
    }
}