using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;
using MetaBloom.AI.ArenaOverlay.Services;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.Services.TextFormatting;
using MetaBloom.AI.ArenaOverlay.ViewModels;
using MetaBloom.AI.ArenaOverlay.ViewModels.Dashboard;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Auth;
using MetaBloom.AI.ArenaOverlay.ViewModels.ControlPanel.Profile;
using MetaBloom.AI.ArenaOverlay.Services.ControlPanel;
using MetaBloom.AI.ArenaOverlay.Views;
using MetaBloom.AI.ArenaOverlay.Views.Dashboard;
using MetaBloom.AI.ArenaOverlay.Views.ControlPanel;
using Squirrel;

namespace MetaBloom.AI.ArenaOverlay
{
    public partial class App : Application
    {
        private IHost _host;
        private IServiceProvider _serviceProvider;
        private SystemTrayManager _systemTrayManager;
        private MainDashboard _mainDashboard;
        private ShellWindow _shellWindow;
        private bool _useNewControlPanel = true; // Using new ControlPanel for active development

        private void ValidateResources()
        {
            LogMessage("=== Resource Validation ===");
            var resources = this.Resources;

            // List all available resource keys
            LogMessage("Available Application Resource Keys:");
            foreach (var key in resources.Keys.OfType<string>().OrderBy(k => k))
            {
                LogMessage($"  - {key}");
            }

            // Check for commonly used resources
            var requiredResources = new[]
            {
                "Background0", "Background1", "Background2",
                "TextPrimary", "TextSecondary", "Accent",
                "Border", "RadiusWindow", "WindowControlButton",
                "CloseButton", "SpacingM", "BooleanToVisibilityConverter",
                "BoolToTooltipConverter"
            };

            LogMessage("Checking Required Resources:");
            foreach (var key in requiredResources)
            {
                var exists = resources.Contains(key);
                LogMessage($"  {key}: {(exists ? "✓ Found" : "✗ MISSING")}");
                if (!exists)
                {
                    LogMessage($"    WARNING: Resource '{key}' not found in application resources!");
                }
            }
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            try
            {
                var startTime = DateTime.Now;
                LogMessage("========== APPLICATION STARTUP BEGIN ==========");
                LogMessage($"Application starting at {startTime:HH:mm:ss.fff}");

                // Validate resources early
                ValidateResources();

                // Check for Squirrel updates
                await CheckForUpdates();

                // Configure and build host
                LogMessage("Building host and DI container...");
                _host = CreateHostBuilder().Build();
                _serviceProvider = _host.Services;
                LogMessage($"Host built (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");

                // Handle unhandled exceptions
                AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
                DispatcherUnhandledException += OnDispatcherUnhandledException;

                // Start the host
                _host.Start();
                LogMessage($"Host started (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");

                // Initialize core services that need to start immediately
                LogMessage("--- Phase 1: Core Services ---");
                var draftOrchestrator = _serviceProvider.GetRequiredService<IDraftOrchestrator>();
                LogMessage($"DraftOrchestrator initialized: {draftOrchestrator != null} (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                
                // Initialize ReAnalysisOrchestrator to handle re-analysis requests
                var reAnalysisService = _serviceProvider.GetRequiredService<IReAnalysisService>();
                LogMessage($"ReAnalysisOrchestrator initialized: {reAnalysisService != null} (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                
                // Create ChatViewModel early so it can subscribe to events
                LogMessage("--- Phase 2: ViewModels (Event Subscriptions) ---");
                var chatViewModel = _serviceProvider.GetRequiredService<ChatViewModel>();
                LogMessage($"ChatViewModel initialized: {chatViewModel != null} (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                
                // Create ScoreViewModel early so it can subscribe to events
                var scoreViewModel = _serviceProvider.GetRequiredService<ScoreViewModel>();
                LogMessage($"ScoreViewModel initialized: {scoreViewModel != null} (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                
                // Create DeckTrackerViewModel early so it can subscribe to events
                var deckTrackerViewModel = _serviceProvider.GetRequiredService<DeckTrackerViewModel>();
                LogMessage($"DeckTrackerViewModel initialized: {deckTrackerViewModel != null} (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                
                // Initialize card highlighting service
                // COMMENTED OUT: Replaced by ScoreOverlay system
                // var cardHighlighter = _serviceProvider.GetRequiredService<CardHighlightService>();
                // LogMessage($"CardHighlightService initialized: {cardHighlighter != null}");
                
                // Initialize card image service and load mappings
                LogMessage("--- Phase 3: Background Services ---");
                var cardImageService = _serviceProvider.GetRequiredService<ICardImageService>();
                Task.Run(async () => await cardImageService.LoadCardMappingsAsync());
                LogMessage($"CardImageService initialized and loading mappings (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                
                // Initialize deck tracking service first (GameStateService depends on it)
                // NOTE: StartTracking() is now called by BootstrapService after MindVision is ready
                var deckTrackingService = _serviceProvider.GetRequiredService<IDeckTrackingService>();
                LogMessage($"DeckTrackingService created (deferred start) (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                
                // Initialize game state service
                // NOTE: StartMonitoring() is now called by BootstrapService after MindVision is ready
                var gameStateService = _serviceProvider.GetRequiredService<IGameStateService>();
                LogMessage($"GameStateService created (deferred start) (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");

                // Initialize Dashboard and System Tray (NEW - Phase 3.5)
                LogMessage("--- Phase 3.5: Dashboard and System Tray ---");
                _systemTrayManager = _serviceProvider.GetRequiredService<SystemTrayManager>();
                LogMessage($"SystemTrayManager created (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                _systemTrayManager.Initialize();
                LogMessage($"System tray initialized (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                
                // Choose which dashboard to use based on config flag
                if (_useNewControlPanel)
                {
                    try
                    {
                        _shellWindow = _serviceProvider.GetRequiredService<ShellWindow>();
                        LogMessage($"ShellWindow (new ControlPanel) created (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                        _systemTrayManager.SetDashboardWindow(_shellWindow);
                        _shellWindow.Show(); // Show immediately for active development
                        LogMessage("Using NEW ControlPanel with clean architecture - WINDOW SHOWN");
                    }
                    catch (System.Windows.Markup.XamlParseException xamlEx)
                    {
                        LogMessage($"XAML Parse Error in ShellWindow: {xamlEx.Message}");
                        if (xamlEx.InnerException != null)
                        {
                            LogMessage($"  Inner: {xamlEx.InnerException.Message}");
                            if (xamlEx.InnerException.Message.Contains("StaticResource"))
                            {
                                var match = System.Text.RegularExpressions.Regex.Match(
                                    xamlEx.InnerException.Message,
                                    @"'([^']*)'|resource '([^']*)'");
                                if (match.Success)
                                {
                                    var resourceKey = match.Groups[1].Value != "" ? match.Groups[1].Value : match.Groups[2].Value;
                                    LogMessage($"  >>> Missing Resource: '{resourceKey}' <<<");
                                }
                            }
                        }
                        LogMessage($"  Line: {xamlEx.LineNumber}, Position: {xamlEx.LinePosition}");

                        // NEW: Full exception dump for complete details
                        LogMessage($"Full XAML Exception Details:\n{xamlEx.ToString()}");
                        System.Diagnostics.Debug.WriteLine($"Full XAML Exception:\n{xamlEx.ToString()}");

                        // Show dialog for immediate dev feedback
                        System.Windows.MessageBox.Show(
                            $"XAML Error Details:\n\nMessage: {xamlEx.Message}\n\nInner: {xamlEx.InnerException?.Message}\n\nLine: {xamlEx.LineNumber}, Position: {xamlEx.LinePosition}\n\nCheck overlay_debug.log for full stack trace.",
                            "Debug: Resource Load Fail");

                        throw;
                    }
                }
                else
                {
                    _mainDashboard = _serviceProvider.GetRequiredService<MainDashboard>();
                    LogMessage($"MainDashboard (legacy) created (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                    _systemTrayManager.SetDashboardWindow(_mainDashboard);
                    _mainDashboard.Show(); // Show legacy dashboard if using it
                    LogMessage("Using LEGACY MainDashboard");
                }

                LogMessage($"Dashboard window displayed (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");

                // Initialize overlay manager
                LogMessage("--- Phase 4: Overlay Manager (UI Creation) ---");
                var overlayManager = _serviceProvider.GetRequiredService<OverlayManager>();
                LogMessage($"OverlayManager created, initializing... (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                
                // Check if initialization completed (Phase 0.5 change)
                bool initComplete = overlayManager.Initialize();
                
                if (initComplete)
                {
                    LogMessage($"OverlayManager.Initialize() complete (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                }
                else
                {
                    LogMessage($"OverlayManager.Initialize() deferred - Hearthstone not running (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                    LogMessage("--- Phase 5: Bootstrap Listening Mode ---");
                    
                    // Start bootstrap service in listening mode
                    var bootstrapService = _serviceProvider.GetRequiredService<IBootstrapService>();
                    LogMessage($"BootstrapService created, entering listening mode... (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                    bootstrapService.StartListening();
                    LogMessage($"BootstrapService listening for Hearthstone... (+{(DateTime.Now - startTime).TotalMilliseconds:F0}ms)");
                }

                base.OnStartup(e);

                var totalTime = (DateTime.Now - startTime).TotalMilliseconds;
                LogMessage($"========== APPLICATION STARTUP {(initComplete ? "COMPLETE" : "DEFERRED (LISTENING)")} ==========");
                LogMessage($"Total startup time: {totalTime:F0}ms");
            }
            catch (Exception ex)
            {
                LogError("Error during application startup", ex);
                throw;
            }
        }

        private IHostBuilder CreateHostBuilder()
        {
            return Host.CreateDefaultBuilder()
                .ConfigureAppConfiguration((context, config) =>
                {
                    config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                    config.AddUserSecrets<App>();
                })
                .ConfigureLogging((context, logging) =>
                {
                    logging.ClearProviders();

                    var logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs", "overlay-.log");
                    var logger = new LoggerConfiguration()
                        .MinimumLevel.Debug()
                        .WriteTo.File(logPath, rollingInterval: Serilog.RollingInterval.Day)
                        .CreateLogger();

                    logging.AddSerilog(logger);
                })
                .ConfigureServices((context, services) =>
                {
                    ConfigureServices(services, context.Configuration);
                })
                .UseConsoleLifetime();
        }

        private void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            // Configuration
            services.AddSingleton(configuration);

            // Memory cache for prompt caching
            services.AddMemoryCache();
            
            // Prompt service for context-aware system prompts
            services.AddSingleton<IPromptService, PromptService>();
            
            // Text formatting service for universal text rendering
            services.AddSingleton<ITextFormatterService, TextFormatterService>();
            
            // Asset management service for images and resources
            services.AddSingleton<IAssetService, AssetService>();
            
            // Matrix cache service for persisting information matrices
            services.AddSingleton<IMatrixCacheService, MatrixCacheService>();
            
            // Coverage tracking service for deck coverage analysis
            // MUST be singleton so all services share the same cache
            services.AddSingleton<ICoverageService, CoverageService>();
            
            // Card image service for fetching card artwork
            services.AddSingleton<ICardImageService, CardImageService>();
            
            // Hydration services for overlay state persistence
            services.AddSingleton<ISessionPersistence, JsonSessionPersistence>();
            services.AddSingleton<IDraftSessionService, DraftSessionService>();
            services.AddSingleton<IScoresService, ScoresService>();
            services.AddSingleton<IDeckService, DeckService>();
            
            // Response comparison logger for tracking Claude decisions
            services.AddSingleton<IResponseComparisonLogger, ResponseComparisonLogger>();
            
            // AI Service - Choose between Cloud or Local based on configuration
            var useCloudClaude = configuration.GetValue<bool>("CloudClaude:Enabled");
            if (useCloudClaude)
            {
                LogMessage("CloudClaudeService enabled - using AWS Lambda for AI recommendations");
                services.AddHttpClient<IAiService, CloudClaudeService>(client =>
                {
                    client.Timeout = TimeSpan.FromMilliseconds(
                        configuration.GetValue<int>("CloudClaude:TimeoutMs", 30000));
                });
            }
            else
            {
                throw new InvalidOperationException("CloudClaude must be enabled - local AnthropicService has been removed");
            }

            // Services
            services.AddSingleton<IEventBus, EventBus>();
            
            // MindVision consolidation - single instance for all memory reading
            services.AddSingleton<IMindVisionService, MindVisionService>();
            
            // Bootstrap and monitoring services (Phase 0.5)
            services.AddSingleton<IHearthstoneMonitor, HearthstoneMonitor>();
            services.AddSingleton<IBootstrapService, BootstrapService>();
            
            services.AddSingleton<IZOrderService, ZOrderService>();
            services.AddSingleton<IWindowManager, WindowManager>();
            services.AddSingleton<IGameStateService, GameStateService>();
            services.AddSingleton<ICardDetectionService, CardDetectionService>();
            services.AddSingleton<IHeroDetectionService, HeroDetectionService>();
            // Score Engine - Choose between Cloud or Local based on configuration
            var useCloudScoring = configuration.GetValue<bool>("CloudScoring:Enabled");
            if (useCloudScoring)
            {
                LogMessage("CloudScoreEngine enabled - using AWS Lambda for scoring");
                services.AddHttpClient<IScoreEngine, CloudScoreEngine>(client =>
                {
                    client.Timeout = TimeSpan.FromMilliseconds(
                        configuration.GetValue<int>("CloudScoring:TimeoutMs", 5000));
                });
            }
            else
            {
                throw new InvalidOperationException("CloudScoring must be enabled - local PythonScoreEngine has been removed");
            }
            services.AddSingleton<IMatrixBuilder, MatrixBuilderService>();
            services.AddSingleton<IDraftOrchestrator, DraftOrchestrator>();
            services.AddSingleton<IReAnalysisService, ReAnalysisOrchestrator>();
            services.AddSingleton<OverlayManager>();
            // services.AddSingleton<CardHighlightService>(); // Replaced by ScoreOverlay system
            services.AddSingleton<IDeckTrackingService, DeckTrackingService>();

            // ViewModels
            services.AddSingleton<ChatViewModel>();
            services.AddSingleton<ScoreViewModel>();
            services.AddSingleton<HeroWinrateViewModel>();
            services.AddSingleton<InteractionViewModel>();
            services.AddSingleton<CoverageViewModel>();
            services.AddSingleton<DeckTrackerViewModel>();
            services.AddSingleton<DashboardViewModel>();
            services.AddSingleton<ChatDashboardViewModel>();
            services.AddSingleton<ArenaNavigationViewModel>();
            services.AddSingleton<MyRunsViewModel>();
            services.AddSingleton<StatsViewModel>();
            
            // ControlPanel ViewModels
            services.AddSingleton<ShellViewModel>();

            // Auth services
            services.AddSingleton<AuthStore>();

            // Credential storage service for auth token persistence
            services.AddSingleton<CredentialService>();

            // Toggle between Fake and Real auth service
            // Set to true to use real Firebase authentication
            bool useRealAuth = true; // Using real Firebase authentication
            if (useRealAuth)
            {
                services.AddHttpClient<IAuthService, RealAuthService>();
            }
            else
            {
                services.AddSingleton<IAuthService, FakeAuthService>();
            }

            services.AddSingleton<LoginViewModel>();
            services.AddSingleton<AccountViewModel>();

            // Views
            services.AddTransient<ChatOverlay>();
            services.AddTransient<ScoreOverlay>();
            services.AddTransient<HeroWinrateOverlay>();
            services.AddTransient<InteractionOverlay>();
            services.AddTransient<CoverageOverlay>();
            services.AddTransient<DeckTrackerOverlay>();
            
            // Dashboard and System Tray
            services.AddSingleton<SystemTrayManager>();
            services.AddSingleton<MainDashboard>();
            
            // ControlPanel (Strangler Fig - parallel implementation)
            services.AddSingleton<ShellWindow>();
            
            // Dashboard enhancements
            services.AddSingleton<ICardTranslationService, CardTranslationService>();
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var exception = e.ExceptionObject as Exception;
            LogError("Unhandled exception", exception);
        }

        private void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            LogError("Dispatcher unhandled exception", e.Exception);
            e.Handled = true;
        }


        private void LogMessage(string message)
        {
            try
            {
                var logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "overlay_debug.log");
                File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss.fff}] {message}\n");
            }
            catch { } // Ignore logging errors
        }

        private void LogError(string message, Exception exception)
        {
            var errorMessage = $"{message}: {exception?.Message ?? "Unknown error"}\n{exception?.StackTrace ?? string.Empty}";

            // Log to file
            LogMessage($"ERROR: {errorMessage}");

            // Show message box
            MessageBox.Show(errorMessage, "Arena Overlay Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        private async Task CheckForUpdates()
        {
            try
            {
                using (var mgr = new UpdateManager("<YOUR_S3_INSTALLER_URL>"))
                {
                    LogMessage("Checking for updates from S3...");
                    var updateInfo = await mgr.CheckForUpdate();
                    
                    if (updateInfo?.ReleasesToApply?.Count > 0)
                    {
                        LogMessage($"Found {updateInfo.ReleasesToApply.Count} update(s) available");
                        
                        // Download and apply updates
                        await mgr.UpdateApp();
                        
                        // Notify user that restart is needed
                        MessageBox.Show(
                            "MetaBloom has been updated! Please restart the application to use the latest version.",
                            "Update Complete",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }
                    else
                    {
                        LogMessage("No updates available");
                    }
                }
            }
            catch (Exception ex)
            {
                // Don't crash the app if update check fails
                LogMessage($"Update check failed (non-critical): {ex.Message}");
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                // Cleanup dashboard and tray
                _mainDashboard?.Close();
                _systemTrayManager?.Dispose();
                
                // Shutdown overlay manager
                var overlayManager = _serviceProvider?.GetService<OverlayManager>();
                overlayManager?.Shutdown();
                
                _host?.StopAsync(TimeSpan.FromSeconds(5)).Wait();
                _host?.Dispose();
            }
            catch (Exception ex)
            {
                LogError("Error during application shutdown", ex);
            }

            base.OnExit(e);
        }
    }
}