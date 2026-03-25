using System;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.ViewModels.Dashboard
{
    public class ArenaNavigationViewModel : ViewModelBase
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ArenaNavigationViewModel> _logger;
        private readonly ChatDashboardViewModel _chatViewModel;
        
        private object _currentTabViewModel;
        private string _selectedTab = "Chat";

        public ArenaNavigationViewModel(
            IServiceProvider serviceProvider,
            ChatDashboardViewModel chatViewModel,
            ILogger<ArenaNavigationViewModel> logger)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _chatViewModel = chatViewModel ?? throw new ArgumentNullException(nameof(chatViewModel));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            
            // Initialize commands
            SelectChatCommand = new Commands.RelayCommand(() => SelectedTab = "Chat");
            // Temporarily disabled until fully implemented
            SelectMyRunsCommand = new Commands.RelayCommand(() => { /* Disabled */ }, () => false);
            SelectStatsCommand = new Commands.RelayCommand(() => { /* Disabled */ }, () => false);
            
            // Initialize with Chat tab
            UpdateCurrentTab();
        }

        #region Properties

        public object CurrentTabViewModel
        {
            get => _currentTabViewModel;
            set => SetProperty(ref _currentTabViewModel, value);
        }

        public string SelectedTab
        {
            get => _selectedTab;
            set
            {
                if (SetProperty(ref _selectedTab, value))
                {
                    UpdateCurrentTab();
                }
            }
        }

        public bool IsChatSelected => SelectedTab == "Chat";
        public bool IsMyRunsSelected => SelectedTab == "My Runs";
        public bool IsStatsSelected => SelectedTab == "Stats";

        #endregion

        #region Commands

        public ICommand SelectChatCommand { get; }
        public ICommand SelectMyRunsCommand { get; }
        public ICommand SelectStatsCommand { get; }

        #endregion

        #region Methods

        private void UpdateCurrentTab()
        {
            _logger.LogDebug("Switching to tab: {Tab}", SelectedTab);
            
            // Only Chat tab is currently enabled
            CurrentTabViewModel = _chatViewModel;
            
            /* Future implementation:
            CurrentTabViewModel = SelectedTab switch
            {
                "Chat" => _chatViewModel,
                "My Runs" => GetOrCreateMyRunsViewModel(),
                "Stats" => GetOrCreateStatsViewModel(),
                _ => _chatViewModel
            };
            */

            // Notify UI about selection changes
            OnPropertyChanged(nameof(IsChatSelected));
            OnPropertyChanged(nameof(IsMyRunsSelected));
            OnPropertyChanged(nameof(IsStatsSelected));
        }

        private object GetOrCreateMyRunsViewModel()
        {
            try
            {
                // Try to get MyRunsViewModel from DI if it's registered
                var viewModel = _serviceProvider.GetService<MyRunsViewModel>();
                if (viewModel != null) return viewModel;
                
                // Otherwise return null for now (will be implemented in Phase 5)
                _logger.LogWarning("MyRunsViewModel not found in DI container");
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating MyRunsViewModel");
                return null;
            }
        }

        private object GetOrCreateStatsViewModel()
        {
            try
            {
                // Try to get StatsViewModel from DI if it's registered
                var viewModel = _serviceProvider.GetService<StatsViewModel>();
                if (viewModel != null) return viewModel;
                
                // Otherwise return null for now (will be implemented in Phase 5)
                _logger.LogWarning("StatsViewModel not found in DI container");
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating StatsViewModel");
                return null;
            }
        }

        public void NavigateToChat()
        {
            _logger.LogInformation("NavigateToChat called");
            SelectedTab = "Chat";
        }

        #endregion
    }
}