# Models & Cloud Service Data Conversion Guide (Updated 2025-09-08)

## CRITICAL: Cloud API ↔ C# JSON Serialization

### Snake_case → PascalCase Mapping
**Cloud APIs use snake_case, C# expects PascalCase**

#### When SENDING to Cloud Services (C# → Cloud)
```csharp
// C# model
var input = new
{
    cards = cardOptions,           // Cloud API expects "cards" not "Cards"
    hero_class = context.HeroClass, // Cloud API expects "hero_class" not "HeroClass"
    pick_number = context.PickNumber, // Cloud API expects "pick_number" not "PickNumber"
    current_deck = context.CurrentDeck,
    mana_curve = context.ManaCurve,
    draft_mode = context.DraftMode
};
```

#### When RECEIVING from Cloud Services (Cloud → C#)
```csharp
// Cloud API returns this:
{
    "success": true,
    "scores": {...},
    "recommended_card": "Holy Nova",
    "recommended_index": 2,
    "enhanced_cards": [...],
    "pick_phase": "foundation",
    "deck_analysis": {...}
}

// Must map to C# properties:
public class ScoreResult
{
    public Dictionary<string, double> Scores { get; set; }
    public string RecommendedCard { get; set; }  // Maps from recommended_card
    public int RecommendedIndex { get; set; }    // Maps from recommended_index
    public string PickPhase { get; set; }        // Maps from pick_phase
    public object DeckAnalysis { get; set; }     // Maps from deck_analysis
}
```

### JSON Deserialization Options
```csharp
// WRONG - Default won't handle snake_case
var result = JsonSerializer.Deserialize<ScoreResult>(json);

// RIGHT - Use PropertyNamingPolicy
var options = new JsonSerializerOptions 
{ 
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase // Still won't handle snake_case!
};

// BEST - Manual mapping or JsonPropertyName attributes
[JsonPropertyName("recommended_card")]
public string RecommendedCard { get; set; }
```

## Model Organization

### Payload Models (Request/Response)
- **CardPayload** - Basic card detection data
- **EnhancedCardPayload** - Extends CardPayload with scores
- **ScoreResult** - Cloud scorer response
- **DraftContext** - Current draft state

### Data Models
- **CardMetadata** - Win rates and tier scores
- **TrackedCard** - Card tracking in deck
- **FormattedContent** - Text formatting segments
- **ChatMessage** - AI conversation history

### Integration Models
- **AnthropicModels** - Claude API request/response
- **PromptConfiguration** - Prompt template config

## Common Cloud API → C# Conversion Issues

### Issue 1: Missing Properties
**Cloud API sends:**
```json
{
    "scores": {"Card1": 75.5},
    "error": null
}
```
**C# expects all properties - use defaults:**
```csharp
public ScoreResult()
{
    Scores = new Dictionary<string, double>();
    RecommendedIndex = -1;  // Default for missing
    DebugInfo = new Dictionary<string, object>();
}
```

### Issue 2: Type Mismatches
**Cloud API might send:**
- Integers where C# expects doubles
- Strings where C# expects ints
- null where C# expects empty collection

**Solution:**
```csharp
// Defensive parsing
if (json.TryGetProperty("recommended_index", out var indexProp))
{
    result.RecommendedIndex = indexProp.ValueKind == JsonValueKind.Number 
        ? indexProp.GetInt32() 
        : -1;
}
```

### Issue 3: Dynamic/Unknown Properties
**Cloud API sends variable structure:**
```json
{
    "deck_analysis": {
        "avg_mana_cost": 3.2,
        "custom_field": "varies by class"
    }
}
```
**Use object or JsonElement:**
```csharp
public object DeckAnalysis { get; set; }  // Flexible
// OR
public JsonElement DeckAnalysis { get; set; }  // More control
```

## Model Validation Rules

### CardPayload Validation
```csharp
public bool IsValid()
{
    return CardNames?.Count == 3 &&  // Always 3 cards
           PickNumber > 0 &&          // Valid pick number
           !string.IsNullOrEmpty(DeckClass);  // Has hero class
}
```

### ScoreResult Validation
```csharp
public bool IsValid()
{
    return Scores?.Count > 0 &&
           RecommendedIndex >= 0 && 
           RecommendedIndex < 3 &&
           !string.IsNullOrEmpty(RecommendedCard);
}
```

