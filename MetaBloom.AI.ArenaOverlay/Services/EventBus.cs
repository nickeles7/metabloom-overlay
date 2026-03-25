using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    public class EventBus : IEventBus
    {
        private readonly ConcurrentDictionary<Type, List<Subscription>> _subscriptions = new();
        private readonly ConcurrentDictionary<Type, object> _lastEvents = new();
        private readonly ConcurrentDictionary<Type, bool> _replayEnabled = new();
        private readonly ILogger<EventBus> _logger;
        private readonly object _lock = new();

        public EventBus(ILogger<EventBus> logger)
        {
            _logger = logger;
            
            // Enable replay for ScoreDataReadyEvent by default
            ConfigureReplay<Events.ScoreDataReadyEvent>(true);
        }

        public void Publish<TEvent>(TEvent @event) where TEvent : class
        {
            var eventType = typeof(TEvent);
            _logger.LogInformation("Publishing event of type {EventType}", eventType.Name);
            
            // Store event for replay if enabled
            if (_replayEnabled.TryGetValue(eventType, out var enabled) && enabled)
            {
                _lastEvents[eventType] = @event;
                _logger.LogDebug("Cached event of type {EventType} for replay", eventType.Name);
            }

            if (_subscriptions.TryGetValue(eventType, out var subscriptions))
            {
                List<Subscription> activeSubscriptions;
                lock (_lock)
                {
                    // Clean up dead weak references and get active subscriptions
                    activeSubscriptions = subscriptions.Where(s => s.IsAlive).ToList();
                    
                    // Update the list if we removed any dead subscriptions
                    if (activeSubscriptions.Count < subscriptions.Count)
                    {
                        _subscriptions[eventType] = activeSubscriptions;
                    }
                }

                _logger.LogInformation("Found {Count} active subscriptions for {EventType}", 
                    activeSubscriptions.Count, eventType.Name);

                // Invoke handlers outside of lock
                int invoked = 0;
                foreach (var subscription in activeSubscriptions)
                {
                    try
                    {
                        subscription.Invoke(@event);
                        invoked++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error invoking event handler for {EventType}", eventType.Name);
                    }
                }
                
                _logger.LogInformation("Successfully invoked {Invoked}/{Total} handlers for {EventType}", 
                    invoked, activeSubscriptions.Count, eventType.Name);
            }
            else
            {
                _logger.LogWarning("No subscriptions found for event type {EventType}", eventType.Name);
            }
        }

        public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : class
        {
            return SubscribeInternal(handler, false);
        }

        public IDisposable SubscribeWeak<TEvent>(Action<TEvent> handler) where TEvent : class
        {
            return SubscribeInternal(handler, true);
        }

        private IDisposable SubscribeInternal<TEvent>(Action<TEvent> handler, bool isWeak) where TEvent : class
        {
            var eventType = typeof(TEvent);
            var subscription = new Subscription(handler, isWeak);

            lock (_lock)
            {
                if (!_subscriptions.TryGetValue(eventType, out var subscriptions))
                {
                    subscriptions = new List<Subscription>();
                    _subscriptions[eventType] = subscriptions;
                }
                subscriptions.Add(subscription);
            }

            _logger.LogDebug("Subscribed to event type {EventType} (weak: {IsWeak})", eventType.Name, isWeak);

            return new SubscriptionToken(() => Unsubscribe(eventType, subscription));
        }

        private void Unsubscribe(Type eventType, Subscription subscription)
        {
            lock (_lock)
            {
                if (_subscriptions.TryGetValue(eventType, out var subscriptions))
                {
                    subscriptions.Remove(subscription);
                    if (subscriptions.Count == 0)
                    {
                        _subscriptions.TryRemove(eventType, out _);
                    }
                }
            }
        }

        private class Subscription
        {
            private readonly Delegate _handler;
            private readonly WeakReference _weakHandler;
            private readonly bool _isWeak;

            public Subscription(Delegate handler, bool isWeak)
            {
                _isWeak = isWeak;
                if (isWeak)
                {
                    _weakHandler = new WeakReference(handler);
                }
                else
                {
                    _handler = handler;
                }
            }

            public bool IsAlive => !_isWeak || _weakHandler.IsAlive;

            public void Invoke<TEvent>(TEvent @event)
            {
                var handler = _isWeak ? _weakHandler.Target as Action<TEvent> : _handler as Action<TEvent>;
                handler?.Invoke(@event);
            }
        }

        private class SubscriptionToken : IDisposable
        {
            private Action _unsubscribe;

            public SubscriptionToken(Action unsubscribe)
            {
                _unsubscribe = unsubscribe;
            }

            public void Dispose()
            {
                Interlocked.Exchange(ref _unsubscribe, null)?.Invoke();
            }
        }

        public bool RequestReplay<TEvent>(string key = null) where TEvent : class
        {
            var eventType = typeof(TEvent);
            
            if (!_replayEnabled.TryGetValue(eventType, out var enabled) || !enabled)
            {
                _logger.LogWarning("Replay not enabled for event type {EventType}", eventType.Name);
                return false;
            }
            
            if (!_lastEvents.TryGetValue(eventType, out var lastEvent))
            {
                _logger.LogInformation("No cached event found for replay of type {EventType}", eventType.Name);
                return false;
            }
            
            var typedEvent = lastEvent as TEvent;
            if (typedEvent == null)
            {
                _logger.LogError("Cached event type mismatch for {EventType}", eventType.Name);
                return false;
            }
            
            // If key validation is needed, check it here
            if (!string.IsNullOrEmpty(key))
            {
                // For ScoreDataReadyEvent, validate options hash
                if (typedEvent is Events.ScoreDataReadyEvent scoreEvent)
                {
                    // The key should match the options hash
                    // This would require the event to have an OptionsHash property
                    _logger.LogDebug("Key-based replay validation for ScoreDataReadyEvent with key: {Key}", key);
                }
            }
            
            _logger.LogInformation("Replaying cached event of type {EventType}", eventType.Name);
            
            // Re-publish the cached event
            Publish(typedEvent);
            
            return true;
        }

        public void ConfigureReplay<TEvent>(bool enabled) where TEvent : class
        {
            var eventType = typeof(TEvent);
            _replayEnabled[eventType] = enabled;
            
            if (!enabled)
            {
                // Clear cached event if disabling replay
                _lastEvents.TryRemove(eventType, out _);
            }
            
            _logger.LogInformation("Replay {Status} for event type {EventType}", 
                enabled ? "enabled" : "disabled", eventType.Name);
        }
    }
}