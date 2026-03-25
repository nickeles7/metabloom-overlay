using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.Services.TextFormatting;

namespace MetaBloom.AI.ArenaOverlay.ViewModels
{
    public partial class ChatViewModel : ObservableObject, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly IWindowManager _windowManager;
        private readonly IAssetService _assetService;
        private readonly ILogger<ChatViewModel> _logger;
        private readonly ITextFormatterService _textFormatter;
        private readonly List<IDisposable> _subscriptions = new();
        
        // Current draft state
        private readonly List<string> _currentDeck = new();
        private int _pickNumber = 0;
        private string _recommendedCard = "";
        private string _heroClass = "";
        private string _draftPhase = "";
        
        // Public properties for ChatOverlay access
        public List<string> CurrentDeck => _currentDeck;
        public int PickNumber => _pickNumber;
        public string HeroClass => _heroClass;
        public string DraftPhase => _draftPhase;
        
        // AI response state
        private string _aiExplanation = "";
        private bool _isAiStreaming = false;
        private readonly System.Text.StringBuilder _aiResponseBuilder = new();
        private CancellationTokenSource _clearResponseCts;
        
        // Formatted content for the new system
        private FormattedContent _formattedAiResponse;
        
        // UI state
        private string _pickInfoText = "";
        private string _statusText = "Ready";
        private bool _isProcessing;
        private bool _shouldShowOverlay;
        
        // Asset properties
        private BitmapImage _backgroundImageSource;
        private BitmapImage _borderFrameImageSource;
        private BitmapImage _assistantIconSource;
        private bool _showBackgroundImage;
        private bool _showBorderFrame;
        private bool _showAssistantIcon;
        private Brush _containerBackground = new SolidColorBrush(Color.FromArgb(0xE6, 0x12, 0x12, 0x12));

        public string AiExplanation
        {
            get => _aiExplanation;
            set => SetProperty(ref _aiExplanation, value);
        }
        
        public FormattedContent FormattedAiResponse
        {
            get => _formattedAiResponse;
            set => SetProperty(ref _formattedAiResponse, value);
        }
        
        public bool IsAiStreaming
        {
            get => _isAiStreaming;
            set => SetProperty(ref _isAiStreaming, value);
        }
        