## Cloud API Integration Checklist

### Before Sending to Cloud API
- [ ] Convert PascalCase to snake_case
- [ ] Ensure lists are not null (use empty list)
- [ ] Default empty strings to meaningful values
- [ ] Validate required fields exist

### After Receiving from Cloud API
- [ ] Check for error property first
- [ ] Handle missing properties with defaults
- [ ] Map snake_case to PascalCase
- [ ] Validate data makes sense

## Common Patterns

### Pattern 1: Payload Enhancement
```csharp
// Start with basic payload
var basic = new CardPayload { ... };

// Enhance with scores
var enhanced = EnhancedCardPayload.FromCardPayload(basic);
enhanced.Scores = scoreResult.Scores;
enhanced.RecommendedIndex = scoreResult.RecommendedIndex;
```

### Pattern 2: Safe Dictionary Access
```csharp
// Getting score safely
double score = Scores.TryGetValue(cardName, out var s) ? s : 0.0;

// Getting metadata safely  
var metadata = WinRates?.GetValueOrDefault(cardName) ?? new CardMetadata();
```

### Pattern 3: JSON Round-trip
```csharp
// Serialize for Cloud API
var json = JsonSerializer.Serialize(new 
{
    cards = model.Cards,  // Explicit snake_case
    hero_class = model.HeroClass
});

// Deserialize from Cloud API
var response = JsonSerializer.Deserialize<Dictionary<string, object>>(output);
if (response.TryGetValue("scores", out var scoresObj))
{
    // Manual conversion needed
}
```

## Debugging Cloud API-C# Data Issues

### Log Both Sides
```csharp
// C# side
_logger.LogDebug("Sending to Cloud API: {Json}", inputJson);
_logger.LogDebug("Cloud API response: {Json}", outputJson);
```

```python
# Cloud API side
if DEBUG:
    with open('debug_input.json', 'w') as f:
        json.dump(input_data, f)
    with open('debug_output.json', 'w') as f:
        json.dump(output_data, f)
```

### Common Error Messages
- **"Cannot deserialize the current JSON"** - Property name mismatch
- **"Object reference not set"** - Missing expected property
- **"Invalid cast"** - Type mismatch (int vs double)
- **"The JSON value could not be converted"** - Structural mismatch

## Model File Responsibilities

### CardPayload.cs
- Basic card detection data
- Used by all services
- Must stay simple (no dependencies)

### EnhancedCardPayload.cs
- Extends CardPayload
- Adds scoring and AI context
- Bridge between services

### ScoreResult.cs (in IScoreEngine.cs)
- Cloud scorer response structure
- Contains enhanced cards, deck analysis
- Uses object types to avoid circular deps

### DraftContext.cs (in IScoreEngine.cs)
- Maintains draft state across picks
- Passed to Cloud scorer
- Updated by DraftOrchestrator

### CardMetadata.cs
- Win rate data from external source
- Displayed in UI
- Cached for performance

## Anti-Patterns to Avoid

❌ **Assuming property names match between Cloud API/C#**
❌ **Not handling null/missing properties**
❌ **Using strict types for dynamic Cloud API data**
❌ **Forgetting to initialize collections**
❌ **Not logging serialization for debugging**
❌ **Tight coupling between models**

## Asset-Related View Model Patterns (Added 2025-07-13)

### ViewModel Asset Properties
When view models need to expose assets for overlays with AssetService:

```csharp
public class InteractionViewModel : INotifyPropertyChanged
{
    private readonly IAssetService _assetService;
    
    // Asset properties for binding
    public BitmapImage ContainerImage => 
        _assetService.LoadImage("container-interaction.png");
        
    public BitmapImage ReAnalyzeButtonImage => 
        _assetService.LoadImage(IsReAnalyzeUsed ? 
            "button-reanalyze-used.png" : "button-reanalyze-active.png");
            
    // State changes trigger property notifications for asset updates
    private bool _isReAnalyzeUsed;
    public bool IsReAnalyzeUsed 
    {
        get => _isReAnalyzeUsed;
        set 
        {
            _isReAnalyzeUsed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ReAnalyzeButtonImage)); // Update asset
        }
    }
}
```

