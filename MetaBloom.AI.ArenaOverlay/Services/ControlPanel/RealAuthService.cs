using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Auth;
using System.Collections.Generic;
using System.Net.Http.Headers;

namespace MetaBloom.AI.ArenaOverlay.Services.ControlPanel
{
    public class RealAuthService : IAuthService
    {
        private readonly ILogger<RealAuthService> _logger;
        private readonly HttpClient _httpClient;
        private readonly CredentialService _credentialService;
        private string _currentUserToken;
        private string _currentUserId;
        private string _currentUserEmail;
        private string _currentRefreshToken;

        public RealAuthService(
            ILogger<RealAuthService> logger,
            HttpClient httpClient,
            CredentialService credentialService)
        {
            _logger = logger;
            _httpClient = httpClient;
            _credentialService = credentialService;
            _httpClient.BaseAddress = new Uri(FirebaseConfig.BaseApiUrl);
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        public async Task<bool> LoginAsync(string email, string password, CancellationToken ct = default)
        {
            try
            {
                _logger.LogInformation("Attempting Firebase authentication for {Email}", email);

                // Firebase Auth REST API endpoint for email/password sign-in
                var firebaseAuthUrl = $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={FirebaseConfig.ApiKey}";

                var requestBody = new
                {
                    email = email,
                    password = password,
                    returnSecureToken = true
                };

                var json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                using (var authClient = new HttpClient())
                {
                    var response = await authClient.PostAsync(firebaseAuthUrl, content, ct);
                    var responseContent = await response.Content.ReadAsStringAsync();

                    if (!response.IsSuccessStatusCode)
                    {
                        _logger.LogWarning("Firebase auth failed: {Response}", responseContent);
                        return false;
                    }

                    var authResponse = JsonConvert.DeserializeObject<FirebaseAuthResponse>(responseContent);

                    // Store auth token and user ID for subsequent API calls
                    _currentUserToken = authResponse.IdToken;
                    _currentUserId = authResponse.LocalId;
                    _currentUserEmail = email;
                    _currentRefreshToken = authResponse.RefreshToken;

                    _logger.LogInformation("Successfully authenticated user {UserId}", _currentUserId);

                    // Store credentials for session persistence
                    await _credentialService.StoreCredentialsAsync(
                        authResponse.RefreshToken,
                        authResponse.IdToken,
                        authResponse.LocalId,
                        email);

                    // Initialize user profile in Firestore via website API
                    await InitializeUserProfile(email, authResponse.DisplayName, authResponse.EmailVerified, ct);

                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Login failed for {Email}", email);
                return false;
            }
        }

        public async Task<bool> LoginWithGoogleAsync(CancellationToken ct = default)
        {
            try
            {
                _logger.LogInformation("Starting Google OAuth authentication");

                // Create OAuth helper with proper logger
                var loggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder => builder.AddConsole());
                var oauthLogger = loggerFactory.CreateLogger<GoogleOAuthHelper>();
                var oauthHelper = new GoogleOAuthHelper(oauthLogger);

                // Perform OAuth authentication
                var result = await oauthHelper.AuthenticateAsync();

                if (!result.Success)
                {
                    _logger.LogWarning("Google authentication failed: {Error}", result.Error);
                    return false;
                }

                // Store auth credentials
                _currentUserToken = result.FirebaseIdToken;
                _currentUserId = result.FirebaseUserId;
                _currentUserEmail = result.Email;
                _currentRefreshToken = result.RefreshToken;

                _logger.LogInformation("Successfully authenticated via Google for user {Email}", result.Email);

                // Store credentials for session persistence
                await _credentialService.StoreCredentialsAsync(
                    result.RefreshToken,
                    result.FirebaseIdToken,
                    result.FirebaseUserId,
                    result.Email);

                // Initialize user profile in Firestore
                await InitializeUserProfile(result.Email, result.DisplayName, result.EmailVerified, ct);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Google login failed");
                return false;
            }
        }

        public async Task<SubscriptionStatus> GetSubscriptionAsync(string email, CancellationToken ct = default)
        {
            try
            {
                if (string.IsNullOrEmpty(_currentUserId))
                {
                    _logger.LogWarning("No current user ID available for subscription check");
                    return SubscriptionStatus.Unknown;
                }

                _logger.LogInformation("Fetching subscription status for user {UserId}", _currentUserId);

                // Call the website's subscription status API
                var url = $"{FirebaseConfig.SubscriptionStatusEndpoint}?userId={_currentUserId}";

                // Add auth token to request headers
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", _currentUserToken);

                var response = await _httpClient.GetAsync(url, ct);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Failed to fetch subscription status: {StatusCode}", response.StatusCode);
                    return SubscriptionStatus.Free;
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                _logger.LogInformation("Subscription API response: {Response}", responseContent);

                var subscriptionResponse = JsonConvert.DeserializeObject<SubscriptionStatusResponse>(responseContent);

                // Log the plan details
                _logger.LogInformation("Parsed subscription - Plan: {Plan}, HasActive: {Active}",
                    subscriptionResponse.CurrentPlan,
                    subscriptionResponse.HasActiveSubscription);

                // Map the plan type to our SubscriptionStatus enum
                var result = subscriptionResponse.CurrentPlan switch
                {
                    "plus" => SubscriptionStatus.Premium,     // MetaBloom Plus subscription
                    "premium" => SubscriptionStatus.Premium,
                    "standard" => SubscriptionStatus.Premium, // Treat standard as premium for overlay access
                    "free" => SubscriptionStatus.Free,
                    _ => SubscriptionStatus.Free
                };

                _logger.LogInformation("Mapped subscription status: {Status}", result);
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get subscription status");
                return SubscriptionStatus.Unknown;
            }
        }

        public string GetCurrentUserEmail()
        {
            return _currentUserEmail;
        }

        public async Task LogoutAsync(CancellationToken ct = default)
        {
            _logger.LogInformation("Logging out user");

            // Clear stored tokens
            _currentUserToken = null;
            _currentUserId = null;
            _currentUserEmail = null;
            _currentRefreshToken = null;

            // Clear persisted credentials
            await _credentialService.ClearCredentialsAsync();

            // Firebase automatically handles token revocation on client side
            // No API call needed for basic logout

            await Task.CompletedTask;
        }

        private async Task InitializeUserProfile(string email, string displayName, bool emailVerified, CancellationToken ct)
        {
            try
            {
                var requestBody = new
                {
                    userId = _currentUserId,
                    email = email,
                    displayName = displayName ?? email.Split('@')[0],
                    emailVerified = emailVerified
                };

                var json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", _currentUserToken);

                var response = await _httpClient.PostAsync(FirebaseConfig.UserInitializeEndpoint, content, ct);

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("User profile initialized successfully");
                }
                else
                {
                    _logger.LogWarning("Failed to initialize user profile: {StatusCode}", response.StatusCode);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize user profile");
                // Don't throw - this is not critical for login success
            }
        }

        public async Task<bool> TryRestoreSessionAsync(CancellationToken ct = default)
        {
            try
            {
                _logger.LogInformation("Attempting to restore previous session");

                // Get stored credentials
                var stored = await _credentialService.GetStoredCredentialsAsync();
                if (stored == null)
                {
                    _logger.LogDebug("No stored credentials found");
                    return false;
                }

                _logger.LogInformation("Found stored credentials for {Email}, attempting token refresh", stored.Email);

                // Exchange refresh token for new ID token
                var refreshUrl = $"https://securetoken.googleapis.com/v1/token?key={FirebaseConfig.ApiKey}";

                var refreshRequest = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    {"grant_type", "refresh_token"},
                    {"refresh_token", stored.RefreshToken}
                });

                using (var refreshClient = new HttpClient())
                {
                    var response = await refreshClient.PostAsync(refreshUrl, refreshRequest, ct);

                    if (!response.IsSuccessStatusCode)
                    {
                        _logger.LogWarning("Token refresh failed: {StatusCode}", response.StatusCode);

                        // Clear invalid credentials
                        await _credentialService.ClearCredentialsAsync();
                        return false;
                    }

                    var responseContent = await response.Content.ReadAsStringAsync();
                    var refreshResponse = JsonConvert.DeserializeObject<FirebaseRefreshResponse>(responseContent);

                    // Update current session
                    _currentUserToken = refreshResponse.IdToken;
                    _currentRefreshToken = refreshResponse.RefreshToken;
                    _currentUserId = stored.UserId ?? refreshResponse.UserId;
                    _currentUserEmail = stored.Email;

                    _logger.LogInformation("Session restored successfully for {Email}", stored.Email);

                    // Store updated tokens
                    await _credentialService.StoreCredentialsAsync(
                        refreshResponse.RefreshToken,
                        refreshResponse.IdToken,
                        _currentUserId,
                        _currentUserEmail);

                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to restore session");
                return false;
            }
        }

