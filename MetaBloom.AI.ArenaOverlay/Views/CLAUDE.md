# Overlay Window Patterns Guide (Updated 2025-07-14)

## Central Control Pattern: WindowManager
**WindowManager is the single source of truth for all overlay visibility and positioning. Overlays never call Show() or Hide() directly.**

### Unified Positioning System (Refactored 2025-07-11)
- **Single method** `UpdateWindowPosition()` handles all window positioning
- **Fallback recovery** when Hearthstone unavailable (prevents 0,0 stuck windows)
- **Display changes** automatically trigger repositioning
- **Minimize/restore sync** with Hearthstone window state
- **Position state tracking** via enhanced RegisteredWindow class

## Standard Window Creation Method
**THIS IS .NET FRAMEWORK - Files must be added to .csproj!**

To create a new overlay:
1. Create `MyOverlay.xaml` and `MyOverlay.xaml.cs`
2. **IMMEDIATELY update MetaBloom.AI.ArenaOverlay.csproj:**
```xml
<Page Include="Views\MyOverlay.xaml">
  <SubType>Designer</SubType>
  <Generator>MSBuild:Compile</Generator>
</Page>
<Compile Include="Views\MyOverlay.xaml.cs">
  <DependentUpon>MyOverlay.xaml</DependentUpon>
</Compile>
```
3. If you skip this, the build WILL fail

## Standard Overlay Window Template

### XAML Structure (COPY THIS)
```xml
<Window x:Class="MetaBloom.AI.ArenaOverlay.Views.MyOverlay"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        WindowStyle="None"
        AllowsTransparency="True"
        Background="Transparent"
        ShowInTaskbar="False"
        Width="720" Height="100"
        ResizeMode="NoResize">
    
    <!-- Premium container styling -->
    <Border x:Name="MainBorder"
            Background="#E6121212"
            BorderBrush="#33FFD700"
            BorderThickness="1"
            CornerRadius="5">
        <Border.Effect>
            <DropShadowEffect Opacity="0.7" ShadowDepth="4" 
                            BlurRadius="16" Color="Black"/>
        </Border.Effect>
        
        <!-- Content here -->
    </Border>
</Window>
```

### Code-Behind Requirements (UPDATED PATTERN)
```csharp
public partial class MyOverlay : Window
{
    private readonly IWindowManager _windowManager;
    private readonly ILogger<MyOverlay> _logger;
    
    public MyOverlay(
        IWindowManager windowManager,
        ILogger<MyOverlay> logger)
    {
        InitializeComponent();
        _windowManager = windowManager;
        _logger = logger;
        
        // Note: Do NOT subscribe to visibility events
        // WindowManager controls all visibility
        
        InitializeWindow();
    }
    
    private void InitializeWindow()
    {
        // Configure window for overlay
        this.WindowStyle = WindowStyle.None;
        this.AllowsTransparency = true;
        this.ShowInTaskbar = false;
        this.Topmost = false; // WindowManager handles this
        this.ResizeMode = ResizeMode.NoResize;
        
        // Start at 0,0 - WindowManager will position before showing
        // Note: WindowManager has fallback positioning to recover if stuck at 0,0
        this.Left = 0;
        this.Top = 0;
    }
    
    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        // CRITICAL: Prevent focus stealing
        var helper = new WindowInteropHelper(this);
        Win32Helper.SetupOverlayWindow(helper.Handle);
        
        _logger.LogInformation("MyOverlay window configured");
    }
    
    // NO AnimateShow() method - WindowManager.AnimateShowWindow() handles this
    // NO AnimateHide() method - WindowManager.AnimateHideWindow() handles this
    // NO Show() or Hide() calls anywhere in this class
}
```

## Window Management Integration

