# Services Architecture Guide (Updated 2025-07-14)

## CRITICAL: WindowManager Now Controls All Overlay Visibility
- **WindowManager.AnimateShowWindow()** - Positions then shows overlays
- **WindowManager.AnimateHideWindow()** - Animates then hides overlays
- **Overlays NEVER call Show/Hide directly**

## CRITICAL: .NET Framework Project Rules
- **This is .NET Framework 4.8, NOT .NET Core/5+**
- **EVERY new .cs file MUST be added to MetaBloom.AI.ArenaOverlay.csproj**
- **EVERY new .xaml file MUST be added with proper build action**
- If Claude creates a file without updating .csproj, the build WILL fail

## Loose Coupling Principles
**NEVER directly reference one service from another. Use these patterns:**

1. **Event-Driven Communication**
   ```csharp
   // GOOD: Publish event, let interested services subscribe
   _eventBus.Publish(new CardsDetectedEvent(cards));
   
   // BAD: Direct service call
   _draftOrchestrator.ProcessCards(cards);
   ```

2. **Interface-Based Dependencies**
   ```csharp
   // GOOD: Depend on interface
   public MyService(IEventBus eventBus, ILogger<MyService> logger)
   
   // BAD: Depend on concrete class
   public MyService(EventBus eventBus)
   ```

## Service Interfaces

### Active Interfaces (Have implementations)
- **IAiService** → CloudClaudeService - AI provider abstraction via cloud
- **IAssetService** → AssetService - DPI-aware asset loading for overlay graphics
- **ICardDetectionService** → CardDetectionService - Card detection from memory
- **ICardMetadataService** → CardMetadataService - External card data
- **IDeckTrackingService** → DeckTrackingService - Tracks picked cards
- **IDraftOrchestrator** → DraftOrchestrator - Coordinates draft flow
- **IEventBus** → EventBus - Message broker pattern
- **IGameStateService** → GameStateService - Game state tracking
- **IHeroDetectionService** → HeroDetectionService - Hero selection detection
- **IMindVisionService** → MindVisionService - Singleton MindVision wrapper
- **IPromptService** → PromptService - Prompt templates
- **IScoreEngine** → CloudScoreEngine - Scoring abstraction via cloud
- **ITextFormatterService** → TextFormatterService - Text formatting
- **IWindowManager** → WindowManager - Window control
- **IZOrderService** → ZOrderService - Z-order management
  - `RegisteredWindow` class enhanced with position tracking (2025-07-11)
  - Tracks DesiredPosition, LastValidPosition, TargetMonitorIndex, PositionValid flag

### Unused Interfaces (No active implementation)
- **IPipeline** - Pipeline pattern (future feature)

### Deleted Interfaces
- ~~**IWindowTrackingService**~~ - DELETED 2025-07-11, functionality merged into WindowManager
- ~~**IUnityObjectTracker**~~ - DELETED 2025-08-20, replaced with HasThreeActiveHeroes() in WindowManager

## Service Patterns

### Creating a New Service
1. Create interface in `Services/Interfaces/IMyService.cs`
2. Implement in `Services/MyService.cs`
3. **UPDATE MetaBloom.AI.ArenaOverlay.csproj** - Add both files
4. Register in `App.xaml.cs`:
   ```csharp
   services.AddSingleton<IMyService, MyService>();  // or AddTransient
   // OR for HttpClient services:
   services.AddHttpClient<IMyService, MyService>(client => { ... });
   ```

### Service Lifecycle (From App.xaml.cs Registration)
**Singleton Services** (Single instance for entire app lifetime):
- **IEventBus** → EventBus - Central message broker
- **IPromptService** → PromptService - Prompt template management
- **ITextFormatterService** → TextFormatterService - Markdown/card formatting
- **IAssetService** → AssetService - DPI-aware asset loading for overlays
- **ICoverageService** → CoverageService - Deck coverage analysis
- **ICardImageService** → CardImageService - Card artwork fetching
- **IResponseComparisonLogger** → ResponseComparisonLogger - Claude decision tracking
- **IMindVisionService** → MindVisionService - Single MindVision instance
- **IZOrderService** → ZOrderService - Window z-order management
- **IWindowManager** → WindowManager - Central overlay controller
- **IGameStateService** → GameStateService - Game state tracking
- **ICardDetectionService** → CardDetectionService - Card detection from memory
- **IHeroDetectionService** → HeroDetectionService - Hero selection detection
- **IScoreEngine** → CloudScoreEngine - Cloud scoring service
- **IDraftOrchestrator** → DraftOrchestrator - Coordinates scoring + AI
- **IReAnalysisService** → ReAnalysisOrchestrator - Re-analysis orchestration
- **OverlayManager** - Window creation and registration
- **IDeckTrackingService** → DeckTrackingService - Tracks picked cards
- **ICardMetadataService** → CardMetadataService - External card data
- **ChatViewModel** - Chat overlay view model
- **ScoreViewModel** - Score overlay view model
- **HeroWinrateViewModel** - Hero winrate overlay view model
- **InteractionViewModel** - Interaction overlay view model
- **CoverageViewModel** - Coverage overlay view model
- **DeckTrackerViewModel** - Deck tracker overlay view model

