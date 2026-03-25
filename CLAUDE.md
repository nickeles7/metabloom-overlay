# CLAUDE.md (Updated 2025-07-14)

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## CLAUDE-INDEX

### Distributed Documentation Files
- **MetaBloom.AI.ArenaOverlay/Events/CLAUDE.md** - Event system patterns, EventBus usage, and event flow documentation for arena events
- **MetaBloom.AI.ArenaOverlay/Models/CLAUDE.md** - Data model documentation including Python-C# JSON mapping, model validation patterns, and overlay factory configuration models
- **MetaBloom.AI.ArenaOverlay/Services/CLAUDE.md** - Service layer architecture, dependency injection patterns, service implementation guidelines, and overlay factory service
- **MetaBloom.AI.ArenaOverlay/Views/CLAUDE.md** - WPF view patterns, overlay implementation, XAML best practices, window management, and dynamic overlay factory system

### Critical Implementation Documentation
- **docs/MINDVISION-INITIALIZATION.md** - Detailed solution for "overlay started before Hearthstone" issue, MindVision reset patterns, and critical initialization rules
- **docs/DASHBOARD-IMPLEMENTATION.md** - Dashboard and control panel implementation details, navigation patterns, and system tray integration
- **docs/CRITICAL-PATH-DOCUMENTATION.md** - Deep technical documentation of UnitySpy internals and memory reading patterns (advanced debugging)

## Project Overview

MetaBloom AI Arena Assistant - An intelligent Hearthstone Arena draft companion that provides real-time card recommendations using cloud-based scoring and Claude AI.

**Environment**: Windows (.NET Framework 4.8)  
**Main Branch**: main  
**Active Branch**: gk-local-metabloom

## Build and Run Commands

```powershell
# Build the solution (user runs this manually)
msbuild MetaBloom-AI.sln /p:Configuration=Release

# Run the overlay application
cd C:\Users\nicke\Desktop\MetaBloom-AI\MetaBloom.AI.ArenaOverlay\bin\Release
.\MetaBloom.AI.ArenaOverlay.exe

# Kill the overlay
Stop-Process -Name "MetaBloom.AI.ArenaOverlay" -Force -ErrorAction SilentlyContinue
```

## Core Architecture Patterns

### MindVision Singleton Pattern (Enhanced 2025-08-23)
The application uses a singleton `IMindVisionService` to manage all game memory access:
- **Single instance** ensures consistent game state reading
- **Scene validation** built into service methods
- **Traditional .NET events** for scene and draft state changes
- All services inject `IMindVisionService` rather than creating MindVision instances
- **NEW: Reset capability** - `ResetMindVision()` forces recreation when Hearthstone launches
- **NEW: Validation** - `IsMindVisionProperlyAttached()` ensures proper game connection
- **NEW: Retry logic** - 10 attempts with 500ms delays for robust initialization

### Bootstrap Architecture (Added 2025-08-23)
Application startup now supports two modes to handle "overlay started before Hearthstone" scenario:
- **Immediate Mode**: When Hearthstone is already running, full initialization proceeds
- **Deferred Mode**: When Hearthstone isn't running, minimal resource usage until game detected

#### Key Components:
1. **BootstrapService** - Orchestrates initialization sequence
   - Subscribes to `HearthstoneDetectedEvent`
   - Waits 2 seconds after detection for Unity initialization
   - Calls `MindVisionService.ResetMindVision()` to ensure proper attachment
   - Completes initialization only after validation

2. **HearthstoneMonitor** - Process detection service
   - Polls every 2 seconds for Hearthstone.exe
   - Publishes `HearthstoneDetectedEvent` when found
   - Minimal CPU usage during monitoring

3. **Enhanced MindVisionService**
   - `ResetMindVision()` - Forces recreation with fresh attachment
   - `IsMindVisionProperlyAttached()` - Validates scene reading works
   - Retry logic prevents initialization failures

#### Critical Rules:
- **NEVER** create MindVision before Hearthstone exists
- **ALWAYS** reset MindVision after Hearthstone launches if created before
- **ALWAYS** wait for Unity components to initialize (2 second delay)

### Smart Scene Detection
Overlays only appear during actual arena card selection through strict validation:
- **CardDetectionService** validates `IsInArenaCardSelection()` before publishing events
- Checks: Scene=DRAFT, DraftStep=CARD_SELECTION, PickNumber=1-30
- Prevents false positives from hero selection, collection browsing, or arena lobby

