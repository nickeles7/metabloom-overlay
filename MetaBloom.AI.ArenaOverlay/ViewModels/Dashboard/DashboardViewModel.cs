using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using MetaBloom.AI.ArenaOverlay.Commands;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace MetaBloom.AI.ArenaOverlay.ViewModels.Dashboard
{
    /// <summary>
    /// View model for the main dashboard window
    /// </summary>
    public class DashboardViewModel : ViewModelBase
    {
        private readonly IServiceProvider _serviceProvider;
        private string _currentFeature = "Arena";
        private string _currentTab = "My Runs";
        private bool _isHearthstoneRunning;
        private bool _isInDraft;
        private int? _currentPickNumber;
        private string _currentScene = "Unknown";
        private List<string> _lastCardsDetected;
        private string _lastPickedCard;
        private string _lastAiRecommendation;
        private object _currentViewModel;
        
        public DashboardViewModel(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            
            // Initialize commands
            NavigateToArenaCommand = new Commands.RelayCommand(() => SetCurrentViewModel(CreateArenaNavigationViewModel()));
        }

        #region Commands

        public ICommand NavigateToArenaCommand { get; }
        // Future commands for Analysis and Profile tabs will be added here when implemented

        #endregion

        #region Properties

        public object CurrentViewModel
        {
            get => _currentViewModel;
            set => SetProperty(ref _currentViewModel, value);
        }

        public string CurrentFeature
        {
            get => _currentFeature;
            set => SetProperty(ref _currentFeature, value);
        }

        public string CurrentTab
        {
            get => _currentTab;
            set => SetProperty(ref _currentTab, value);
        }

        public bool IsHearthstoneRunning
        {
            get => _isHearthstoneRunning;
            set
            {
                if (SetProperty(ref _isHearthstoneRunning, value))
                {
                    OnPropertyChanged(nameof(ConnectionStatusText));
                }
            }
        }

        public bool IsInDraft
        {
            get => _isInDraft;
            set
            {
                if (SetProperty(ref _isInDraft, value))
                {
                    OnPropertyChanged(nameof(DraftStatusText));
                }
            }
        }

        public int? CurrentPickNumber
        {
            get => _currentPickNumber;
            set
            {
                if (SetProperty(ref _currentPickNumber, value))
                {
                    // Batch notifications for related properties
                    OnPropertyChanged(nameof(DraftProgressText));
                    OnPropertyChanged(nameof(DraftProgressPercent));
                }
            }
        }

        public string CurrentScene
        {
            get => _currentScene;
            set => SetProperty(ref _currentScene, value);
        }

        public List<string> LastCardsDetected
        {
            get => _lastCardsDetected;
            set => SetProperty(ref _lastCardsDetected, value);
        }

        public string LastPickedCard
        {
            get => _lastPickedCard;
            set => SetProperty(ref _lastPickedCard, value);
        }

        public string LastAiRecommendation
        {
            get => _lastAiRecommendation;
            set => SetProperty(ref _lastAiRecommendation, value);
        }

        #endregion

        #region Computed Properties

        public string ConnectionStatusText
        {
            get => IsHearthstoneRunning ? "Connected" : "Waiting for Hearthstone";
        }

        public string DraftStatusText
        {
            get
            {
                if (!IsInDraft) return "Not in draft";
                if (CurrentPickNumber.HasValue) return $"Pick {CurrentPickNumber}/30";
                return "In draft";
            }
        }

        public string DraftProgressText
        {
            get => CurrentPickNumber.HasValue ? $"{CurrentPickNumber}/30" : "—";
        }

        public double DraftProgressPercent
        {
            get => CurrentPickNumber.HasValue ? (CurrentPickNumber.Value / 30.0 * 100) : 0;
        }

        #endregion

        #region Methods

        public void SetCurrentViewModel(object viewModel)
        {
            CurrentViewModel = viewModel;
            CurrentFeature = viewModel?.GetType().Name.Replace("NavigationViewModel", "") ?? "Arena";
        }

        private object CreateArenaNavigationViewModel()
        {
            // Create ArenaNavigationViewModel using DI
            return _serviceProvider.GetService<ArenaNavigationViewModel>();
        }

        #endregion
    }
}