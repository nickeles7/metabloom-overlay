using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.ViewModels
{
    /// <summary>
    /// ViewModel for the ScoreOverlay that displays card scores and win rates
    /// </summary>
    public partial class ScoreViewModel : ObservableObject, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly IWindowManager _windowManager;
        private readonly IAssetService _assetService;
        private readonly IDraftSessionService _draftSessionService;
        private readonly IScoresService _scoresService;
        private readonly IMindVisionService _mindVisionService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ScoreViewModel> _logger;
        private readonly List<IDisposable> _subscriptions = new();
        
        // Score data for each card position
        private ScoreData _leftScore;
        private ScoreData _centerScore;
        private ScoreData _rightScore;
        
        // Visibility state
        private bool _shouldShowOverlay;
        private bool _isVisible;
        
        public ScoreData LeftScore
        {
            get => _leftScore;
            set => SetProperty(ref _leftScore, value);
        }
        
        public ScoreData CenterScore
        {
            get => _centerScore;
            set => SetProperty(ref _centerScore, value);
        }
        
        public ScoreData RightScore
        {
            get => _rightScore;
            set => SetProperty(ref _rightScore, value);
        }
        
        // Removed ShouldShowOverlay - WindowManager controls visibility directly
        
        public bool IsVisible
        {
            get => _isVisible;
            set => SetProperty(ref _isVisible, value);
        }
        
        // Removed OverlayVisibilityChanged event - WindowManager handles visibility
        
        public ScoreViewModel(
            IEventBus eventBus, 
            IWindowManager windowManager, 
            IAssetService assetService,
            IDraftSessionService draftSessionService,
            IScoresService scoresService,
            IMindVisionService mindVisionService,
            IConfiguration configuration,
            ILogger<ScoreViewModel> logger)
        {
            _eventBus = eventBus;
            _windowManager = windowManager;
            _assetService = assetService;
            _draftSessionService = draftSessionService;
            _scoresService = scoresService;
            _mindVisionService = mindVisionService;
            _configuration = configuration;
            _logger = logger;
            
            // Initialize empty score data with asset service
            LeftScore = new ScoreData(_assetService, "left");
            CenterScore = new ScoreData(_assetService, "center");
            RightScore = new ScoreData(_assetService, "right");
            
            // Subscribe to events
            SubscribeToEvents();
        }
        
        private void SubscribeToEvents()
        {
            // Subscribe to score data ready event
            _subscriptions.Add(_eventBus.Subscribe<ScoreDataReadyEvent>(OnScoreDataReady));
            
            // NOTE: We don't hide on CardsDetectedEvent because that happens BEFORE scoring
            // The score overlay should stay visible until either:
            // 1. User picks a card (UserPickedCardEvent)
            // 2. New cards are detected and NEW scores arrive (ScoreDataReadyEvent will handle it)
            
            // Subscribe to user picked card event (hide scores after pick)
            _subscriptions.Add(_eventBus.Subscribe<UserPickedCardEvent>(evt =>
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    _logger.LogDebug("User picked card - hiding score overlay");
                    _windowManager?.AnimateHideWindow("score_overlay");
                    ClearScores();
                });
            }));
        }
        
        private void OnScoreDataReady(ScoreDataReadyEvent evt)
        {
            // Ensure we're on the UI thread for all UI operations
            Application.Current.Dispatcher.Invoke(() =>
            {
                try
                {
                    _logger.LogInformation("ScoreDataReady event received:");
                    _logger.LogInformation("  - CardNames: [{Names}]", string.Join(", ", evt.CardNames));
                    _logger.LogInformation("  - Scores count: {Count}", evt.Scores.Count);
                    _logger.LogInformation("  - WinRates count: {Count}", evt.WinRates.Count);
                    _logger.LogInformation("  - RecommendedIndex: {Index}", evt.RecommendedIndex);
                    
                    // Clear previous scores first
                    ClearScores();
                
                // Update score data for each position
                for (int i = 0; i < evt.CardNames.Count && i < 3; i++)
                {
                    var cardName = evt.CardNames[i];
                    
                    _logger.LogInformation("Processing position {Index} for card [{Card}]:", i, cardName);
                    
                    var score = 0.0;
                    if (evt.Scores.ContainsKey(cardName))
                    {
                        score = evt.Scores[cardName];
                        _logger.LogInformation("  - Found score: {Score}", score);
                    }
                    else
                    {
                        _logger.LogWarning("  - Score NOT FOUND for [{Card}] in dictionary!", cardName);
                        _logger.LogWarning("  - Available keys in Scores: [{Keys}]", string.Join(", ", evt.Scores.Keys));
                    }
                    
                    CardMetadata metadata = null;
                    if (evt.WinRates.ContainsKey(cardName))
                    {
                        metadata = evt.WinRates[cardName];
                        _logger.LogInformation("  - Found winrate: {WR}", metadata?.DeckWinrate ?? "NULL");
                    }
                    else
                    {
                        metadata = new CardMetadata { CardName = cardName };
                        _logger.LogWarning("  - WinRate NOT FOUND for [{Card}]!", cardName);
                    }
                    
                    var isRecommended = (i == evt.RecommendedIndex);
                    
                    // Update existing ScoreData instances (preserves asset management)
                    ScoreData targetScore = null;
                    string positionName = "";
                    
                    switch (i)
                    {
                        case 0:
                            targetScore = LeftScore;
                            positionName = "LEFT";
                            break;
                        case 1:
                            targetScore = CenterScore;
                            positionName = "CENTER";
                            break;
                        case 2:
                            targetScore = RightScore;
                            positionName = "RIGHT";
                            break;
                    }
                    
                    if (targetScore != null)
                    {
                        targetScore.UpdateData(cardName, score, metadata.DeckWinrate ?? "N/A", isRecommended);
                        
                        _logger.LogInformation("Updated {Position} ScoreData: Card={Card}, Score={Score}, WinRate={WR}, IsRec={Rec}, ScoreDisplay={Display}",
                            positionName, targetScore.CardName, targetScore.Score, targetScore.WinRate, targetScore.IsRecommended, targetScore.ScoreDisplay);
                    }
                    
                    _logger.LogInformation("Final position {Index}: {Card} - S:{Score:F1} W:{WinRate} {Recommended}",
                        i, cardName, score, metadata.DeckWinrate, isRecommended ? "(RECOMMENDED)" : "");
                }
                
                    // Show the overlay
                    _windowManager?.AnimateShowWindow("score_overlay");
                    IsVisible = true;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing score data");
                }
            });
        }
        
        private void ClearScores()
        {
            LeftScore.Clear();
            CenterScore.Clear();
            RightScore.Clear();
        }
        
        /// <summary>
        /// Hydrates the score overlay with cached or replay data
        /// </summary>
        public void Hydrate()
        {
            try
            {
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                _logger.LogInformation("Starting ScoreOverlay hydration");
                
                // CRITICAL: Validate we're actually in arena card selection before hydrating
                // This prevents overlays from appearing during hero selection
                if (!_mindVisionService.IsInArenaCardSelection())
                {
                    _logger.LogDebug("Not in arena card selection, skipping hydration display");
                    ShowSkeletonState();
                    return;
                }
                
                // Step 1: Get current options from draft session
                var currentOptions = _draftSessionService.GetCurrentOptions();
                if (currentOptions == null || currentOptions.CardNames == null || currentOptions.CardNames.Count == 0)
                {
                    _logger.LogInformation("No current options available for hydration, showing skeleton state");
                    ShowSkeletonState();
                    return;
                }
                
                _logger.LogInformation("Current options available: [{Cards}] at pick #{Pick}",
                    string.Join(", ", currentOptions.CardNames), currentOptions.PickNumber);
                
                // Step 2: Compute options hash
                var optionsHash = _scoresService.ComputeOptionsHash(currentOptions);
                _logger.LogDebug("Computed options hash: {Hash}", optionsHash);
                
                // Step 3: Try to get cached scores for this hash
                var scores = _scoresService.GetLatestScoresFor(currentOptions);
                
                if (scores != null)
                {
                    // Step 4: Validate the scores are still valid
                    var scoreAge = DateTime.Now - scores.CalculatedAt;
                    if (scoreAge.TotalSeconds > 300) // 5 minute max age
                    {
                        _logger.LogWarning("Cached scores are stale (age: {Age}s), requesting fresh scores",
                            scoreAge.TotalSeconds);
                        RequestFreshScores(currentOptions);
                        return;
                    }
                    
                    _logger.LogInformation("Found valid cached scores (age: {Age}s), hydrating overlay",
                        scoreAge.TotalSeconds);
                    
                    // Hydrate the overlay with cached scores
                    HydrateWithScores(currentOptions.CardNames, scores);
                    
                    stopwatch.Stop();
                    _logger.LogInformation("ScoreOverlay hydrated from cache in {Ms}ms", stopwatch.ElapsedMilliseconds);
                }
                else
                {
                    _logger.LogInformation("No cached scores found for hash {Hash}", optionsHash);
                    
                    // Step 5: If replay is enabled, try to request replay
                    var replayEnabledConfig = _configuration["OverlayHydration:ReplayForScores"] ?? "true";
                    bool replayEnabled = bool.Parse(replayEnabledConfig);
                    
                    if (replayEnabled)
                    {
                        _logger.LogInformation("Attempting to replay last ScoreDataReadyEvent");
                        bool replayed = _eventBus.RequestReplay<Events.ScoreDataReadyEvent>(optionsHash);
                        
                        if (replayed)
                        {
                            _logger.LogInformation("Score replay requested successfully");
                            // The replayed event will be handled by the normal event handler
                            // which will update the overlay
                        }
                        else
                        {
                            _logger.LogWarning("Score replay failed, showing skeleton state");
                            ShowSkeletonState();
                        }
                    }
                    else
                    {
                        _logger.LogDebug("Score replay disabled in configuration, showing skeleton state");
                        ShowSkeletonState();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to hydrate score overlay");
                ShowSkeletonState();
            }
        }
        
        /// <summary>
        /// Hydrates the overlay with the given scores
        /// </summary>
        private void HydrateWithScores(List<string> cardNames, Scores scores)
        {
            // Ensure we're on the UI thread for all UI operations
            Application.Current.Dispatcher.Invoke(() =>
            {
                try
                {
                    _logger.LogDebug("Hydrating with scores for {Count} cards", cardNames.Count);
                    
                    // Clear previous scores first
                    ClearScores();
                
                // Update score data for each position
                for (int i = 0; i < cardNames.Count && i < 3; i++)
                {
                    var cardName = cardNames[i];
                    var score = scores.CardScores.ContainsKey(cardName) ? scores.CardScores[cardName] : 0.0;
                    var isRecommended = (i == scores.RecommendedIndex);
                    
                    // Get metadata if available (from last ScoreDataReadyEvent)
                    var winRate = "N/A"; // Default if no metadata available
                    
                    ScoreData targetScore = null;
                    switch (i)
                    {
                        case 0:
                            targetScore = LeftScore;
                            break;
                        case 1:
                            targetScore = CenterScore;
                            break;
                        case 2:
                            targetScore = RightScore;
                            break;
                    }
                    
                    if (targetScore != null)
                    {
                        targetScore.UpdateData(cardName, score, winRate, isRecommended);
                        _logger.LogDebug("Hydrated position {Index}: {Card} - Score: {Score}, Recommended: {Rec}",
                            i, cardName, score, isRecommended);
                    }
                }
                
                    // Show the overlay
                    _windowManager?.AnimateShowWindow("score_overlay");
                    IsVisible = true;
                    
                    _logger.LogInformation("Score overlay hydrated and shown");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to hydrate with scores");
                    ShowSkeletonState();
                }
            });
        }
        
        /// <summary>
        /// Shows skeleton state when no data is available
        /// </summary>
        private void ShowSkeletonState()
        {
            _logger.LogDebug("Showing skeleton state for score overlay");
            
            // Clear all scores
            ClearScores();
            
            // Optionally show a loading/skeleton UI
            // For now, just keep the overlay hidden
            IsVisible = false;
        }
        
        /// <summary>
        /// Requests fresh scores for the given options
        /// </summary>
        private void RequestFreshScores(CurrentOptions options)
        {
            // This would trigger a new score calculation
            // The actual implementation depends on the orchestrator
            _logger.LogInformation("Requesting fresh scores for options at pick #{Pick}", options.PickNumber);
            
            // For now, show skeleton state
            ShowSkeletonState();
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
    
    /// <summary>
    /// Data for a single card score display
    /// </summary>
    public class ScoreData : ObservableObject
    {
        private readonly IAssetService _assetService;
        private readonly string _position;
        
        private string _cardName = "";
        private double _score;
        private string _winRate = "N/A";
        private bool _isRecommended;
        private bool _isVisible;
        private BitmapImage _backgroundImage;
        private BitmapImage _borderImage;
        private string _assetPath;
        private bool _showAssets;
        
        public ScoreData()
        {
            // Parameterless constructor for backwards compatibility
            _position = "center";
            _showAssets = false;
        }
        
        public ScoreData(IAssetService assetService, string position)
        {
            _assetService = assetService;
            _position = position;
            _showAssets = true;
            UpdateAssets();
        }
        
        public string CardName
        {
            get => _cardName;
            set => SetProperty(ref _cardName, value);
        }
        
        public double Score
        {
            get => _score;
            set
            {
                if (SetProperty(ref _score, value))
                {
                    OnPropertyChanged(nameof(ScoreDisplay));
                    OnPropertyChanged(nameof(ScoreColor));
                }
            }
        }
        
        public string WinRate
        {
            get => _winRate;
            set
            {
                if (SetProperty(ref _winRate, value))
                {
                    OnPropertyChanged(nameof(WinRateDisplay));
                }
            }
        }
        
        public bool IsRecommended
        {
            get => _isRecommended;
            set 
            { 
                if (SetProperty(ref _isRecommended, value))
                {
                    UpdateAssets();
                    OnPropertyChanged(nameof(ScoreColor));
                }
            }
        }
        
        // Score-based color property
        public string ScoreColor
        {
            get
            {
                // Get base color tier based on score
                string baseColor = GetBaseColorForScore(_score);
                
                // If this is not the recommended card and would be green, downgrade it
                if (!_isRecommended && baseColor == "#00FF00")
                {
                    // Downgrade green to yellow for non-recommended cards
                    return "#FFFF00";  // Yellow
                }
                
                return baseColor;
            }
        }
        
        private string GetBaseColorForScore(double score)
        {
            // Color ranges based on score values (adjusted for arena_scorer ranges)
            if (score >= 90) return "#00FF00";       // Green - Excellent (90+)
            else if (score >= 80) return "#FFFF00";  // Yellow - Good (80-89)
            else if (score >= 70) return "#FFA500";  // Orange - Average (70-79)
            else return "#FF4444";                   // Red - Poor (below 70)
        }
        
        public bool IsVisible
        {
            get => _isVisible;
            set => SetProperty(ref _isVisible, value);
        }
        
        // Asset properties
        public BitmapImage BackgroundImage
        {
            get => _backgroundImage;
            set => SetProperty(ref _backgroundImage, value);
        }
        
        public BitmapImage BorderImage
        {
            get => _borderImage;
            set => SetProperty(ref _borderImage, value);
        }
        
        public string AssetPath
        {
            get => _assetPath;
            set => SetProperty(ref _assetPath, value);
        }
        
        public bool ShowAssets
        {
            get => _showAssets;
            set => SetProperty(ref _showAssets, value);
        }
        
        // Formatted display properties
        public string ScoreDisplay => $"{Score:F0}";
        public string WinRateDisplay
        {
            get
            {
                if (string.IsNullOrEmpty(WinRate) || WinRate == "N/A")
                    return WinRate;
                
                // Try to parse the percentage value and round it
                string cleanValue = WinRate.Replace("%", "").Trim();
                if (double.TryParse(cleanValue, out double percentage))
                {
                    return $"{Math.Round(percentage):F0}%";
                }
                
                return WinRate; // Return original if parsing fails
            }
        }
        
        // Update method for existing code compatibility
        public void UpdateData(string cardName, double score, string winRate, bool isRecommended)
        {
            CardName = cardName;
            Score = score;
            WinRate = winRate;
            IsRecommended = isRecommended;
            IsVisible = true;
            UpdateAssets(); // Update assets after setting IsRecommended
        }
        
        public void Clear()
        {
            CardName = "";
            Score = 0;
            WinRate = "N/A";
            IsRecommended = false;
            IsVisible = false;
            UpdateAssets();
        }
        
        private void UpdateAssets()
        {
            if (!_showAssets || _assetService == null)
                return;
            
            // Ensure we're on the UI thread when creating BitmapImages
            if (System.Windows.Application.Current?.Dispatcher != null &&
                !System.Windows.Application.Current.Dispatcher.CheckAccess())
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() => UpdateAssets());
                return;
            }
            
            // Load background image based on position and recommended state (DPI-aware)
            var bgPath = _assetService.GetScorePodBackground(_position, IsRecommended);
            BackgroundImage = _assetService.LoadImageForDpi(bgPath);
            AssetPath = bgPath; // For backward compatibility with existing binding
            
            // Load border image based on recommended state (DPI-aware)
            var borderPath = _assetService.GetScorePodBorder(IsRecommended);
            if (!string.IsNullOrEmpty(borderPath))
            {
                BorderImage = _assetService.LoadImageForDpi(borderPath);
            }
        }
    }
}