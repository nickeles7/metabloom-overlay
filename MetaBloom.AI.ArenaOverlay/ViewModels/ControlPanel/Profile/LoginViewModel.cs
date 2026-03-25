using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.Commands;
using MetaBloom.AI.ArenaOverlay.Services.ControlPanel;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Auth;

namespace MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Profile
{
    public class LoginViewModel : ViewModelBase
    {
        private readonly AuthStore _authStore;
        private readonly IAuthService _authService;
        private readonly ILogger<LoginViewModel> _logger;

        private string _email;
        private string _password;
        private bool _isBusy;
        private string _errorMessage;

        public LoginViewModel(AuthStore authStore, IAuthService authService, ILogger<LoginViewModel> logger)
        {
            _authStore = authStore;
            _authService = authService;
            _logger = logger;

            SignInCommand = new AsyncRelayCommand(SignInAsync, () => !IsBusy);
            SignInWithGoogleCommand = new AsyncRelayCommand(SignInWithGoogleAsync, () => !IsBusy);
            ContinueWithoutLoginCommand = new Commands.RelayCommand(() => ContinueWithoutLogin());
            OpenWebsiteCommand = new Commands.RelayCommand(() => OpenWebsite());
        }

        public string Email
        {
            get => _email;
            set => SetProperty(ref _email, value);
        }

        public string Password
        {
            get => _password;
            set => SetProperty(ref _password, value);
        }

        public bool IsBusy
        {
            get => _isBusy;
            set => SetProperty(ref _isBusy, value);
        }

        public string ErrorMessage
        {
            get => _errorMessage;
            set => SetProperty(ref _errorMessage, value);
        }

        public AsyncRelayCommand SignInCommand { get; }
        public AsyncRelayCommand SignInWithGoogleCommand { get; }
        public Commands.RelayCommand ContinueWithoutLoginCommand { get; }
        public Commands.RelayCommand OpenWebsiteCommand { get; }

        private async Task SignInAsync()
        {
            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
            {
                ErrorMessage = "Email and password are required";
                return;
            }

            ErrorMessage = null;
            IsBusy = true;
            _authStore.SetAuthenticating();

            try
            {
                var success = await _authService.LoginAsync(Email, Password);
                if (success)
                {
                    var subscription = await _authService.GetSubscriptionAsync(Email);
                    _authStore.SetAuthenticated(Email, subscription);
                    _logger.LogInformation("User logged in: {Email}, Subscription: {Subscription}", Email, subscription);
                }
                else
                {
                    ErrorMessage = "Invalid credentials";
                    _authStore.SetUnauthenticated();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Login failed");
                ErrorMessage = "Login failed. Please try again.";
                _authStore.SetUnauthenticated();
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task SignInWithGoogleAsync()
        {
            ErrorMessage = null;
            IsBusy = true;
            _authStore.SetAuthenticating();

            try
            {
                var success = await _authService.LoginWithGoogleAsync();
                if (success)
                {
                    // Get the email from the authenticated user
                    var email = _authService.GetCurrentUserEmail();
                    var subscription = await _authService.GetSubscriptionAsync(email);
                    _authStore.SetAuthenticated(email, subscription);
                    _logger.LogInformation("User logged in via Google: {Email}, Subscription: {Subscription}", email, subscription);
                }
                else
                {
                    ErrorMessage = "Google authentication failed";
                    _authStore.SetUnauthenticated();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Google login failed");
                ErrorMessage = "Google login failed. Please try again.";
                _authStore.SetUnauthenticated();
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void ContinueWithoutLogin()
        {
            _authStore.SetUnauthenticated();
            // Navigation handled by ShellViewModel watching auth state
        }

        private void OpenWebsite()
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://metabloom.ai/login",
                UseShellExecute = true
            });
        }
    }
}