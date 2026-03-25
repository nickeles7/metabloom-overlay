using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views.Dashboard.Arena
{
    /// <summary>
    /// Shows current and historical arena runs
    /// </summary>
    public partial class MyRunsView : UserControl, IDisposable
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<MyRunsView> _logger;
        private readonly IMindVisionService _mindVisionService;
        private readonly IDeckTrackingService _deckTrackingService;
        private readonly ICardTranslationService _cardTranslationService;
        private readonly IEventBus _eventBus;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private DispatcherTimer _refreshTimer;
        
        // Cache last known good state to prevent flicker
        private string _lastKnownClass = null;
        private int? _lastKnownPickNumber = null;
        private List<string> _lastKnownDeck = null;
        private bool _isConfirmedInDraft = false;
        private bool _isMindVisionReady = false;

        public MyRunsView(
            ILogger<MyRunsView> logger,
            IMindVisionService mindVisionService,
            IDeckTrackingService deckTrackingService,
            ICardTranslationService cardTranslationService,
            IEventBus eventBus,
            IServiceProvider serviceProvider)
        {
            InitializeComponent();
            
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _logger = logger;
            _mindVisionService = mindVisionService;
            _deckTrackingService = deckTrackingService;
            _cardTranslationService = cardTranslationService;
            _eventBus = eventBus;
            
            SubscribeToEvents();
            InitializeRefreshTimer();
            
            // Add visibility tracking to only update when visible
            this.IsVisibleChanged += OnVisibilityChanged;
            
            // Don't update immediately - wait for visibility
            // UpdateCurrentDraftInfo();
            
            _logger?.LogDebug("MyRunsView initialized");
        }

        private void SubscribeToEvents()
        {
            if (_eventBus != null)
            {
                _subscriptions.Add(_eventBus.Subscribe<MindVisionReadyEvent>(OnMindVisionReady));
                _subscriptions.Add(_eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected));
                _subscriptions.Add(_eventBus.Subscribe<UserPickedCardEvent>(OnUserPickedCard));
                _subscriptions.Add(_eventBus.Subscribe<DraftExitedEvent>(OnDraftExited));
            }
            
            if (_mindVisionService != null)
            {
                _mindVisionService.DraftStateChanged += OnDraftStateChanged;
            }
        }

        private void InitializeRefreshTimer()
        {
            _refreshTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(60) // Less aggressive - only update once per minute
            };
            _refreshTimer.Tick += (s, e) => UpdateCurrentDraftInfo();
            // Don't start immediately - wait for visibility
            // _refreshTimer.Start();
        }

        private void UpdateCurrentDraftInfo()
        {
            _logger?.LogDebug("[Dashboard] UpdateCurrentDraftInfo called");
            
            // Show loading indicator
            Dispatcher.Invoke(() => 
            {
                LoadingIndicator.Visibility = Visibility.Visible;
                _logger?.LogDebug("[Dashboard] Loading indicator shown");
            });
            
            // Run the update on a background thread with timeout to prevent UI blocking
            Task.Run(async () =>
            {
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                _logger?.LogDebug("[Dashboard] Starting background update task");
                
                try
                {
                    await UpdateCurrentDraftInfoAsync();
                    _logger?.LogDebug("[Dashboard] UpdateCurrentDraftInfoAsync completed in {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "[Dashboard] Error updating draft info after {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
                    Dispatcher.Invoke(() => UpdateNoDraftUI());
                }
                finally
                {
                    // Always hide loading indicator
                    Dispatcher.Invoke(() => 
                    {
                        LoadingIndicator.Visibility = Visibility.Collapsed;
                        _logger?.LogDebug("[Dashboard] Loading indicator hidden after {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
                    });
                    stopwatch.Stop();
                }
            });
        }
        
        private async Task UpdateCurrentDraftInfoAsync()
        {
            // Guard against early MindVision access
            if (!_isMindVisionReady)
            {
                _logger?.LogDebug("[Dashboard] Skipping UpdateCurrentDraftInfoAsync - MindVision not ready yet");
                return;
            }
            
            if (_mindVisionService == null)
            {
                // Only reset if we're confirmed not in draft
                if (!_isConfirmedInDraft)
                {
                    Dispatcher.Invoke(() => UpdateNoDraftUI());
                }
                return;
            }
            
            try
            {
                // Add timeout to prevent hanging
                _logger?.LogDebug("[Dashboard] Checking if in arena draft with 2s timeout...");
                var timeoutTask = Task.Delay(2000); // 2 second timeout
                var checkDraftTask = Task.Run(() => 
                {
                    _logger?.LogDebug("[Dashboard] Calling MindVision.IsInArenaDraft()...");
                    var result = _mindVisionService.IsInArenaDraft();
                    _logger?.LogDebug("[Dashboard] MindVision.IsInArenaDraft() returned: {Result}", result);
                    return result;
                });
                
                var completedTask = await Task.WhenAny(checkDraftTask, timeoutTask);
                
                if (completedTask == timeoutTask)
                {
                    _logger?.LogWarning("[Dashboard] MindVision timed out after 2000ms checking draft status");
                    return;
                }

                // Check if we're in a draft
                bool isInDraft = await checkDraftTask;
                
                if (!isInDraft && !_isConfirmedInDraft)
                {
                    // Don't immediately reset - MindVision might be temporarily lost
                    _logger?.LogDebug("[Dashboard] Not in draft (isInDraft={IsInDraft}, _isConfirmedInDraft={Confirmed}), maintaining cached state", isInDraft, _isConfirmedInDraft);
                    return;
                }
                
                if (isInDraft)
                {
                    _isConfirmedInDraft = true;
                    _logger?.LogDebug("[Dashboard] Confirmed in draft mode");
                }

                // Get current draft info with timeout protection
                int? pickNumber = null;
                HackF5.UnitySpy.HearthstoneLib.IDeck deck = null;
                
                try
                {
                    _logger?.LogDebug("[Dashboard] Getting current draft slot with 1s timeout...");
                    var pickTask = Task.Run(() => 
                    {
                        var slot = _mindVisionService.GetCurrentDraftSlot();
                        _logger?.LogDebug("[Dashboard] GetCurrentDraftSlot returned: {Slot}", slot);
                        return slot;
                    });
                    if (await Task.WhenAny(pickTask, Task.Delay(1000)) == pickTask)
                    {
                        pickNumber = await pickTask;
                        _logger?.LogDebug("[Dashboard] Successfully got pick number: {PickNumber}", pickNumber);
                    }
                    else
                    {
                        _logger?.LogWarning("[Dashboard] GetCurrentDraftSlot timed out after 1000ms");
                    }
                    
                    _logger?.LogDebug("[Dashboard] Getting arena deck with 1s timeout...");
                    var deckTask = Task.Run(() => 
                    {
                        var d = _mindVisionService.GetArenaDeck();
                        _logger?.LogDebug("[Dashboard] GetArenaDeck returned deck with {Count} cards", d?.DeckList?.Count ?? 0);
                        return d;
                    });
                    if (await Task.WhenAny(deckTask, Task.Delay(1000)) == deckTask)
                    {
                        deck = await deckTask;
                        _logger?.LogDebug("[Dashboard] Successfully got deck with {Count} cards", deck?.DeckList?.Count ?? 0);
                    }
                    else
                    {
                        _logger?.LogWarning("[Dashboard] GetArenaDeck timed out after 1000ms");
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "[Dashboard] Exception getting draft info from MindVision");
                }
                
                // Update cached values only if we have good data
                if (pickNumber.HasValue && pickNumber.Value > 0)
                {
                    _lastKnownPickNumber = pickNumber;
                }
                
                if (deck != null && deck.HeroClass > 0)
                {
                    _lastKnownClass = GetHeroClassName(deck.HeroClass);
                }
                
                if (deck?.DeckList != null && deck.DeckList.Count > 0)
                {
                    _lastKnownDeck = deck.DeckList.ToList();
                }
                
                // Update UI with cached or current values
                Dispatcher.Invoke(() =>
                {
                    // Update progress - use cached if current is invalid
                    var displayPickNumber = (pickNumber.HasValue && pickNumber.Value > 0) 
                        ? pickNumber.Value 
                        : _lastKnownPickNumber ?? 0;
                    
                    if (displayPickNumber > 0)
                    {
                        ProgressText.Text = $"{displayPickNumber}/30 picks";
                        ProgressBar.Value = displayPickNumber;
                        
                        // Show the tile when we have draft data
                        CurrentDraftTile.Visibility = Visibility.Visible;
                        
                        // Hide empty state message
                        EmptyStateMessage.Visibility = Visibility.Collapsed;
                    }
                    
                    // Update class - use cached if current is invalid
                    if (!string.IsNullOrEmpty(_lastKnownClass))
                    {
                        CurrentClassText.Text = _lastKnownClass;
                    }
                    else if (deck != null && deck.HeroClass > 0)
                    {
                        CurrentClassText.Text = GetHeroClassName(deck.HeroClass);
                    }
                    
                    // Update deck size - use cached or current
                    var deckToDisplay = (deck?.DeckList != null && deck.DeckList.Count > 0) 
                        ? deck.DeckList 
                        : _lastKnownDeck;
                    
                    if (deckToDisplay != null && deckToDisplay.Count > 0)
                    {
                        var cardCount = deckToDisplay.Count;
                        DeckSizeText.Text = $"{cardCount} cards";
                        
                        // Translate card IDs to names
                        var translatedCards = _cardTranslationService?.IsInitialized == true
                            ? _cardTranslationService.TranslateCardIds(deckToDisplay)
                            : deckToDisplay;
                        
                        DeckListControl.ItemsSource = translatedCards;
                        
                        // Show export button when deck has cards
                        ExportDeckButton.Visibility = Visibility.Visible;
                    }
                    else if (_deckTrackingService != null)
                    {
                        // Fallback to deck tracking service
                        var trackedDeck = _deckTrackingService.GetCurrentDeck();
                        if (trackedDeck?.DeckList != null)
                        {
                            DeckSizeText.Text = $"{trackedDeck.DeckList.Count} cards";
                            
                            // Translate card IDs to names
                            var translatedCards = _cardTranslationService?.IsInitialized == true
                                ? _cardTranslationService.TranslateCardIds(trackedDeck.DeckList)
                                : trackedDeck.DeckList;
                            
                            DeckListControl.ItemsSource = translatedCards;
                        }
                    }
                    
                    // Update record (would need match tracking for this)
                    CurrentRecordText.Text = "—"; // Not tracked yet
                });
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error in UpdateCurrentDraftInfoAsync");
                Dispatcher.Invoke(() => UpdateNoDraftUI());
            }
        }

        private void UpdateNoDraftUI()
        {
            Dispatcher.Invoke(() =>
            {
                CurrentClassText.Text = "Start an Arena run in Hearthstone";
                ProgressText.Text = "0/30 picks";
                ProgressBar.Value = 0;
                CurrentRecordText.Text = "—";
                DeckSizeText.Text = "0 cards";
                DeckListControl.ItemsSource = null;
                ExportDeckButton.Visibility = Visibility.Collapsed;
                
                // Hide the tile when there's no draft
                CurrentDraftTile.Visibility = Visibility.Collapsed;
                
                // Show empty state message
                EmptyStateMessage.Visibility = Visibility.Visible;
            });
        }

        private void OnCardsDetected(CardsDetectedEvent evt)
        {
            // Update cached state
            _isConfirmedInDraft = true;
            
            if (evt.PickNumber > 0)
            {
                _lastKnownPickNumber = evt.PickNumber;
            }
            
            if (!string.IsNullOrEmpty(evt.DeckClass))
            {
                _lastKnownClass = evt.DeckClass;
            }
            
            Dispatcher.Invoke(() =>
            {
                if (evt.PickNumber > 0)
                {
                    ProgressText.Text = $"{evt.PickNumber}/30 picks";
                    ProgressBar.Value = evt.PickNumber;
                    
                    // Show the tile when we detect cards
                    CurrentDraftTile.Visibility = Visibility.Visible;
                    
                    // Hide empty state message
                    EmptyStateMessage.Visibility = Visibility.Collapsed;
                }
                
                if (!string.IsNullOrEmpty(evt.DeckClass))
                {
                    CurrentClassText.Text = evt.DeckClass;
                }
            });
        }

        private async void OnUserPickedCard(UserPickedCardEvent evt)
        {
            // Wait a moment for the deck to update, then refresh
            await Task.Delay(1000);
            
            // UpdateCurrentDraftInfo now handles its own threading
            UpdateCurrentDraftInfo();
        }

        private void OnDraftExited(DraftExitedEvent evt)
        {
            // Clear cached state
            _isConfirmedInDraft = false;
            _lastKnownClass = null;
            _lastKnownPickNumber = null;
            _lastKnownDeck = null;
            
            UpdateNoDraftUI();
        }

        private void OnMindVisionReady(MindVisionReadyEvent evt)
        {
            _isMindVisionReady = evt.IsReady;
            _logger?.LogInformation("MyRunsView received MindVisionReadyEvent: IsReady={IsReady}", evt.IsReady);
            
            if (_isMindVisionReady && IsVisible)
            {
                // Now safe to update UI with MindVision data
                Task.Run(async () =>
                {
                    try
                    {
                        await UpdateCurrentDraftInfoAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError(ex, "Error updating draft info after MindVision ready");
                    }
                });
            }
        }

        private void OnDraftStateChanged(object sender, DraftStateChangedEventArgs e)
        {
            // Update confirmed draft status
            if (e.IsInDraft)
            {
                _isConfirmedInDraft = true;
                
                if (e.PickNumber.HasValue && e.PickNumber.Value > 0)
                {
                    _lastKnownPickNumber = e.PickNumber;
                }
            }
            
            UpdateCurrentDraftInfo();
        }

        private async void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            var isVisible = (bool)e.NewValue;
            _logger?.LogInformation("[Dashboard] MyRunsView visibility changed to: {IsVisible}", isVisible);
            
            if (isVisible)
            {
                // Initialize translator if needed - but don't block UI
                if (_cardTranslationService != null && !_cardTranslationService.IsInitialized)
                {
                    _logger?.LogDebug("Initializing card translation service in background...");
                    // Fire and forget - don't await to avoid blocking UI
                    _ = Task.Run(async () => 
                    {
                        try
                        {
                            await _cardTranslationService.InitializeAsync();
                            _logger?.LogDebug("Card translation service initialized");
                            
                            // Update UI after initialization completes
                            Dispatcher.Invoke(() => UpdateCurrentDraftInfo());
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogError(ex, "Failed to initialize card translation service");
                        }
                    });
                }
                
                // View became visible - start timer and update
                _refreshTimer?.Start();
                UpdateCurrentDraftInfo();
                _logger?.LogDebug("MyRunsView became visible - starting updates");
            }
            else
            {
                // View hidden - stop expensive updates
                _refreshTimer?.Stop();
                _logger?.LogDebug("MyRunsView hidden - stopping updates");
            }
        }

        private void OnExportDeckClick(object sender, RoutedEventArgs e)
        {
            // Guard against early MindVision access
            if (!_isMindVisionReady)
            {
                _logger?.LogDebug("[Dashboard] Cannot export deck - MindVision not ready yet");
                return;
            }
            
            try
            {
                var deck = _mindVisionService?.GetArenaDeck();
                var deckToExport = (deck?.DeckList != null && deck.DeckList.Count > 0) 
                    ? deck.DeckList 
                    : _lastKnownDeck;
                    
                if (deckToExport != null && deckToExport.Count > 0)
                {
                    // Translate and format for export
                    var translatedCards = _cardTranslationService?.IsInitialized == true
                        ? _cardTranslationService.TranslateCardIds(deckToExport)
                        : deckToExport;
                    
                    var heroClass = !string.IsNullOrEmpty(_lastKnownClass) 
                        ? _lastKnownClass 
                        : (deck != null ? GetHeroClassName(deck.HeroClass) : "Unknown");
                    
                    var deckString = $"Arena Deck - {heroClass}\n" +
                                   $"Cards ({deckToExport.Count}/30):\n" +
                                   string.Join("\n", translatedCards.OrderBy(c => c));
                    
                    Clipboard.SetText(deckString);
                    
                    // Show success feedback
                    var originalContent = ExportDeckButton.Content;
                    ExportDeckButton.Content = "✅ Copied!";
                    
                    var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                    timer.Tick += (s, args) =>
                    {
                        ExportDeckButton.Content = originalContent;
                        timer.Stop();
                    };
                    timer.Start();
                    
                    _logger?.LogInformation("Deck exported to clipboard");
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Failed to export deck");
                ExportDeckButton.Content = "❌ Failed";
            }
        }

        private string GetHeroClassName(int heroClass)
        {
            // Map hero class enum value to name
            return heroClass switch
            {
                1 => "Warrior",
                2 => "Paladin",
                3 => "Hunter",
                4 => "Rogue",
                5 => "Priest",
                6 => "Death Knight",
                7 => "Shaman",
                8 => "Mage",
                9 => "Warlock",
                10 => "Monk",
                11 => "Druid",
                12 => "Demon Hunter",
                _ => "Unknown"
            };
        }

        public void Dispose()
        {
            _refreshTimer?.Stop();
            
            foreach (var subscription in _subscriptions)
            {
                subscription?.Dispose();
            }
            
            if (_mindVisionService != null)
            {
                _mindVisionService.DraftStateChanged -= OnDraftStateChanged;
            }
        }
    }
}