        public string PickInfoText
        {
            get => _pickInfoText;
            set => SetProperty(ref _pickInfoText, value);
        }
        
        
        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }
        
        // Keep Messages for compatibility but don't use it
        public ObservableCollection<Models.ChatMessage> Messages { get; } = new();

        public bool IsProcessing
        {
            get => _isProcessing;
            set => SetProperty(ref _isProcessing, value);
        }
        
        // Asset properties
        public BitmapImage BackgroundImageSource
        {
            get => _backgroundImageSource;
            set => SetProperty(ref _backgroundImageSource, value);
        }
        
        public BitmapImage BorderFrameImageSource
        {
            get => _borderFrameImageSource;
            set => SetProperty(ref _borderFrameImageSource, value);
        }
        
        public BitmapImage AssistantIconSource
        {
            get => _assistantIconSource;
            set => SetProperty(ref _assistantIconSource, value);
        }
        
        public bool ShowBackgroundImage
        {
            get => _showBackgroundImage;
            set => SetProperty(ref _showBackgroundImage, value);
        }
        
        public bool ShowBorderFrame
        {
            get => _showBorderFrame;
            set => SetProperty(ref _showBorderFrame, value);
        }
        
        public bool ShowAssistantIcon
        {
            get => _showAssistantIcon;
            set => SetProperty(ref _showAssistantIcon, value);
        }
        
        public Brush ContainerBackground
        {
            get => _containerBackground;
            set => SetProperty(ref _containerBackground, value);
        }
        
        // Removed ShouldShowOverlay and OverlayVisibilityChanged - WindowManager controls visibility directly

        public ChatViewModel(IEventBus eventBus, IWindowManager windowManager, IAssetService assetService, ILogger<ChatViewModel> logger, ITextFormatterService textFormatter = null)
        {
            _eventBus = eventBus;
            _windowManager = windowManager;
            _assetService = assetService;
            _logger = logger;
            _textFormatter = textFormatter ?? new TextFormatterService();
            
            // Initialize assets
            LoadAssets();
            
            // Subscribe to events
            _subscriptions.Add(_eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected));
            _subscriptions.Add(_eventBus.Subscribe<ScoresCalculatedEvent>(OnScoresCalculated));
            _subscriptions.Add(_eventBus.Subscribe<AiResponseChunkEvent>(OnAiResponseChunk));
            _subscriptions.Add(_eventBus.Subscribe<UserPickedCardEvent>(OnCardPicked));
            _subscriptions.Add(_eventBus.Subscribe<ReAnalysisRequestedEvent>(OnReAnalysisRequested));
            
            // Initial display
            UpdateDisplay();
        }

        private async void OnCardsDetected(CardsDetectedEvent evt)
        {
            try
            {
            _logger.LogDebug("Cards detected in ChatViewModel");
            _pickNumber = evt.PickNumber;
            
            // Cancel any pending clear operation
            _clearResponseCts?.Cancel();
            _clearResponseCts?.Dispose();
            _clearResponseCts = new CancellationTokenSource();
            
            // ALWAYS clear the response buffer for new cards, even if streaming
            // This prevents old responses from bleeding into new ones
            if (IsAiStreaming)
            {
                _logger.LogDebug("New cards detected while streaming - clearing old response immediately");
                IsAiStreaming = false; // Stop the old stream
            }
            
            // Clear the buffers
            try
            {
                // Small delay only if NOT streaming (to avoid visual glitches)
                if (!IsAiStreaming)
                {
                    await Task.Delay(100, _clearResponseCts.Token);
                }
                
                _aiResponseBuilder.Clear();
                AiExplanation = "";
                FormattedAiResponse = null;
                _textFormatter.ClearStreamingState();
            }
            catch (TaskCanceledException)
            {
                // Cancelled, which means new cards detected again
            }
            
            // Sync deck from the event payload
            if (evt.Payload?.CurrentDeck != null)
            {
                _currentDeck.Clear();
                _currentDeck.AddRange(evt.Payload.CurrentDeck);
            }
            
            // Extract hero class and phase if available
            if (evt.Payload != null)
            {
                _heroClass = evt.Payload.DeckClass ?? "Unknown";
                _draftPhase = DeterminePhase(_pickNumber);
                
                _logger.LogInformation("ChatViewModel updated context: Hero={Hero}, Pick={Pick}, Phase={Phase}, DeckSize={Size}",
                    _heroClass, _pickNumber, _draftPhase, _currentDeck.Count);
            }
            else
            {
                _logger.LogWarning("ChatViewModel received CardsDetectedEvent with null payload");
            }
            
            // Only hide overlays if we're starting fresh processing
            // Don't hide if we already have a response or are mid-processing (prevents flicker on startup)
            bool shouldHideOverlay = !IsProcessing && string.IsNullOrEmpty(_aiResponseBuilder.ToString());
            
            IsProcessing = true;
            
            if (shouldHideOverlay)
            {
                // Hide overlay during processing
                _logger.LogInformation("ChatViewModel: Cards detected, hiding overlay during processing (Pick #{Pick})", _pickNumber);
                _windowManager?.AnimateHideWindow("chat_overlay");
                _windowManager?.AnimateHideWindow("interaction_overlay");  // Hide interaction overlay too
            }
            else
            {
                _logger.LogDebug("ChatViewModel: Cards detected but already processing or have response, not hiding overlay");
            }
            
            UpdateDisplay();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling CardsDetectedEvent in ChatViewModel");
                // Don't rethrow - event handlers should not crash the app
            }
        }

        private void OnScoresCalculated(ScoresCalculatedEvent evt)
        {
            _logger.LogDebug("Scores calculated in ChatViewModel");
            _recommendedCard = evt.RecommendedCard;
            // Don't set IsProcessing = false here anymore, wait for AI response
            UpdateDisplay();
        }
        
        private void OnAiResponseChunk(AiResponseChunkEvent evt)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (evt.IsComplete)
                {
                    // AI response complete - now format and display everything at once
                    IsAiStreaming = false;
                    IsProcessing = false;
                    
                    // Apply final formatting with card detection
                    var finalText = _aiResponseBuilder.ToString();
                    
                    FormattedAiResponse = _textFormatter.DetectAndFormatCards(finalText);
                    
                    if (FormattedAiResponse != null)
                    {
                    }
                    
                    // NOW show the overlay with complete, formatted content
                    _logger.LogInformation("ChatViewModel: AI response complete, showing chat overlay");
                    _logger.LogInformation("ChatViewModel: Final text length={Length}, formatted segments={Segments}", 
                        finalText?.Length ?? 0, 
                        FormattedAiResponse?.Segments?.Count ?? 0);
                    
                    // Reload assets before showing (in case they weren't available at startup)
                    LoadAssets();
                    
                    // Show overlay now that we have complete response
                    _windowManager?.AnimateShowWindow("chat_overlay");
                    _windowManager?.AnimateShowWindow("interaction_overlay");  // Show interaction overlay too
                    
                    UpdateDisplay();
                }
                else if (!string.IsNullOrEmpty(evt.Chunk))
                {
                    // If we were not streaming before, clear and prepare
                    if (!IsAiStreaming)
                    {
                        _aiResponseBuilder.Clear();
                        FormattedAiResponse = null;
                        IsAiStreaming = true;
                        // Don't show overlay yet - wait for complete response
                    }
                    
                    // Simply collect chunks - don't display anything yet
                    _aiResponseBuilder.Append(evt.Chunk);
                    
                    // We're just buffering, not displaying
                    // The overlay will fade in when the response is complete
                }
            });
        }

        private void OnCardPicked(UserPickedCardEvent evt)
        {
            _logger.LogInformation("ChatViewModel: User picked card: {CardName} - hiding overlay immediately", evt.CardName);
            
            // IMMEDIATE cleanup - hide overlay right away
            _windowManager?.AnimateHideWindow("chat_overlay");
            _windowManager?.AnimateHideWindow("interaction_overlay");  // Hide interaction overlay too
            
            // Reset streaming state if still streaming
            if (IsAiStreaming)
            {
                _logger.LogDebug("Card picked while streaming - stopping stream");
                IsAiStreaming = false;
            }
            
            // Clear content for next pick
            _aiResponseBuilder.Clear();
            AiExplanation = "";
            FormattedAiResponse = null;
            _textFormatter.ClearStreamingState();
            IsProcessing = false;
            UpdateDisplay();
        }
        
        private async void OnReAnalysisRequested(ReAnalysisRequestedEvent evt)
        {
            try
            {
                _logger.LogInformation("ChatViewModel: Re-analysis requested, clearing current response");
                
                // Cancel any pending clear operation (following Pattern 4)
                _clearResponseCts?.Cancel();
                _clearResponseCts?.Dispose();
                _clearResponseCts = new CancellationTokenSource();
                
                // Following Pattern 1: Hide → Clear → Process
                // Fade out gently before clearing
                _windowManager?.AnimateHideWindow("chat_overlay");
                
                // Small delay for smooth transition
                try
                {
                    await Task.Delay(200, _clearResponseCts.Token);
                    
                    // Clear current content (following the same pattern as OnCardsDetected)
                    _aiResponseBuilder.Clear();
                    AiExplanation = "";
                    FormattedAiResponse = null;
                    _textFormatter.ClearStreamingState();
                    
                    // Set processing state (Pattern 5)
                    IsProcessing = true;
                    IsAiStreaming = false;
                    
                    // Don't change status text - let the button handle visual feedback
                    UpdateDisplay();
                }
                catch (TaskCanceledException)
                {
                    // Cancelled, which means another event occurred
                    _logger.LogDebug("Re-analysis preparation cancelled");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling ReAnalysisRequestedEvent in ChatViewModel");
                // Don't rethrow - event handlers should not crash the app
            }
        }

        private void UpdateDisplay()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                // Update pick info
                if (_pickNumber > 0)
                {
                    PickInfoText = $"Pick #{_pickNumber}/30";
                    
                    if (IsProcessing)
                    {
                        StatusText = IsAiStreaming ? "AI analyzing..." : "Calculating scores...";
                    }
                    else
                    {
                        StatusText = !string.IsNullOrEmpty(AiExplanation) ? "AI ready" : "Ready";
                    }
                }
                else
                {
                    PickInfoText = "Waiting for draft...";
                    StatusText = "Ready";
                }
            });
        }

        // No longer needed - removed AddMessage method

        private string DeterminePhase(int pickNum)
        {
            if (pickNum == 1) return "legendary_choice";
            if (pickNum <= 10) return "foundation";
            if (pickNum <= 20) return "refinement";
            return "completion";
        }
        
        public void Dispose()
        {
            _clearResponseCts?.Cancel();
            _clearResponseCts?.Dispose();
            
            foreach (var subscription in _subscriptions)
            {
                subscription?.Dispose();
            }
            _subscriptions.Clear();
        }

        // These are no longer used but kept for compatibility
        public bool IsScrolledToBottom { get; set; } = true;
        public Action ScrollToBottom { get; set; }
        
        [RelayCommand]
        private void Cancel()
        {
            // No longer needed for scoring
        }

        public bool CanCancel => false;
        
        // Legacy method - no longer used
        public async Task ProcessCardsAsync(CardPayload payload)
        {
            await Task.CompletedTask;
        }
        
        private void LoadAssets()
        {
            try
            {
                // Load background image if available (DPI-aware)
                var bgPath = _assetService.GetChatOverlayBackground();
                BackgroundImageSource = _assetService.LoadImageForDpi(bgPath);
                ShowBackgroundImage = BackgroundImageSource != null;
                
                // If we have a background image, make the container transparent
                if (ShowBackgroundImage)
                {
                    ContainerBackground = Brushes.Transparent;
                }
                
                // Load border/frame image if available (DPI-aware)
                var borderPath = _assetService.GetChatOverlayBorder();
                if (!string.IsNullOrEmpty(borderPath))
                {
                    BorderFrameImageSource = _assetService.LoadImageForDpi(borderPath);
                    ShowBorderFrame = BorderFrameImageSource != null;
                }
                
                // Load AI assistant icon if available (DPI-aware)
                AssistantIconSource = _assetService.LoadImageForDpi("Images/Icons/metabloom-logo.png");
                ShowAssistantIcon = AssistantIconSource != null;
                
                _logger.LogInformation("Chat overlay assets loaded - BG: {BG}, Border: {Border}, Icon: {Icon}",
                    ShowBackgroundImage, ShowBorderFrame, ShowAssistantIcon);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load chat overlay assets");
                // Continue with default styling
                ShowBackgroundImage = false;
                ShowBorderFrame = false;
                ShowAssistantIcon = false;
            }
        }
    }
}