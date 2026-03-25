using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json;
using HackF5.UnitySpy.HearthstoneLib;

namespace HackF5.UnitySpy.HearthstoneLib.Detail.CardTranslation
{
    /// <summary>
    /// Translates Hearthstone card IDs to user-friendly card information using the HearthstoneJSON API
    /// </summary>
    public class HSCardTranslator
    {
        // Static HttpClient for all instances to share (best practice for HttpClient)
        private static readonly HttpClient httpClient = new HttpClient();
        
        // Static card data shared across all instances (no need to download multiple times)
        private static Dictionary<string, string> sharedIdToNameLookup; // Simple ID -> Name mapping
        private static Dictionary<string, HSCardInfo> sharedCardIndex;   // Full card info
        private static bool sharedDataInitialized = false;
        private static readonly object sharedLockObject = new object();
        
        // Instance fields
        private readonly string locale;
        
        // Initialize HttpClient only once
        static HSCardTranslator()
        {
            httpClient.Timeout = TimeSpan.FromSeconds(30);
        }

        public HSCardTranslator(string locale = "enUS")
        {
            this.locale = locale;
        }

        /// <summary>
        /// Initialize the card database by downloading from HearthstoneJSON API
        /// </summary>
        public async Task InitializeAsync()
        {
            // Check if shared data is already initialized
            if (sharedDataInitialized)
            {
                Logger.Log("Card database already initialized by another instance, skipping...");
                return;
            }

            // Use double-check locking pattern for thread safety
            lock (sharedLockObject)
            {
                if (sharedDataInitialized)
                {
                    Logger.Log("Card database already initialized (double-check), skipping...");
                    return;
                }
            }

            try
            {
                var url = $"https://api.hearthstonejson.com/v1/latest/{locale}/cards.collectible.json";
                Logger.Log($"Downloading card database from: {url}");

                var response = await httpClient.GetAsync(url);
                Logger.Log($"HTTP Response Status: {response.StatusCode}");

                if (!response.IsSuccessStatusCode)
                {
                    Logger.Log($"HTTP request failed with status: {response.StatusCode} - {response.ReasonPhrase}");
                    throw new HttpRequestException($"API request failed: {response.StatusCode} - {response.ReasonPhrase}");
                }

                var jsonContent = await response.Content.ReadAsStringAsync();
                Logger.Log($"Downloaded JSON content length: {jsonContent.Length} characters");

                if (string.IsNullOrEmpty(jsonContent))
                {
                    throw new InvalidOperationException("Received empty response from HearthstoneJSON API");
                }

                var cards = JsonConvert.DeserializeObject<List<HSCardData>>(jsonContent);
                Logger.Log($"Deserialized {cards?.Count ?? 0} cards from JSON");

                if (cards == null || cards.Count == 0)
                {
                    throw new InvalidOperationException("No cards found in API response");
                }

                // Build both the simple ID->Name lookup and full card info
                lock (sharedLockObject)
                {
                    sharedCardIndex = new Dictionary<string, HSCardInfo>();
                    sharedIdToNameLookup = new Dictionary<string, string>();
                    var validCardCount = 0;

                    foreach (var card in cards)
                    {
                        if (!string.IsNullOrEmpty(card.id) && !string.IsNullOrEmpty(card.name))
                        {
                            // Simple ID to Name mapping for fast lookups - this is the key part!
                            sharedIdToNameLookup[card.id] = card.name;

                            // Full card info for detailed lookups
                            sharedCardIndex[card.id] = new HSCardInfo
                            {
                                Id = card.id,
                                Name = card.name,
                                Cost = card.cost,
                                Type = card.type,
                                Rarity = card.rarity,
                                CardClass = card.cardClass,
                                Attack = card.attack,
                                Health = card.health,
                                Text = card.text
                            };
                            validCardCount++;
                        }
                    }

                    sharedDataInitialized = true;
                    
                    Logger.Log($"Card database initialized successfully with {validCardCount} valid cards out of {cards.Count} total");

                    // Log some sample cards for debugging
                    var sampleCards = sharedCardIndex.Take(5).ToList();
                    Logger.Log("Sample cards loaded:");
                    foreach (var kvp in sampleCards)
                    {
                        Logger.Log($"  {kvp.Key} -> {kvp.Value.Name} ({kvp.Value.Cost} mana)");
                    }
                } // End of lock block

                // Test with some known card IDs
                TestKnownCards();
            }
            catch (Exception ex)
            {
                lock (sharedLockObject)
                {
                    sharedDataInitialized = false;
                }
                Logger.Log($"Failed to initialize card database: {ex.Message}");
                Logger.Log($"Exception type: {ex.GetType().Name}");
                Logger.Log($"Stack trace: {ex.StackTrace}");

                if (ex.InnerException != null)
                {
                    Logger.Log($"Inner exception: {ex.InnerException.Message}");
                }

                throw;
            }
        }

        /// <summary>
        /// Look up card information by card ID
        /// </summary>
        public HSCardInfo Lookup(string cardId)
        {
            if (!sharedDataInitialized)
            {
                Logger.Log("Card database not initialized. Call InitializeAsync() first.");
                return null;
            }

            if (string.IsNullOrEmpty(cardId))
            {
                Logger.Log("Card ID is null or empty");
                return null;
            }

            HSCardInfo card = null;
            
            // Thread-safe access to sharedCardIndex for ALL operations
            lock (sharedLockObject)
            {
                sharedCardIndex.TryGetValue(cardId, out card);
                
                if (card == null)
                {
                    Logger.Log($"Card ID '{cardId}' not found in database of {sharedCardIndex.Count} cards");

                    // Log some similar card IDs for debugging
                    var similarCards = sharedCardIndex.Keys.Where(k => k.Contains(cardId.Substring(0, Math.Min(3, cardId.Length)))).Take(3);
                    if (similarCards.Any())
                    {
                        Logger.Log($"Similar card IDs found: {string.Join(", ", similarCards)}");
                    }
                }
                else
                {
                    Logger.Log($"Successfully found card: {cardId} -> {card.Name}");
                }
            }

            return card;
        }

