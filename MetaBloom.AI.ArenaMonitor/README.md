# Hearthstone Arena Draft Spy

This example demonstrates how to use Unity Spy to read Hearthstone Arena draft data in real-time, including:

- **Hero class selection** - Reading the 3 hero class options at the start of Arena draft
- **Card draft choices** - Reading the 3 card options presented during each draft pick  
- **Deck tracking** - Monitoring the current deck composition as cards are selected

## Features

### 1. Hero Class Options
```csharp
var heroOptions = mindVision.GetArenaHeroOptions();
// Returns: List<string> with 3 hero class card IDs
// Example: ["HERO_01", "HERO_02", "HERO_03"]
```

### 2. Card Draft Options
```csharp
var cardOptions = mindVision.GetArenaCardOptions();
// Returns: List<ArenaCardOption> with 3 card choices
// Each ArenaCardOption contains:
//   - CardId: Main card ID
//   - PackageCardIds: Additional cards if it's a bundle
```

### 3. Deck Composition Tracking
```csharp
var deck = mindVision.GetArenaDeck();
var deckInfo = mindVision.GetNumberOfCardsInArenaDraftDeck();
// Returns current deck with all selected cards
// deckInfo returns (cardCount, heroCardId)
```

### 4. Draft State Information
```csharp
var draftStep = mindVision.GetArenaDraftStep();     // HERO or CARD selection
var draftMode = mindVision.GetArenaDraftMode();     // DRAFTING or REDRAFTING
var clientState = mindVision.GetArenaClientState(); // Current UI state
var isHidden = mindVision.IsArenaDraftScreenHidden(); // Screen overlay check
```

### 5. Pick History
```csharp
var latestPick = mindVision.GetArenaLatestCardPick();
// Returns ArenaCardPick with:
//   - PickNumber: Sequential pick number
//   - CardId: Selected card
//   - Options: All 3 options that were available
//   - HeroCardId: Current hero
//   - RunId: Unique identifier for this Arena run
```

## Usage Examples

### Basic Polling Example
The `BasicArenaExample` class demonstrates simple polling:

```csharp
var mindVision = new MindVision();

while (true)
{
    // Check for hero options
    var heroOptions = mindVision.GetArenaHeroOptions();
    if (heroOptions != null && heroOptions.Count > 0)
    {
        Console.WriteLine("Hero options available:");
        foreach (var hero in heroOptions)
            Console.WriteLine($"  {hero}");
    }

    // Check for card options
    var cardOptions = mindVision.GetArenaCardOptions();
    if (cardOptions != null && cardOptions.Count > 0)
    {
        Console.WriteLine("Card options available:");
        foreach (var card in cardOptions)
            Console.WriteLine($"  {card.CardId}");
    }

    Thread.Sleep(500);
}
```

### Real-Time Event-Based Monitoring
The `RealTimeArenaMonitor` class provides efficient event-based monitoring:

```csharp
var monitor = new RealTimeArenaMonitor();

// Subscribe to events
monitor.HeroOptionsChanged += (sender, e) => {
    Console.WriteLine("New hero options detected!");
    foreach (var hero in e.HeroOptions)
        Console.WriteLine($"  {hero}");
};

monitor.CardOptionsChanged += (sender, e) => {
    Console.WriteLine("New card options detected!");
    foreach (var card in e.CardOptions)
        Console.WriteLine($"  {card.CardId}");
};

monitor.CardPicked += (sender, e) => {
    Console.WriteLine($"Card picked: {e.CardPick.CardId}");
};

monitor.DeckChanged += (sender, e) => {
    Console.WriteLine($"Deck updated: {e.CardCount}/30 cards");
};

// Start monitoring
monitor.StartMonitoring();
```

## Running the Examples

1. **Build the solution:**
   ```
   msbuild UnitySpy.sln /p:Configuration=Release
   ```

2. **Start Hearthstone** and navigate to Arena mode

3. **Run the example:**
   ```
   ArenaSpyExample.exe
   ```

4. **Choose monitoring mode:**
   - Option 1: Basic polling example
   - Option 2: Real-time event-based monitoring (recommended)
   - Option 3: Show all available methods

## Important Notes

### Arena Draft States
The library detects different Arena draft states:

- **DraftSlotType.DRAFT_SLOT_HERO**: Hero selection phase
- **DraftSlotType.DRAFT_SLOT_CARD**: Card selection phase
- **DraftMode.DRAFTING**: Normal drafting
- **DraftMode.REDRAFTING**: Re-drafting (some Arena formats)

### Memory Update System
For efficient monitoring, use the built-in memory update system:

```csharp
mindVision.ListenForChanges(500, (updateResult) => {
    var result = updateResult as MemoryUpdateResult;
    if (result?.HasUpdates == true)
    {
        // Process updates
        if (result.ArenaHeroOptions != null) { /* Handle hero options */ }
        if (result.ArenaCardOptions != null) { /* Handle card options */ }
        if (result.ArenaCardPick != null) { /* Handle card pick */ }
        if (result.ArenaDeck != null) { /* Handle deck changes */ }
    }
});
```

### Error Handling
Always wrap Unity Spy calls in try-catch blocks:

```csharp
try
{
    var heroOptions = mindVision.GetArenaHeroOptions();
    // Process options...
}
catch (Exception ex)
{
    Console.WriteLine($"Error reading hero options: {ex.Message}");
}
```

## Supported Arena Formats
- Standard Arena
- Underground Arena (Duels-style)
- Both regular drafting and re-drafting modes

## Requirements
- Hearthstone must be running
- .NET Framework 4.5 or higher
- Administrator privileges may be required for memory access
