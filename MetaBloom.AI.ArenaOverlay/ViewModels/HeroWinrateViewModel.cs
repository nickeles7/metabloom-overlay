using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.ViewModels
{
    /// <summary>
    /// ViewModel for displaying hero winrates during hero selection
    /// </summary>
    public partial class HeroWinrateViewModel : ObservableObject, IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly IWindowManager _windowManager;
        private readonly IAssetService _assetService;
        private readonly IMindVisionService _mindVisionService;
        private readonly ILogger<HeroWinrateViewModel> _logger;
        private readonly List<IDisposable> _subscriptions = new();
        
        // Hero winrate data for each position
        private HeroWinrateData _leftHero;
        private HeroWinrateData _centerHero;
        private HeroWinrateData _rightHero;
        
        // Visibility state
        private bool _isVisible;
        
        // Absolute positions for each hero
        private double _leftHeroX;
        private double _centerHeroX;
        private double _rightHeroX;
        
        public double LeftHeroX
        {
            get => _leftHeroX;
            set => SetProperty(ref _leftHeroX, value);
        }
        
        public double CenterHeroX
        {
            get => _centerHeroX;
            set => SetProperty(ref _centerHeroX, value);
        }
        
        public double RightHeroX
        {
            get => _rightHeroX;
            set => SetProperty(ref _rightHeroX, value);
        }
        
        public HeroWinrateData LeftHero
        {
            get => _leftHero;
            set => SetProperty(ref _leftHero, value);
        }
        
        public HeroWinrateData CenterHero
        {
            get => _centerHero;
            set => SetProperty(ref _centerHero, value);
        }
        
        public HeroWinrateData RightHero
        {
            get => _rightHero;
            set => SetProperty(ref _rightHero, value);
        }
        
        public bool IsVisible
        {
            get => _isVisible;
            set => SetProperty(ref _isVisible, value);
        }
        
        public HeroWinrateViewModel(
            IEventBus eventBus, 
            IWindowManager windowManager, 
            IAssetService assetService, 
            IMindVisionService mindVisionService,
            ILogger<HeroWinrateViewModel> logger)
        {
            _eventBus = eventBus;
            _windowManager = windowManager;
            _assetService = assetService;
            _mindVisionService = mindVisionService;
            _logger = logger;
            
            _logger.LogInformation("HeroWinrateViewModel constructor starting");
            
            // Initialize empty hero data
            LeftHero = new HeroWinrateData { Position = "left" };
            CenterHero = new HeroWinrateData { Position = "center" };
            RightHero = new HeroWinrateData { Position = "right" };
            
            // Subscribe to events
            SubscribeToEvents();
            
            _logger.LogInformation("HeroWinrateViewModel initialized and subscribed to events");
        }
        
        private void SubscribeToEvents()
        {
            _logger.LogInformation("SubscribeToEvents called - subscribing to HeroOptionsDetectedEvent");
            
            // Subscribe to hero options detected event
            _subscriptions.Add(_eventBus.Subscribe<HeroOptionsDetectedEvent>(OnHeroOptionsDetected));
            
            _logger.LogInformation("Successfully subscribed to HeroOptionsDetectedEvent");
            
            // SIMPLIFIED: WindowManager handles all visibility based on HasThreeActiveHeroes()
            // No need to subscribe to hide events anymore
        }
        
        private void OnHeroOptionsDetected(HeroOptionsDetectedEvent evt)
        {
            try
            {
                _logger.LogInformation("HeroOptionsDetected event received:");
                _logger.LogInformation("  - Heroes: [{Heroes}]", string.Join(", ", evt.HeroOptions));
                _logger.LogInformation("  - Winrates count: {Count}", evt.HeroWinrates.Count);
                
                // SIMPLIFIED: Just update the data, WindowManager handles visibility
                // Clear previous data
                ClearHeroData();
                
                // Calculate absolute positions based on Hearthstone window width
                UpdateHeroPositions();
                
                // Update hero data for each position (up to 3 heroes)
                for (int i = 0; i < evt.HeroOptions.Count && i < 3; i++)
                {
                    var heroName = evt.HeroOptions[i];
                    var winrate = 50.0; // Default winrate
                    
                    if (evt.HeroWinrates.ContainsKey(heroName))
                    {
                        winrate = evt.HeroWinrates[heroName];
                        _logger.LogInformation("  - {Hero}: {Winrate:F1}%", heroName, winrate);
                    }
                    else
                    {
                        _logger.LogDebug("  - {Hero}: Using default winrate", heroName);
                    }
                    
                    var heroData = new HeroWinrateData
                    {
                        HeroName = heroName,
                        Winrate = winrate,
                        IsVisible = true,
                        Position = i == 0 ? "left" : (i == 1 ? "center" : "right")
                    };
                    
                    // Assign to correct position
                    switch (i)
                    {
                        case 0:
                            LeftHero = heroData;
                            break;
                        case 1:
                            CenterHero = heroData;
                            break;
                        case 2:
                            RightHero = heroData;
                            break;
                    }
                }
                
                // SIMPLIFIED: WindowManager's UpdateHeroWinrateOverlay() handles visibility
                // based on HasThreeActiveHeroes() check in the update loop
                IsVisible = true;
                _logger.LogInformation("Hero data updated - WindowManager will handle visibility");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling HeroOptionsDetected event");
            }
        }
        
        private void UpdateHeroPositions()
        {
            try
            {
                // Get Hearthstone window dimensions
                var hsRect = Helpers.Win32Helper.GetHearthstoneWindowRect();
                if (hsRect.Right == 0 && hsRect.Left == 0) return; // Window not found
                
                var hsWidth = hsRect.Right - hsRect.Left;
                
                // Hero portraits are at FIXED percentages of Hearthstone window
                // These percentages are consistent regardless of window size
                const double LEFT_HERO_PERCENT = 0.28;    // 28% from left
                const double CENTER_HERO_PERCENT = 0.42;  // 42% from left
                const double RIGHT_HERO_PERCENT = 0.55;   // 55% from left
                
                // Calculate absolute pixel positions
                // Subtract some offset to center the text on the portrait
                const double TEXT_OFFSET = 40; // Half the approximate text width
                
                LeftHeroX = (hsWidth * LEFT_HERO_PERCENT) - TEXT_OFFSET;
                CenterHeroX = (hsWidth * CENTER_HERO_PERCENT) - TEXT_OFFSET;
                RightHeroX = (hsWidth * RIGHT_HERO_PERCENT) - TEXT_OFFSET;
                
                _logger.LogDebug("Updated hero positions - Width: {Width}, Left: {Left}, Center: {Center}, Right: {Right}",
                    hsWidth, LeftHeroX, CenterHeroX, RightHeroX);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating hero positions");
                // Fallback to default positions
                LeftHeroX = 200;
                CenterHeroX = 400;
                RightHeroX = 600;
            }
        }
        
        private void ClearHeroData()
        {
            LeftHero = new HeroWinrateData { Position = "left" };
            CenterHero = new HeroWinrateData { Position = "center" };
            RightHero = new HeroWinrateData { Position = "right" };
            IsVisible = false;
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
    /// Data for a single hero's winrate display
    /// </summary>
    public partial class HeroWinrateData : ObservableObject
    {
        private string _heroName;
        private double _winrate;
        private bool _isVisible;
        private string _position;
        
        public string HeroName
        {
            get => _heroName;
            set => SetProperty(ref _heroName, value);
        }
        
        public double Winrate
        {
            get => _winrate;
            set
            {
                if (SetProperty(ref _winrate, value))
                {
                    OnPropertyChanged(nameof(WinrateDisplay));
                    OnPropertyChanged(nameof(FormattedWinrate));
                    OnPropertyChanged(nameof(WinrateColor));
                }
            }
        }
        
        public bool IsVisible
        {
            get => _isVisible;
            set => SetProperty(ref _isVisible, value);
        }
        
        public string Position
        {
            get => _position;
            set => SetProperty(ref _position, value);
        }
        
        // Display properties
        public string WinrateDisplay => $"{Winrate:F1}%";
        
        public string FormattedWinrate => $"Winrate: {Winrate:F1}%";
        
        public Brush WinrateColor
        {
            get
            {
                // Color based on winrate tier
                if (Winrate >= 54) return new SolidColorBrush(Color.FromRgb(80, 200, 80));  // Green - excellent
                if (Winrate >= 52) return new SolidColorBrush(Color.FromRgb(100, 180, 100)); // Light green - good
                if (Winrate >= 50) return new SolidColorBrush(Color.FromRgb(255, 255, 255)); // White - average
                if (Winrate >= 48) return new SolidColorBrush(Color.FromRgb(255, 200, 100)); // Yellow - below average
                return new SolidColorBrush(Color.FromRgb(255, 100, 100)); // Red - poor
            }
        }
    }
}