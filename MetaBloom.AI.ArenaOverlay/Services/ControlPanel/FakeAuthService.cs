using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Auth;

namespace MetaBloom.AI.ArenaOverlay.Services.ControlPanel
{
    public class FakeAuthService : IAuthService
    {
        private readonly ILogger<FakeAuthService> _logger;

        public FakeAuthService(ILogger<FakeAuthService> logger)
        {
            _logger = logger;
        }

        public async Task<bool> LoginAsync(string email, string password, CancellationToken ct = default)
        {
            _logger.LogInformation("Fake login attempt for {Email}", email);
            await Task.Delay(1500, ct);

            // Accept any non-empty email and password
            return !string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password);
        }

        public async Task<bool> LoginWithGoogleAsync(CancellationToken ct = default)
        {
            _logger.LogInformation("Fake Google login attempt");
            await Task.Delay(1500, ct);

            // Always succeed for fake auth
            return true;
        }

        public async Task<SubscriptionStatus> GetSubscriptionAsync(string email, CancellationToken ct = default)
        {
            await Task.Delay(500, ct);

            // Return Premium for @metabloom.ai emails, otherwise Free
            return email?.Contains("@metabloom.ai") == true
                ? SubscriptionStatus.Premium
                : SubscriptionStatus.Free;
        }

        public string GetCurrentUserEmail()
        {
            return "fake.user@metabloom.ai";
        }

        public async Task LogoutAsync(CancellationToken ct = default)
        {
            _logger.LogInformation("Fake logout");
            await Task.Delay(500, ct);
        }

        public async Task<bool> TryRestoreSessionAsync(CancellationToken ct = default)
        {
            _logger.LogInformation("Fake session restore attempt");
            await Task.Delay(1000, ct);

            // Simulate 50% chance of having stored credentials
            return new Random().Next(2) == 1;
        }

        public async Task<bool> HasStoredCredentialsAsync(CancellationToken ct = default)
        {
            await Task.Delay(100, ct);

            // Always return false for fake auth
            return false;
        }
    }
}