**Transient Services** (New instance per request):
- **ChatOverlay** - AI response overlay window (with asset support)
- **ScoreOverlay** - Card scores overlay window (with asset support)
- **InteractionOverlay** - Three-button user interface (with full asset support)
- **HeroWinrateOverlay** - Hero winrate display overlay
- **CoverageOverlay** - Deck coverage analysis overlay
- **DeckTrackerOverlay** - Deck tracking overlay

**HttpClient Services** (Special registration pattern):
- **IAiService** → CloudClaudeService - Claude AI integration via cloud

**Unused/Legacy Services** (Not registered in DI):
- **HearthstoneLogReader** - Not currently used
- **CardHighlightService** - Replaced by ScoreOverlay system

**Deleted Services**:
- ~~**WindowTrackingService**~~ - Removed 2025-07-11, functionality merged into WindowManager
- ~~**CoverageOverlay**~~ - Removed 2025-07-14, dead code never used
- ~~**DuplicateOverlay**~~ - Removed 2025-07-14, dead code never used
- ~~**UnityObjectTracker**~~ - Removed 2025-08-20, 666 lines of dead code, replaced with HasThreeActiveHeroes()
- ~~**ObjectConfidenceAnalyzer**~~ - Removed 2025-08-20, 286 lines of unused confidence scoring

### Re-Analysis Services (Added 2025-07-13)
- **IReAnalysisService** → ReAnalysisOrchestrator - User-triggered re-analysis orchestration
  - Handles ReAnalysisRequestedEvent from InteractionViewModel
  - Builds enhanced context for Claude's reconsideration
  - Uses specialized reanalysis.txt prompts per hero class
  - Coordinates with CloudClaudeService for deeper thinking

**Registration**: `services.AddSingleton<IReAnalysisService, ReAnalysisOrchestrator>()`

## Cloud Service Configuration (Added 2025-09-09)

### Service Registration
Cloud services are registered with HttpClient for proper HTTP connection management:

```csharp
// In App.xaml.cs ConfigureServices method
services.AddHttpClient<IScoreEngine, CloudScoreEngine>();
services.AddHttpClient<IAiService, CloudClaudeService>();
```

### Configuration Structure
```json
{
  "CloudScoring": {
    "Enabled": true,  // MUST be true - no local fallback exists
    "Endpoint": "<YOUR_AWS_API_GATEWAY_URL>/score",
    "TimeoutMs": 5000,
    "EnableDetailedLogging": true
  },
  "CloudClaude": {
    "Enabled": true,  // MUST be true - no local fallback exists
    "Endpoint": "<YOUR_AWS_API_GATEWAY_URL>/claude",
    "TimeoutMs": 30000,
    "EnableDetailedLogging": true
  }
}
```

### Key Features
- **No API Keys Required** - IP-secured endpoints eliminate client-side key management
- **Automatic Retry Logic** - Built into CloudScoreEngine and CloudClaudeService
- **Timeout Configuration** - Separate timeouts for scoring (5s) and Claude (30s)
- **Detailed Logging** - Enable for debugging cloud communication issues
- **Snake_case JSON** - All requests/responses use snake_case for AWS Lambda compatibility

### Error Handling
If cloud services are disabled in configuration, the application will throw:
```csharp
throw new InvalidOperationException("CloudScoring must be enabled - local PythonScoreEngine has been removed");
throw new InvalidOperationException("CloudClaude must be enabled - local AnthropicService has been removed");
```

## Logging Requirements

### BEFORE Debugging - Verify Logging Exists
```csharp
// Check that the service has logging injected
private readonly ILogger<ServiceName> _logger;

// Check that key operations log
_logger.LogInformation("Operation starting with {Param}", param);
_logger.LogError(ex, "Operation failed");
```

