using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using System.Diagnostics;
using Newtonsoft.Json;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services.ControlPanel
{
    public class GoogleOAuthHelper
    {
        private readonly ILogger<GoogleOAuthHelper> _logger;
        private readonly HttpListener _httpListener;
        private readonly string _redirectUri = "http://localhost:8080/";

        // Use the OAuth client ID from configuration
        private readonly string _clientId = FirebaseConfig.GoogleOAuthClientId;

        // Google OAuth 2.0 endpoints
        private const string AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
        private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
        private const string UserInfoEndpoint = "https://www.googleapis.com/oauth2/v1/userinfo";

        public GoogleOAuthHelper(ILogger<GoogleOAuthHelper> logger)
        {
            _logger = logger;
            _httpListener = new HttpListener();
            _httpListener.Prefixes.Add(_redirectUri);
        }

        public async Task<GoogleAuthResult> AuthenticateAsync()
        {
            try
            {
                // Generate random state for CSRF protection
                var state = Guid.NewGuid().ToString("N");

                // Build authorization URL
                var authorizationUrl = BuildAuthorizationUrl(state);

                // Start local HTTP listener for redirect
                _httpListener.Start();
                _logger.LogInformation("Started HTTP listener on {RedirectUri}", _redirectUri);

                // Open browser for user authentication
                Process.Start(new ProcessStartInfo
                {
                    FileName = authorizationUrl,
                    UseShellExecute = true
                });

                // Wait for the OAuth callback
                var context = await _httpListener.GetContextAsync();

                // Extract authorization code from query string
                var code = HttpUtility.ParseQueryString(context.Request.Url.Query).Get("code");
                var returnedState = HttpUtility.ParseQueryString(context.Request.Url.Query).Get("state");

                // Validate state to prevent CSRF
                if (returnedState != state)
                {
                    throw new Exception("Invalid state parameter - possible CSRF attack");
                }

                // Send response to browser
                await SendBrowserResponse(context);

                // Stop listener
                _httpListener.Stop();

                if (string.IsNullOrEmpty(code))
                {
                    throw new Exception("No authorization code received");
                }

                // Exchange authorization code for tokens
                var tokens = await ExchangeCodeForTokensAsync(code);

                // Get user info using access token
                var userInfo = await GetUserInfoAsync(tokens.AccessToken);

                // Now exchange Google tokens for Firebase auth
                var firebaseResult = await SignInWithGoogleToFirebase(tokens.IdToken);

                return new GoogleAuthResult
                {
                    Success = true,
                    Email = userInfo.Email,
                    DisplayName = userInfo.Name,
                    FirebaseIdToken = firebaseResult.IdToken,
                    FirebaseUserId = firebaseResult.LocalId,
                    RefreshToken = firebaseResult.RefreshToken,
                    EmailVerified = userInfo.VerifiedEmail
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Google OAuth authentication failed");
                return new GoogleAuthResult
                {
                    Success = false,
                    Error = ex.Message
                };
            }
            finally
            {
                if (_httpListener.IsListening)
                {
                    _httpListener.Stop();
                }
            }
        }

        private string BuildAuthorizationUrl(string state)
        {
            var parameters = new[]
            {
                $"client_id={Uri.EscapeDataString(_clientId)}",
                $"redirect_uri={Uri.EscapeDataString(_redirectUri)}",
                "response_type=code",
                "scope=openid%20email%20profile",
                $"state={state}",
                "access_type=offline",
                "prompt=select_account" // Force account selection
            };

            return $"{AuthorizationEndpoint}?{string.Join("&", parameters)}";
        }

        private async Task SendBrowserResponse(HttpListenerContext context)
        {
            var response = context.Response;
            const string responseHtml = @"
                <html>
                <head>
                    <title>Authentication Complete</title>
                    <style>
                        body { font-family: Arial; text-align: center; padding: 50px; }
                        .success { color: green; }
                    </style>
                </head>
                <body>
                    <h1 class='success'>Authentication Successful!</h1>
                    <p>You can now close this window and return to MetaBloom.</p>
                    <script>window.setTimeout(function(){window.close();}, 2000);</script>
                </body>
                </html>";

            var buffer = Encoding.UTF8.GetBytes(responseHtml);
            response.ContentLength64 = buffer.Length;
            response.ContentType = "text/html; charset=utf-8";
            await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
            response.OutputStream.Close();
        }

        private async Task<GoogleTokens> ExchangeCodeForTokensAsync(string code)
        {
            using (var httpClient = new HttpClient())
            {
                var tokenRequest = new
                {
                    code = code,
                    client_id = _clientId,
                    client_secret = "", // Not needed for native apps
                    redirect_uri = _redirectUri,
                    grant_type = "authorization_code"
                };

                var json = JsonConvert.SerializeObject(tokenRequest);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await httpClient.PostAsync(TokenEndpoint, content);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new Exception($"Token exchange failed: {responseContent}");
                }

                return JsonConvert.DeserializeObject<GoogleTokens>(responseContent);
            }
        }

        private async Task<GoogleUserInfo> GetUserInfoAsync(string accessToken)
        {
            using (var httpClient = new HttpClient())
            {
                httpClient.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var response = await httpClient.GetAsync(UserInfoEndpoint);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new Exception($"Failed to get user info: {responseContent}");
                }

                return JsonConvert.DeserializeObject<GoogleUserInfo>(responseContent);
            }
        }

        private async Task<FirebaseGoogleAuthResponse> SignInWithGoogleToFirebase(string googleIdToken)
        {
            // Exchange Google ID token for Firebase auth
            var firebaseAuthUrl = $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithIdp?key={FirebaseConfig.ApiKey}";

            using (var httpClient = new HttpClient())
            {
                var requestBody = new
                {
                    postBody = $"id_token={googleIdToken}&providerId=google.com",
                    requestUri = _redirectUri,
                    returnIdpCredential = true,
                    returnSecureToken = true
                };

                var json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await httpClient.PostAsync(firebaseAuthUrl, content);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Firebase Google auth failed: {Response}", responseContent);
                    throw new Exception("Failed to authenticate with Firebase using Google credentials");
                }

                return JsonConvert.DeserializeObject<FirebaseGoogleAuthResponse>(responseContent);
            }
        }

        // Response models
        public class GoogleAuthResult
        {
            public bool Success { get; set; }
            public string Email { get; set; }
            public string DisplayName { get; set; }
            public string FirebaseIdToken { get; set; }
            public string FirebaseUserId { get; set; }
            public string RefreshToken { get; set; }
            public bool EmailVerified { get; set; }
            public string Error { get; set; }
        }

        private class GoogleTokens
        {
            [JsonProperty("access_token")]
            public string AccessToken { get; set; }

            [JsonProperty("id_token")]
            public string IdToken { get; set; }

            [JsonProperty("refresh_token")]
            public string RefreshToken { get; set; }

            [JsonProperty("expires_in")]
            public int ExpiresIn { get; set; }
        }

        private class GoogleUserInfo
        {
            [JsonProperty("email")]
            public string Email { get; set; }

            [JsonProperty("name")]
            public string Name { get; set; }

            [JsonProperty("verified_email")]
            public bool VerifiedEmail { get; set; }

            [JsonProperty("picture")]
            public string Picture { get; set; }
        }

        private class FirebaseGoogleAuthResponse
        {
            [JsonProperty("localId")]
            public string LocalId { get; set; }

            [JsonProperty("idToken")]
            public string IdToken { get; set; }

            [JsonProperty("email")]
            public string Email { get; set; }

            [JsonProperty("displayName")]
            public string DisplayName { get; set; }

            [JsonProperty("emailVerified")]
            public bool EmailVerified { get; set; }
        }
    }
}