        public async Task<bool> HasStoredCredentialsAsync(CancellationToken ct = default)
        {
            try
            {
                var stored = await _credentialService.GetStoredCredentialsAsync();
                return stored != null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking for stored credentials");
                return false;
            }
        }

        private async Task<FirebaseRefreshResponse> RefreshAuthToken(string refreshToken, CancellationToken ct = default)
        {
            try
            {
                var refreshUrl = $"https://securetoken.googleapis.com/v1/token?key={FirebaseConfig.ApiKey}";

                var refreshRequest = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    {"grant_type", "refresh_token"},
                    {"refresh_token", refreshToken}
                });

                using (var refreshClient = new HttpClient())
                {
                    var response = await refreshClient.PostAsync(refreshUrl, refreshRequest, ct);

                    if (!response.IsSuccessStatusCode)
                    {
                        _logger.LogWarning("Token refresh failed");
                        return null;
                    }

                    var responseContent = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<FirebaseRefreshResponse>(responseContent);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to refresh auth token");
                return null;
            }
        }

        // Helper classes for Firebase API responses
        private class FirebaseAuthResponse
        {
            [JsonProperty("localId")]
            public string LocalId { get; set; }

            [JsonProperty("idToken")]
            public string IdToken { get; set; }

            [JsonProperty("refreshToken")]
            public string RefreshToken { get; set; }