### Reactive Cleanup Pattern
- **WindowManager** subscribes to scene changes for automatic overlay cleanup
- **ViewModels** subscribe to `UserPickedCardEvent` for immediate hiding
- Clean state management ensures overlays appear only when appropriate

## High-Level Architecture

### Core Components

1. **MetaBloom.AI.ArenaOverlay** - Main WPF application
   - Entry point: `App.xaml.cs` → `OverlayManager` → Overlay Windows
   - **WindowManager** controls ALL overlay visibility and positioning
   - Multi-monitor support with automatic positioning

2. **MetaBloom.AI.Core** - Shared core functionality
   - Common models and utilities

3. **MetaBloom.AI.HearthstoneLib** - Game integration
   - MindVision memory reading
   - Card detection and translation

### Event-Driven Architecture (UPDATED)

```
Cards Detected → IEventBus → DraftOrchestrator
                    ↓                ↓
             CloudScoreEngine    CloudClaudeService
                    ↓                ↓
         ScoreViewModel       ChatViewModel
                    ↓                ↓
        WindowManager.AnimateShowWindow()
                                 ↓
                    AiResponseChunkEvent (IsComplete=true)
                                 ↓
                        InteractionViewModel

Re-Analysis Flow:
ReAnalysisRequestedEvent → ReAnalysisOrchestrator
                                 ↓
                         CloudClaudeService
                                 ↓
                    AiResponseChunkEvent → ChatViewModel
```

**Key Events**:
- `CardsDetectedEvent` - Triggers scoring and AI analysis
- `UserPickedCardEvent` - Cleanup trigger for overlays
- `AiResponseChunkEvent` - Streaming AI response chunks (IsComplete=true signals completion)
- `ReAnalysisRequestedEvent` - User requests deeper analysis
- `ReAnalysisCompleteEvent` - Re-analysis finished

**Key Change**: ViewModels call WindowManager directly for overlay visibility (no more OverlayVisibilityChanged events)

### Key Services and Interfaces

- **IBootstrapService** - Orchestrates application initialization (immediate vs deferred modes)
- **IHearthstoneMonitor** - Detects Hearthstone process and publishes detection events
- **IEventBus** - Decoupled component communication
- **IWindowManager** - **CENTRAL OVERLAY CONTROLLER** (positioning, visibility, animations, dragging)
  - `AnimateShowWindow()` - Positions on correct monitor, shows, animates
  - `AnimateHideWindow()` - Animates fade-out, then hides
  - `GetWindowConfig()` - Returns window configuration with position and behavior
  - `RegisterWindow()` - Registers window with type and configuration
  - `UnregisterWindow()` - Removes window from management
  - `UpdateWindowPosition()` - Updates position for all or specific windows
  - `SetWindowPosition()` - Sets position for specific window
  - `GetWindowPositionForType()` - Gets configured position for window type
  - `StartDragging()` - Initiates drag operation for a window
  - `DoDragMove()` - Updates position during drag operation
  - `EndDragging()` - Completes drag and persists position
  - `GetFallbackPosition()` - Returns safe fallback position when Hearthstone not found
  - `IsPositionValidOnAnyScreen()` - Validates position across all monitors
- **IScoreEngine** - Scoring engine interface
- **IAiService** - AI service interface
- **IDraftOrchestrator** - Coordinates scoring + AI (`DraftOrchestrator.cs`)
- **IPromptService** - Template management (`PromptService.cs`)
- **IAssetService** - DPI-aware asset loading (`AssetService.cs`)

## Cloud Architecture (Updated 2025-09-09)

### AWS Lambda Services
The application has migrated from local Python scripts to cloud-based AWS Lambda functions for enhanced security, scalability, and reliability.

#### Cloud Endpoints
- **Base URL**: `<YOUR_AWS_API_GATEWAY_URL>/`
- **Scoring Endpoint**: `/score` - Contextual card scoring with deck analysis
- **Claude Endpoint**: `/claude` - AI-powered recommendations
- **Coverage Templates**: `/coverage-templates` - Deck coverage analysis templates

#### Cloud Benefits
- **No local dependencies** - All Python scoring logic hosted on AWS
- **Enhanced security** - API keys and system prompts stored server-side
- **IP-secured endpoints** - No client-side API key management required
- **Auto-scaling** - Lambda functions handle load automatically
- **Unified JSON protocol** - Consistent request/response format