### Log Locations
- **Structured logs**: `bin/Release/logs/overlay-{YYYYMMDD}.log`
- **Debug output**: `bin/Release/overlay_debug.log`
- **Check BOTH before assuming what's happening**

### Adding Logging to New Code
```csharp
public class NewService : INewService
{
    private readonly ILogger<NewService> _logger;
    
    public NewService(ILogger<NewService> logger)
    {
        _logger = logger;
        _logger.LogInformation("NewService initialized");
    }
    
    public void DoOperation()
    {
        _logger.LogDebug("Starting operation");
        try 
        {
            // operation
            _logger.LogInformation("Operation completed successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Operation failed");
            throw;
        }
    }
}
```

## Event Bus Usage

### Publishing Events
```csharp
// Synchronous - blocks until all handlers complete
_eventBus.Publish(new MyEvent { Data = data });

// Fire and forget for UI updates
Task.Run(() => _eventBus.Publish(new UiUpdateEvent()));
```

### Subscribing to Events
```csharp
// In constructor
_subscription = _eventBus.Subscribe<CardsDetectedEvent>(OnCardsDetected);

// Handler - MUST be exception safe
private async void OnCardsDetected(CardsDetectedEvent evt)
{
    try
    {
        await ProcessAsync(evt);
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Failed to process event");
        // DON'T rethrow - will crash app
    }
}

// In Dispose
_subscription?.Dispose();
```

## Service Communication Patterns

### Pattern 1: Request via Event, Response via Event
```csharp
// Service A requests
_eventBus.Publish(new CalculateScoresRequest(cards));

// Service B handles and responds
_eventBus.Subscribe<CalculateScoresRequest>(async req =>
{
    var scores = await Calculate(req.Cards);
    _eventBus.Publish(new ScoresCalculatedEvent(scores));
});
```

### Pattern 2: Shared State Service
```csharp
// DraftContext holds shared state
// Services read/write through interface
_draftContext.UpdateDeck(newCards);
var deck = _draftContext.GetCurrentDeck();
```

### Pattern 3: Visibility Control (UPDATED)
```csharp
// ViewModels control overlay visibility through WindowManager
public class ChatViewModel
{
    private void OnAiResponseComplete(AiResponseChunkEvent evt)
    {
        // Update internal state
        UpdateContent(evt.CompleteResponse);
        
        // Request overlay visibility through WindowManager
        _windowManager.AnimateShowWindow("chat_overlay");
    }
}
```

### Pattern 4: Pipeline Processing
```csharp
// Each service handles one step
CardsDetected → ScoreEngine → AIService → WindowManager (visibility)
```

## Common Service Files

### Core Infrastructure
- **EventBus.cs** - Message broker, DON'T modify without understanding impact
- **MindVisionService.cs** - **SINGLETON** MindVision access
  - Single MindVision instance pattern
  - Scene detection and validation
  - Arena state monitoring
  - Fires SceneChanged and DraftStateChanged events
- **OverlayManager.cs** - Creates and registers overlay windows
- **WindowManager.cs** - **CONTROLS ALL OVERLAY VISIBILITY AND POSITIONING**
  - Constructor: `(ILogger, IEventBus, IZOrderService, IMindVisionService)` 
  - **Unified Positioning System (Refactored 2025-07-11):**
    - `UpdateWindowPosition()` - Single unified method for all window positioning
    - `GetFallbackPosition()` - Recovery positioning when Hearthstone not found
    - `IsPositionValidOnAnyScreen()` - Multi-monitor validation
    - `GetNearestValidPosition()` - Edge case position adjustment
    - `OnDisplaySettingsChanged()` - Handles display configuration changes
  - **Animation & Visibility:**
    - `AnimateShowWindow()` - Positions then shows with animation
    - `AnimateHideWindow()` - Animates then hides
  - **Hero Detection (Added 2025-08-20):**
    - `HasThreeActiveHeroes()` - Direct Unity object checking via reflection
    - `UpdateHeroWinrateOverlay()` - Manages hero overlay visibility
    - Uses reflection to access DraftDisplay and DraftManager Unity objects
    - Simplified from complex confidence scoring to boolean check
  - **State Management:**
    - Enhanced minimize/restore synchronization with Hearthstone
    - Position state tracking (desired, last valid, target monitor)
    - Automatic Hearthstone reappearance detection
  - `HideAllDraftOverlays()` - Cleanup when leaving draft
  - Subscribes to MindVisionService.SceneChanged events
  - Subscribes to SystemEvents.DisplaySettingsChanged (2025-07-11)

