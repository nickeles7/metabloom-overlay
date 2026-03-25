using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.ViewModels
{
    /// <summary>
    /// ViewModel for the InteractionOverlay, managing re-analysis button state and assets
    /// </summary>
    public class InteractionViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly IWindowManager _windowManager;
        private readonly IAssetService _assetService;
        private readonly ILogger<InteractionViewModel> _logger;
        private readonly List<IDisposable> _subscriptions = new();
        
        private bool _canReAnalyze = false;
        private bool _hasUsedReAnalysis = false;
        private bool _isReAnalyzing = false;
        private bool _initialAnalysisComplete = false;
        private string _buttonText = "🔄";
        
        // Asset support properties - Container
        private BitmapImage _backgroundImageSource;
        private bool _showBackgroundImage;
        
        // Asset support properties - Re-analyze Button (Button 1)
        private BitmapImage _buttonImageSource;
        private bool _showButtonImage;
        private bool _showButtonFallback = true; // Default to fallback until assets load
        
        // Asset support properties - Simulation Button (Button 2)
        private BitmapImage _placeholderButtonImageSource;
        private bool _showPlaceholderButtonImage;
        private bool _showPlaceholderButtonFallback = true;
        private string _placeholderButtonText = "🎲";
        private string _placeholderButtonBackground = "#FF1E1E1E";
        private string _placeholderButtonForeground = "#FFFFD700";
        private bool _isSimulationActive = true; // true = can click, false = on cooldown
        
        // Asset support properties - Bug Report Button (Button 3)
        private BitmapImage _bugButtonImageSource;
        private bool _showBugButtonImage;
        private bool _showBugButtonFallback = true;
        
        // Store current context for re-analysis
        private EnhancedCardPayload _currentPayload;
        private CardPayload _basePayload;
        private string _originalResponse;
        private int _originalRecommendedIndex;

        public InteractionViewModel(
            IEventBus eventBus,
            IWindowManager windowManager,
            IAssetService assetService,
            ILogger<InteractionViewModel> logger)
        {
            _eventBus = eventBus;
            _windowManager = windowManager;
            _assetService = assetService;
            _logger = logger;
            
            // Load assets on initialization
            LoadAssets();
            
            SubscribeToEvents();
            _logger.LogInformation("InteractionViewModel initialized with asset support");
        }

        #region Properties

        public bool CanReAnalyze
        {
            get => _canReAnalyze;
            private set
            {
                if (_canReAnalyze != value)
                {
                    _canReAnalyze = value;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsReAnalyzing
        {
            get => _isReAnalyzing;
            private set
            {
                if (_isReAnalyzing != value)
                {
                    _isReAnalyzing = value;
                    OnPropertyChanged();
                }
            }
        }

        public string ButtonText
        {
            get => _buttonText;
            private set
            {
                if (_buttonText != value)
                {
                    _buttonText = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public BitmapImage BackgroundImageSource
        {
            get => _backgroundImageSource;
            private set
            {
                if (_backgroundImageSource != value)
                {
                    _backgroundImageSource = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public bool ShowBackgroundImage
        {
            get => _showBackgroundImage;
            private set
            {
                if (_showBackgroundImage != value)
                {
                    _showBackgroundImage = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public BitmapImage ButtonImageSource
        {
            get => _buttonImageSource;
            private set
            {
                if (_buttonImageSource != value)
                {
                    _buttonImageSource = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public bool ShowButtonImage
        {
            get => _showButtonImage;
            private set
            {
                if (_showButtonImage != value)
                {
                    _showButtonImage = value;
                    OnPropertyChanged();
                    // Update fallback visibility when button image visibility changes
                    ShowButtonFallback = !value;
                }
            }
        }
        
        public bool ShowButtonFallback
        {
            get => _showButtonFallback;
            private set
            {
                if (_showButtonFallback != value)
                {
                    _showButtonFallback = value;
                    OnPropertyChanged();
                }
            }
        }
        
        // Placeholder Button Properties
        public BitmapImage PlaceholderButtonImageSource
        {
            get => _placeholderButtonImageSource;
            private set
            {
                if (_placeholderButtonImageSource != value)
                {
                    _placeholderButtonImageSource = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public bool ShowPlaceholderButtonImage
        {
            get => _showPlaceholderButtonImage;
            private set
            {
                if (_showPlaceholderButtonImage != value)
                {
                    _showPlaceholderButtonImage = value;
                    OnPropertyChanged();
                    ShowPlaceholderButtonFallback = !value;
                }
            }
        }
        
        public bool ShowPlaceholderButtonFallback
        {
            get => _showPlaceholderButtonFallback;
            private set
            {
                if (_showPlaceholderButtonFallback != value)
                {
                    _showPlaceholderButtonFallback = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public string PlaceholderButtonText
        {
            get => _placeholderButtonText;
            set
            {
                if (_placeholderButtonText != value)
                {
                    _placeholderButtonText = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public string PlaceholderButtonBackground
        {
            get => _placeholderButtonBackground;
            set
            {
                if (_placeholderButtonBackground != value)
                {
                    _placeholderButtonBackground = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public string PlaceholderButtonForeground
        {
            get => _placeholderButtonForeground;
            set
            {
                if (_placeholderButtonForeground != value)
                {
                    _placeholderButtonForeground = value;
                    OnPropertyChanged();
                }
            }
        }
        
        // Bug Button Properties
        public BitmapImage BugButtonImageSource
        {
            get => _bugButtonImageSource;
            private set
            {
                if (_bugButtonImageSource != value)
                {
                    _bugButtonImageSource = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public bool ShowBugButtonImage
        {
            get => _showBugButtonImage;
            private set
            {
                if (_showBugButtonImage != value)
                {
                    _showBugButtonImage = value;
                    OnPropertyChanged();
                    ShowBugButtonFallback = !value;
                }
            }
        }
        
        public bool ShowBugButtonFallback
        {
            get => _showBugButtonFallback;
            private set
            {
                if (_showBugButtonFallback != value)
                {
                    _showBugButtonFallback = value;
                    OnPropertyChanged();
                }
            }
        }

        #endregion

        #region Event Subscriptions

        private void SubscribeToEvents()
        {
            // Store the base payload when cards are detected
            _subscriptions.Add(
                _eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected)
            );
            
            // Enable button after initial AI response completes
            _subscriptions.Add(
                _eventBus.Subscribe<AiResponseChunkEvent>(OnAiResponseChunk)
            );
            
            // Store the score data when ready
            _subscriptions.Add(
                _eventBus.Subscribe<ScoreDataReadyEvent>(OnScoreDataReady)
            );
            
            // Reset state when user picks a card
            _subscriptions.Add(
                _eventBus.Subscribe<UserPickedCardEvent>(OnUserPickedCard)
            );
            
            // Handle re-analysis complete
            _subscriptions.Add(
                _eventBus.Subscribe<ReAnalysisCompleteEvent>(OnReAnalysisComplete)
            );
            
            // Hide overlay when draft exits
            _subscriptions.Add(
                _eventBus.Subscribe<DraftExitedEvent>(OnDraftExited)
            );
        }

        private void OnCardsDetected(CardsDetectedEvent evt)
        {
            // Check if this is a new turn (we had a previous payload and button was used)
            if (_basePayload != null && _hasUsedReAnalysis)
            {
                // This is a new turn after using re-analysis, reset the button
                ResetForNewPick();
                _logger.LogDebug("New turn detected, resetting re-analysis button");
            }
            
            // Store the base payload with all card data
            _basePayload = evt.Payload;
            _logger.LogDebug("Stored base payload with DeckClass: {DeckClass}", _basePayload?.DeckClass);
        }

        private void OnAiResponseChunk(AiResponseChunkEvent evt)
        {
            if (evt.IsComplete && !_isReAnalyzing)
            {
                // Initial analysis is complete
                _initialAnalysisComplete = true;
                _originalResponse = evt.Chunk;  // Store the final chunk as the complete response
                
                // Enable re-analysis if we haven't used it this turn
                if (!_hasUsedReAnalysis)
                {
                    CanReAnalyze = true;
                    _logger.LogDebug("Initial analysis complete, re-analysis button enabled");
                }
            }
        }

        private void OnScoreDataReady(ScoreDataReadyEvent evt)
        {
            // Store the current data for re-analysis
            if (evt.Scores != null && evt.CardNames != null && _basePayload != null)
            {
                // Create an EnhancedCardPayload from the base payload and score data
                _currentPayload = EnhancedCardPayload.FromCardPayload(_basePayload);
                _currentPayload.Scores = evt.Scores;
                _currentPayload.RecommendedIndex = evt.RecommendedIndex;
                
                // CRITICAL: Include enhanced card data from Python for re-analysis
                _currentPayload.EnhancedCards = evt.EnhancedCards;
                _currentPayload.PickPhase = evt.PickPhase;
                _currentPayload.DeckAnalysis = evt.DeckAnalysis;
                
                // Store win rates in metadata if needed for re-analysis
                _currentPayload.Metadata = new Dictionary<string, object>
                {
                    { "WinRates", evt.WinRates }
                };
                
                _originalRecommendedIndex = evt.RecommendedIndex;
                _logger.LogDebug("Stored enhanced payload for re-analysis with DeckClass: {DeckClass}, EnhancedCards: {Count}", 
                    _currentPayload.DeckClass, _currentPayload.EnhancedCards?.Count ?? 0);
            }
            else if (_basePayload == null)
            {
                _logger.LogWarning("Cannot store score data - base payload is null");
            }
        }

        private void OnUserPickedCard(UserPickedCardEvent evt)
        {
            // Don't reset immediately - wait for next turn's cards
            // This preserves the checkmark until new cards appear
            _logger.LogDebug("User picked card, waiting for next turn to reset");
        }

        private void OnReAnalysisComplete(ReAnalysisCompleteEvent evt)
        {
            IsReAnalyzing = false;
            // Button stays as 🔄 but becomes disabled (handled by CanReAnalyze property)
            _logger.LogInformation("Re-analysis complete");
        }

        private void OnDraftExited(DraftExitedEvent evt)
        {
            // Hide the interaction overlay when leaving draft
            _windowManager.AnimateHideWindow("interaction_overlay");
            ResetForNewPick();
        }

        #endregion

        #region Public Methods

        public void TogglePlaceholderButtonMode()
        {
            // Toggle between active and cooldown states
            _isSimulationActive = !_isSimulationActive;
            
            if (_isSimulationActive)
            {
                PlaceholderButtonBackground = "#FF1E1E1E"; // Active - clickable
                PlaceholderButtonForeground = "#FFFFD700"; // Gold
                PlaceholderButtonText = "🎲"; // Active icon
            }
            else
            {
                PlaceholderButtonBackground = "#FF0A0A0A"; // Cooldown - darker/disabled
                PlaceholderButtonForeground = "#FF808080"; // Gray
                PlaceholderButtonText = "⏳"; // Cooldown icon
            }
            
            // Load the appropriate asset
            LoadPlaceholderButtonAsset(_isSimulationActive);
            
            _logger.LogInformation("Toggled simulation button to {State} state", 
                _isSimulationActive ? "active" : "cooldown");
        }
        
        public void ReportBug()
        {
            // Placeholder for bug reporting functionality
            _logger.LogInformation("Bug report button clicked");
            
            // TODO: Implement actual bug reporting logic
            // Could open a browser to GitHub issues or launch an email client
            // For now, just log the action
        }
        
        public void RequestReAnalysis()
        {
            if (!CanReAnalyze || _isReAnalyzing)
            {
                _logger.LogWarning("Re-analysis request ignored - CanReAnalyze: {CanReAnalyze}, IsReAnalyzing: {IsReAnalyzing}", 
                    CanReAnalyze, _isReAnalyzing);
                return;
            }
            
            // Validate we have the necessary context
            if (_currentPayload == null)
            {
                _logger.LogError("Cannot re-analyze - no current payload");
                return;
            }
            
            _logger.LogInformation("Requesting re-analysis for current cards");
            
            // Update state
            IsReAnalyzing = true;
            CanReAnalyze = false;
            _hasUsedReAnalysis = true;
            
            // Update button to "used" state visual
            ButtonText = "✓";
            UpdateButtonState(true); // Load used state button asset
            
            // Create re-analysis context
            var reAnalysisContext = new ReAnalysisContext
            {
                OriginalPayload = _currentPayload,
                OriginalRecommendation = _currentPayload.CardNames[_originalRecommendedIndex],
                OriginalRecommendedIndex = _originalRecommendedIndex,
                OriginalResponse = _originalResponse,
                CurrentScores = _currentPayload.Scores,
                IsFirstReAnalysis = true
            };
            
            // Publish re-analysis request event
            _eventBus.Publish(new ReAnalysisRequestedEvent(reAnalysisContext));
        }

        #endregion

        #region Asset Management
        
        private void LoadAssets()
        {
            try
            {
                // Load the container image with DPI awareness
                var containerPath = GetInteractionOverlayAssetPath();
                var containerImage = _assetService.LoadImageForDpi(containerPath);
                
                if (containerImage != null)
                {
                    BackgroundImageSource = containerImage;
                    ShowBackgroundImage = true;
                    _logger.LogInformation("Loaded interaction overlay container asset from {Path}", containerPath);
                }
                else
                {
                    // Asset not found, will use fallback XAML border
                    ShowBackgroundImage = false;
                    _logger.LogDebug("Interaction overlay container asset not found, using fallback border");
                }
                
                // Load the button image (active state by default)
                LoadButtonAsset(false); // Not used state initially
                
                // Load simulation button (active state by default)
                LoadPlaceholderButtonAsset(true); // Active state initially
                
                // Load bug report button
                LoadBugButtonAsset();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load interaction overlay assets");
                ShowBackgroundImage = false;
                ShowButtonImage = false;
            }
        }
        
        private void LoadButtonAsset(bool isUsedState)
        {
            try
            {
                // Determine which button asset to load based on state
                var buttonPath = isUsedState 
                    ? "Images/InteractionOverlay/button-reanalyze-used.png"
                    : "Images/InteractionOverlay/button-reanalyze-active.png";
                
                var buttonImage = _assetService.LoadImageForDpi(buttonPath);
                
                if (buttonImage != null)
                {
                    ButtonImageSource = buttonImage;
                    ShowButtonImage = true;
                    _logger.LogInformation("Loaded button asset from {Path} (Used: {IsUsed})", buttonPath, isUsedState);
                }
                else
                {
                    // Button asset not found, will use fallback XAML button
                    ShowButtonImage = false;
                    _logger.LogDebug("Button asset not found at {Path}, using fallback button", buttonPath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load button asset");
                ShowButtonImage = false;
            }
        }
        
        private string GetInteractionOverlayAssetPath()
        {
            // Return the path for the interaction overlay container asset
            // This follows the same pattern as ChatOverlay and ScoreOverlay
            return "Images/InteractionOverlay/container-interaction.png";
        }
        
        private void LoadPlaceholderButtonAsset(bool isActive)
        {
            try
            {
                // Determine which simulation button asset to load based on state
                var buttonPath = isActive 
                    ? "Images/InteractionOverlay/sim-active.png"
                    : "Images/InteractionOverlay/sim-cd.png";
                
                var buttonImage = _assetService.LoadImageForDpi(buttonPath);
                
                if (buttonImage != null)
                {
                    PlaceholderButtonImageSource = buttonImage;
                    ShowPlaceholderButtonImage = true;
                    _logger.LogInformation("Loaded simulation button asset from {Path} (Active: {IsActive})", buttonPath, isActive);
                }
                else
                {
                    // Button asset not found, will use fallback XAML button
                    ShowPlaceholderButtonImage = false;
                    _logger.LogDebug("Simulation button asset not found at {Path}, using fallback button", buttonPath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load placeholder button asset");
                ShowPlaceholderButtonImage = false;
            }
        }
        
        private void LoadBugButtonAsset()
        {
            try
            {
                var buttonPath = "Images/InteractionOverlay/report.png";
                var buttonImage = _assetService.LoadImageForDpi(buttonPath);
                
                if (buttonImage != null)
                {
                    BugButtonImageSource = buttonImage;
                    ShowBugButtonImage = true;
                    _logger.LogInformation("Loaded bug button asset from {Path}", buttonPath);
                }
                else
                {
                    ShowBugButtonImage = false;
                    _logger.LogDebug("Bug button asset not found at {Path}, using fallback icon", buttonPath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load bug button asset");
                ShowBugButtonImage = false;
            }
        }
        
        public void UpdateButtonState(bool isUsedState)
        {
            // Update button visual state based on whether it's been used
            LoadButtonAsset(isUsedState);
            
            // Optionally also update the container if you have state-specific container assets
            if (isUsedState)
            {
                // Could load a "used" state container here if available
                var usedContainerPath = "Images/InteractionOverlay/container-interaction-used.png";
                var usedContainer = _assetService.LoadImageForDpi(usedContainerPath);
                if (usedContainer != null)
                {
                    BackgroundImageSource = usedContainer;
                    _logger.LogDebug("Updated container to 'used' state");
                }
            }
        }
        
        #endregion

        #region Private Methods

        private void ResetForNewPick()
        {
            _canReAnalyze = false;
            _hasUsedReAnalysis = false;
            _isReAnalyzing = false;
            _initialAnalysisComplete = false;
            _currentPayload = null;
            _basePayload = null;
            _originalResponse = null;
            _originalRecommendedIndex = -1;
            ButtonText = "🔄"; // Reset to re-analyze icon
            
            // Reset button to active state visual
            UpdateButtonState(false); // Load active state button asset
        }

        #endregion

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription?.Dispose();
            }
            _subscriptions.Clear();
            _logger.LogInformation("InteractionViewModel disposed");
        }

        #endregion
    }
}