#### Service Implementation
- **CloudScoreEngine** (`CloudScoreEngine.cs`) - Handles scoring requests via HttpClient
- **CloudClaudeService** (`CloudClaudeService.cs`) - Manages Claude AI integration
- **Retry logic** - Built-in retry mechanism for network resilience
- **Timeout configuration** - Configurable via `appsettings.json`

### Cloud Service Flow
```
Cards Detected → CloudScoreEngine → AWS Lambda (Scoring)
                         ↓
                  Score Results
                         ↓
              CloudClaudeService → AWS Lambda (Claude AI)
                         ↓
                  AI Recommendations → Chat Overlay
```

## Logging System

### Two Log Files

1. **Serilog**: `logs\overlay-{YYYYMMDD}.log`
   - Structured logging for services
   - Claude AI requests/responses
   - Cloud scoring results

2. **Debug Log**: `overlay_debug.log`
   - Card detection events
   - Window positioning
   - Real-time debugging

### Useful Commands

```powershell
# Watch logs in real-time
Get-Content "logs\overlay-$(Get-Date -Format 'yyyyMMdd').log" -Wait -Tail 20
Get-Content "overlay_debug.log" -Wait -Tail 20

# Search for Claude responses
Select-String -Path "logs\*.log" -Pattern "Claude response:"

# Find errors
Select-String -Path "*.log", "logs\*.log" -Pattern "ERROR|Exception"
```

## Current Feature Status

### ✅ Working Features

1. **Hero Detection and Winrate Display**
   - Hero selection detection during arena draft
   - Real-time winrate display for each hero option
   - Automatic hiding after hero selection
   - Integration with all_cards.json for actual winrates

2. **Cloud Scoring Engine**
   - Contextual scoring with deck state via AWS Lambda
   - Hero class detection
   - Enhanced card metadata (mana costs, types, coverage)
   - Graceful error handling for deck analysis

3. **Claude AI Integration**
   - Non-streaming display (buffers complete response)
   - Phase-specific prompt templates (FULLY IMPLEMENTED)
   - Enhanced context with scores and deck analysis
   - Clean markdown formatting without artifacts

4. **Card Highlighting**
   - Visual glow on recommended card
   - Tracks Hearthstone window position
   - Color-coded by score strength

5. **Window Management**
   - Overlay confined to game window
   - Smart visibility (fades in/out based on draft state)
   - Smooth animations with easing curves
   - Multi-monitor support (overlays follow Hearthstone to any monitor)

6. **User Interaction Overlay & Re-Analysis**
   - Three-button architecture: Re-analyze (🔄), Simulation, Report bug
   - Container size: 120x80 pixels
   - Full asset support with DPI-aware loading via AssetService
   - Draggable positioning with position persistence
   - One-per-turn usage limit for re-analysis
   - Shows/hides with other overlays automatically
   - Re-analysis uses structured "thinking harder" prompt

7. **Universal Text Formatting System**
   - Full markdown parsing (bold, italic, code)
   - Automatic card name detection with rarity colors
   - Non-streaming display to prevent markdown artifacts
   - Theme system (Dark, Light, HighContrast)
   - FormattedTextView control integrated in ChatOverlay
   - All 44 prompt templates updated with markdown instructions

8. **Overlay Z-Order Management**
   - Fixed overlay going behind Hearthstone during card selection
   - Implemented HDT-style `WS_EX_NOACTIVATE` window flag
   - Overlay never steals focus from Hearthstone
   - Windows event hooks + 50ms timer backup for positioning
   - No more Z-order fighting when clicking cards

9. **Smart Game State Detection**
   - Overlay appearing on hero selection screen fixed
   - Overlay appearing in arena lobby fixed
   - Overlay appearing in collection view fixed
   - MindVisionService singleton pattern ensures consistency
   - Scene validation ensures CardsDetectedEvent only fires during drafts
   - Immediate cleanup on UserPickedCardEvent
   - WindowManager subscribes to scene changes for automatic cleanup

10. **Multi-Monitor Overlay Positioning**
   - Unified positioning system with single `UpdateWindowPosition()` method
   - Position state management with desired, last valid, and target monitor tracking
   - Automatic repositioning on display configuration changes
   - Fallback positioning (screen center) when Hearthstone not available
   - Proper minimize/restore synchronization with Hearthstone
   - Recovery when Hearthstone window reappears
   - Centralized all visibility control in WindowManager

