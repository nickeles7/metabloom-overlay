using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.ViewModels.Dashboard
{
    /// <summary>
    /// View model for the Stats tab
    /// </summary>
    public class StatsViewModel : ViewModelBase
    {
        private readonly ILogger<StatsViewModel> _logger;
        private readonly IMindVisionService _mindVisionService;
        private readonly IDeckTrackingService _deckTrackingService;
        
        // Properties for binding
        private double _overallWinRate;
        private int _totalRuns;
        private int _totalWins;
        private int _totalLosses;
        private ObservableCollection<ClassStatistic> _classStatistics;
        private ObservableCollection<CardStatistic> _cardStatistics;
        private bool _isLoading;
        private string _statusMessage;
        
        public StatsViewModel(
            ILogger<StatsViewModel> logger,
            IMindVisionService mindVisionService,
            IDeckTrackingService deckTrackingService)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _mindVisionService = mindVisionService;
            _deckTrackingService = deckTrackingService;
            
            // Initialize collections
            ClassStatistics = new ObservableCollection<ClassStatistic>();
            CardStatistics = new ObservableCollection<CardStatistic>();
            
            // Initialize commands
            RefreshStatsCommand = new Commands.RelayCommand(async () => await RefreshStatisticsAsync());
            ExportStatsCommand = new Commands.RelayCommand(ExportStatistics, () => CardStatistics?.Count > 0);
            
            _logger.LogDebug("StatsViewModel initialized");
        }
        
        #region Properties
        
        public double OverallWinRate
        {
            get => _overallWinRate;
            set => SetProperty(ref _overallWinRate, value);
        }
        
        public int TotalRuns
        {
            get => _totalRuns;
            set => SetProperty(ref _totalRuns, value);
        }
        
        public int TotalWins
        {
            get => _totalWins;
            set => SetProperty(ref _totalWins, value);
        }
        
        public int TotalLosses
        {
            get => _totalLosses;
            set => SetProperty(ref _totalLosses, value);
        }
        
        public ObservableCollection<ClassStatistic> ClassStatistics
        {
            get => _classStatistics;
            set => SetProperty(ref _classStatistics, value);
        }
        
        public ObservableCollection<CardStatistic> CardStatistics
        {
            get => _cardStatistics;
            set => SetProperty(ref _cardStatistics, value);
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
        
        public ICommand RefreshStatsCommand { get; }
        public ICommand ExportStatsCommand { get; }
        
        #endregion
        
        #region Methods
        
        private async Task RefreshStatisticsAsync()
        {
            IsLoading = true;
            StatusMessage = "Calculating statistics...";
            
            try
            {
                await Task.Run(() =>
                {
                    CalculateOverallStatistics();
                    CalculateClassStatistics();
                    CalculateCardStatistics();
                });
                
                StatusMessage = "Statistics updated";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refreshing statistics");
                StatusMessage = "Error calculating statistics";
            }
            finally
            {
                IsLoading = false;
            }
        }
        
        private void CalculateOverallStatistics()
        {
            // Calculate overall win rate from historical data
            // This would typically come from a persistence service
            TotalRuns = 0;
            TotalWins = 0;
            TotalLosses = 0;
            OverallWinRate = TotalRuns > 0 ? (double)TotalWins / TotalRuns * 100 : 0;
        }
        
        private void CalculateClassStatistics()
        {
            // Calculate per-class statistics
            var stats = new List<ClassStatistic>();
            
            // Placeholder data - would come from persistence
            var classes = new[] { "Warrior", "Shaman", "Rogue", "Paladin", "Hunter", 
                                  "Druid", "Warlock", "Mage", "Priest", "Demon Hunter" };
            
            foreach (var heroClass in classes)
            {
                stats.Add(new ClassStatistic
                {
                    ClassName = heroClass,
                    Runs = 0,
                    AverageWins = 0,
                    WinRate = 0
                });
            }
            
            ClassStatistics = new ObservableCollection<ClassStatistic>(stats);
        }
        
        private void CalculateCardStatistics()
        {
            // Calculate per-card statistics
            var stats = new List<CardStatistic>();
            
            // Would typically analyze historical draft and performance data
            // For now, just create empty collection
            
            CardStatistics = new ObservableCollection<CardStatistic>(stats);
        }
        
        private void ExportStatistics()
        {
            _logger.LogInformation("Exporting statistics");
            // Export logic would go here
        }
        
        #endregion
    }
    
    // Model classes for statistics
    public class ClassStatistic
    {
        public string ClassName { get; set; }
        public int Runs { get; set; }
        public double AverageWins { get; set; }
        public double WinRate { get; set; }
    }
    
    public class CardStatistic
    {
        public string CardName { get; set; }
        public int TimesPicked { get; set; }
        public int TimesOffered { get; set; }
        public double PickRate { get; set; }
        public double WinRateWhenPicked { get; set; }
    }
}