### Register in OverlayManager
```csharp
// In OverlayManager.cs
private MyOverlay _myOverlay;

public void InitializeOverlays()
{
    _myOverlay = _serviceProvider.GetService<MyOverlay>();
    
    // Register with WindowManager
    _windowManager.RegisterWindow("my_overlay", _myOverlay, WindowType.MainOverlay);
    
    // WindowManager handles all visibility - no direct Show/Hide calls
}
```

### Register in DI Container (App.xaml.cs)
```csharp
services.AddTransient<MyOverlay>();
```

### Control Visibility from ViewModels
```csharp
// In your ViewModel that needs to show/hide the overlay
public class MyViewModel
{
    private readonly IWindowManager _windowManager;
    
    private void ShowOverlay()
    {
        // Use WindowManager to show with proper positioning
        _windowManager.AnimateShowWindow("my_overlay");
    }
    
    private void HideOverlay()
    {
        // Use WindowManager to hide with animation
        _windowManager.AnimateHideWindow("my_overlay");
    }
}
```

## Critical Window Flags

**EVERY overlay MUST set these flags to prevent focus issues:**
```csharp
// In Win32Helper.SetupOverlayWindow()
WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_TOPMOST
```

This prevents:
- Overlay stealing focus from Hearthstone
- Z-order fighting when clicking cards
- Overlay appearing in Alt+Tab

## Positioning Patterns (Updated 2025-07-11)

### Unified Positioning via WindowManager
```csharp
// WRONG - Overlays should NOT position themselves
this.Left = hsWindow.Left + (hsWindow.Width * 0.5);
this.Top = hsWindow.Top + (hsWindow.Height * 0.8);

// RIGHT - WindowManager handles all positioning
// WindowManager.UpdateWindowPosition() internally calculates:
// - Position relative to Hearthstone (if available)
// - Fallback to last valid position or screen center
// - Validation that position is on-screen
// - Adjustment if position invalid
```

### Card Position Constants (Used by WindowManager)
```csharp
// WindowManager uses these percentages internally:
// Left card: 22.5% from left, 21% from top
// Center: 36% from left, 21% from top  
// Right: 49.5% from left, 21% from top
```

## Visibility Management (UPDATED)

### WindowManager Controls Everything
```csharp
// WRONG - Overlays should NEVER control their own visibility
_eventBus.Subscribe<CardsDetectedEvent>(e => 
{
    this.Show(); // ❌ NEVER DO THIS
});

// RIGHT - ViewModels request visibility through WindowManager
public class MyViewModel
{
    private void OnCardsDetected(CardsDetectedEvent evt)
    {
        // Process the cards first
        ProcessCards(evt);
        // Then show overlay - WindowManager handles positioning
        _windowManager.AnimateShowWindow("my_overlay");
    }
    
    private void OnUserPickedCard(UserPickedCardEvent evt)
    {
        // Hide overlay when user picks a card
        _windowManager.AnimateHideWindow("my_overlay");
    }
}
```

### Smart Visibility Rules (Enhanced 2025-07-11)
- WindowManager checks game state before showing
- Position is set via unified `UpdateWindowPosition()` method
- **Fallback positioning** when Hearthstone unavailable (screen center)
- **Position recovery** when Hearthstone reappears
- **Display change handling** - automatic repositioning
- **Minimize/restore sync** - follows Hearthstone window state
- Animations are handled by WindowManager
- Position state tracked in RegisteredWindow class

## Existing Overlay Reference

### ChatOverlay.xaml/.cs
- Main AI response display
- 720x100px fixed size
- No scrolling, minimal chrome
- WindowManager controls visibility
- No AnimateShow/AnimateHide methods

### ScoreOverlay.xaml/.cs
- Shows card scores
- Positioned near cards
- WindowManager controls visibility
- Updates triggered by ScoreViewModel

### HeroWinrateOverlay.xaml/.cs
- Shows hero winrates during hero selection
- Transparent text-only display
- Positioned over hero portraits
- Updates triggered by HeroWinrateViewModel
- Subscribes to HeroOptionsDetectedEvent

## InteractionOverlay - Three-Button User Interface