### Processing Pipeline
- **CardDetectionService.cs** - Detects cards from game memory
  - Uses IMindVisionService for scene validation
  - Only publishes CardsDetectedEvent when in valid arena draft
- **DraftOrchestrator.cs** - Coordinates scoring + AI
- **CloudScoreEngine.cs** - Cloud scoring service communication
  - AWS Lambda endpoint for scoring
  - Context-aware scoring algorithms
  - Mind Vision service as authority for pick number determination
  - Enhanced card data passed to Claude AI for better context
  - Unified JSON format for API communication
- **CloudClaudeService.cs** - Claude AI integration via cloud
  - AWS Lambda endpoint for Claude responses
  - Receives enhanced card data from cloud scoring
  - Improved context quality for recommendations

### Game State Services
- **GameStateService.cs** - Tracks overall game state
- **DeckTrackingService.cs** - Tracks cards picked during draft
- **CardMetadataService.cs** - External card win rate data

### UI Services
- **AssetService.cs** - DPI-aware asset loading for overlay graphics
  - Loads PNG assets from `Assets/` directory with fallback patterns
  - Handles DPI scaling for crisp display on high-DPI monitors
  - Supports asset fallbacks: exact filename → generic fallback → embedded resource
  - Used by all overlays (ChatOverlay, ScoreOverlay, InteractionOverlay)
  - Critical for InteractionOverlay's three-button architecture
- **ZOrderService.cs** - Manages overlay z-order behavior
  - Configurable behaviors: FollowHearthstone, AlwaysTopmost, Normal
- **TextFormatterService.cs** - Markdown + card formatting
- **PromptService.cs** - AI prompt template management

### Re-Analysis Services
- **ReAnalysisOrchestrator.cs** - Handles user-triggered re-analysis requests
  - Subscribes to ReAnalysisRequestedEvent from InteractionViewModel
  - Builds ReAnalysisContext with card data, scores, and original response
  - Calls CloudClaudeService with `isReAnalysis: true` flag
  - Uses class-specific `SystemPrompts\{CLASS}\reanalysis.txt` prompts
  - Provides structured "thinking harder" approach with context review

## Testing New Services
1. Check service is registered in DI container
2. Verify logging outputs appear in log files
3. Test event subscriptions fire correctly
4. Ensure Dispose() cleans up properly
5. Run with Hearthstone to test real scenarios

## Window Positioning System (REFACTORED 2025-07-11)

### CRITICAL: WindowManager Controls EVERYTHING
- **Unified Positioning**: `UpdateWindowPosition()` - Single method handles all window types
- **Position Recovery**: `GetFallbackPosition()` - Centers on screen when Hearthstone unavailable
- **Multi-Monitor**: Full validation and automatic repositioning on display changes
- **State Tracking**: Windows maintain desired position, last valid position, target monitor
- **THIS IS THE ONLY PLACE TO CONTROL OVERLAYS**

### Positioning Flow (2025-07-11 Refactoring)
```csharp
// Unified positioning method replaces multiple approaches
public void UpdateWindowPosition(RegisteredWindow regWindow, bool forceUpdate = false)
{
    // 1. Attempts to calculate position relative to Hearthstone
    // 2. Falls back to last valid position or screen center if HS not found
    // 3. Validates position is on-screen
    // 4. Adjusts if position invalid
    // 5. Updates window position and state tracking
}
```

### Animation Methods
```csharp
public void AnimateShowWindow(string windowId)
{
    // 1. Calls UpdateWindowPosition() for proper placement
    // 2. Shows window at calculated position
    // 3. Animates fade-in
}

public void AnimateHideWindow(string windowId)
{
    // 1. Animates fade-out
    // 2. Hides window after animation
}
```

### Position State Management (NEW)
- **RegisteredWindow** enhanced with position tracking:
  - `DesiredPosition` - Where window should be
  - `LastValidPosition` - Last known good position
  - `TargetMonitorIndex` - Which monitor to display on
  - `PositionValid` - Whether current position is valid
  - `LastHearthstoneHandle` - Track HS window changes

### Position Settings by Window Type:
- **ChatOverlay**: 53.3% from top (below cards)
- **ScoreOverlay**: 14% from top (above cards)  
- **FloatingIcon**: 1.5% from left, 5.5% from bottom
- **InteractionOverlay**: Under hero portrait (29.5% from left, 63.4% from top)

