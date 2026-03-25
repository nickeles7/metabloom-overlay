using System;
using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Orchestrates the application bootstrap and initialization sequence
    /// </summary>
    public class BootstrapService : IBootstrapService, IDisposable
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IEventBus _eventBus;
        private readonly IHearthstoneMonitor _hearthstoneMonitor;
        private readonly ILogger<BootstrapService> _logger;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private bool _isInitialized;
        
        public bool IsInitialized => _isInitialized;
        
        public BootstrapService(
            IServiceProvider serviceProvider,
            IEventBus eventBus,
            IHearthstoneMonitor hearthstoneMonitor,
            ILogger<BootstrapService> logger)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _hearthstoneMonitor = hearthstoneMonitor ?? throw new ArgumentNullException(nameof(hearthstoneMonitor));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            
            _logger.LogInformation("BootstrapService initialized");
        }
        
        public void StartListening()
        {
            _logger.LogInformation("Bootstrap entering listening mode - minimal resource usage");
            
            // Subscribe to Hearthstone detection event
            _subscriptions.Add(
                _eventBus.Subscribe<HearthstoneDetectedEvent>(OnHearthstoneDetected)
            );
            
            // Start monitoring for Hearthstone
            _hearthstoneMonitor.StartMonitoring();
            
            // Check if Hearthstone is already running
            if (_hearthstoneMonitor.IsHearthstoneRunning)
            {
                _logger.LogInformation("Hearthstone already running, proceeding with full initialization");
                InitializeFull();
            }
            else
            {
                _logger.LogInformation("Waiting for Hearthstone to start...");
            }
        }
        
        private void OnHearthstoneDetected(HearthstoneDetectedEvent evt)
        {
            try
            {
                if (!_isInitialized)
                {
                    _logger.LogInformation("Hearthstone detected via event, beginning progressive initialization");
                    
                    // Give Hearthstone a moment to fully initialize its Unity components
                    // This helps ensure MindVision can properly attach
                    _logger.LogInformation("Waiting 2 seconds for Hearthstone Unity components to initialize...");
                    System.Threading.Thread.Sleep(2000);
                    
                    // CRITICAL: Reset MindVision to ensure it can properly attach to Hearthstone
                    // This fixes the issue where MindVision created before Hearthstone can't read memory
                    // The ResetMindVision now includes retry logic to ensure proper attachment
                    var mindVisionService = _serviceProvider.GetRequiredService<IMindVisionService>();
                    mindVisionService.ResetMindVision();
                    _logger.LogInformation("MindVision reset completed - proceeding with initialization");
                    
                    InitializeFull();
                }
                else
                {
                    // Hearthstone restarted after we were already initialized
                    _logger.LogInformation("Hearthstone restarted - resetting MindVision to re-attach");
                    
                    // Reset MindVision to attach to the new Hearthstone process
                    var mindVisionService = _serviceProvider.GetRequiredService<IMindVisionService>();
                    mindVisionService.ResetMindVision();
                    _logger.LogInformation("MindVision reset completed after Hearthstone restart");
                    
                    // Note: We don't need to call InitializeFull again, just reset MindVision
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling HearthstoneDetectedEvent");
                // Don't rethrow - per CLAUDE.md rules
            }
        }
        
        public void InitializeFull()
        {
            if (_isInitialized)
            {
                _logger.LogWarning("InitializeFull called but already initialized");
                return;
            }
            
            try
            {
                _logger.LogInformation("Beginning full initialization sequence");
                
                // Get OverlayManager and complete its initialization
                var overlayManager = _serviceProvider.GetRequiredService<OverlayManager>();
                
                // Call the deferred initialization method
                // This will create overlays, start hero detection, etc.
                overlayManager.OnHearthstoneDetected();
                
                // Start services that need MindVision now that it's properly initialized
                _logger.LogInformation("Starting MindVision-dependent services...");
                
                var deckTrackingService = _serviceProvider.GetRequiredService<IDeckTrackingService>();
                deckTrackingService.StartTracking();
                _logger.LogInformation("DeckTrackingService.StartTracking() started");
                
                var gameStateService = _serviceProvider.GetRequiredService<IGameStateService>();
                gameStateService.StartMonitoring();
                _logger.LogInformation("GameStateService.StartMonitoring() started");
                
                // Publish event that MindVision is ready for dashboard and other UI components
                _eventBus.Publish(new MindVisionReadyEvent(true));
                _logger.LogInformation("Published MindVisionReadyEvent - Dashboard can now safely use MindVision");
                
                _isInitialized = true;
                _logger.LogInformation("Full initialization complete");
                
                // Keep monitoring active to detect Hearthstone restarts
                // DO NOT stop monitoring - we need to detect if Hearthstone closes and reopens
                _logger.LogInformation("HearthstoneMonitor will continue monitoring for Hearthstone restarts");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during full initialization");
                // Don't rethrow - per CLAUDE.md rules
                // Could retry or alert user here
            }
        }
        
        public void Dispose()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription?.Dispose();
            }
            _subscriptions.Clear();
            
            // Note: Don't dispose _hearthstoneMonitor here as it's managed by DI container
        }
    }
}