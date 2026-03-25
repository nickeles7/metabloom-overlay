using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.ViewModels.Dashboard
{
    /// <summary>
    /// View model for the My Runs tab
    /// </summary>
    public class MyRunsViewModel : ViewModelBase, IDisposable
    {
        private readonly ILogger<MyRunsViewModel> _logger;
        private readonly IMindVisionService _mindVisionService;
        private readonly IDeckTrackingService _deckTrackingService;
        private readonly ICardTranslationService _cardTranslationService;
        private readonly IEventBus _eventBus;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        
        // Properties for binding
        private ObservableCollection<ArenaRun> _arenaRuns;
        private ArenaRun _currentRun;
        private bool _isInDraft;
        private string _currentHeroClass;
        private int? _currentPickNumber;
        private ObservableCollection<string> _currentDeck;
        private bool _isLoading;
        private string _statusMessage;
        
        public MyRunsViewModel(
            ILogger<MyRunsViewModel> logger,
            IMindVisionService mindVisionService,
            IDeckTrackingService deckTrackingService,
            ICardTranslationService cardTranslationService,
            IEventBus eventBus)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _mindVisionService = mindVisionService;
            _deckTrackingService = deckTrackingService;
            _cardTranslationService = cardTranslationService;
            _eventBus = eventBus;
            
            // Initialize collections
            ArenaRuns = new ObservableCollection<ArenaRun>();
            CurrentDeck = new ObservableCollection<string>();
            
            // Initialize commands
            RefreshCommand = new Commands.RelayCommand(async () => await RefreshDataAsync());
            ExportDeckCommand = new Commands.RelayCommand(ExportDeck, CanExportDeck);
            
            // Subscribe to events
            SubscribeToEvents();
            
            _logger.LogDebug("MyRunsViewModel initialized");
        }
        
        #region Properties
        
        public ObservableCollection<ArenaRun> ArenaRuns
        {
            get => _arenaRuns;
            set => SetProperty(ref _arenaRuns, value);
        }
        
        public ArenaRun CurrentRun
        {
            get => _currentRun;
            set => SetProperty(ref _currentRun, value);
        }
        
        public bool IsInDraft
        {
            get => _isInDraft;
            set => SetProperty(ref _isInDraft, value);
        }
        
        public string CurrentHeroClass
        {
            get => _currentHeroClass;
            set => SetProperty(ref _currentHeroClass, value);
        }
        
        public int? CurrentPickNumber
        {
            get => _currentPickNumber;
            set => SetProperty(ref _currentPickNumber, value);
        }
        
        public ObservableCollection<string> CurrentDeck
        {
            get => _currentDeck;
            set => SetProperty(ref _currentDeck, value);
        }
        
        public bool IsLoading
        {
            get => _isLoading;
            set => SetProperty(ref _isLoading, value);
        }
        
        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }
        
        #endregion
        
        #region Commands
        
        public ICommand RefreshCommand { get; }
        public ICommand ExportDeckCommand { get; }
        
        #endregion
        
        #region Methods
        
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
        
        private async Task RefreshDataAsync()
        {
            IsLoading = true;
            StatusMessage = "Refreshing draft info...";
            
            try
            {
                await UpdateCurrentDraftInfoAsync();
                await LoadHistoricalRunsAsync();
                StatusMessage = "Updated";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refreshing data");
                StatusMessage = "Error refreshing data";
            }
            finally
            {
                IsLoading = false;
            }
        }
        
        private async Task UpdateCurrentDraftInfoAsync()
        {
            await Task.Run(() =>
            {
                if (_mindVisionService?.IsInArenaCardSelection() == true)
                {
                    IsInDraft = true;
                    // Hero class would come from the deck or arena info
                    var deck = _mindVisionService.GetArenaDeck();
                    if (deck != null)
                    {
                        // HeroClass is an int enum value representing the class
                        CurrentHeroClass = GetHeroClassName(deck.HeroClass);
                        if (deck.DeckList != null)
                        {
                            CurrentDeck = new ObservableCollection<string>(deck.DeckList);
                        }
                    }
                    CurrentPickNumber = _mindVisionService.GetCurrentDraftSlot();
                }
                else
                {
                    IsInDraft = false;
                }
            });
        }
        
        private async Task LoadHistoricalRunsAsync()
        {
            // Load historical runs from persistence service
            await Task.CompletedTask; // Placeholder for actual implementation
        }
        
        private void ExportDeck()
        {
            if (CurrentDeck?.Count > 0)
            {
                // Export deck logic
                _logger.LogInformation("Exporting deck with {Count} cards", CurrentDeck.Count);
            }
        }
        
        private bool CanExportDeck()
        {
            return CurrentDeck?.Count > 0;
        }
        
        private void OnMindVisionReady(MindVisionReadyEvent evt)
        {
            if (evt.IsReady)
            {
                Task.Run(async () => await RefreshDataAsync());
            }
        }
        
        private void OnCardsDetected(CardsDetectedEvent evt)
        {
            CurrentPickNumber = evt.PickNumber;
        }
        
        private void OnUserPickedCard(UserPickedCardEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.CardName))
            {
                CurrentDeck?.Add(evt.CardName);
            }
        }
        
        private void OnDraftExited(DraftExitedEvent evt)
        {
            IsInDraft = false;
        }
        
        private void OnDraftStateChanged(object sender, DraftStateChangedEventArgs e)
        {
            IsInDraft = e.IsInDraft;
            if (e.PickNumber.HasValue)
            {
                CurrentPickNumber = e.PickNumber;
            }
        }
        
        private string GetHeroClassName(int heroClass)
        {
            // Hero class enum values from Hearthstone
            return heroClass switch
            {
                1 => "Warrior",
                2 => "Shaman",
                3 => "Rogue",
                4 => "Paladin",
                5 => "Hunter",
                6 => "Druid",
                7 => "Warlock",
                8 => "Mage",
                9 => "Priest",
                10 => "Demon Hunter",
                _ => "Unknown"
            };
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
            
            if (_mindVisionService != null)
            {
                _mindVisionService.DraftStateChanged -= OnDraftStateChanged;
            }
        }
        
        #endregion
    }
    
    // Model class for Arena Run (if not already defined elsewhere)
    public class ArenaRun
    {
        public DateTime StartDate { get; set; }
        public string HeroClass { get; set; }
        public int Wins { get; set; }
        public int Losses { get; set; }
        public List<string> Deck { get; set; }
        public bool IsActive { get; set; }
    }
}