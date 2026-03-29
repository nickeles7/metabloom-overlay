# MetaBloom AI Arena Companion

Desktop overlay for Hearthstone Arena drafts. Reads the game's memory in real-time, scores each card option, and overlays Claude AI recommendations directly on top of the game. No game modification. No screen capture. Direct memory reading.

## Problem

Arena drafts consist of 30 picks, where you choose 1 of 3 cards each time to build a 30-card deck. Every pick matters. The existing tools (HSReplay, HearthArena, Firestone) give you static tier scores. They don't account for what's already in your deck, what your curve looks like at pick 22, or whether you're building aggro or control. MetaBloom does. It scores contextually and puts an AI coach on screen that adapts its reasoning to where you are in the draft.

## How It Works

The app attaches to Hearthstone's Unity process and reads game state through memory. When three cards appear during a draft, MetaBloom detects them in under 100ms, sends them to AWS Lambda for scoring, builds a set of 10 structured analytical matrices (deck composition, mana curve, synergies, coverage gaps, archetype coherence), and sends everything to Claude for a recommendation. The response renders as a formatted overlay on top of the game window.

```
Hearthstone Process
    │ (Win32 ReadProcessMemory)
    ▼
MindVision Memory Reader
    │
    ▼
Card Detection Service ──► Event Bus
    │
    ▼
Draft Orchestrator
    ├── Cloud Score Engine (AWS Lambda)
    ├── Matrix Builder (10 matrices)
    └── Cloud Claude Service (AWS Lambda)
           │
           ▼
    Overlay renders on screen
```

Six overlay windows managed by a central WindowManager. Multi-monitor support, z-order management relative to the game window, percentage-based positioning so it works across resolutions. Overlays appear only during card selection. Not during hero picks, not in the lobby, not in the collection.

## What Was Hard

**Memory reading quirks.** Hearthstone has multiple arena modes (standard and underground). Toggling between them changes which parts of Unity's memory are the source of truth. Finding the right assets in the game's memory to reliably identify which mode the user is in took real iteration. Small quirks like that were constant.

**Reverse engineering competitor scoring.** I studied HSReplay, HearthArena, and Firestone's overlays. Figuring out how each one scored cards, through which lenses, and why certain cards got certain scores in certain contexts. That was an entire project on its own. Reverse engineering three proprietary scoring systems to build a base scoring foundation, then modifying it into MetaBloom's own variation.

**Scoping AI interaction.** Deciding how much control to give the user over how they interact with the AI. The tool needs to feel like an enhancement, not a general chatbot. Balancing that, giving enough interaction surface to be useful without over-engineering it into something it's not, was a constant design decision.

**The 10-matrix system.** Through trial and error I landed on 10 structured matrices that give Claude the right analytical context per pick. Things like deck coverage gaps, archetype coherence, mana efficiency, risk assessment. Which matrices get sent depends on the draft phase. Early picks get different context than late picks. The goal was giving the AI the right mindset to be actually helpful, not just verbose.

## Stack

C#, .NET 4.8, WPF, UnitySpy/MindVision, AWS Lambda, Claude API, Firebase Auth, Stripe, Squirrel.Windows, Serilog
