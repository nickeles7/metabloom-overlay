using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    public class CoverageService : ICoverageService
    {
        private readonly ILogger<CoverageService> _logger;
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;
        private readonly Dictionary<string, Dictionary<string, CoverageCategory>> _coverageData;
        private readonly Dictionary<string, List<string>> _cardBucketMappings;
        private readonly Dictionary<string, int> _cardManaCosts;
        private readonly Dictionary<string, string> _cardRarities;
        private readonly string _coverageJsonPath;
        private readonly string _allCardsJsonPath;
        private readonly string _lambdaEndpoint;
        private bool _useCloudTemplates;

        public CoverageService(ILogger<CoverageService> logger, IConfiguration configuration, HttpClient httpClient)
        {
            _logger = logger;
            _configuration = configuration;
            _httpClient = httpClient;
            _coverageData = new Dictionary<string, Dictionary<string, CoverageCategory>>();
            _cardBucketMappings = new Dictionary<string, List<string>>();
            _cardManaCosts = new Dictionary<string, int>();
            _cardRarities = new Dictionary<string, string>();
            
            // Configure cloud endpoint
            _lambdaEndpoint = _configuration["CloudCoverage:Endpoint"] 
                ?? throw new InvalidOperationException("CloudCoverage:Endpoint not configured in appsettings.json");
            _useCloudTemplates = bool.Parse(_configuration["CloudCoverage:Enabled"] ?? "false");
            
            // Paths to JSON files (no longer used - data comes from Lambda)
            _coverageJsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Python", "deck-coverage.json");
            _allCardsJsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Python", "card_data", "all_cards.json");
            
            // Initialize with default structure (no longer loading from files)
            InitializeDefaultStructures();
            
            _logger.LogInformation("CoverageService initialized with default structures - data will be populated from Lambda");
        }
        
        private void InitializeDefaultStructures()
        {
            // Initialize empty structures - will be populated from Lambda
            // No need to load from files anymore
            _logger.LogInformation("Initializing default coverage structures");
            
            // Create basic structure for all classes (will be populated as needed)
            var heroClasses = new[] { "mage", "warrior", "priest", "rogue", "hunter", 
                                      "shaman", "paladin", "warlock", "druid", "demon-hunter", "death-knight" };
            
            foreach (var heroClass in heroClasses)
            {
                // Structure will be created on-demand when EnsureCoverageStructure is called
                _logger.LogDebug($"Class {heroClass} will use on-demand structure creation");
            }
        }

        private async Task InitializeCoverageStructureAsync()
        {
            try
            {
                if (_useCloudTemplates)
                {
                    // Try to load from cloud database first
                    _logger.LogInformation("Loading coverage templates from cloud database...");
                    var success = await LoadCoverageTemplatesFromCloud();
                    
                    if (!success)
                    {
                        _logger.LogWarning("Failed to load from cloud, falling back to local JSON");
                        LoadCoverageTemplatesFromLocal();
                    }
                }
                else
                {
                    // Use local JSON file
                    LoadCoverageTemplatesFromLocal();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize coverage structure, using fallback");
                LoadCoverageTemplatesFromLocal();
            }
        }

        private async Task<bool> LoadCoverageTemplatesFromCloud()
        {
            try
            {
                _httpClient.Timeout = TimeSpan.FromSeconds(5);
                var response = await _httpClient.GetAsync(_lambdaEndpoint);
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning($"Cloud coverage templates request failed: {response.StatusCode}");
                    return false;
                }

                var json = await response.Content.ReadAsStringAsync();
                var templates = JsonConvert.DeserializeObject<CoverageTemplateResponse>(json);
                
                if (templates?.Templates == null || !templates.Templates.Any())
                {
                    _logger.LogWarning("No coverage templates received from cloud");
                    return false;
                }

                // Process cloud templates into our structure
                foreach (var template in templates.Templates)
                {
                    var normalizedClass = NormalizeHeroClass(template.ClassName);
                    
                    if (!_coverageData.ContainsKey(normalizedClass))
                    {
                        _coverageData[normalizedClass] = new Dictionary<string, CoverageCategory>();
                    }
                    
                    _coverageData[normalizedClass][template.CategoryName] = new CoverageCategory
                    {
                        Id = template.CategoryName,
                        Title = template.CategoryTitle,
                        Cards = new List<CoverageCard>(),
                        Status = CoverageStatus.Empty,
                        Priority = template.DisplayOrder
                    };
                }
                
                _logger.LogInformation($"Loaded {templates.Templates.Count} coverage templates from cloud for {_coverageData.Count} classes");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading coverage templates from cloud");
                return false;
            }
        }

        private void LoadCoverageTemplatesFromLocal()
        {
            try
            {
                // Load the coverage structure from deck-coverage.json
                if (File.Exists(_coverageJsonPath))
                {
                    var json = File.ReadAllText(_coverageJsonPath);
                    var coverageStructure = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, CoverageJsonItem>>>(json);

                    foreach (var heroClass in coverageStructure.Keys)
                    {
                        var normalizedClass = NormalizeHeroClass(heroClass);
                        _coverageData[normalizedClass] = new Dictionary<string, CoverageCategory>();

                        var priority = 0;
                        foreach (var kvp in coverageStructure[heroClass])
                        {
                            _coverageData[normalizedClass][kvp.Key] = new CoverageCategory
                            {
                                Id = kvp.Key,
                                Title = kvp.Value.Title,
                                Cards = new List<CoverageCard>(),
                                Status = CoverageStatus.Empty,
                                Priority = GetCategoryPriority(kvp.Key, priority++)
                            };
                        }
                    }
                    
                    _logger.LogInformation($"Initialized coverage structure from local JSON for {_coverageData.Count} classes");
                }
                else
                {
                    _logger.LogWarning($"Coverage structure file not found at {_coverageJsonPath}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load coverage structure from local file");
            }
        }

        public void LoadCardBuckets()
        {
            // No longer loading from local JSON - data comes from Lambda
            _logger.LogDebug("LoadCardBuckets called but skipping - data now comes from Lambda");
            return;
            
            /* DEPRECATED - Keeping for reference
            try
            {
                if (File.Exists(_allCardsJsonPath))
                {
                    var json = File.ReadAllText(_allCardsJsonPath);
                    
                    // The JSON has a nested structure with version and classes
                    var allCardsRoot = System.Text.Json.JsonSerializer.Deserialize<AllCardsRoot>(json);
                    
                    if (allCardsRoot?.Classes == null)
                    {
                        _logger.LogWarning("Failed to parse all_cards.json structure");
                        return;
                    }

                    // Iterate through all classes and their cards
                    foreach (var heroClass in allCardsRoot.Classes.Values)
                    {
                        if (heroClass.Cards == null) continue;
                        
                        foreach (var card in heroClass.Cards)
                        {
                            if (!string.IsNullOrEmpty(card.Name))
                            {
                                if (card.Coverage != null && card.Coverage.Count > 0)
                                {
                                    _cardBucketMappings[card.Name] = card.Coverage;
                                }
                                _cardManaCosts[card.Name] = card.ManaCost;
                                _cardRarities[card.Name] = card.Rarity ?? "COMMON";
                            }
                        }
                    }
                    
                    _logger.LogInformation($"Loaded bucket mappings for {_cardBucketMappings.Count} cards");
                    _logger.LogDebug($"Sample card mappings:");
                    int sampleCount = 0;
                    foreach (var kvp in _cardBucketMappings.Take(5))
                    {
                        _logger.LogDebug($"  - {kvp.Key}: [{string.Join(", ", kvp.Value)}]");
                        sampleCount++;
                    }
                }
                else
                {
                    _logger.LogWarning($"All cards file not found at {_allCardsJsonPath}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load card bucket mappings");
            }
            */
        }

        public void UpdateCardMetadata(string cardName, int manaCost, string rarity)
        {
            if (!string.IsNullOrEmpty(cardName))
            {
                _cardManaCosts[cardName] = manaCost;
                _cardRarities[cardName] = rarity ?? "COMMON";
                _logger.LogDebug($"Cached metadata for {cardName}: {manaCost} mana, {rarity}");
            }
        }
        
        public void UpdateCardBuckets(string cardName, List<string> buckets)
        {
            if (!string.IsNullOrEmpty(cardName) && buckets != null && buckets.Count > 0)
            {
                _cardBucketMappings[cardName] = buckets;
                _logger.LogDebug($"Cached coverage buckets for {cardName}: [{string.Join(", ", buckets)}]");
            }
        }
        
        public void EnsureCoverageStructure(string heroClass)
        {
            var normalizedClass = NormalizeHeroClass(heroClass);
            
            if (!_coverageData.ContainsKey(normalizedClass))
            {
                _logger.LogInformation($"Creating class-specific coverage structure for {normalizedClass}");
                _coverageData[normalizedClass] = CreateClassSpecificCoverageStructure(normalizedClass);
            }
        }
        
        private Dictionary<string, CoverageCategory> CreateClassSpecificCoverageStructure(string heroClass)
        {
            var structure = new Dictionary<string, CoverageCategory>();
            
            // Common categories for ALL classes (based on analysis)
            var commonCategories = new (string id, string title, int priority)[]
            {
                ("oneDrop", "1-Drop", 0),
                ("twoDrop", "2-Drop", 1),
                ("threeDrop", "3-Drop", 2),
                ("fourDrop", "4-Drop", 3),
                ("fiveDrop", "5-Drop", 4),
                ("sixPlusDrop", "6+ Drop", 5),
                ("bigDrop", "Big Drop", 6),
                ("earlyRemoval", "Early Removal", 7),
                ("largeRemoval", "Large Removal", 8),
                ("boardClear", "Board Clear", 9),
                ("ping", "Pings", 10),
                ("reach", "Reach", 11),
                ("survivability", "Survivability", 12),
                ("cardDraw", "Card Draw", 13),
                ("silenceEnemy", "Silence", 14),
                ("mech", "Mechs", 15),
                ("dragon", "Dragons", 16),
                ("elemental", "Elementals", 17),
                ("inspire", "Inspire", 18)
            };
            
            // Add common categories
            foreach (var (id, title, priority) in commonCategories)
            {
                structure[id] = new CoverageCategory
                {
                    Id = id,
                    Title = title,
                    Cards = new List<CoverageCard>(),
                    Status = CoverageStatus.Empty,
                    Priority = priority
                };
            }
            
            // Class-specific categories (based on SQL analysis)
            var nextPriority = 19;
            switch (heroClass.ToLower())
            {
                case "mage":
                    AddCategory(structure, "arcane", "Arcane", nextPriority++);
                    AddCategory(structure, "fire", "Fire", nextPriority++);
                    AddCategory(structure, "frost", "Frost", nextPriority++);
                    AddCategory(structure, "secret", "Secrets", nextPriority++);
                    break;
                    
                case "death-knight":
                    AddCategory(structure, "frost", "Frost", nextPriority++);
                    AddCategory(structure, "shadow", "Shadow", nextPriority++);
                    AddCategory(structure, "undead", "Undead", nextPriority++);
                    AddCategory(structure, "weapon", "Weapons", nextPriority++);
                    break;
                    
                case "demon-hunter":
                    AddCategory(structure, "demon", "Demons", nextPriority++);
                    AddCategory(structure, "fel", "Fel", nextPriority++);
                    AddCategory(structure, "weapon", "Weapons", nextPriority++);
                    break;
                    
                case "druid":
                    AddCategory(structure, "beast", "Beasts", nextPriority++);
                    AddCategory(structure, "jade", "Jades", nextPriority++);
                    AddCategory(structure, "nature", "Nature", nextPriority++);
                    break;
                    
                case "hunter":
                    AddCategory(structure, "beast", "Beasts", nextPriority++);
                    AddCategory(structure, "secret", "Secrets", nextPriority++);
                    AddCategory(structure, "weapon", "Weapons", nextPriority++);
                    break;
                    
                case "paladin":
                    AddCategory(structure, "holy", "Holy", nextPriority++);
                    AddCategory(structure, "secret", "Secrets", nextPriority++);
                    AddCategory(structure, "weapon", "Weapons", nextPriority++);
                    break;
                    
                case "priest":
                    AddCategory(structure, "holy", "Holy", nextPriority++);
                    AddCategory(structure, "shadow", "Shadow", nextPriority++);
                    break;
                    
                case "rogue":
                    AddCategory(structure, "jade", "Jades", nextPriority++);
                    AddCategory(structure, "secret", "Secrets", nextPriority++);
                    AddCategory(structure, "weapon", "Weapons", nextPriority++);
                    break;
                    
                case "shaman":
                    AddCategory(structure, "jade", "Jades", nextPriority++);
                    AddCategory(structure, "murloc", "Murlocs", nextPriority++);
                    AddCategory(structure, "nature", "Nature", nextPriority++);
                    AddCategory(structure, "overload", "Overload", nextPriority++);
                    AddCategory(structure, "weapon", "Weapons", nextPriority++);
                    break;
                    
                case "warlock":
                    AddCategory(structure, "demon", "Demons", nextPriority++);
                    AddCategory(structure, "fel", "Fel", nextPriority++);
                    AddCategory(structure, "shadow", "Shadow", nextPriority++);
                    break;
                    
                case "warrior":
                    AddCategory(structure, "weapon", "Weapons", nextPriority++);
                    break;
            }
            
            _logger.LogInformation($"Created {structure.Count} categories for {heroClass} ({commonCategories.Length} common + {structure.Count - commonCategories.Length} class-specific)");
            
            return structure;
        }
        
        private void AddCategory(Dictionary<string, CoverageCategory> structure, string id, string title, int priority)
        {
            structure[id] = new CoverageCategory
            {
                Id = id,
                Title = title,
                Cards = new List<CoverageCard>(),
                Status = CoverageStatus.Empty,
                Priority = priority
            };
        }
        
        private Dictionary<string, CoverageCategory> CreateDefaultCoverageStructure()
        {
            // DEPRECATED - Use CreateClassSpecificCoverageStructure instead
            // Create a default structure based on common categories from Lambda
            var structure = new Dictionary<string, CoverageCategory>();
            
            // Define common categories that appear in Lambda responses
            var categories = new (string id, string title, int priority)[]
            {
                ("oneDrop", "1-Drop", 0),
                ("twoDrop", "2-Drop", 1),
                ("threeDrop", "3-Drop", 2),
                ("fourDrop", "4-Drop", 3),
                ("fiveDrop", "5-Drop", 4),
                ("sixPlusDrop", "6+ Drop", 5),
                ("earlyRemoval", "Early Removal", 6),
                ("largeRemoval", "Large Removal", 7),
                ("boardClear", "Board Clear", 8),
                ("cardDraw", "Card Draw", 9),
                ("reach", "Reach", 10),
                ("taunt", "Taunt", 11),
                ("healing", "Healing", 12),
                ("secret", "Secret", 13),
                ("weapon", "Weapon", 14),
                ("buff", "Buff", 15),
                ("discover", "Discover", 16),
                ("elemental", "Elemental", 17),
                ("beast", "Beast", 18),
                ("mech", "Mech", 19),
                ("demon", "Demon", 20),
                ("murloc", "Murloc", 21),
                ("pirate", "Pirate", 22),
                ("dragon", "Dragon", 23),
                ("frost", "Frost", 24),
                ("fire", "Fire", 25),
                ("arcane", "Arcane", 26),
                ("nature", "Nature", 27),
                ("holy", "Holy", 28),
                ("shadow", "Shadow", 29),
                ("bigDrop", "Big Drop", 30)
            };
            
            foreach (var (id, title, priority) in categories)
            {
                structure[id] = new CoverageCategory
                {
                    Id = id,
                    Title = title,
                    Cards = new List<CoverageCard>(),
                    Status = CoverageStatus.Empty,
                    Priority = priority
                };
            }
            
            return structure;
        }

        public void AddCard(string cardName, string heroClass)
        {
            try
            {
                var normalizedClass = NormalizeHeroClass(heroClass);
                
                // Ensure coverage structure exists for this class
                EnsureCoverageStructure(heroClass);
                
                if (!_coverageData.ContainsKey(normalizedClass))
                {
                    _logger.LogWarning($"Failed to create coverage data for class {normalizedClass}");
                    return;
                }
                
                _logger.LogDebug($"Adding card '{cardName}' to {normalizedClass} coverage");

                // Get buckets for this card
                if (_cardBucketMappings.TryGetValue(cardName, out var buckets))
                {
                    foreach (var bucket in buckets)
                    {
                        if (_coverageData[normalizedClass].TryGetValue(bucket, out var category))
                        {
                            // Check if card already exists in category
                            var existingCard = category.Cards.FirstOrDefault(c => c.Name == cardName);
                            if (existingCard != null)
                            {
                                existingCard.Quantity++;
                            }
                            else
                            {
                                category.Cards.Add(new CoverageCard
                                {
                                    Name = cardName,
                                    Mana = GetCardManaCost(cardName),
                                    Quantity = 1
                                });
                            }
                            
                            UpdateCategoryStatus(category);
                        }
                    }
                    
                    _logger.LogInformation($"Added '{cardName}' to {buckets.Count} coverage categories: [{string.Join(", ", buckets)}]");
                }
                else
                {
                    _logger.LogWarning($"No bucket mappings found for card '{cardName}' - card will not appear in any coverage category");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to add card {cardName} to coverage");
            }
        }

        public void RemoveCard(string cardName, string heroClass)
        {
            try
            {
                var normalizedClass = NormalizeHeroClass(heroClass);
                
                if (!_coverageData.ContainsKey(normalizedClass))
                    return;

                if (_cardBucketMappings.TryGetValue(cardName, out var buckets))
                {
                    foreach (var bucket in buckets)
                    {
                        if (_coverageData[normalizedClass].TryGetValue(bucket, out var category))
                        {
                            var card = category.Cards.FirstOrDefault(c => c.Name == cardName);
                            if (card != null)
                            {
                                if (card.Quantity > 1)
                                {
                                    card.Quantity--;
                                }
                                else
                                {
                                    category.Cards.Remove(card);
                                }
                                
                                UpdateCategoryStatus(category);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to remove card {cardName} from coverage");
            }
        }

        public Dictionary<string, CoverageCategory> GetCoverage(string heroClass)
        {
            var normalizedClass = NormalizeHeroClass(heroClass);
            
            if (_coverageData.TryGetValue(normalizedClass, out var coverage))
            {
                // Return a sorted copy
                return coverage.OrderBy(kvp => kvp.Value.Priority)
                               .ThenByDescending(kvp => kvp.Value.Count)
                               .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
            }
            
            return new Dictionary<string, CoverageCategory>();
        }

        public void ClearCoverage()
        {
            foreach (var classData in _coverageData.Values)
            {
                foreach (var category in classData.Values)
                {
                    category.Cards.Clear();
                    category.Status = CoverageStatus.Empty;
                }
            }
            
            _logger.LogInformation("Cleared all coverage data");
        }

        private void UpdateCategoryStatus(CoverageCategory category)
        {
            var count = category.Cards.Sum(c => c.Quantity);
            
            var oldStatus = category.Status;
            category.Status = count switch
            {
                0 => CoverageStatus.Empty,
                1 or 2 => CoverageStatus.Weak,
                3 or 4 => CoverageStatus.Good,
                _ => CoverageStatus.Strong
            };
            
            if (oldStatus != category.Status)
            {
                _logger.LogDebug($"Category '{category.Title}' status changed from {oldStatus} to {category.Status} (count: {count})");
            }
        }

        private int GetCategoryPriority(string categoryId, int defaultPriority)
        {
            // Prioritize important categories
            return categoryId switch
            {
                "oneDrop" => 0,
                "twoDrop" => 1,
                "threeDrop" => 2,
                "fourDrop" => 3,
                "earlyRemoval" => 4,
                "largeRemoval" => 5,
                "boardClear" => 6,
                "cardDraw" => 7,
                _ => defaultPriority + 10
            };
        }

        private string NormalizeHeroClass(string heroClass)
        {
            // Normalize class names to match JSON structure
            return heroClass?.ToLower().Replace("_", "-") ?? "mage";
        }

        public int GetCardManaCost(string cardName)
        {
            var result = _cardManaCosts.TryGetValue(cardName, out var cost) ? cost : 0;
            if (result == 0 && !string.IsNullOrEmpty(cardName))
            {
                _logger.LogWarning($"GetCardManaCost: No mana cost found for '{cardName}'. Cache has {_cardManaCosts.Count} entries.");
            }
            return result;
        }
        
        public string GetCardRarity(string cardName)
        {
            return _cardRarities.TryGetValue(cardName, out var rarity) ? rarity : "COMMON";
        }

        // Helper classes for JSON deserialization
        private class CoverageJsonItem
        {
            [JsonPropertyName("title")]
            public string Title { get; set; }
            
            [JsonPropertyName("cards")]
            public List<object> Cards { get; set; }
        }

        // Cloud response models
        private class CoverageTemplateResponse
        {
            public List<CoverageTemplate> Templates { get; set; }
        }

        private class CoverageTemplate
        {
            [JsonProperty("class_name")]
            public string ClassName { get; set; }
            
            [JsonProperty("category_name")]
            public string CategoryName { get; set; }
            
            [JsonProperty("category_title")]
            public string CategoryTitle { get; set; }
            
            [JsonProperty("display_order")]
            public int DisplayOrder { get; set; }
            
            [JsonProperty("category_type")]
            public string CategoryType { get; set; }
            
            [JsonProperty("thresholds")]
            public Dictionary<string, int> Thresholds { get; set; }
            
            [JsonProperty("is_active")]
            public bool IsActive { get; set; }
            
            [JsonProperty("is_class_specific")]
            public bool IsClassSpecific { get; set; }
        }

        private class CardData
        {
            [JsonPropertyName("name")]
            public string Name { get; set; }
            
            [JsonPropertyName("mana_cost")]
            public int ManaCost { get; set; }
            
            [JsonPropertyName("coverage")]
            public List<string> Coverage { get; set; }
            
            [JsonPropertyName("rarity")]
            public string Rarity { get; set; }
        }
        
        // Root structure for all_cards.json
        private class AllCardsRoot
        {
            [JsonPropertyName("version")]
            public string Version { get; set; }
            
            [JsonPropertyName("classes")]
            public Dictionary<string, HeroClassCards> Classes { get; set; }
        }
        
        private class HeroClassCards
        {
            [JsonPropertyName("card_count")]
            public int CardCount { get; set; }
            
            [JsonPropertyName("cards")]
            public List<CardData> Cards { get; set; }
        }
    }
}