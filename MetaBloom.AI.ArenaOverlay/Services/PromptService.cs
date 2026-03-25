using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Memory;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service for managing context-aware system prompts based on hero class and draft phase
    /// </summary>
    public class PromptService : IPromptService, IDisposable
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<PromptService> _logger;
        private readonly IMemoryCache _cache;
        private readonly PromptConfiguration _config;
        private readonly Dictionary<string, Dictionary<string, string>> _prompts;
        private readonly PromptUsageStats _stats;
        private readonly HashSet<string> _cacheKeys;
        private FileSystemWatcher _watcher;
        private bool _isInitialized;

        // All hero classes
        private readonly string[] HeroClasses = 
        {
            "MAGE", "DRUID", "HUNTER", "PALADIN", "PRIEST", 
            "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR", "DEATH_KNIGHT", "DEMON_HUNTER"
        };
        
        // All draft phases
        private readonly string[] DraftPhases = 
        {
            "legendary_choice", "foundation", "refinement", "completion", "reanalysis", "redraft"
        };

        public PromptService(IConfiguration configuration, ILogger<PromptService> logger, IMemoryCache cache)
        {
            _configuration = configuration;
            _logger = logger;
            _cache = cache;
            _prompts = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            _stats = new PromptUsageStats();
            _cacheKeys = new HashSet<string>();
            
            // Load configuration
            _config = new PromptConfiguration();
            configuration.GetSection("AI:PromptConfiguration").Bind(_config);
            
            // Use existing SystemPrompt as default if no specific default configured
            if (string.IsNullOrEmpty(_config.DefaultPrompt))
            {
                _config.DefaultPrompt = configuration["AI:SystemPrompt"];
            }
            
            // Initialize prompts
            LoadPrompts();
            
            // Setup hot reload if enabled
            if (_config.EnableHotReload)
            {
                InitializeWatcher();
            }
        }

        public bool IsInitialized => _isInitialized;

        public string GetSystemPrompt(string heroClass, string pickPhase)
        {
            _stats.TotalRequests++;
            
            _logger.LogInformation("[PROMPT] Request #{Requests} - Raw input: Class='{Class}', Phase='{Phase}'", 
                _stats.TotalRequests, heroClass, pickPhase);
            
            // Normalize inputs
            var originalClass = heroClass;
            var originalPhase = pickPhase;
            heroClass = NormalizeHeroClass(heroClass);
            pickPhase = NormalizePickPhase(pickPhase);
            
            if (originalClass != heroClass || originalPhase != pickPhase)
            {
                _logger.LogDebug("[PROMPT] Normalized: '{OrigClass}'/'{OrigPhase}' -> '{Class}'/'{Phase}'", 
                    originalClass, originalPhase, heroClass, pickPhase);
            }
            
            // Try cache first
            var cacheKey = $"prompt_{heroClass}_{pickPhase}";
            if (_cache.TryGetValue<string>(cacheKey, out var cachedPrompt))
            {
                _stats.CacheHits++;
                return cachedPrompt;
            }
            
            // Fallback chain
            string prompt = null;
            
            // 1. Try exact match: {CLASS}/{PHASE}
            if (TryGetPrompt($"{heroClass}/{pickPhase}", out prompt))
            {
                _logger.LogInformation("[PROMPT] EXACT match: {HeroClass}/{PickPhase} (Length: {Length})", 
                    heroClass, pickPhase, prompt?.Length ?? 0);
            }
            // 2. Try class default: {CLASS}/default
            else if (TryGetPrompt($"{heroClass}/default", out prompt))
            {
                _logger.LogWarning("[PROMPT] FALLBACK to class default for {HeroClass} (no {Phase} template)", 
                    heroClass, pickPhase);
                _stats.FallbacksUsed++;
            }
            // 3. Try phase default: default/{PHASE}
            else if (TryGetPrompt($"default/{pickPhase}", out prompt))
            {
                _logger.LogWarning("[PROMPT] FALLBACK to phase default for {PickPhase} (no {Class} template)", 
                    pickPhase, heroClass);
                _stats.FallbacksUsed++;
            }
            // 4. Use global default
            else
            {
                prompt = GetDefaultPromptWithPlaceholder(heroClass, pickPhase);
                _logger.LogWarning("[PROMPT] FALLBACK to global default (no templates found for {Class}/{Phase})", 
                    heroClass, pickPhase);
                _stats.FallbacksUsed++;
            }
            
            // Log cache statistics periodically
            if (_stats.TotalRequests % 10 == 0)
            {
                _logger.LogInformation("[PROMPT] Stats - Requests: {Total}, Cache hits: {Hits} ({Rate:P}), Fallbacks: {Fallbacks}", 
                    _stats.TotalRequests, _stats.CacheHits, _stats.CacheHitRate, _stats.FallbacksUsed);
            }
            
            // Cache the result
            var cacheOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(_config.CacheDurationMinutes));
            _cache.Set(cacheKey, prompt, cacheOptions);
            _cacheKeys.Add(cacheKey);
            
            return prompt;
        }

        public Task<string> GetSystemPromptAsync(string heroClass, string pickPhase)
        {
            // For now, just wrap the sync version
            // In future, could load from external sources asynchronously
            return Task.FromResult(GetSystemPrompt(heroClass, pickPhase));
        }

        public void ReloadPrompts()
        {
            _logger.LogInformation("Reloading prompts...");
            // Clear cache by creating a new instance (IMemoryCache doesn't have Clear in .NET Framework)
            // Alternative: track cache keys and remove them individually
            ClearCache();
            LoadPrompts();
        }

        public PromptUsageStats GetUsageStats()
        {
            return _stats;
        }

        private void LoadPrompts()
        {
            try
            {
                _prompts.Clear();
                var baseDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _config.PromptsPath);
                
                // Create directory structure if it doesn't exist
                if (!Directory.Exists(baseDir))
                {
                    _logger.LogInformation("Creating SystemPrompts directory structure at {Path}", baseDir);
                    CreatePlaceholderStructure(baseDir);
                }
                
                // Load prompts from files
                LoadPromptsFromFileSystem(baseDir);
                
                // If no prompts loaded, create placeholders
                if (_prompts.Count == 0)
                {
                    _logger.LogWarning("No prompts loaded from file system, using placeholders");
                    LoadPlaceholderPrompts();
                }
                
                _isInitialized = true;
                _logger.LogInformation("Loaded {Count} prompts", _prompts.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading prompts, using defaults");
                LoadPlaceholderPrompts();
                _isInitialized = true;
            }
        }

        private void LoadPromptsFromFileSystem(string baseDir)
        {
            int loadedCount = 0;
            
            // Load each hero class directory
            foreach (var heroClass in HeroClasses)
            {
                var classDir = Path.Combine(baseDir, heroClass);
                if (Directory.Exists(classDir))
                {
                    foreach (var phase in DraftPhases)
                    {
                        var promptFile = Path.Combine(classDir, $"{phase}.txt");
                        if (File.Exists(promptFile))
                        {
                            var key = $"{heroClass}/{phase}";
                            var content = File.ReadAllText(promptFile, System.Text.Encoding.UTF8);
                            
                            if (!_prompts.ContainsKey(heroClass))
                                _prompts[heroClass] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                            
                            _prompts[heroClass][phase] = content;
                            loadedCount++;
                        }
                    }
                }
            }
            
            // Load default prompts
            var defaultDir = Path.Combine(baseDir, "default");
            if (Directory.Exists(defaultDir))
            {
                _prompts["default"] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                
                foreach (var phase in DraftPhases)
                {
                    var promptFile = Path.Combine(defaultDir, $"{phase}.txt");
                    if (File.Exists(promptFile))
                    {
                        _prompts["default"][phase] = File.ReadAllText(promptFile, System.Text.Encoding.UTF8);
                        loadedCount++;
                    }
                }
            }
            
            // Log summary instead of individual prompts
            _logger.LogInformation("Loaded {Count} prompt templates from {BaseDir}", loadedCount, baseDir);
        }

        private void LoadPlaceholderPrompts()
        {
            // Create placeholder prompts for each class/phase combination
            // These will be replaced when you have the actual templates
            
            foreach (var heroClass in HeroClasses)
            {
                if (!_prompts.ContainsKey(heroClass))
                    _prompts[heroClass] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                
                foreach (var phase in DraftPhases)
                {
                    _prompts[heroClass][phase] = GeneratePlaceholderPrompt(heroClass, phase);
                }
            }
            
            // Add phase defaults
            _prompts["default"] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var phase in DraftPhases)
            {
                _prompts["default"][phase] = GeneratePhaseDefaultPrompt(phase);
            }
        }

        private string GeneratePlaceholderPrompt(string heroClass, string phase)
        {
            // Generate class-specific placeholder prompts
            // These maintain the spirit of what the prompts should be
            
            var classLower = heroClass.ToLower().Replace("_", " ");
            
            return phase switch
            {
                "legendary_choice" => $"You are a {classLower} Arena specialist evaluating legendary options. " +
                    $"Consider {classLower}'s unique strengths, win conditions, and how the legendary enables them. " +
                    $"Focus on long-term value and package quality. Keep response under 60 words.",
                    
                "foundation" => $"You are advising a {classLower} in the foundation phase (picks 2-10). " +
                    $"Prioritize establishing {classLower}'s core identity, early game presence, and curve foundation. " +
                    $"Consider class-specific synergies and mechanics. Keep response under 60 words.",
                    
                "refinement" => $"You are guiding a {classLower} through draft refinement (picks 11-20). " +
                    $"Focus on filling gaps, enabling synergies, and adding power spikes specific to {classLower}. " +
                    $"Balance between covering weaknesses and enhancing strengths. Keep response under 60 words.",
                    
                "completion" => $"You are helping a {classLower} complete their draft (picks 21-30). " +
                    $"Critical focus on curve gaps, win condition support, and missing essentials for {classLower}. " +
                    $"Every pick must address a specific need. Keep response under 60 words.",
                    
                "reanalysis" => $"You are reconsidering your {classLower} Arena pick with deeper analysis. " +
                    $"Review your initial recommendation, consider overlooked factors specific to {classLower}, " +
                    $"and provide refined advice. Use 🔄 emoji and indicate (Reinforced) or (Reconsidered). Keep response under 60 words.",
                    
                _ => _config.DefaultPrompt
            };
        }

        private string GeneratePhaseDefaultPrompt(string phase)
        {
            return phase switch
            {
                "legendary_choice" => "You are evaluating legendary Arena options. Consider deck impact, win condition potential, " +
                    "and package quality. Compare the long-term value each legendary brings. Keep response under 60 words.",
                    
                "foundation" => "You are in the foundation phase of Arena draft (picks 2-10). Focus on establishing " +
                    "mana curve, early game presence, and core deck identity. Prioritize quality 2-3 drops. Keep response under 60 words.",
                    
                "refinement" => "You are in the refinement phase of Arena draft (picks 11-20). Focus on filling gaps, " +
                    "adding synergies, and including power cards. Balance the deck's needs. Keep response under 60 words.",
                    
                "completion" => "You are completing an Arena draft (picks 21-30). Focus on critical gaps, curve fixes, " +
                    "and win condition support. Every pick should address a specific need. Keep response under 60 words.",
                    
                "reanalysis" => "You are reconsidering your Arena pick recommendation with deeper analysis. " +
                    "Review your initial choice, identify overlooked factors, and provide refined advice. " +
                    "Use 🔄 emoji and indicate (Reinforced) or (Reconsidered) after the card name. Keep response under 60 words.",
                    
                _ => _config.DefaultPrompt
            };
        }

        private string GetDefaultPromptWithPlaceholder(string heroClass, string pickPhase)
        {
            // Enhanced default that at least mentions the context
            return $"{_config.DefaultPrompt} [Context: {heroClass} - {pickPhase} phase]";
        }

        private void CreatePlaceholderStructure(string baseDir)
        {
            try
            {
                Directory.CreateDirectory(baseDir);
                
                // Create hero class directories
                foreach (var heroClass in HeroClasses)
                {
                    var classDir = Path.Combine(baseDir, heroClass);
                    Directory.CreateDirectory(classDir);
                    
                    // Create placeholder files
                    foreach (var phase in DraftPhases)
                    {
                        var promptFile = Path.Combine(classDir, $"{phase}.txt");
                        if (!File.Exists(promptFile))
                        {
                            File.WriteAllText(promptFile, GeneratePlaceholderPrompt(heroClass, phase));
                        }
                    }
                }
                
                // Create default directory
                var defaultDir = Path.Combine(baseDir, "default");
                Directory.CreateDirectory(defaultDir);
                
                foreach (var phase in DraftPhases)
                {
                    var promptFile = Path.Combine(defaultDir, $"{phase}.txt");
                    if (!File.Exists(promptFile))
                    {
                        File.WriteAllText(promptFile, GeneratePhaseDefaultPrompt(phase));
                    }
                }
                
                // Create a README
                var readmeFile = Path.Combine(baseDir, "README.md");
                if (!File.Exists(readmeFile))
                {
                    File.WriteAllText(readmeFile, @"# System Prompts Directory

This directory contains hero class and phase-specific prompts for the AI assistant.

## Structure:
- `{HERO_CLASS}/{phase}.txt` - Class-specific prompts for each phase
- `default/{phase}.txt` - Default prompts for each phase
- Classes: MAGE, DRUID, HUNTER, PALADIN, PRIEST, ROGUE, SHAMAN, WARLOCK, WARRIOR, DEATH_KNIGHT, DEMON_HUNTER
- Phases: legendary_choice, foundation, refinement, completion

## Placeholder Status:
These are placeholder prompts. Replace with actual optimized prompts when available.
");
                }
                
                _logger.LogInformation("Created placeholder prompt structure at {Path}", baseDir);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating placeholder structure");
            }
        }

        private bool TryGetPrompt(string key, out string prompt)
        {
            prompt = null;
            var parts = key.Split('/');
            
            if (parts.Length != 2)
                return false;
                
            var heroClass = parts[0];
            var phase = parts[1];
            
            if (_prompts.ContainsKey(heroClass) && _prompts[heroClass].ContainsKey(phase))
            {
                prompt = _prompts[heroClass][phase];
                return !string.IsNullOrWhiteSpace(prompt);
            }
            
            return false;
        }

        private string NormalizeHeroClass(string heroClass)
        {
            if (string.IsNullOrWhiteSpace(heroClass))
                return "UNKNOWN";
                
            heroClass = heroClass.ToUpper();
            
            // Check for aliases
            if (_config.ClassAliases != null && _config.ClassAliases.ContainsKey(heroClass))
            {
                return _config.ClassAliases[heroClass];
            }
            
            return heroClass;
        }

        private string NormalizePickPhase(string pickPhase)
        {
            if (string.IsNullOrWhiteSpace(pickPhase))
                return "unknown";
                
            // Handle Python phases that might come through
            var normalizedPhase = pickPhase.ToLower() switch
            {
                "legendary" => "legendary_choice",
                "early" => "foundation",
                "mid" => "refinement",
                "late" => "completion",
                _ => pickPhase.ToLower()
            };
            
            return normalizedPhase;
        }

        private void InitializeWatcher()
        {
            try
            {
                var watchPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _config.PromptsPath);
                
                if (!Directory.Exists(watchPath))
                    return;
                    
                _watcher = new FileSystemWatcher
                {
                    Path = watchPath,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName,
                    Filter = "*.txt",
                    IncludeSubdirectories = true,
                    EnableRaisingEvents = true
                };
                
                _watcher.Changed += OnPromptFileChanged;
                _watcher.Created += OnPromptFileChanged;
                _watcher.Deleted += OnPromptFileChanged;
                _watcher.Renamed += OnPromptFileRenamed;
                
                _logger.LogInformation("Hot reload enabled for prompts at {Path}", watchPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing file watcher for hot reload");
            }
        }

        private void OnPromptFileChanged(object sender, FileSystemEventArgs e)
        {
            _logger.LogInformation("Prompt file changed: {FileName}, reloading prompts", e.Name);
            
            // Debounce rapid changes
            Task.Delay(500).ContinueWith(_ => ReloadPrompts());
        }

        private void OnPromptFileRenamed(object sender, RenamedEventArgs e)
        {
            _logger.LogInformation("Prompt file renamed: {OldName} -> {NewName}, reloading prompts", e.OldName, e.Name);
            ReloadPrompts();
        }

        private void ClearCache()
        {
            // Remove all tracked cache keys
            foreach (var key in _cacheKeys)
            {
                _cache.Remove(key);
            }
            _cacheKeys.Clear();
        }

        public void Dispose()
        {
            _watcher?.Dispose();
            _cache?.Dispose();
        }
    }
}