11. **Legendary Groups Tracking & Cloud Scoring**
   - Tracks legendary card offerings across the draft
   - Provides context for legendary choice decisions
   - Cloud-based scoring with context-aware algorithms
   - Mind Vision as authority for pick number determination
   - Enhanced card data fully passed to Claude AI for improved recommendations
   - Configurable package weighting for legendary choices

### 🚧 In Development

- Settings persistence
- Control panel architecture

### 📋 Not Yet Implemented

- Pipeline system for custom AI workflows
- System tray support

## Important Implementation Details

### Card Highlighting Positions
- Left card: 22.5% from left, 21% from top
- Center card: 36% from left, 21% from top
- Right card: 49.5% from left, 21% from top

### Property Name Mapping
Python returns snake_case, C# uses PascalCase:
- `mana_cost` → `ManaCost`
- `card_type` → `CardType`
- `deck_winrate` → `DeckWinrate`

### Critical Files for Debugging
- **`BootstrapService.cs`** - Orchestrates deferred initialization when Hearthstone not running
- **`HearthstoneMonitor.cs`** - Process detection, publishes HearthstoneDetectedEvent
- **`MindVisionService.cs`** - **SINGLETON** MindVision access, scene validation, reset capability
- **`HeroDetectionService.cs`** - Hero selection detection and winrate calculation
- **`WindowManager.cs`** - **CENTRAL OVERLAY CONTROLLER** (visibility, positioning, animations, dragging)
  - Takes IMindVisionService in constructor
  - Subscribes to scene changes for cleanup
  - `UpdateWindowPosition()` - Unified positioning method for all window types
  - `GetFallbackPosition()` - Recovery positioning when Hearthstone not found
  - `IsPositionValidOnAnyScreen()` - Multi-monitor validation
  - `HasThreeActiveHeroes()` - Simple boolean check for three active heroes using reflection
  - `UpdateHeroWinrateOverlay()` - Manages hero overlay visibility with polling-based approach
  - Handles display settings changes and minimize/restore states
  - Drag operations via `StartDragging()`, `DoDragMove()`, `EndDragging()`
- `ChatViewModel.cs` - Controls ChatOverlay visibility via WindowManager
  - Subscribes to UserPickedCardEvent for immediate cleanup
- `ScoreViewModel.cs` - Controls ScoreOverlay visibility via WindowManager
  - Subscribes to UserPickedCardEvent for immediate cleanup
- **`InteractionViewModel.cs`** - Re-analysis button state and context management
  - Subscribes to AiResponseChunkEvent (IsComplete=true) for button enabling
  - Tracks usage per turn and manages regeneration requests
- **`HeroWinrateViewModel.cs`** - Hero winrate overlay view model
  - Subscribes to HeroOptionsDetectedEvent
  - Manages hero winrate display
- `CardDetectionService.cs` - Card detection with scene validation
- `DraftOrchestrator.cs` - Coordination logic
- **`ReAnalysisOrchestrator.cs`** - Handles re-analysis requests
  - Coordinates with CloudClaudeService for deeper analysis
  - Publishes events for ChatViewModel updates
- `CloudScoreEngine.cs` - Cloud scoring service integration (AWS Lambda)
- `CloudClaudeService.cs` - Claude API integration via cloud service (receives enhanced card data)
  - Detects re-analysis flag and uses appropriate prompts
- `PromptService.cs` - Template management (includes reanalysis.txt support)
- `TextFormatterService.cs` - Markdown parsing and card detection
- `FormattedTextView.xaml.cs` - Text rendering control
- `ZOrderService.cs` - Window Z-order management
  - `RegisteredWindow` class enhanced with position tracking (DesiredPosition, LastValidPosition, TargetMonitorIndex)
