namespace MetaBloom.AI.ArenaOverlay.Services.ControlPanel
{
    public static class FirebaseConfig
    {
        // Firebase Configuration — populate from your Firebase Console
        public const string ApiKey = "<YOUR_FIREBASE_API_KEY>";
        public const string AuthDomain = "<YOUR_FIREBASE_AUTH_DOMAIN>";
        public const string ProjectId = "<YOUR_FIREBASE_PROJECT_ID>";
        public const string StorageBucket = "<YOUR_FIREBASE_STORAGE_BUCKET>";
        public const string MessagingSenderId = "<YOUR_FIREBASE_MESSAGING_SENDER_ID>";
        public const string AppId = "<YOUR_FIREBASE_APP_ID>";
        public const string MeasurementId = "<YOUR_FIREBASE_MEASUREMENT_ID>";

        // Google OAuth Client ID — get from Google Cloud Console -> Credentials
        public const string GoogleOAuthClientId = "<YOUR_GOOGLE_OAUTH_CLIENT_ID>";

        // API endpoints
        // The website is deployed at www.metabloom.io with Next.js API routes
        public const string BaseApiUrl = "https://www.metabloom.io";
        public const string UserInitializeEndpoint = "/api/user/initialize";
        public const string SubscriptionStatusEndpoint = "/api/subscription/status";
    }
}