# Event System Guide (Updated 2025-07-10)

## CRITICAL: Overlay Visibility Change
**OverlayVisibilityChanged events have been REMOVED - WindowManager controls all overlay visibility directly**

## Event Naming Conventions

### Naming Pattern: `[Subject][Action]Event`
- **CardsDetectedEvent** - Cards have been detected
- **ScoresCalculatedEvent** - Scores have been calculated  
- **UserPickedCardEvent** - User picked a card
- **AiResponseChunkEvent** - AI response chunk received
- **ScoreDataReadyEvent** - Score data is ready for display

### Naming Rules
- **Past tense for completed actions**: `DetectedEvent`, `CalculatedEvent`, `PickedEvent`
- **Present tense for ongoing**: `ChunkEvent` (streaming)
- **"Ready" for prepared data**: `DataReadyEvent`
- **Clear subject first**: `Cards`, `Scores`, `User`, `Ai`

## Event Structure Pattern

### Standard Event Template
```csharp
public class [Subject][Action]Event
{
    // Primary data - what changed
    public DataType MainData { get; set; }
    
    // Context - additional info
    public int Index { get; set; }
    public string Identifier { get; set; }
    
    // Constructor with required data
    public EventNameEvent(DataType mainData)
    {
        MainData = mainData;
        // Calculate derived properties if needed
    }
}
```

### Event Property Guidelines
- **Always include primary data in constructor**
- **Make derived data read-only or calculate in constructor**
- **Use clear property names** (not `Data` or `Value`)
- **Include enough context** for handlers to act independently

## Event Flow Sequences

### Draft Detection Flow
```
1. MindVisionService detects scene change → SceneChangedEventArgs
   ↓
2. CardDetectionService validates IsInArenaCardSelection()
   ↓ (Only if TRUE)
3. CardDetectionService → CardsDetectedEvent
   ↓
4. DraftOrchestrator → (processes)
   ↓
5. CloudScoreEngine → ScoresCalculatedEvent
   ↓                    + ScoreDataReadyEvent
6. ScoreViewModel → WindowManager.AnimateShowWindow("score_overlay")
   ↓
7. CloudClaudeService → AiResponseChunkEvent (multiple)
   ↓
8. CloudClaudeService → AiResponseChunkEvent (isComplete=true)
   ↓
9. ChatViewModel → WindowManager.AnimateShowWindow("chat_overlay")
```

**Scene Validation Requirements**: CardsDetectedEvent only fires when:
- Scene is DRAFT (SceneModeEnum.DRAFT)
- DraftStep is CARD selection (not HERO selection)
- Pick number is 1-30

**Architecture Note:** ViewModels call WindowManager directly for overlay control

### User Interaction Flow
```
1. User clicks card in game
   ↓
2. CardDetectionService → UserPickedCardEvent
   ↓
3. Multiple handlers fire in parallel:
   - ScoreViewModel → WindowManager.AnimateHideWindow("score_overlay")
   - ChatViewModel → WindowManager.AnimateHideWindow("chat_overlay")
   - ChatViewModel → Clears AI response state
   - ScoreViewModel → Clears scores/winrates
   - DraftOrchestrator → Updates deck tracking
```

**Reactive Pattern**: ViewModels subscribe to UserPickedCardEvent for immediate state cleanup

### Draft Exit Flow
```
1. User leaves draft (back button, complete 30 picks, etc.)
   ↓
2. MindVisionService → SceneChangedEventArgs (OldScene=DRAFT)
   ↓
3. WindowManager.OnSceneChanged() detects exit
   ↓
4. WindowManager.HideAllDraftOverlays()
   ↓
5. WindowManager → Publishes DraftExitedEvent
   ↓
6. Services clean up draft state
```

## Publishing Events

### Basic Publish
```csharp
_eventBus.Publish(new CardsDetectedEvent(payload));
```

### Publish with Complex Data
```csharp
_eventBus.Publish(new ScoreDataReadyEvent
{
    Scores = scoreResult.Scores,
    WinRates = winRates,
    RecommendedIndex = scoreResult.RecommendedIndex,
    CardNames = cards.CardNames
});
```

### Async Publishing (for UI updates)
```csharp
// Don't block on UI updates
Task.Run(() => _eventBus.Publish(new UiUpdateEvent()));
```