- `Win32Helper.cs` - Windows API integration
- **`InteractionOverlay.xaml/.cs`** - Three-button UI (Re-analyze, Simulation, Report bug) with draggable window and full asset support
- **`HeroWinrateOverlay.xaml/.cs`** - Hero winrate display during selection
- **`AssetService.cs`** - DPI-aware asset loading service for overlay graphics
- **`ArenaEvents.cs`** - Contains ReAnalysisRequestedEvent and ReAnalysisCompleteEvent
- ~~`WindowTrackingService.cs`~~ - **REMOVED 2025-07-11** (functionality merged into WindowManager)
- ~~`UnityObjectTracker.cs`~~ - **REMOVED 2025-08-20** (666 lines replaced with HasThreeActiveHeroes() in WindowManager)
- ~~`ObjectConfidenceAnalyzer.cs`~~ - **REMOVED 2025-08-20** (286 lines of unused confidence scoring)
- ~~`IUnityObjectTracker.cs`~~ - **REMOVED 2025-08-20** (interface no longer needed)
- ~~`ObjectTracking models`~~ - **REMOVED 2025-08-20** (TrackedObject, SceneObjectCatalog, DraftConfidenceResult, ObjectHierarchy)

## Windows Development Notes

- Always use backslash paths (`C:\Users\...`)
- User builds manually - Claude should NOT run msbuild
- .NET Framework 4.8 (not .NET Core/5+)
- WPF for UI components

## Configuration

Main config: `MetaBloom.AI.ArenaOverlay\appsettings.json`

### Cloud Service Configuration
```json
{
  "CloudScoring": {
    "Enabled": true,
    "Endpoint": "<YOUR_AWS_API_GATEWAY_URL>/score",
    "TimeoutMs": 5000,
    "EnableDetailedLogging": true
  },
  "CloudClaude": {
    "Enabled": true,
    "Endpoint": "<YOUR_AWS_API_GATEWAY_URL>/claude",
    "TimeoutMs": 30000,
    "EnableDetailedLogging": true
  },
  "CloudCoverage": {
    "Enabled": false,
    "Endpoint": "<YOUR_AWS_API_GATEWAY_URL>/coverage-templates",
    "Comment": "Set Enabled to true to fetch coverage templates from cloud database"
  }
}
```

### Additional Settings
- **Overlay positioning** - Window positions and monitor preferences
- **Logging levels** - Structured logging configuration
- **Feature flags** - Enable/disable specific features

## Quick Troubleshooting

1. **Overlay started before Hearthstone**: Check logs for "APPLICATION STARTUP DEFERRED (LISTENING)"
   - This is NORMAL - app will wait for Hearthstone to launch
   - BootstrapService handles deferred initialization automatically
2. **Cards not scoring**: Check cloud service endpoint in `appsettings.json` and hero detection in `overlay_debug.log`
3. **No AI response**: Verify cloud service is enabled and endpoint is accessible
4. **Highlight wrong position**: Check Hearthstone window detection
5. **Cloud service errors**: Check CloudScoring and CloudClaude configuration in `appsettings.json`
6. **Text not formatting**: Check if prompts include FORMATTING REQUIREMENTS section
7. **Missing text in overlay**: Check `DetectAndFormatCards` segment processing
8. **Overlay goes behind Hearthstone**: Ensure `WS_EX_NOACTIVATE` is applied in `ChatOverlay.OnWindowLoaded`
9. **Z-order issues**: Check `ZOrderService` logs and verify window event hooks are working
10. **Overlay appears at wrong time**: Check scene validation in CardDetectionService - should only fire during actual draft picks
11. **InteractionOverlay not showing**: 
    - Should appear with ChatOverlay after AI response
    - Check WindowManager logs for "interaction_overlay" registration
    - Verify position is valid (default: under hero portrait)
    - Ensure `AiResponseCompleteEvent` is being published
12. **MindVision not reading game**: Check for "MindVision reset called" and "properly attached" in logs

## Overlay Window Management ✅ COMPLETED

### Positioning System (Updated 2025-07-11)
Complete overhaul of window positioning with unified system:
- **Unified positioning** - Single `UpdateWindowPosition()` method for all windows
- **State management** - Windows track desired position, last valid position, target monitor
- **Fallback recovery** - Centers on screen when Hearthstone not available (fixes 0,0 bug)
- **Monitor changes** - Automatic repositioning on display configuration changes
- **Minimize sync** - Overlays properly follow Hearthstone's minimize/restore state

### Z-Order Solution (Updated 2025-07-09)
The overlay uses a configurable z-order behavior system that allows different windows to behave differently:

#### Z-Order Behaviors
1. **`FollowHearthstone`** (Default for overlays)
   - Windows attach to Hearthstone's z-order level
   - When Chrome covers HS, it also covers overlays
   - When HS comes forward, overlays come with it
   - Used by: ChatOverlay, ScoreOverlay, InteractionOverlay, Highlights

