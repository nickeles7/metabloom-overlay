using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.Events;
using HackF5.UnitySpy.HearthstoneLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service for detecting and monitoring hero selection during arena draft
    /// </summary>
    public class HeroDetectionService : IHeroDetectionService, IDisposable
    {
        private readonly ILogger<HeroDetectionService> _logger;
        private readonly IEventBus _eventBus;
        private readonly IMindVisionService _mindVisionService;
        private DispatcherTimer _detectionTimer;
        private List<string> _lastDetectedHeroes;
        private bool _isDetectionActive;
        private bool _wasInHeroSelection;
        private readonly string _logPath;
        
        public bool IsDetectionActive => _isDetectionActive;

        public HeroDetectionService(
            ILogger<HeroDetectionService> logger,
            IEventBus eventBus,
            IMindVisionService mindVisionService)
        {
            _logger = logger;
            _eventBus = eventBus;
            _mindVisionService = mindVisionService;
            _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hero_detection_debug.log");
            
            _lastDetectedHeroes = new List<string>();
            _wasInHeroSelection = false;
            
            // Subscribe to scene changes to detect when leaving hero selection
            _mindVisionService.SceneChanged += OnSceneChanged;
            _mindVisionService.DraftStateChanged += OnDraftStateChanged;
            
            LogToFile("HeroDetectionService initialized");
        }

        public void StartDetection()
        {
            if (_isDetectionActive)
            {
                _logger.LogDebug("Hero detection already active");
                return;
            }

            try
            {
                LogToFile("Starting hero detection service");
                _logger.LogInformation("Starting hero detection service");
                
                // Start monitoring for hero selection
                _detectionTimer = new DispatcherTimer();
                _detectionTimer.Interval = TimeSpan.FromMilliseconds(500); // Check every 500ms
                _detectionTimer.Tick += OnDetectionTimerTick;
                _detectionTimer.Start();
                
                _isDetectionActive = true;
                
                // Start scene monitoring if not already started
                _mindVisionService.StartSceneMonitoring();
                
                // Do an immediate check
                CheckForHeroOptions();
                
                _logger.LogInformation("Hero detection service started successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start hero detection service");
                LogToFile($"Error starting hero detection: {ex.Message}");
            }
        }

        public void StopDetection()
        {
            if (!_isDetectionActive)
            {
                return;
            }

            try
            {
                LogToFile("Stopping hero detection service");
                _logger.LogInformation("Stopping hero detection service");
                
                _detectionTimer?.Stop();
                _detectionTimer = null;
                
                _isDetectionActive = false;
                _lastDetectedHeroes.Clear();
                _wasInHeroSelection = false;
                
                _logger.LogInformation("Hero detection service stopped");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error stopping hero detection service");
            }
        }

        public List<string> GetCurrentHeroOptions()
        {
            try
            {
                if (_mindVisionService.IsInArenaHeroSelection())
                {
                    var heroes = _mindVisionService.GetArenaHeroOptions();
                    if (heroes != null && heroes.Count > 0)
                    {
                        LogToFile($"Current hero options: {string.Join(", ", heroes)}");
                        return heroes;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting current hero options");
            }
            
            return new List<string>();
        }

        public void CheckForHeroOptions()
        {
            try
            {
                // Log current scene for debugging pre-render issue
                var currentScene = _mindVisionService.GetCurrentScene();
                var draftStep = _mindVisionService.GetDraftStep();
                
                // Always log the current state for debugging
                LogToFile($"CheckForHeroOptions - Scene: {currentScene}, Step: {draftStep}");
                
                // WORKAROUND: Scene detection may be broken - try to get heroes regardless of scene
                // Try to get hero options directly regardless of reported scene
                bool isInHeroSelection = false;
                
                LogToFile($"Attempting to get hero options regardless of scene ({currentScene})");
                var heroOptions = _mindVisionService.GetArenaHeroOptions();
                LogToFile($"GetArenaHeroOptions returned: {heroOptions?.Count ?? 0} heroes");
                
                if (heroOptions != null && heroOptions.Count == 3)
                {
                    isInHeroSelection = true;
                    LogToFile($"DETECTED HERO SELECTION: 3 heroes found - {string.Join(", ", heroOptions)} (Scene: {currentScene})");
                }
                else if (heroOptions != null && heroOptions.Count > 0)
                {
                    LogToFile($"Got {heroOptions.Count} heroes (expected 3): {string.Join(", ", heroOptions)}");
                }
                else if (currentScene == SceneModeEnum.DRAFT)
                {
                    LogToFile($"In DRAFT scene but no heroes detected");
                }
                else
                {
                    // Only log periodically to avoid spam
                    if (DateTime.Now.Second % 5 == 0)
                    {
                        LogToFile($"No heroes detected (Scene: {currentScene})");
                    }
                }
                
                // Check if we're in hero selection
                if (!isInHeroSelection)
                {
                    // If we were in hero selection before, hero was picked
                    if (_wasInHeroSelection && _lastDetectedHeroes.Count > 0)
                    {
                        LogToFile($"Hero selection ended - hero was picked - Scene: {currentScene}, Step: {draftStep}");
                        _wasInHeroSelection = false;
                        _lastDetectedHeroes.Clear();
                    }
                    
                    // Log periodically when we're not in hero selection but might have pre-rendered data
                    var testHeroes = _mindVisionService.GetArenaHeroOptions();
                    if (testHeroes != null && testHeroes.Count > 0)
                    {
                        LogToFile($"WARNING: Heroes exist but not in hero selection! Scene: {currentScene}, Step: {draftStep}, Heroes: {string.Join(", ", testHeroes)}");
                    }
                    
                    return;
                }

                // Unity object tracking now handled by WindowManager.UpdateHeroWinrateOverlay()
                // which uses HasThreeActiveHeroes() for simple detection

                _wasInHeroSelection = true;
                
                // Get hero options
                var heroes = _mindVisionService.GetArenaHeroOptions();
                if (heroes == null || heroes.Count == 0)
                {
                    LogToFile($"In hero selection but no heroes detected yet - Scene: {currentScene}, Step: {draftStep}");
                    return;
                }

                // Check if this is a new set of heroes (or first detection)
                if (!AreHeroesEqual(_lastDetectedHeroes, heroes))
                {
                    LogToFile($"New hero options detected: {string.Join(", ", heroes)} - Scene: {currentScene}, Step: {draftStep}");
                    _lastDetectedHeroes = new List<string>(heroes);
                    
                    // Get winrates from all_cards.json
                    var winrates = GetHeroWinrates(heroes);
                    
                    // Publish event - WindowManager handles visibility via HasThreeActiveHeroes()
                    var heroEvent = new HeroOptionsDetectedEvent(heroes, winrates);
                    _eventBus.Publish(heroEvent);
                    
                    _logger.LogInformation("Published HeroOptionsDetectedEvent with {Count} heroes", heroes.Count);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking for hero options");
                LogToFile($"Error in CheckForHeroOptions: {ex.Message}");
            }
        }

        private void OnDetectionTimerTick(object sender, EventArgs e)
        {
            LogToFile($"Timer tick - checking for hero options at {DateTime.Now:HH:mm:ss.fff}");
            CheckForHeroOptions();
        }

        private void OnSceneChanged(object sender, SceneChangedEventArgs e)
        {
            LogToFile($"Scene changed from {e.OldScene} to {e.NewScene}");
            
            // If we ENTERED the DRAFT scene, immediately check for heroes
            if (e.NewScene == SceneModeEnum.DRAFT && e.OldScene != SceneModeEnum.DRAFT)
            {
                LogToFile("Entered DRAFT scene - immediately checking for hero options");
                // Small delay to let scene stabilize
                Task.Run(async () =>
                {
                    await Task.Delay(500);
                    CheckForHeroOptions();
                });
            }
            
            // If we left the DRAFT scene entirely, clear hero selection state
            if (e.OldScene == SceneModeEnum.DRAFT && e.NewScene != SceneModeEnum.DRAFT)
            {
                _wasInHeroSelection = false;
                _lastDetectedHeroes.Clear();
                LogToFile("Left draft scene - clearing hero selection state");
            }
        }

        private void OnDraftStateChanged(object sender, DraftStateChangedEventArgs e)
        {
            LogToFile($"Draft state changed - Step: {e.CurrentStep}, PickNumber: {e.PickNumber}");
            
            // Check if we transitioned from hero selection to card selection
            if (e.CurrentStep == DraftSlotType.DRAFT_SLOT_CARD && _wasInHeroSelection)
            {
                LogToFile("Transitioned from hero selection to card selection");
                _wasInHeroSelection = false;
                _lastDetectedHeroes.Clear();
            }
        }

        private bool AreHeroesEqual(List<string> list1, List<string> list2)
        {
            if (list1.Count != list2.Count) return false;
            
            for (int i = 0; i < list1.Count; i++)
            {
                if (list1[i] != list2[i]) return false;
            }
            
            return true;
        }

        private Dictionary<string, double> GetHeroWinrates(List<string> heroes)
        {
            var winrates = new Dictionary<string, double>();
            
            try
            {
                // Load all_cards.json to get class winrates
                var jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Python", "card_data", "all_cards.json");
                
                if (!File.Exists(jsonPath))
                {
                    _logger.LogWarning("all_cards.json not found at {Path}, using default winrates", jsonPath);
                    LogToFile($"all_cards.json not found at {jsonPath}");
                    return GetDefaultWinrates(heroes);
                }
                
                var jsonContent = File.ReadAllText(jsonPath);
                var data = JObject.Parse(jsonContent);
                
                if (data["classes"] == null)
                {
                    _logger.LogWarning("Classes data not found in all_cards.json");
                    return GetDefaultWinrates(heroes);
                }
                
                // Map hero IDs to class names for JSON lookup
                var heroToClass = new Dictionary<string, string>
                {
                    { "HERO_01", "WARRIOR" },      // Garrosh
                    { "HERO_02", "SHAMAN" },       // Thrall
                    { "HERO_03", "ROGUE" },        // Valeera
                    { "HERO_04", "PALADIN" },      // Uther
                    { "HERO_05", "HUNTER" },       // Rexxar
                    { "HERO_06", "DRUID" },        // Malfurion
                    { "HERO_07", "WARLOCK" },      // Gul'dan
                    { "HERO_08", "MAGE" },         // Jaina
                    { "HERO_09", "PRIEST" },       // Anduin
                    { "HERO_10", "DEMONHUNTER" },  // Illidan
                    { "HERO_11", "DEATHKNIGHT" }   // Lich King
                };
                
                foreach (var hero in heroes)
                {
                    var heroUpper = hero.ToUpper();
                    
                    // Normalize hero ID: Extract just HERO_XX (first 7 characters)
                    // This handles HERO_06ax, HERO_05ak_Rexxar_hnv, etc.
                    string normalizedHero = heroUpper;
                    if (heroUpper.StartsWith("HERO_") && heroUpper.Length >= 7)
                    {
                        normalizedHero = heroUpper.Substring(0, 7); // Get "HERO_XX"
                    }
                    
                    LogToFile($"Normalizing {hero} -> {normalizedHero}");
                    
                    // Get the class name for this hero
                    string className = null;
                    if (heroToClass.ContainsKey(normalizedHero))
                    {
                        className = heroToClass[normalizedHero];
                    }
                    
                    if (!string.IsNullOrEmpty(className))
                    {
                        // Try to find the class data
                        var classData = data["classes"][className];
                        if (classData != null && classData["arena_winrate_float"] != null)
                        {
                            var winrate = classData["arena_winrate_float"].Value<double>();
                            winrates[hero] = winrate;
                            _logger.LogInformation("Found real winrate for {Hero} ({Class}): {Winrate:F1}%", hero, className, winrate);
                            LogToFile($"Found winrate for {hero} ({className}): {winrate:F1}%");
                        }
                        else
                        {
                            // Default winrate if class data not found
                            winrates[hero] = 50.0;
                            _logger.LogDebug("No winrate data for {Class}, using default 50%", className);
                            LogToFile($"No winrate data for {className}, using default 50%");
                        }
                    }
                    else
                    {
                        // Unknown hero ID
                        winrates[hero] = 50.0;
                        _logger.LogDebug("Unknown hero {Hero}, using default 50%", normalizedHero);
                        LogToFile($"Unknown hero {normalizedHero}, using default 50%");
                    }
                }
                
                LogToFile($"Loaded winrates: {string.Join(", ", winrates.Select(kvp => $"{kvp.Key}:{kvp.Value:F1}%"))}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading winrates from all_cards.json");
                LogToFile($"Error loading winrates: {ex.Message}");
                return GetDefaultWinrates(heroes);
            }
            
            return winrates;
        }
        
        private Dictionary<string, double> GetDefaultWinrates(List<string> heroes)
        {
            var winrates = new Dictionary<string, double>();
            foreach (var hero in heroes)
            {
                winrates[hero] = 50.0;
            }
            return winrates;
        }

        private void LogToFile(string message)
        {
            try
            {
                var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                var logMessage = $"[{timestamp}] {message}{Environment.NewLine}";
                File.AppendAllText(_logPath, logMessage);
            }
            catch
            {
                // Ignore logging errors
            }
        }

        public void Dispose()
        {
            try
            {
                StopDetection();
                
                if (_mindVisionService != null)
                {
                    _mindVisionService.SceneChanged -= OnSceneChanged;
                    _mindVisionService.DraftStateChanged -= OnDraftStateChanged;
                }
                
                _logger.LogInformation("HeroDetectionService disposed");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error disposing HeroDetectionService");
            }
        }
    }
}