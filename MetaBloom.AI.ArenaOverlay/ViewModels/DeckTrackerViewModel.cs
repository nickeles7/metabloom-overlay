using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.ViewModels
{
    public class DeckTrackerViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly IWindowManager _windowManager;
        private readonly ILogger<DeckTrackerViewModel> _logger;
        private readonly ICoverageService _coverageService;
        private readonly ICardImageService _cardImageService;
        private readonly IDraftSessionService _draftSessionService;
        private readonly IMindVisionService _mindVisionService;
        private readonly IDisposable _cardsDetectedSubscription;
        private readonly IDisposable _cardPickedSubscription;
        private readonly IDisposable _draftExitedSubscription;
        private readonly IDisposable _categoryHoveredSubscription;
        private readonly IDisposable _categoryUnhoveredSubscription;
        private readonly IDisposable _metadataCachedSubscription;

        private ObservableCollection<DeckCardViewModel> _deckCards;
        private List<string> _currentDeckCardNames;
        private string _cardCount;
        private double[] _manaCurve;
        private bool _isVisible;

        public DeckTrackerViewModel(
            IEventBus eventBus,
            IWindowManager windowManager,
            ICoverageService coverageService,
            ICardImageService cardImageService,
            IDraftSessionService draftSessionService,
            IMindVisionService mindVisionService,
            ILogger<DeckTrackerViewModel> logger)
        {
            _eventBus = eventBus;
            _windowManager = windowManager;
            _coverageService = coverageService;
            _cardImageService = cardImageService;
            _draftSessionService = draftSessionService;
            _mindVisionService = mindVisionService;
            _logger = logger;
            
            // Initialize card image service mappings
            Task.Run(async () => await _cardImageService.LoadCardMappingsAsync());

            DeckCards = new ObservableCollection<DeckCardViewModel>();
            ManaCurve = new double[8]; // 0-7+ mana costs
            
            // Start hidden
            _isVisible = false;
            
            _logger.LogInformation("DeckTrackerViewModel initialized - starting hidden");

            // Subscribe to events
            _cardsDetectedSubscription = _eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected);
            _cardPickedSubscription = _eventBus.Subscribe<UserPickedCardEvent>(OnCardPicked);
            _draftExitedSubscription = _eventBus.Subscribe<DraftExitedEvent>(OnDraftExited);
            _categoryHoveredSubscription = _eventBus.Subscribe<CategoryHoveredEvent>(OnCategoryHovered);
            _categoryUnhoveredSubscription = _eventBus.Subscribe<CategoryUnhoveredEvent>(OnCategoryUnhovered);
            _metadataCachedSubscription = _eventBus.Subscribe<DeckMetadataCachedEvent>(OnMetadataCached);

            _logger.LogInformation("DeckTrackerViewModel event subscriptions registered");
        }

        public ObservableCollection<DeckCardViewModel> DeckCards
        {
            get => _deckCards;
            set
            {
                _deckCards = value;
                OnPropertyChanged();
                UpdateCardCount();
                UpdateManaCurve();
            }
        }

        public string CardCount
        {
            get => _cardCount;
            set
            {
                _cardCount = value;
                OnPropertyChanged();
            }
        }

        public double[] ManaCurve
        {
            get => _manaCurve;
            set
            {
                _manaCurve = value;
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
                        _logger.LogInformation($"Showing deck tracker with {DeckCards?.Count ?? 0} cards");
                        _windowManager.AnimateShowWindow("deck_tracker_overlay");
                    }
                    else
                    {
                        _logger.LogInformation("Hiding deck tracker");
                        _windowManager.AnimateHideWindow("deck_tracker_overlay");
                    }
                }
            }
        }

        private void OnCardsDetected(CardsDetectedEvent evt)
        {
            try
            {
                _logger.LogInformation($"CardsDetected event received - Pick #{evt.PickNumber}");
                
                // Update deck from the payload
                if (evt.Payload?.CurrentDeck != null && evt.Payload.CurrentDeck.Count > 0)
                {
                    _logger.LogInformation($"Updating deck tracker with {evt.Payload.CurrentDeck.Count} cards");
                    
                    // Store the card names for refresh after metadata is cached
                    _currentDeckCardNames = new List<string>(evt.Payload.CurrentDeck);
                    
                    System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                    {
                        DeckCards.Clear();
                        
                        // Group cards by name and count duplicates
                        var cardGroups = evt.Payload.CurrentDeck
                            .GroupBy(card => card)
                            .OrderBy(g => GetManaCost(g.Key))
                            .ThenBy(g => g.Key);
                        
                        foreach (var group in cardGroups)
                        {
                            var cardViewModel = new DeckCardViewModel
                            {
                                CardName = group.Key,
                                ManaCost = GetManaCost(group.Key),
                                Quantity = group.Count(),
                                RarityColor = GetRarityColor(group.Key)
                            };
                            
                            // Load card image asynchronously
                            Task.Run(async () =>
                            {
                                var imageSource = await _cardImageService.GetCardImageAsync(group.Key);
                                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                                {
                                    cardViewModel.CardImage = imageSource;
                                });
                            });
                            
                            DeckCards.Add(cardViewModel);
                            _logger.LogDebug($"Added card to tracker: {cardViewModel.CardName} x{cardViewModel.Quantity}");
                        }
                        
                        UpdateCardCount();
                        UpdateManaCurve();
                    });
                    
                    // Show overlay after first pick (not during legendary choice)
                    if (evt.PickNumber > 1 || evt.Payload.CurrentDeck.Count > 0)
                    {
                        IsVisible = true;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle cards detected event");
            }
        }

        private void OnCardPicked(UserPickedCardEvent evt)
        {
            try
            {
                _logger.LogDebug($"Card picked: {evt.CardName}");
                // Deck will be refreshed on next CardsDetected event
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle card picked event");
            }
        }

        private void OnDraftExited(DraftExitedEvent evt)
        {
            _logger.LogInformation("Draft exited - clearing deck tracker");
            
            // Hide overlay and clear data
            IsVisible = false;
            
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                DeckCards.Clear();
                CardCount = "0/30";
                ManaCurve = new double[8];
            });
        }

        private void OnCategoryHovered(CategoryHoveredEvent evt)
        {
            try
            {
                _logger.LogInformation($"Category hovered: {evt.CategoryId} with {evt.CardNames.Count} cards");
                
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    // Highlight all cards that match the category
                    foreach (var card in DeckCards)
                    {
                        card.IsHighlighted = evt.CardNames.Contains(card.CardName);
                        
                        if (card.IsHighlighted)
                        {
                            _logger.LogDebug($"Highlighting card: {card.CardName}");
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to handle category hover for {evt?.CategoryId}");
            }
        }

        private void OnCategoryUnhovered(CategoryUnhoveredEvent evt)
        {
            try
            {
                _logger.LogDebug($"Category unhovered: {evt.CategoryId}");
                
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    // Clear all highlights
                    foreach (var card in DeckCards)
                    {
                        card.IsHighlighted = false;
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle category unhover");
            }
        }

        private void OnMetadataCached(DeckMetadataCachedEvent evt)
        {
            try
            {
                _logger.LogInformation("Metadata cached event received - refreshing deck tracker with updated mana costs");
                
                // Refresh the deck with the cached metadata
                if (_currentDeckCardNames != null && _currentDeckCardNames.Count > 0)
                {
                    System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                    {
                        DeckCards.Clear();
                        
                        // Group cards by name and count duplicates
                        var cardGroups = _currentDeckCardNames
                            .GroupBy(card => card)
                            .OrderBy(g => GetManaCost(g.Key))
                            .ThenBy(g => g.Key);
                        
                        foreach (var group in cardGroups)
                        {
                            var cardViewModel = new DeckCardViewModel
                            {
                                CardName = group.Key,
                                ManaCost = GetManaCost(group.Key),
                                Quantity = group.Count(),
                                RarityColor = GetRarityColor(group.Key)
                            };
                            
                            // Load card image asynchronously
                            Task.Run(async () =>
                            {
                                var imageSource = await _cardImageService.GetCardImageAsync(group.Key);
                                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                                {
                                    cardViewModel.CardImage = imageSource;
                                });
                            });
                            
                            DeckCards.Add(cardViewModel);
                            _logger.LogDebug($"Refreshed card: {cardViewModel.CardName} with {cardViewModel.ManaCost} mana");
                        }
                        
                        UpdateCardCount();
                        UpdateManaCurve();
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to handle metadata cached event");
            }
        }

        private void UpdateCardCount()
        {
            var total = DeckCards.Sum(c => c.Quantity);
            CardCount = $"{total}/30";
        }

        private void UpdateManaCurve()
        {
            var curve = new double[8];
            var maxCount = 0;
            
            // Count cards at each mana cost
            foreach (var card in DeckCards)
            {
                var index = Math.Min(card.ManaCost, 7); // 7+ goes in last bucket
                curve[index] += card.Quantity;
                maxCount = Math.Max(maxCount, (int)curve[index]);
            }
            
            // Normalize heights (max height = 25 pixels)
            if (maxCount > 0)
            {
                for (int i = 0; i < curve.Length; i++)
                {
                    curve[i] = (curve[i] / maxCount) * 25;
                }
            }
            
            ManaCurve = curve;
        }

        private int GetManaCost(string cardName)
        {
            return _coverageService.GetCardManaCost(cardName);
        }

        private Brush GetRarityColor(string cardName)
        {
            var rarity = _coverageService.GetCardRarity(cardName);
            
            return rarity?.ToUpper() switch
            {
                "LEGENDARY" => new SolidColorBrush(Color.FromRgb(255, 140, 0)),    // Orange
                "EPIC" => new SolidColorBrush(Color.FromRgb(163, 53, 238)),        // Purple
                "RARE" => new SolidColorBrush(Color.FromRgb(0, 112, 221)),         // Blue
                "COMMON" => new SolidColorBrush(Colors.White),                     // White
                _ => new SolidColorBrush(Colors.White)                             // Default to white
            };
        }

        /// <summary>
        /// Hydrates the deck tracker overlay with current deck snapshot
        /// </summary>
        public void Hydrate()
        {
            try
            {
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                _logger.LogInformation("Starting DeckTrackerOverlay hydration");
                
                // CRITICAL: Validate we're actually in arena card selection before hydrating
                // This prevents overlays from appearing during hero selection
                if (!_mindVisionService.IsInArenaCardSelection())
                {
                    _logger.LogDebug("Not in arena card selection, skipping deck hydration");
                    ShowSkeletonState();
                    return;
                }
                
                // Step 1: Get deck snapshot from draft session
                var deckSnapshot = _draftSessionService.GetCurrentDeck();
                
                if (deckSnapshot == null || deckSnapshot.Cards == null || deckSnapshot.Cards.Count == 0)
                {
                    _logger.LogInformation("No deck data available for hydration, showing skeleton state");
                    ShowSkeletonState();
                    return;
                }
                
                _logger.LogInformation("Deck snapshot available: {Count} cards",
                    deckSnapshot.TotalCards);
                
                // Store the card names for refresh
                _currentDeckCardNames = new List<string>(deckSnapshot.Cards);
                
                // Update the deck display
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    DeckCards.Clear();
                    
                    // Group cards by name and count duplicates
                    var cardGroups = deckSnapshot.Cards
                        .GroupBy(card => card)
                        .OrderBy(g => GetManaCost(g.Key))
                        .ThenBy(g => g.Key);
                    
                    foreach (var group in cardGroups)
                    {
                        var cardViewModel = new DeckCardViewModel
                        {
                            CardName = group.Key,
                            ManaCost = GetManaCost(group.Key),
                            Quantity = group.Count(),
                            RarityColor = GetRarityColor(group.Key)
                        };
                        
                        // Load card image asynchronously
                        Task.Run(async () =>
                        {
                            var imageSource = await _cardImageService.GetCardImageAsync(group.Key);
                            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                            {
                                cardViewModel.CardImage = imageSource;
                            });
                        });
                        
                        DeckCards.Add(cardViewModel);
                        _logger.LogDebug("Hydrated card: {CardName} x{Quantity} ({ManaCost} mana)",
                            cardViewModel.CardName, cardViewModel.Quantity, cardViewModel.ManaCost);
                    }
                    
                    UpdateCardCount();
                    UpdateManaCurve();
                });
                
                // Show overlay if we have cards and it's past pick 1
                var pickNumber = _draftSessionService.GetPickNumber();
                if (deckSnapshot.TotalCards > 0 || pickNumber > 1)
                {
                    IsVisible = true;
                    stopwatch.Stop();
                    _logger.LogInformation("DeckTrackerOverlay hydrated with {Count} unique cards in {Ms}ms",
                        DeckCards.Count, stopwatch.ElapsedMilliseconds);
                }
                else
                {
                    _logger.LogInformation("Not showing deck tracker - no cards yet (pick #{Pick})", pickNumber);
                    IsVisible = false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to hydrate deck tracker overlay");
                ShowSkeletonState();
            }
        }
        
        /// <summary>
        /// Shows skeleton/empty state when deck is unavailable
        /// </summary>
        private void ShowSkeletonState()
        {
            _logger.LogDebug("Showing skeleton state for deck tracker");
            
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                DeckCards.Clear();
                CardCount = "0/30";
                ManaCurve = new double[8];
            });
            
            // Keep overlay hidden in skeleton state
            IsVisible = false;
        }

        public void Dispose()
        {
            _cardsDetectedSubscription?.Dispose();
            _cardPickedSubscription?.Dispose();
            _draftExitedSubscription?.Dispose();
            _categoryHoveredSubscription?.Dispose();
            _categoryUnhoveredSubscription?.Dispose();
            _metadataCachedSubscription?.Dispose();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// View model for individual deck cards
    /// </summary>
    public class DeckCardViewModel : INotifyPropertyChanged
    {
        private string _cardName;
        private int _manaCost;
        private int _quantity;
        private Brush _rarityColor;
        private bool _isHighlighted;
        private ImageSource _cardImage;

        public string CardName
        {
            get => _cardName;
            set { _cardName = value; OnPropertyChanged(); }
        }

        public int ManaCost
        {
            get => _manaCost;
            set { _manaCost = value; OnPropertyChanged(); }
        }

        public int Quantity
        {
            get => _quantity;
            set 
            { 
                _quantity = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(QuantityDisplay));
                OnPropertyChanged(nameof(ShowQuantity));
            }
        }

        public string QuantityDisplay => Quantity > 1 ? $"x{Quantity}" : "";
        
        public bool ShowQuantity => Quantity > 1;

        public Brush RarityColor
        {
            get => _rarityColor;
            set { _rarityColor = value; OnPropertyChanged(); }
        }

        public bool IsHighlighted
        {
            get => _isHighlighted;
            set { _isHighlighted = value; OnPropertyChanged(); }
        }

        public ImageSource CardImage
        {
            get => _cardImage;
            set { _cardImage = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}