## Subscribing to Events

### Service Subscription Pattern
```csharp
public class MyService : IMyService, IDisposable
{
    private readonly List<IDisposable> _subscriptions = new();
    
    public MyService(IEventBus eventBus)
    {
        // Subscribe in constructor
        _subscriptions.Add(
            eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected)
        );
        
        // Multiple subscriptions
        _subscriptions.Add(
            eventBus.Subscribe<UserPickedCardEvent>(OnUserPicked)
        );
    }
    
    private void OnCardsDetected(CardsDetectedEvent evt)
    {
        try
        {
            // Handle event
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to handle CardsDetectedEvent");
            // DON'T rethrow - will crash app
        }
    }
    
    public void Dispose()
    {
        // Clean up ALL subscriptions
        foreach (var sub in _subscriptions)
            sub?.Dispose();
    }
}
```

### ViewModel Subscription Pattern (UPDATED)
```csharp
public class MyViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IEventBus _eventBus;
    private readonly IWindowManager _windowManager;
    private readonly List<IDisposable> _subscriptions = new();
    
    public MyViewModel(IEventBus eventBus, IWindowManager windowManager)
    {
        _eventBus = eventBus;
        _windowManager = windowManager;
        
        _subscriptions.Add(
            eventBus.Subscribe<ScoreDataReadyEvent>(evt =>
            {
                // Update internal state
                UpdateScores(evt);
                
                // Use WindowManager to control overlay visibility
                _windowManager.AnimateShowWindow("score_overlay");
            })
        );
    }
}
```

**Key Changes:**
- ViewModels inject IWindowManager
- No more OverlayVisibilityChanged events
- ViewModels call WindowManager directly for visibility

## Creating New Events

### When to Create a New Event
✅ **New data flow between decoupled components**
✅ **State change that multiple components care about**
✅ **User action that triggers system response**
✅ **Async operation completion**

### When NOT to Create a New Event
❌ **Direct parent-child communication**
❌ **Single component internal state**
❌ **Synchronous method returns**
❌ **One-time initialization**

### New Event Checklist
1. Add to `Events/ArenaEvents.cs`
2. Follow naming convention
3. Include XML documentation
4. Constructor with required data
5. Keep event data immutable if possible
6. Update this CLAUDE.md with flow

## Event Documentation Template
```csharp
/// <summary>
/// Event fired when [what happens]
/// </summary>
public class [Name]Event
{
    /// <summary>
    /// [What this property represents]
    /// </summary>
    public Type Property { get; set; }
}
```

## Event Types in the System

### EventBus Events (in ArenaEvents.cs)
These are published via `_eventBus.Publish()` and subscribed via `_eventBus.Subscribe()`:

#### Core Flow Events
- **CardsDetectedEvent** - 3 new cards detected for draft pick (WITH scene validation)
- **ScoresCalculatedEvent** - Cloud scorer returned scores
- **ScoreDataReadyEvent** - Scores + win rates ready for UI
- **AiResponseChunkEvent** - Claude streaming response chunk
- **DraftExitedEvent** - Draft mode exited (completed or abandoned)
- **HeroOptionsDetectedEvent** - Hero options detected during arena draft
- **HeroSelectedEvent** - Hero selected in arena draft

#### User Action Events  
- **UserPickedCardEvent** - User selected a card (triggers immediate cleanup)
- **HighlightCardEvent** - Request to highlight a card
- **PipelineRequestedEvent** - Custom pipeline button clicked
- **ReAnalysisRequestedEvent** - User clicked regenerate button for deeper analysis
- **ReAnalysisCompleteEvent** - Re-analysis finished with new recommendation
- **CategoryHoveredEvent** - Mouse hovers over a coverage category
- **CategoryUnhoveredEvent** - Mouse leaves a coverage category

### Traditional .NET EventArgs (NOT EventBus)
These use standard C# event pattern with `EventHandler<T>`:

#### In IMindVisionService.cs
- **SceneChangedEventArgs** - Hearthstone scene changed (e.g., DRAFT → GAMEPLAY)
- **DraftStateChangedEventArgs** - Draft state changed (hero/card selection)

#### In IDeckTrackingService.cs  
- **DeckTrackingEventArgs** - Deck tracking updates
- **MatchEventArgs** - Match state changes

