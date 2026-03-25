using MetaBloom.AI.ArenaOverlay.ViewModels;

namespace MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Auth
{
    public enum AuthStatus
    {
        Unauthenticated,
        Authenticating,
        Authenticated
    }

    public enum SubscriptionStatus
    {
        Unknown,
        Free,
        Premium
    }

    public class AuthStore : ViewModelBase
    {
        private AuthStatus _status = AuthStatus.Unauthenticated;
        private SubscriptionStatus _subscription = SubscriptionStatus.Unknown;
        private string _userEmail;

        public AuthStatus Status
        {
            get => _status;
            private set
            {
                if (SetProperty(ref _status, value))
                {
                    OnPropertyChanged(nameof(IsAuthenticated));
                }
            }
        }

        public SubscriptionStatus Subscription
        {
            get => _subscription;
            private set
            {
                if (SetProperty(ref _subscription, value))
                {
                    OnPropertyChanged(nameof(IsPremium));
                }
            }
        }

        public string UserEmail
        {
            get => _userEmail;
            private set => SetProperty(ref _userEmail, value);
        }

        public bool IsAuthenticated => Status == AuthStatus.Authenticated;
        public bool IsPremium => Subscription == SubscriptionStatus.Premium;

        public void SetAuthenticating()
        {
            Status = AuthStatus.Authenticating;
        }

        public void SetAuthenticated(string email, SubscriptionStatus subscription)
        {
            UserEmail = email;
            Subscription = subscription;
            Status = AuthStatus.Authenticated;
        }

        public void SetUnauthenticated()
        {
            UserEmail = null;
            Subscription = SubscriptionStatus.Unknown;
            Status = AuthStatus.Unauthenticated;
        }
    }
}