### Key Points
- **Asset properties** use getter-only properties with AssetService
- **State-dependent assets** change based on view model state
- **Property notifications** trigger UI updates when state changes affect assets
- **DPI awareness** is handled automatically by AssetService

## Re-Analysis System Models

### ReAnalysisContext.cs
```csharp
public class ReAnalysisContext
{
    public List<string> CardNames { get; set; }
    public Dictionary<string, double> Scores { get; set; }
    public string RecommendedCard { get; set; }
    public int RecommendedIndex { get; set; }
    public string DeckClass { get; set; }
    public int PickNumber { get; set; }
    public string OriginalResponse { get; set; }
}
```

**Purpose**: Context data for user-triggered re-analysis requests
**Usage**: Passed between InteractionViewModel and ReAnalysisOrchestrator
**Key Fields**:
- `OriginalResponse` - Claude's first recommendation for comparison
- `Scores` - Cloud scoring results for context
- `DeckClass` - Required for selecting proper reanalysis.txt prompt

### Re-Analysis Data Flow
```
InteractionViewModel → ReAnalysisContext
    ↓
ReAnalysisOrchestrator → Enhanced AnthropicService call
    ↓
AnthropicService → Uses specialized reanalysis.txt prompt
    ↓
ChatViewModel → Displays "(Reinforced)" or "(Reconsidered)" result
```

### Model Validation for Re-Analysis
```csharp
public bool IsValidForReAnalysis()
{
    return CardNames?.Count == 3 &&
           Scores?.Count == 3 &&
           !string.IsNullOrEmpty(RecommendedCard) &&
           !string.IsNullOrEmpty(DeckClass) &&
           RecommendedIndex >= 0 && RecommendedIndex < 3;
}
```

## Cloud Service Request/Response Models (Added 2025-09-09)

### CloudScoreRequest
Sent to AWS Lambda scoring endpoint. Uses snake_case for JSON compatibility.

```csharp
public class CloudScoreRequest
{
    public List<string> cards { get; set; }           // The 3 card options
    public string hero_class { get; set; }            // e.g., "WARRIOR"
    public int pick_number { get; set; }              // 1-30
    public List<string> current_deck { get; set; }    // Cards already picked
    public Dictionary<int, int> mana_curve { get; set; } // Mana distribution
    public string draft_mode { get; set; } = "arena"; // Always "arena"
}
```

### CloudScoreResponse
Received from AWS Lambda scoring endpoint.

```csharp
public class CloudScoreResponse
{
    public bool success { get; set; }
    public Dictionary<string, double> scores { get; set; }  // Card name -> score
    public string recommended_card { get; set; }            // Best pick
    public int recommended_index { get; set; }              // 0, 1, or 2
    public List<object> enhanced_cards { get; set; }        // Additional metadata
    public string pick_phase { get; set; }                  // "foundation", "refinement", etc.
    public object deck_analysis { get; set; }               // Deck statistics
    public string error { get; set; }                       // Error message if failed
}
```

### CloudClaudeRequest
Sent to AWS Lambda Claude endpoint for AI recommendations.

```csharp
public class CloudClaudeRequest
{
    public List<string> card_names { get; set; }        // The 3 options
    public string hero_class { get; set; }              // e.g., "WARRIOR"
    public int pick_number { get; set; }                // 1-30
    public Dictionary<string, double> scores { get; set; } // From CloudScoreResponse
    public object enhanced_cards { get; set; }          // From CloudScoreResponse
    public bool is_reanalysis { get; set; } = false;    // Re-analysis flag
    public string original_response { get; set; }       // Previous recommendation for re-analysis
    public List<string> current_deck { get; set; }      // Current deck state
    public object deck_analysis { get; set; }           // From CloudScoreResponse
}
```

### CloudClaudeResponse
Received from AWS Lambda Claude endpoint.

```csharp
public class CloudClaudeResponse
{
    public bool success { get; set; }
    public string response { get; set; }                // Claude's recommendation
    public string error { get; set; }                   // Error if failed
    public int tokens_used { get; set; }                // Token count for monitoring
}
```

### Error Handling Pattern
```csharp
// All cloud responses follow this pattern
if (!response.success)
{
    _logger.LogError("Cloud service error: {Error}", response.error);
    // Handle fallback logic
}
```