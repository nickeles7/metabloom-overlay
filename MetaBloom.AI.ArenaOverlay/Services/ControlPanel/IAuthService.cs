using System.Threading;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Auth;

namespace MetaBloom.AI.ArenaOverlay.Services.ControlPanel
{
    public interface IAuthService
    {
        Task<bool> LoginAsync(string email, string password, CancellationToken ct = default);
        Task<bool> LoginWithGoogleAsync(CancellationToken ct = default);
        Task LogoutAsync(CancellationToken ct = default);
        Task<SubscriptionStatus> GetSubscriptionAsync(string email, CancellationToken ct = default);
        string GetCurrentUserEmail();

        // Session persistence methods
        Task<bool> TryRestoreSessionAsync(CancellationToken ct = default);
        Task<bool> HasStoredCredentialsAsync(CancellationToken ct = default);
    }
}