2. **`AlwaysTopmost`** (For critical UI elements)
   - Traditional topmost behavior
   - Always visible above all windows
   - Used by: FloatingIcon

3. **`Normal`** (Standard windows)
   - Never topmost
   - Standard window z-order behavior

#### Key Implementation
- **`WS_EX_NOACTIVATE`** - Window never gets activated/focused
- **`WS_EX_TOOLWINDOW`** - Doesn't appear in taskbar
- **`WS_EX_LAYERED`** - Enables transparency
- **Event-driven updates** - Windows event hooks detect focus changes
- **50ms timer backup** - Ensures continuous position updates
- **`PositionAboveWindow()`** - Positions overlay directly above Hearthstone in z-order

#### Configuration
Each window type has a default `ZOrderBehavior` in `WindowManager.GetDefaultConfig()`:
- Can be overridden per-window if needed
- Behavior is applied in `ZOrderService.UpdateAllWindowZOrder()`
- Ensures consistent behavior across all overlays

#### Files Modified
- `IWindowManager.cs` - Added `ZOrderBehavior` enum and config property
- `Win32Helper.cs` - Added `PositionAboveWindow()` method with GetWindow API
- `ChatOverlay.xaml.cs` - Uses proper window flags on load
- `ZOrderService.cs` - Implements configurable z-order behaviors
  - `RegisteredWindow` enhanced with position state properties (2025-07-11)
- `WindowManager.cs` - Sets default behaviors for each window type
  - Major refactoring 2025-07-11: Unified positioning system
  - Added display settings change handling
  - Enhanced minimize/restore synchronization

This ensures overlays behave as part of Hearthstone rather than "owning the computer".

## Re-Analysis System ✅ COMPLETED

### Overview
User-triggered re-analysis system that allows Claude to reconsider card choices with deeper thinking through the InteractionOverlay.

### Components

#### InteractionOverlay
- **Location**: `Views\InteractionOverlay.xaml`
- **Container Size**: 120x80 pixels
- **Features**:
  - Three-button architecture: Re-analyze (left), Simulation (right), Report bug (top-right)
  - Full asset support with DPI-aware loading via AssetService
  - Asset paths: container-interaction.png, button-reanalyze-active/used.png, sim-active/cd.png, report.png
  - Draggable window (drag from top 20px area)
  - Position persists until manually reset
  - Shows under hero portrait by default
  - One use per turn for re-analysis (changes to ✓ when used)

#### Re-Analysis Pipeline
1. **InteractionViewModel** manages button state and context
2. **ReAnalysisOrchestrator** handles re-analysis requests
3. **Re-analysis prompts** handled by cloud service
4. **CloudClaudeService** detects re-analysis flag and uses special prompt

### Event Flow
```
Button Click → ReAnalysisRequestedEvent
    ↓
ReAnalysisOrchestrator
    ↓
CloudClaudeService (with cloud-based reanalysis prompt)
    ↓
Claude (deeper thinking with context)
    ↓
AiResponseChunkEvent → ChatViewModel
```

### Re-Analysis Prompt Structure
- Reviews initial recommendation
- Identifies overlooked factors
- Tests alternative perspectives
- Applies class-specific priorities
- Scenario testing (early/mid/late game)
- Risk/reward analysis
- Final synthesis with (Reinforced) or (Reconsidered) indicator

### Key Files
- `Services\ReAnalysisOrchestrator.cs` - Orchestrates re-analysis
- `Services\Interfaces\IReAnalysisService.cs` - Service interface
- `ViewModels\InteractionViewModel.cs` - Button state management
- `Models\ReAnalysisContext.cs` - Context data model
- Cloud service manages re-analysis prompts

## Text Formatting System ✅ COMPLETED

### Overview
A universal, decoupled text formatting system that provides consistent markdown rendering and card detection across the entire application.

### Implementation Details

#### Core Components
- **ITextFormatterService** - Interface for text formatting operations
- **TextFormatterService** - Implementation with markdown parsing and card detection
- **FormattedContent** - Model for formatted text segments with styling
- **FormattedTextView** - Universal WPF control for rendering formatted text
- **TextThemes** - Theme definitions (Dark, Light, HighContrast, Compact)