### Important Notes (Updated 2025-07-11):
- ALL positions use percentages for DPI/resolution independence
- Overlays use fallback positioning (screen center) when Hearthstone unavailable
- Full minimize/restore synchronization with Hearthstone
- Automatic repositioning on display configuration changes
- Position recovery when Hearthstone window reappears
- NEVER call Show/Hide in overlay code - use WindowManager

## Re-Analysis System Architecture (Added 2025-07-13)

### Service Interaction Flow
```
InteractionViewModel → ReAnalysisRequestedEvent
    ↓
ReAnalysisOrchestrator → Enhanced context building
    ↓
CloudClaudeService → Uses cloud-based reanalysis prompt with isReAnalysis flag
    ↓
Standard AiResponseChunkEvent flow → ChatViewModel updates
```

### Key Components
1. **IReAnalysisService**: Interface for re-analysis orchestration
2. **ReAnalysisOrchestrator**: Implementation handling user re-analysis requests
3. **CloudClaudeService Enhancement**: Detects `isReAnalysis` flag and uses special prompts
4. **InteractionViewModel**: Manages button state and publishes re-analysis requests

### Critical Implementation Notes
- **One re-analysis per turn**: Button state managed in InteractionViewModel
- **Context preservation**: Original response and scores passed to re-analysis
- **Prompt selection**: Uses `SystemPrompts\{HERO_CLASS}\reanalysis.txt` files
- **Event publishing**: ReAnalysisOrchestrator must publish AiResponseChunkEvent for display

## MindVision Singleton Pattern

### Architecture Pattern
The application uses a singleton IMindVisionService to centralize all game memory access:
- **Single instance** ensures consistent game state across all services
- **Scene validation** built into service methods
- **Traditional .NET events** for scene/draft state changes
- All services inject IMindVisionService rather than creating MindVision instances

### Scene Validation Flow
```csharp
// CardDetectionService validates scene before publishing events
if (!_mindVisionService.IsInArenaCardSelection()) 
{
    // Don't publish CardsDetectedEvent - not in draft
    return;
}
```

### Automatic Cleanup Patterns
```csharp
// WindowManager subscribes to scene changes
_mindVisionService.SceneChanged += OnSceneChanged;

// When leaving draft scene
if (e.OldScene == SceneModeEnum.DRAFT)
{
    HideAllDraftOverlays();
    _eventBus.Publish(new DraftExitedEvent());
}
```

### Reactive State Management
```csharp
// ViewModels clean up immediately on user action
_eventBus.Subscribe<UserPickedCardEvent>(evt =>
{
    _windowManager.AnimateHideWindow("overlay_id");
    // Clear state for next pick
});
```

## Asset Loading Patterns (Added 2025-07-13)

### AssetService Usage
```csharp
// Overlay constructor
public InteractionOverlay(IAssetService assetService)
{
    _assetService = assetService;
}

// Load assets in ViewModel
public BitmapImage ContainerImage => 
    _assetService.LoadImage("container-interaction.png");

public BitmapImage ReAnalyzeButtonImage => 
    _assetService.LoadImage(IsReAnalyzeUsed ? 
        "button-reanalyze-used.png" : "button-reanalyze-active.png");
```

### Asset Fallback Pattern
1. **Exact filename**: `Assets/button-reanalyze-active.png`
2. **Generic fallback**: `Assets/button-generic.png`  
3. **Embedded resource**: Built-in default from assembly

### DPI-Aware Loading
AssetService automatically handles DPI scaling for crisp display on all monitor types.

## Anti-Patterns to Avoid
❌ Creating multiple MindVision instances - Use IMindVisionService
❌ Services calling each other directly in chains
❌ Storing state in static variables
❌ Event handlers that throw exceptions
❌ Forgetting to dispose subscriptions
❌ Not adding files to .csproj
❌ Assuming logging exists without checking
❌ **Overlays calling Show/Hide directly** - Use WindowManager
❌ **Creating visibility events** - Use WindowManager methods
❌ **Positioning overlays manually** - Use WindowManager.UpdateWindowPosition()
❌ **Publishing CardsDetectedEvent without scene validation** - Check IsInArenaCardSelection()
❌ **Multiple positioning methods** - Use unified UpdateWindowPosition() (2025-07-11)
❌ **Not handling display configuration changes** - Subscribe to DisplaySettingsChanged
❌ **No fallback when Hearthstone unavailable** - Use GetFallbackPosition()
❌ **Hard-coding asset paths** - Use AssetService for DPI-aware loading
❌ **Missing asset fallbacks** - Ensure generic fallback assets exist