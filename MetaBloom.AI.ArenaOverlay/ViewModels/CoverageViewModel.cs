using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.ViewModels
{
    public class CoverageViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly ICoverageService _coverageService;
        private readonly IEventBus _eventBus;
        private readonly IWindowManager _windowManager;
        private readonly IDraftSessionService _draftSessionService;
        private readonly IMindVisionService _mindVisionService;
        private readonly ILogger<CoverageViewModel> _logger;
        private readonly IDisposable _cardPickedSubscription;
        private readonly IDisposable _cardsDetectedSubscription;
        private readonly IDisposable _draftExitedSubscription;

        private ObservableCollection<CoverageItemViewModel> _coverageItems;
        private string _currentHeroClass;
        private bool _isVisible;
        private bool _showEmptyCategories = true;
        private int _currentDeckCount = 0;
        private double _desiredWindowHeight = 650;

        public CoverageViewModel(
            ICoverageService coverageService,
            IEventBus eventBus,
            IWindowManager windowManager,
            IDraftSessionService draftSessionService,
            IMindVisionService mindVisionService,
            ILogger<CoverageViewModel> logger)
        {
            _coverageService = coverageService;
            _eventBus = eventBus;
            _windowManager = windowManager;
            _draftSessionService = draftSessionService;
            _mindVisionService = mindVisionService;
            _logger = logger;

            CoverageItems = new ObservableCollection<CoverageItemViewModel>();
            
            // Start hidden - will show when appropriate
            _isVisible = false;
            
            _logger.LogInformation($"CoverageViewModel initialized - starting hidden");

            // Subscribe to events
            _cardPickedSubscription = _eventBus.Subscribe<UserPickedCardEvent>(OnCardPicked);
            _cardsDetectedSubscription = _eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected);
            _draftExitedSubscription = _eventBus.Subscribe<DraftExitedEvent>(OnDraftExited);

            _logger.LogInformation("CoverageViewModel event subscriptions registered");
        }

        public ObservableCollection<CoverageItemViewModel> CoverageItems
        {
            get => _coverageItems;
            set
            {
                _coverageItems = value;
                OnPropertyChanged();
            }
        }

        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (_isVisible != value)
                {
                    _isVisible = value;
                    OnPropertyChanged();
                    
                    if (value)
                    {
                        _logger.LogInformation($"Showing coverage overlay with {CoverageItems?.Count ?? 0} items");
                        _windowManager.AnimateShowWindow("coverage_overlay");
                    }
                    else
                    {
                        _logger.LogInformation("Hiding coverage overlay");
                        _windowManager.AnimateHideWindow("coverage_overlay");
                    }
                }
            }
        }

        public bool ShowEmptyCategories
        {
            get => _showEmptyCategories;
            set
            {
                _showEmptyCategories = value;
                OnPropertyChanged();
                RefreshCoverage();
            }
        }

        public double DesiredWindowHeight
        {
            get => _desiredWindowHeight;
            set
            {
                _desiredWindowHeight = value;
                OnPropertyChanged();
            }
        }

        private void OnCardsDetected(CardsDetectedEvent evt)
        {
            try
            {
                _logger.LogInformation($"CardsDetected event received - Pick #{evt.PickNumber}, Class: {evt.DeckClass}");
                _currentHeroClass = evt.DeckClass;
                
                // Update deck count from the actual deck in the payload
                if (evt.Payload?.CurrentDeck != null)
                {
                    _currentDeckCount = evt.Payload.CurrentDeck.Count;
                    _logger.LogInformation($"Current deck has {_currentDeckCount} cards: [{string.Join(", ", evt.Payload.CurrentDeck.Take(5))}...]");
                    
                    // Sync coverage with current deck
                    _logger.LogDebug("Clearing coverage and rebuilding from current deck");
                    _coverageService.ClearCoverage();
                    foreach (var card in evt.Payload.CurrentDeck)
                    {
                        _coverageService.AddCard(card, _currentHeroClass);
                    }
                    _logger.LogInformation($"Added {evt.Payload.CurrentDeck.Count} cards to coverage tracking");
                }
                else
                {
                    _logger.LogWarning("No current deck in payload or payload is null");
                }
                
                // Show overlay when:
                // 1. Deck has cards (resumed draft or after first pick)
                // 2. Pick > 1 (past legendary choice)
                // Hide only when: Pick 1 with empty deck (legendary choice)
                bool isLegendaryChoice = evt.PickNumber == 1 && _currentDeckCount == 0;
                
                if (!isLegendaryChoice && ((_currentDeckCount > 0) || (evt.PickNumber > 1)))
                {
                    _logger.LogInformation($"Showing coverage overlay - Pick #{evt.PickNumber} with {_currentDeckCount} cards in deck (not legendary choice)");
                    RefreshCoverage();
                    IsVisible = true;
                }
                else
                {
                    _logger.LogInformation($"Hiding coverage overlay - legendary choice detected (pick #{evt.PickNumber}, deck: {_currentDeckCount})");
                    IsVisible = false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to handle cards detected event for pick #{evt?.PickNumber}");
            }
        }

        private void OnCardPicked(UserPickedCardEvent evt)
        {
            try
            {
                // Note: The full deck sync happens in OnCardsDetected
                // This is just for immediate feedback after a pick
                
                if (!string.IsNullOrEmpty(evt.CardName) && !string.IsNullOrEmpty(_currentHeroClass))
                {
                    // After first card is picked (legendary), show the overlay immediately
                    if (_currentDeckCount == 0)
                    {
                        _currentDeckCount = 1;
                        _logger.LogInformation($"First card picked (legendary): {evt.CardName} - showing coverage overlay");
                        IsVisible = true;
                    }
                    else
                    {
                        _logger.LogDebug($"Card picked: {evt.CardName} (deck now has ~{_currentDeckCount + 1} cards)");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle card picked event");
            }
        }

        private void OnDraftExited(DraftExitedEvent evt)
        {
            _logger.LogInformation("Draft exited - clearing coverage data and hiding overlay");
            
            // Hide overlay and clear data
            IsVisible = false;
            _coverageService.ClearCoverage();
            
            var itemCount = CoverageItems.Count;
            CoverageItems.Clear();
            
            _currentHeroClass = null;
            _currentDeckCount = 0;  // Reset deck count for next draft
            
            _logger.LogInformation($"Coverage overlay reset - cleared {itemCount} coverage items");
        }

        private void RefreshCoverage()
        {
            if (string.IsNullOrEmpty(_currentHeroClass))
            {
                _logger.LogWarning("RefreshCoverage called but no hero class set");
                return;
            }

            _logger.LogDebug($"Refreshing coverage display for {_currentHeroClass}");
            
            try
            {
                var coverage = _coverageService.GetCoverage(_currentHeroClass);
                _logger.LogInformation($"Got {coverage.Count} coverage categories from service");
                
                // Ensure UI updates happen on the UI thread
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    // Clear and rebuild the observable collection
                    CoverageItems.Clear();

                    // Create all items first
                    var allItems = new List<CoverageItemViewModel>();
                    foreach (var kvp in coverage)
                    {
                        var category = kvp.Value;
                        var statusColor = GetStatusColor(category.Status);
                        var item = new CoverageItemViewModel
                        {
                            CategoryId = category.Id,
                            Title = category.Title,
                            Count = category.Count,
                            Status = category.Status,
                            StatusColor = statusColor,
                            StatusGlowColor = GetGlowColor(category.Status),
                            DotDisplay = GenerateDotDisplay(category.Count),
                            CardNames = string.Join(", ", category.Cards.Select(c => 
                                c.Quantity > 1 ? $"{c.Name} x{c.Quantity}" : c.Name)),
                            TileOpacity = 1.0 // Default, will be adjusted for empties
                        };
                        allItems.Add(item);
                    }

                    // Sort by count (high to low), with empties at the bottom
                    var sortedItems = allItems
                        .OrderByDescending(x => x.Count > 0 ? 1 : 0) // Populated first
                        .ThenByDescending(x => x.Count) // Then by count
                        .ToList();

                    // Apply opacity gradient to empty categories
                    int emptyIndex = 0;
                    foreach (var item in sortedItems)
                    {
                        if (item.Count == 0)
                        {
                            // Apply opacity gradient: 50% -> 30% -> 15%
                            if (emptyIndex == 0)
                                item.TileOpacity = 0.5;
                            else if (emptyIndex == 1)
                                item.TileOpacity = 0.3;
                            else
                                item.TileOpacity = 0.15;
                            emptyIndex++;
                        }
                        
                        CoverageItems.Add(item);
                        _logger.LogDebug($"Added coverage item: {item.Title} - {item.Count} cards ({item.Status}) opacity={item.TileOpacity}");
                    }

                    // Calculate and set dynamic height
                    UpdateWindowHeight();

                    _logger.LogInformation($"Coverage display refreshed: {CoverageItems.Count} categories sorted by count");
                }); // End of Dispatcher.Invoke
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to refresh coverage display for {_currentHeroClass}");
            }
        }

        private string GenerateDotDisplay(int count)
        {
            if (count == 0)
                return "○";
            
            if (count > 6)
                return $"●●●●●● ({count})";
            
            return string.Join("", Enumerable.Repeat("●", count));
        }

        private Brush GetStatusColor(CoverageStatus status)
        {
            return status switch
            {
                CoverageStatus.Empty => new SolidColorBrush(Color.FromRgb(200, 60, 60)),    // Red
                CoverageStatus.Weak => new SolidColorBrush(Color.FromRgb(220, 180, 60)),    // Yellow
                CoverageStatus.Good => new SolidColorBrush(Color.FromRgb(80, 200, 80)),     // Green
                CoverageStatus.Strong => new SolidColorBrush(Color.FromRgb(60, 140, 220)),   // Blue
                _ => Brushes.Gray
            };
        }

        private Color GetGlowColor(CoverageStatus status)
        {
            return status switch
            {
                CoverageStatus.Empty => Color.FromRgb(200, 60, 60),    // Red glow
                CoverageStatus.Weak => Color.FromRgb(220, 180, 60),    // Yellow glow
                CoverageStatus.Good => Color.FromRgb(80, 200, 80),     // Green glow
                CoverageStatus.Strong => Color.FromRgb(60, 140, 220),   // Blue glow
                _ => Colors.Gray
            };
        }

        private void UpdateWindowHeight()
        {
            try
            {
                // Calculate required height: 28px per tile + 6px margin (3 top, 3 bottom) + small buffer
                int tileHeight = 28;
                int tileMargin = 4; // 2px top + 2px bottom margin per tile
                int containerMargin = 6; // 3px margin on container
                int buffer = 10; // Small buffer for safety
                
                int totalHeight = (CoverageItems.Count * (tileHeight + tileMargin)) + containerMargin + buffer;
                
                // Store the desired height - the view will bind to this
                DesiredWindowHeight = totalHeight;
                
                _logger.LogDebug($"Set desired coverage overlay height to {totalHeight}px for {CoverageItems.Count} items");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to calculate window height");
            }
        }

        /// <summary>
        /// Hydrates the coverage overlay with current deck snapshot and metrics
        /// </summary>
        public void Hydrate()
        {
            try
            {
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                _logger.LogInformation("Starting CoverageOverlay hydration");
                
                // CRITICAL: Validate we're actually in arena card selection before hydrating
                // This prevents overlays from appearing during hero selection
                if (!_mindVisionService.IsInArenaCardSelection())
                {
                    _logger.LogDebug("Not in arena card selection, skipping coverage hydration");
                    ShowNeutralState();
                    return;
                }
                
                // Step 1: Get current deck snapshot from draft session
                var deckSnapshot = _draftSessionService.GetCurrentDeck();
                
                if (deckSnapshot == null || deckSnapshot.Cards == null || deckSnapshot.Cards.Count == 0)
                {
                    _logger.LogInformation("No deck data available for hydration, showing neutral state");
                    ShowNeutralState();
                    return;
                }
                
                _logger.LogInformation("Deck snapshot available: {Count} cards for {HeroClass}",
                    deckSnapshot.TotalCards, deckSnapshot.HeroClass);
                
                // Step 2: Get hero class
                _currentHeroClass = deckSnapshot.HeroClass ?? _draftSessionService.GetHeroClass();
                if (string.IsNullOrEmpty(_currentHeroClass))
                {
                    _logger.LogWarning("No hero class available, cannot hydrate coverage");
                    ShowNeutralState();
                    return;
                }
                
                // Step 3: Sync coverage service with current deck
                _logger.LogDebug("Syncing coverage service with deck snapshot");
                _coverageService.ClearCoverage();
                foreach (var card in deckSnapshot.Cards)
                {
                    _coverageService.AddCard(card, _currentHeroClass);
                }
                _currentDeckCount = deckSnapshot.TotalCards;
                
                // Step 4: Get coverage metrics
                var coverageMetrics = _draftSessionService.GetCoverageMetrics();
                
                // Determine if we should show the overlay
                var pickNumber = _draftSessionService.GetPickNumber();
                bool isLegendaryChoice = pickNumber == 1 && _currentDeckCount == 0;
                
                if (!isLegendaryChoice && (_currentDeckCount > 0 || pickNumber > 1))
                {
                    _logger.LogInformation("Hydrating coverage display with {Count} categories",
                        coverageMetrics?.Categories?.Count ?? 0);
                    
                    // Refresh coverage display
                    RefreshCoverage();
                    
                    // Show the overlay
                    IsVisible = true;
                    
                    stopwatch.Stop();
                    _logger.LogInformation("CoverageOverlay hydrated in {Ms}ms", stopwatch.ElapsedMilliseconds);
                }
                else
                {
                    _logger.LogInformation("Legendary choice detected, hiding coverage overlay");
                    IsVisible = false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to hydrate coverage overlay");
                ShowNeutralState();
            }
        }
        
        /// <summary>
        /// Shows neutral/empty state when no data is available
        /// </summary>
        private void ShowNeutralState()
        {
            _logger.LogDebug("Showing neutral state for coverage overlay");
            
            // Clear coverage items
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                CoverageItems.Clear();
            });
            
            // Hide the overlay
            IsVisible = false;
        }

        public void Dispose()
        {
            _cardPickedSubscription?.Dispose();
            _cardsDetectedSubscription?.Dispose();
            _draftExitedSubscription?.Dispose();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// View model for individual coverage items
    /// </summary>
    public class CoverageItemViewModel : INotifyPropertyChanged
    {
        private string _categoryId;
        private string _title;
        private int _count;
        private CoverageStatus _status;
        private Brush _statusColor;
        private Color _statusGlowColor;
        private string _dotDisplay;
        private string _cardNames;
        private bool _isExpanded;
        private double _tileOpacity;

        public string CategoryId
        {
            get => _categoryId;
            set { _categoryId = value; OnPropertyChanged(); }
        }

        public string Title
        {
            get => _title;
            set { _title = value; OnPropertyChanged(); }
        }

        public int Count
        {
            get => _count;
            set { _count = value; OnPropertyChanged(); }
        }

        public CoverageStatus Status
        {
            get => _status;
            set { _status = value; OnPropertyChanged(); }
        }

        public Brush StatusColor
        {
            get => _statusColor;
            set { _statusColor = value; OnPropertyChanged(); }
        }

        public Color StatusGlowColor
        {
            get => _statusGlowColor;
            set { _statusGlowColor = value; OnPropertyChanged(); }
        }

        public string DotDisplay
        {
            get => _dotDisplay;
            set { _dotDisplay = value; OnPropertyChanged(); }
        }

        public string CardNames
        {
            get => _cardNames;
            set { _cardNames = value; OnPropertyChanged(); }
        }

        public bool IsExpanded
        {
            get => _isExpanded;
            set { _isExpanded = value; OnPropertyChanged(); }
        }

        public double TileOpacity
        {
            get => _tileOpacity;
            set { _tileOpacity = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}