### Overview
User-triggered action system allowing Claude re-analysis, simulation scenarios, and bug reporting. Features full asset support with DPI-aware loading.

### XAML Structure (InteractionOverlay.xaml)
```xml
<Border x:Name="MainBorder" Background="#E6121212" 
        BorderBrush="#33FFD700" BorderThickness="1" CornerRadius="5">
    <Canvas>
        <!-- Container background asset -->
        <Image Source="{Binding ContainerImage}" Width="280" Height="60"/>
        
        <!-- Re-analyze button (left) -->
        <Button x:Name="ReAnalyzeButton" Canvas.Left="20" Canvas.Top="15"
                Click="OnReAnalyzeClick" 
                Style="{StaticResource AssetButtonStyle}">
            <Image Source="{Binding ReAnalyzeButtonImage}" Width="30" Height="30"/>
        </Button>
        
        <!-- Simulation button (right) -->
        <Button x:Name="SimulationButton" Canvas.Left="210" Canvas.Top="15"
                Click="OnSimulationClick" 
                Style="{StaticResource AssetButtonStyle}">
            <Image Source="{Binding SimulationButtonImage}" Width="30" Height="30"/>
        </Button>
        
        <!-- Report bug button (top-right corner) -->
        <Button x:Name="ReportBugButton" Canvas.Left="250" Canvas.Top="5"
                Click="OnReportBugClick" 
                Style="{StaticResource AssetButtonStyle}">
            <Image Source="{Binding ReportButtonImage}" Width="20" Height="20"/>
        </Button>
    </Canvas>
</Border>
```

### Key Features
- **Three-Button Architecture**: Re-analyze (left), Simulation (right), Report bug (top-right)
- **Container Size**: 120x80 pixels
- **Full Asset Support**: DPI-aware loading via AssetService with fallback patterns
- **Asset Paths**: 
  - Container: `container-interaction.png`
  - Re-analyze: `button-reanalyze-active.png` / `button-reanalyze-used.png`
  - Simulation: `sim-active.png` / `sim-cd.png`
  - Report bug: `report.png`
- **Draggable Window**: Entire window acts as drag handle (configured in WindowManager)
- **One Use Per Turn**: Re-analyze button shows ✓ after use, resets on new cards
- **Position Persistence**: User positioning saved until manual reset
- **Default Position**: Under hero portrait (configured in WindowManager)

### Code-Behind Requirements (InteractionOverlay.xaml.cs)
```csharp
public partial class InteractionOverlay : Window
{
    private readonly IAssetService _assetService;
    
    public InteractionOverlay(
        IWindowManager windowManager,
        IAssetService assetService,
        ILogger<InteractionOverlay> logger)
    {
        InitializeComponent();
        _windowManager = windowManager;
        _assetService = assetService;
        _logger = logger;
        
        InitializeWindow();
    }
    
    private void OnReAnalyzeClick(object sender, RoutedEventArgs e)
    {
        // Click handling delegated to InteractionViewModel
        (DataContext as InteractionViewModel)?.OnReAnalyzeButtonClick();
    }
    
    private void OnSimulationClick(object sender, RoutedEventArgs e)
    {
        // Future simulation functionality
        (DataContext as InteractionViewModel)?.OnSimulationButtonClick();
    }
    
    private void OnReportBugClick(object sender, RoutedEventArgs e)
    {
        // Bug reporting functionality
        (DataContext as InteractionViewModel)?.OnReportBugButtonClick();
    }
    
    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        // Standard overlay setup
        var helper = new WindowInteropHelper(this);
        Win32Helper.SetupOverlayWindow(helper.Handle);
        
        // Register with WindowManager for dragging
        _windowManager.RegisterWindow("interaction_overlay", this, 
            WindowType.MainOverlay, GetDragConfig());
            
        // Load assets via AssetService
        LoadAssets();
    }
    
    private void LoadAssets()
    {
        // Asset loading handled by InteractionViewModel
        // which uses AssetService for DPI-aware loading
    }
}
```

