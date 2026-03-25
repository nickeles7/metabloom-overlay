using System;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.Commands;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Auth;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Profile;
using MetaBloom.AI.ArenaOverlay.Services.ControlPanel;

namespace MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel
{
    /// <summary>
    /// ViewModel for the ControlPanel shell with dual-tier navigation
    /// </summary>
    public class ShellViewModel : ViewModelBase
    {
        private readonly ILogger<ShellViewModel> _logger;
        private readonly AuthStore _authStore;
        private readonly IAuthService _authService;
        private readonly LoginViewModel _loginViewModel;
        private readonly AccountViewModel _accountViewModel;

        // Navigation enums
        public enum PrimaryTab { MetaForgeAI, Profile, Settings }
        public enum ProfileTab { Account, Runs, Stats }
        public enum SettingsTab { General, Overlays, AIConfig, Hotkeys, Advanced }

        // Navigation state
        private PrimaryTab _selectedPrimary = PrimaryTab.MetaForgeAI;
        private ProfileTab _selectedProfile = ProfileTab.Account;
        private SettingsTab _selectedSettings = SettingsTab.General;

        public ShellViewModel(
            ILogger<ShellViewModel> logger,
            AuthStore authStore,
            IAuthService authService,
            LoginViewModel loginViewModel,
            AccountViewModel accountViewModel)
        {
            _logger = logger;
            _authStore = authStore;
            _authService = authService;
            _loginViewModel = loginViewModel;
            _accountViewModel = accountViewModel;
            _logger.LogInformation("ShellViewModel initialized with navigation support");

            // Subscribe to auth changes
            _authStore.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(AuthStore.Status) ||
                    e.PropertyName == nameof(AuthStore.Subscription))
                {
                    _logger.LogInformation("Auth state changed - Status: {Status}, Subscription: {Sub}, CanUseMetaForge: {Can}",
                        _authStore.Status, _authStore.Subscription, CanUseMetaForge);
                    OnPropertyChanged(nameof(CanUseMetaForge));
                    OnPropertyChanged(nameof(IsRunsStatsVisible));
                }
            };

            // Start on Profile if not authenticated
            if (!_authStore.IsAuthenticated)
            {
                SelectedPrimary = PrimaryTab.Profile;

                // Attempt auto-login from stored credentials
                _ = TryAutoLoginAsync();
            }

            // Initialize commands
            SelectPrimaryCommand = new RelayCommand<PrimaryTab>(OnSelectPrimary);
            SelectProfileCommand = new RelayCommand<ProfileTab>(p => SelectedProfile = p);
            SelectSettingsCommand = new RelayCommand<SettingsTab>(s => SelectedSettings = s);
        }

        public string WindowTitle => "MetaBloom Control Panel";

        // Navigation properties
        public PrimaryTab SelectedPrimary
        {
            get => _selectedPrimary;
            set => SetProperty(ref _selectedPrimary, value);
        }

        public ProfileTab SelectedProfile
        {
            get => _selectedProfile;
            set => SetProperty(ref _selectedProfile, value);
        }

        public SettingsTab SelectedSettings
        {
            get => _selectedSettings;
            set => SetProperty(ref _selectedSettings, value);
        }

        public bool IsSubNavVisible => SelectedPrimary != PrimaryTab.MetaForgeAI;
        public bool CanUseMetaForge => _authStore.IsAuthenticated && _authStore.IsPremium;
        public bool IsRunsStatsVisible => _authStore.IsAuthenticated;
        public AuthStore AuthStore => _authStore;
        public LoginViewModel LoginViewModel => _loginViewModel;
        public AccountViewModel AccountViewModel => _accountViewModel;

        // Navigation commands
        public ICommand SelectPrimaryCommand { get; }
        public ICommand SelectProfileCommand { get; }
        public ICommand SelectSettingsCommand { get; }

        private void OnSelectPrimary(PrimaryTab tab)
        {
            if (tab == PrimaryTab.MetaForgeAI && !CanUseMetaForge)
            {
                _logger.LogWarning("User attempted to access MetaForgeAI without premium");
                SelectedPrimary = PrimaryTab.Profile;
                return;
            }

            SelectedPrimary = tab;
            OnPropertyChanged(nameof(IsSubNavVisible));
            SetDefaultSubTab();
        }

        private void SetDefaultSubTab()
        {
            switch (SelectedPrimary)
            {
                case PrimaryTab.Profile:
                    SelectedProfile = ProfileTab.Account;
                    break;
                case PrimaryTab.Settings:
                    SelectedSettings = SettingsTab.General;
                    break;
            }
        }

        private async Task TryAutoLoginAsync()
        {
            try
            {
                _logger.LogInformation("Checking for stored credentials on startup");

                // Check if we have stored credentials
                if (!await _authService.HasStoredCredentialsAsync())
                {
                    _logger.LogDebug("No stored credentials found");
                    return;
                }

                _logger.LogInformation("Found stored credentials, attempting auto-login");

                // Set authenticating state
                _authStore.SetAuthenticating();

                // Try to restore session
                var restored = await _authService.TryRestoreSessionAsync();

                if (restored)
                {
                    // Get current user email from auth service
                    var email = _authService.GetCurrentUserEmail();

                    // Get subscription status
                    var subscription = await _authService.GetSubscriptionAsync(email);

                    // Update auth store with authenticated state
                    _authStore.SetAuthenticated(email, subscription);

                    _logger.LogInformation("Auto-login successful for {Email}, Subscription: {Subscription}",
                        email, subscription);

                    // Navigate to MetaForgeAI if user has premium
                    if (subscription == SubscriptionStatus.Premium)
                    {
                        SelectedPrimary = PrimaryTab.MetaForgeAI;
                    }
                    else
                    {
                        // Stay on Profile tab but show account view instead of login
                        SelectedPrimary = PrimaryTab.Profile;
                    }
                }
                else
                {
                    _logger.LogWarning("Failed to restore session, user will need to login");
                    _authStore.SetUnauthenticated();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during auto-login attempt");
                _authStore.SetUnauthenticated();
            }
        }
    }
}