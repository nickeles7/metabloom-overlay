using System;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Simple event bus for decoupled communication between components
    /// </summary>
    public interface IEventBus
    {
        /// <summary>
        /// Publish an event to all subscribers
        /// </summary>
        void Publish<TEvent>(TEvent @event) where TEvent : class;

        /// <summary>
        /// Subscribe to events of a specific type
        /// </summary>
        IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : class;

        /// <summary>
        /// Subscribe to events with weak reference (prevents memory leaks)
        /// </summary>
        IDisposable SubscribeWeak<TEvent>(Action<TEvent> handler) where TEvent : class;

        /// <summary>
        /// Request replay of the last event of a specific type with optional key
        /// </summary>
        /// <param name="key">Optional key to identify specific event instance</param>
        /// <returns>True if replay was successful, false otherwise</returns>
        bool RequestReplay<TEvent>(string key = null) where TEvent : class;

        /// <summary>
        /// Enable or disable replay caching for a specific event type
        /// </summary>
        void ConfigureReplay<TEvent>(bool enabled) where TEvent : class;
    }
}