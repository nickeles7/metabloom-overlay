using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.Commands;
using MetaBloom.AI.ArenaOverlay.Services.ControlPanel;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Auth;

namespace MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Profile
{
    public class AccountViewModel : ViewModelBase
    {
        private readonly IAuthService _authService;
        private readonly ILogger<AccountViewModel> _logger;

        public AccountViewModel(AuthStore authStore, IAuthService authService, ILogger<AccountViewModel> logger)
        {
            AuthStore = authStore;
            _authService = authService;
            _logger = logger;

            SignOutCommand = new AsyncRelayCommand(SignOutAsync);
            ManageSubscriptionCommand = new Commands.RelayCommand(() => ManageSubscription());
        }

        public AuthStore AuthStore { get; }

        public AsyncRelayCommand SignOutCommand { get; }
        public Commands.RelayCommand ManageSubscriptionCommand { get; }

        private async Task SignOutAsync()
        {
            _logger.LogInformation("User signing out");
            await _authService.LogoutAsync();
            AuthStore.SetUnauthenticated();
        }

        private void ManageSubscription()
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://metabloom.ai/account",
                UseShellExecute = true
            });
        }
    }
}