### WindowManager Integration
- **Registration**: `RegisterWindow("interaction_overlay", overlay, WindowType.MainOverlay, dragConfig)`
- **Dragging Config**: 
  ```csharp
  new WindowConfig 
  { 
      IsDraggable = true, 
      PersistPosition = true
  }
  ```
- **Visibility**: Controlled via `AnimateShowWindow("interaction_overlay")` after AI response

### WindowManager Dragging Support
The IWindowManager interface provides dragging functionality through:
```csharp
void EnableDragging(string windowId);
void HandleDragStart(string windowId, Point clickPosition);
void HandleDragMove(string windowId, Point currentPosition);
void HandleDragEnd(string windowId);
```
These methods are used internally when `WindowConfig.IsDraggable = true` is set during window registration.

### InteractionViewModel Pattern
- **State Management**: Tracks re-analyze button state (🔄 or ✓) and usage per turn
- **Asset Management**: Uses AssetService for DPI-aware loading of button graphics
- **Asset Paths**: Manages container-interaction.png, button states, and fallback patterns
- **Context Building**: Creates ReAnalysisContext from current card data
- **Event Publishing**: Publishes ReAnalysisRequestedEvent to trigger re-analysis
- **Three-Button Support**: Handles clicks for Re-analyze, Simulation, and Report bug
- **Cleanup**: Subscribes to UserPickedCardEvent and AiResponseChunkEvent (IsComplete=true)

### Integration with Chat System
```
ChatViewModel completes response → AiResponseChunkEvent (IsComplete=true)
    ↓
InteractionViewModel enables button
    ↓
WindowManager → AnimateShowWindow("interaction_overlay")
    ↓
User clicks regenerate → ReAnalysisRequestedEvent
    ↓
ReAnalysisOrchestrator → Enhanced CloudClaudeService call
    ↓
ChatViewModel → Updates with new response
```

## Common Mistakes to Avoid

❌ **Calling Show() or Hide() directly in overlays** - Use WindowManager
❌ **Adding AnimateShow/AnimateHide methods** - WindowManager handles animation
❌ **Subscribing to visibility events in overlays** - ViewModels control visibility
❌ **Forgetting to add files to .csproj** - Build will fail
❌ **Not setting WS_EX_NOACTIVATE flag** - Will steal focus
❌ **Hard-coding positions in overlays** - WindowManager.UpdateWindowPosition() handles all positioning
❌ **Not handling Dispatcher for cross-thread updates**
❌ **Manual positioning calculations** - Use unified UpdateWindowPosition() (2025-07-11)
❌ **Not handling display configuration changes** - WindowManager handles this automatically
❌ **No fallback position logic** - WindowManager provides fallback positioning

## Testing New Overlays (Enhanced 2025-07-11)

1. Build project - ensure .csproj includes new files
2. Run with Hearthstone open
3. **Test multi-monitor** - Move Hearthstone to different monitor
4. Verify overlay appears on SAME monitor as Hearthstone
5. **Test fallback positioning** - Close Hearthstone, verify overlay centers on screen
6. **Test recovery** - Reopen Hearthstone, verify overlay repositions correctly
7. **Test display changes** - Change monitor configuration, verify repositioning
8. **Test minimize/restore** - Minimize Hearthstone, verify overlays hide/show
9. Click on Hearthstone - overlay shouldn't steal focus
10. Check WindowManager logs for UpdateWindowPosition() calls
11. Verify animations work through WindowManager
12. Ensure no direct Show/Hide or positioning calls in overlay code

## Theme Consistency

All overlays should use:
- Background: `#E6121212` (90% black)
- Border: `#33FFD700` (subtle gold)
- Text: `#FFFFFF` or formatted via FormattedTextView
- Shadows: 70% opacity, 4px depth
- Corner radius: 5px
- Padding: 8px standard