            [JsonProperty("expiresIn")]
            public string ExpiresIn { get; set; }

            [JsonProperty("email")]
            public string Email { get; set; }

            [JsonProperty("displayName")]
            public string DisplayName { get; set; }

            [JsonProperty("registered")]
            public bool Registered { get; set; }

            [JsonProperty("emailVerified")]
            public bool EmailVerified { get; set; }
        }

        private class FirebaseRefreshResponse
        {
            [JsonProperty("id_token")]
            public string IdToken { get; set; }

            [JsonProperty("refresh_token")]
            public string RefreshToken { get; set; }

            [JsonProperty("expires_in")]
            public string ExpiresIn { get; set; }

            [JsonProperty("user_id")]
            public string UserId { get; set; }

            [JsonProperty("token_type")]
            public string TokenType { get; set; }

            [JsonProperty("project_id")]
            public string ProjectId { get; set; }
        }

        private class SubscriptionStatusResponse
        {
            [JsonProperty("hasActiveSubscription")]
            public bool HasActiveSubscription { get; set; }

            [JsonProperty("currentPlan")]
            public string CurrentPlan { get; set; }

            [JsonProperty("subscription")]
            public SubscriptionDetails Subscription { get; set; }
        }

        private class SubscriptionDetails
        {
            [JsonProperty("planType")]
            public string PlanType { get; set; }

            [JsonProperty("status")]
            public string Status { get; set; }

            [JsonProperty("stripeCustomerId")]
            public string StripeCustomerId { get; set; }

            [JsonProperty("stripeSubscriptionId")]
            public string StripeSubscriptionId { get; set; }
        }
    }
}