### REMOVED Events (Post-Refactor)
- ~~**OverlayVisibilityChanged**~~ - WindowManager handles visibility directly
- ~~**ShowOverlayEvent**~~ - Use WindowManager.AnimateShowWindow()
- ~~**HideOverlayEvent**~~ - Use WindowManager.AnimateHideWindow()

## Common Patterns

### Event Aggregation
When multiple data sources complete:
```csharp
// Collect data from multiple sources
var scores = await GetScores();
var winRates = await GetWinRates();

// Publish single aggregated event
_eventBus.Publish(new ScoreDataReadyEvent
{
    Scores = scores,
    WinRates = winRates
});
```

### Event Chaining
One event triggers another:
```csharp
_eventBus.Subscribe<CardsDetectedEvent>(evt =>
{
    var processed = ProcessCards(evt);
    _eventBus.Publish(new CardsProcessedEvent(processed));
});
```

### Conditional Events
Only publish when conditions met:
```csharp
if (scores.Any() && !cancellationToken.IsCancellationRequested)
{
    _eventBus.Publish(new ScoresCalculatedEvent(scores));
}
```

## Important Distinctions

### EventBus Events vs Traditional EventArgs
- **EventBus Events**: Decoupled pub-sub pattern, any service can subscribe
- **Traditional EventArgs**: Direct event subscription, typically for internal service communication
- **Don't mix them**: SceneChangedEventArgs is NOT published via EventBus

### Scene Validation Requirements
- **Standard Pattern**: Scene validation prevents false positives from hero selection, collection, etc.
- **Required Check**: `_mindVisionService.IsInArenaCardSelection()` before publishing CardsDetectedEvent
- **Result**: Only actual arena draft cards (picks 1-30) trigger overlay events

### Re-Analysis Event Flow
```
Button Click (InteractionOverlay) → ReAnalysisRequestedEvent
    ↓
ReAnalysisOrchestrator → Handles with enhanced context
    ↓
CloudClaudeService → Uses cloud-based reanalysis prompt
    ↓
AiResponseChunkEvent (multiple) → ChatViewModel updates
    ↓
AiResponseChunkEvent (IsComplete=true) → InteractionViewModel (button enabled)
```

#### Core Re-Analysis Events
- **ReAnalysisRequestedEvent** - Published by InteractionViewModel when user clicks regenerate
  - Contains ReAnalysisContext with card data, scores, and original recommendation
  - Handled by ReAnalysisOrchestrator service
- **ReAnalysisCompleteEvent** - Published by ReAnalysisOrchestrator when re-analysis finished
  - Contains new recommendation and whether it changed
  - Includes duration of re-analysis

**Note**: AI response completion is signaled via `AiResponseChunkEvent` with `IsComplete=true`, which enables the re-analysis button in InteractionViewModel.

### Event Documentation Template Updates
Add ReAnalysisRequestedEvent and ReAnalysisCompleteEvent to the EventBus Events section with proper XML documentation format.

## Anti-Patterns to Avoid

❌ **Generic event names**: `DataEvent`, `UpdateEvent`
❌ **Mutable event data**: Events should be snapshots
❌ **Events as commands**: Use past tense, not imperative
❌ **Circular event chains**: A→B→C→A
❌ **Not disposing subscriptions**: Memory leaks
❌ **Throwing in handlers**: Crashes the app
❌ **Blocking UI thread**: Use Dispatcher.Invoke
❌ **Creating overlay visibility events**: Use WindowManager directly
❌ **Overlays subscribing to events**: ViewModels handle logic
❌ **Publishing CardsDetectedEvent without scene validation**: Always check IsInArenaCardSelection()
❌ **Confusing EventBus events with EventArgs**: They're different patterns

## Debugging Events

### Check Event Flow
```csharp
// Add logging to trace flow
_logger.LogDebug("Publishing {EventType}", typeof(TEvent).Name);
_eventBus.Publish(new TEvent());

// In handler
_logger.LogDebug("Handling {EventType}", typeof(TEvent).Name);
```

### Verify Subscriptions
- Check constructor for Subscribe calls
- Verify Dispose() cleans up
- Look for subscription leaks in logs
- Use memory profiler if events stop firing