        /// <summary>
        /// Translate a list of ArenaCardOption to include user-friendly names
        /// </summary>
        public List<TranslatedArenaCardOption> TranslateCardOptions(List<ArenaCardOption> cardOptions)
        {
            if (!sharedDataInitialized)
            {
                Logger.Log("Card database not initialized. Call InitializeAsync() first.");
                return null;
            }

            if (cardOptions == null)
                return null;

            var translatedOptions = new List<TranslatedArenaCardOption>();
            
            foreach (var option in cardOptions)
            {
                var mainCard = Lookup(option.CardId);
                var translatedPackageCards = new List<HSCardInfo>();
                
                if (option.PackageCardIds != null)
                {
                    foreach (var packageCardId in option.PackageCardIds)
                    {
                        var packageCard = Lookup(packageCardId);
                        if (packageCard != null)
                        {
                            translatedPackageCards.Add(packageCard);
                        }
                    }
                }

                translatedOptions.Add(new TranslatedArenaCardOption
                {
                    OriginalOption = option,
                    MainCard = mainCard,
                    PackageCards = translatedPackageCards
                });
            }

            return translatedOptions;
        }

        /// <summary>
        /// Get a simple display name for a card ID
        /// </summary>
        public string GetCardName(string cardId)
        {
            var card = Lookup(cardId);
            return card?.Name ?? cardId; // Return original ID if not found
        }

        /// <summary>
        /// Translate memory ID to card name - follows the exact pattern requested
        /// This is the main translation function that should be used everywhere
        /// </summary>
        public string TranslateId(string memoryId)
        {
            if (!sharedDataInitialized)
            {
                Logger.Log($"TranslateId called but translator not initialized: {memoryId}");
                return memoryId;
            }

            if (string.IsNullOrEmpty(memoryId))
            {
                return memoryId;
            }

            // Use the simple lookup dictionary for fast translation
            if (sharedIdToNameLookup.TryGetValue(memoryId, out string cardName))
            {
                Logger.Log($"TranslateId SUCCESS: {memoryId} -> {cardName}");
                return cardName;
            }

            Logger.Log($"TranslateId NOT FOUND: {memoryId}");
            return memoryId; // Return original ID if not found
        }

        /// <summary>
        /// Check if the translator is ready to use
        /// </summary>
        public bool IsInitialized => sharedDataInitialized;

        /// <summary>
        /// Test with some known card IDs to verify the database is working
        /// </summary>
        private void TestKnownCards()
        {
            var testCards = new[] {
                "CS2_235",   // Northshire Cleric (Classic)
                "CS2_200",   // Boulderfist Ogre (Classic)
                "AT_001",    // Flame Lance (TGT)
                "BT_717",    // Burrowing Scorpid (Outland)
                "EDR_494"    // Recent card
            };

            Logger.Log("Testing known card IDs:");
            foreach (var cardId in testCards)
            {
                var card = Lookup(cardId);
                if (card != null)
                {
                    Logger.Log($"  ✓ {cardId} -> {card.Name} ({card.Cost} mana)");
                }
                else
                {
                    Logger.Log($"  ✗ {cardId} -> NOT FOUND");
                }
            }
        }
    }

    /// <summary>
    /// Raw card data structure from HearthstoneJSON API
    /// </summary>
    internal class HSCardData
    {
        public string id { get; set; }
        public string name { get; set; }
        public int? cost { get; set; }
        public string type { get; set; }
        public string rarity { get; set; }
        public string cardClass { get; set; }
        public int? attack { get; set; }
        public int? health { get; set; }
        public string text { get; set; }
    }

    /// <summary>
    /// Processed card information for easy consumption
    /// </summary>
    public class HSCardInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int? Cost { get; set; }
        public string Type { get; set; }
        public string Rarity { get; set; }
        public string CardClass { get; set; }
        public int? Attack { get; set; }
        public int? Health { get; set; }
        public string Text { get; set; }

        public override string ToString()
        {
            var parts = new List<string> { Name };
            
            if (Cost.HasValue)
                parts.Add($"{Cost} mana");
            
            if (Attack.HasValue && Health.HasValue)
                parts.Add($"{Attack}/{Health}");
            else if (Attack.HasValue)
                parts.Add($"{Attack} attack");
            else if (Health.HasValue)
                parts.Add($"{Health} health");

            if (!string.IsNullOrEmpty(Type))
                parts.Add(Type);

            return string.Join(" - ", parts);
        }
    }

    /// <summary>
    /// Arena card option with translated card information
    /// </summary>
    public class TranslatedArenaCardOption
    {
        public ArenaCardOption OriginalOption { get; set; }
        public HSCardInfo MainCard { get; set; }
        public List<HSCardInfo> PackageCards { get; set; }

        public override string ToString()
        {
            var result = MainCard?.ToString() ?? OriginalOption.CardId;
            
            if (PackageCards != null && PackageCards.Count > 0)
            {
                result += " (Package: " + string.Join(", ", PackageCards.ConvertAll(c => c.Name)) + ")";
            }
            
            return result;
        }
    }
}