#### Key Features Implemented
- ✅ **Markdown Parsing**: Bold (`**text**`), italic (`*text*`), code (`` `code` ``)
- ✅ **Card Detection**: Automatic detection and coloring by rarity
- ✅ **Streaming Support**: Real-time text updates during Claude responses
- ✅ **Auto-Enhancement**: Plain text automatically formatted with key phrases
- ✅ **Theme System**: Multiple themes with consistent styling

#### Prompt Template Updates
Cloud service manages all prompt templates with markdown formatting:
- **Bold** for primary recommendations and card names
- **Bold** for key terms: "best pick", "critical", "essential", etc.
- *Italics* for mana costs and stats: "*2-mana*", "*3-drop*"
- Word limit: 40 words for concise, formatted advice

#### Critical Fix Applied
- Fixed segment processing issue where card matches at position 0 weren't being added
- Added `anySegmentAdded` tracking to ensure all text is rendered
- Handles edge cases where entire segments are card names

### File Locations
```
MetaBloom.AI.ArenaOverlay/
├── Services/
│   ├── Interfaces/ITextFormatterService.cs
│   └── TextFormatting/
│       ├── TextFormatterService.cs ← Main formatting logic
│       └── TextThemes.cs
├── Models/
│   └── FormattedContent.cs ← Text segment models
├── Controls/
│   ├── FormattedTextView.xaml ← Universal text control
│   └── FormattedTextView.xaml.cs
└── ViewModels/
    └── FormattedTextViewModel.cs
```


## ChatOverlay Container Details (Updated 2025-07-08)

### Design Philosophy
The overlay follows an "invisible intelligence" approach - appearing only when needed with exactly the right information, then gracefully disappearing.

### Container Specifications
- **Dimensions**: Fixed 720x100px, no resizing
- **Background**: #E6121212 (90% opacity black)
- **Border**: #33FFD700 (subtle gold glow, 1px)
- **Corner Radius**: 5px
- **Shadow**: 70% opacity, 4px depth, 16px blur
- **Padding**: Minimal 8px for maximum content space
- **Scrolling**: Disabled - content fits within fixed height

### Visibility Behavior
1. **Cards Detected**: Overlay fades out (200ms) if visible
2. **Python Scoring**: Overlay remains hidden
3. **Claude Streaming**: Silently buffers all chunks (no display)
4. **Response Complete**: Formats text, then fades in (300ms)
5. **User Picks Card**: Overlay stays visible for context
6. **Draft Ends**: Overlay fades out

### Key Implementation Files
- `ChatOverlay.xaml` - Container structure and styling
- `ChatOverlay.xaml.cs` - Animation methods (AnimateShow, AnimateHide, FadeOutGently)
- `ChatViewModel.cs` - Visibility management via ShouldShowOverlay property
- `FormattedTextView.xaml` - Text rendering control (streaming indicator disabled)

### Important Notes
- No streaming display - prevents markdown artifacts like "**" appearing
- Complete response is buffered, formatted, then shown all at once
- Overlay never steals focus from Hearthstone (WS_EX_NOACTIVATE)
- Position managed by WindowManager, not user-draggable

## Known Issues

### ✅ FIXED: Game State Detection
**Status**: RESOLVED

**Previous Issue**: Overlays appeared at wrong times (hero selection, arena lobby, collection)

**Solution**: 
- MindVisionService singleton pattern ensures consistent game state
- CardDetectionService validates scene before publishing events
- Smart cleanup through UserPickedCardEvent and scene change subscriptions
- Result: Overlays only appear during actual arena card selection (picks 1-30)

### Current Open Issues
- Settings persistence not implemented
- Control panel architecture not designed

### Recently Fixed Issues (2025-07-11)
- ✅ Overlays appearing at (0,0) on wrong monitor
- ✅ No recovery when Hearthstone window not found
- ✅ Overlays not following Hearthstone minimize/restore
- ✅ No detection or recovery from monitor configuration changes

## Session Context

When starting a new conversation:
1. Check git status for uncommitted changes
2. Review current branch (usually `gk-local-metabloom`)
3. Check both log files for recent errors
4. Verify overlay is not already running
5. Check if app is in deferred initialization mode (logs show "APPLICATION STARTUP DEFERRED")
6. For bootstrap/initialization issues, see Bootstrap Architecture section and docs/MINDVISION-INITIALIZATION.md
7. For overlay UI changes, see ChatOverlay Container Details section
8. For dashboard implementation details, see docs/DASHBOARD-IMPLEMENTATION.md
8. Smart scene detection ensures overlays only appear during actual arena drafts

