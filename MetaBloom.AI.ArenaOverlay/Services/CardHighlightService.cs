using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using MetaBloom.AI.ArenaOverlay.Events;
using MetaBloom.AI.ArenaOverlay.Helpers;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;
using HackF5.UnitySpy.HearthstoneLib;
using static MetaBloom.AI.ArenaOverlay.Helpers.Win32Helper;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Service that manages card highlighting through the WindowManager
    /// </summary>
    public class CardHighlightService : IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly ILogger<CardHighlightService> _logger;
        private readonly IWindowManager _windowManager;
        private readonly MindVision _mindVision;
        private IDisposable _highlightSubscription;
        private IDisposable _cardsDetectedSubscription;
        private IDisposable _userPickedSubscription;

        public CardHighlightService(
            IEventBus eventBus, 
            ILogger<CardHighlightService> logger,
            IWindowManager windowManager)
        {
            _eventBus = eventBus;
            _logger = logger;
            _windowManager = windowManager;
            
            try
            {
                _mindVision = new MindVision();
                _logger.LogInformation("CardHighlightService initialized with MindVision");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize MindVision for card highlighting");
            }

            // Subscribe to highlight events
            _highlightSubscription = _eventBus.Subscribe<HighlightCardEvent>(OnHighlightCard);
            
            // Subscribe to cards detected event to know when draft is active
            _cardsDetectedSubscription = _eventBus.Subscribe<CardsDetectedEvent>(evt => 
            {
                // Cards detected means we're in draft mode
                _logger.LogDebug("Cards detected - draft is active");
            });
            
            // Subscribe to user picked card event to hide all highlights after pick
            _userPickedSubscription = _eventBus.Subscribe<UserPickedCardEvent>(evt =>
            {
                _logger.LogDebug("User picked card - hiding all highlights");
                HideAllHighlights();
            });
        }

        private void OnHighlightCard(HighlightCardEvent evt)
        {
            _logger.LogDebug("Received HighlightCardEvent for index {Index} with score {Score}", 
                evt.CardIndex, evt.Score);
            
            // WindowManager now handles all highlight window management
            // This service only needs to log the event for debugging purposes
            // All actual window operations are handled by WindowManager's event subscription
        }

        private void HideAllHighlights()
        {
            try
            {
                _logger.LogDebug("User picked card - requesting hide of all highlights");
                
                // Publish hide events for all highlights - WindowManager will handle the actual hiding
                for (int i = 0; i < 3; i++)
                {
                    _eventBus.Publish(new HighlightCardEvent(i, 0, false));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error publishing highlight hide events");
            }
        }

        public void Dispose()
        {
            _highlightSubscription?.Dispose();
            _cardsDetectedSubscription?.Dispose();
            _userPickedSubscription?.Dispose();
            HideAllHighlights();
        }
    }
}