using System;
using System.Collections.Generic;
using System.Linq;
using HackF5.UnitySpy.HearthstoneLib;

namespace MetaBloom.AI.ArenaMonitor
{
    /// <summary>
    /// Example program demonstrating real-time Arena draft monitoring
    /// </summary>
    public class RealTimeExample
    {
        private RealTimeArenaMonitor monitor;
        private bool isRunning = true;

        public void Run()
        {
            Console.WriteLine("=== Real-Time Hearthstone Arena Draft Monitor ===");
            Console.WriteLine("This program monitors Arena draft in real-time using event notifications.");
            Console.WriteLine("Start an Arena draft in Hearthstone to see live updates.");
            Console.WriteLine("Press 'q' to quit, 's' to show current status.\n");

            try
            {
                // Initialize the monitor
                monitor = new RealTimeArenaMonitor();
                
                // Subscribe to events
                monitor.HeroOptionsChanged += OnHeroOptionsChanged;
                monitor.CardOptionsChanged += OnCardOptionsChanged;
                monitor.CardPicked += OnCardPicked;
                monitor.DeckChanged += OnDeckChanged;

                // Start monitoring
                monitor.StartMonitoring();

                // Handle user input
                while (isRunning)
                {
                    var key = Console.ReadKey(true);
                    switch (char.ToLower(key.KeyChar))
                    {
                        case 'q':
                            isRunning = false;
                            break;
                        case 's':
                            ShowCurrentStatus();
                            break;
                        case 'h':
                            ShowHelp();
                            break;
                    }
                }

                monitor.StopMonitoring();
                Console.WriteLine("\nMonitoring stopped.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine("Make sure Hearthstone is running and try again.");
            }

            Console.WriteLine("Press any key to exit...");
            Console.ReadKey();
        }

        private void OnHeroOptionsChanged(object sender, ArenaHeroOptionsEventArgs e)
        {
            Console.WriteLine($"\n[{DateTime.Now:HH:mm:ss}] === HERO CLASS OPTIONS DETECTED ===");
            for (int i = 0; i < e.HeroOptions.Count; i++)
            {
                Console.WriteLine($"  Option {i + 1}: {e.HeroOptions[i]}");
            }
            Console.WriteLine("Choose your hero class!\n");
        }

        private void OnCardOptionsChanged(object sender, ArenaCardOptionsEventArgs e)
        {
            Console.WriteLine($"\n[{DateTime.Now:HH:mm:ss}] === CARD DRAFT OPTIONS DETECTED ===");
            for (int i = 0; i < e.CardOptions.Count; i++)
            {
                var option = e.CardOptions[i];
                Console.WriteLine($"  Option {i + 1}: {option.CardId}");
                
                // Show package cards if this is a card bundle
                if (option.PackageCardIds != null && option.PackageCardIds.Count > 0)
                {
                    Console.WriteLine($"    Package: {string.Join(", ", option.PackageCardIds)}");
                }
            }
            Console.WriteLine("Make your pick!\n");
        }

        private void OnCardPicked(object sender, ArenaCardPickEventArgs e)
        {
            var pick = e.CardPick;
            Console.WriteLine($"\n[{DateTime.Now:HH:mm:ss}] === CARD PICKED ===");
            Console.WriteLine($"  Pick #{pick.PickNumber}: {pick.CardId}");
            Console.WriteLine($"  Hero: {pick.HeroCardId}");
            Console.WriteLine($"  Run ID: {pick.RunId}");
            
            if (pick.Options != null && pick.Options.Count > 0)
            {
                Console.WriteLine("  Available options were:");
                for (int i = 0; i < pick.Options.Count; i++)
                {
                    var marker = pick.Options[i].CardId == pick.CardId ? " ← PICKED" : "";
                    Console.WriteLine($"    {i + 1}. {pick.Options[i].CardId}{marker}");
                }
            }
            Console.WriteLine();
        }

        private void OnDeckChanged(object sender, ArenaDeckChangedEventArgs e)
        {
            Console.WriteLine($"\n[{DateTime.Now:HH:mm:ss}] === DECK UPDATED ===");
            Console.WriteLine($"  Cards in deck: {e.CardCount}/30");
            
            if (e.Deck != null && e.Deck.DeckList != null && e.Deck.DeckList.Count > 0)
            {
                // Group cards by ID and count
                var cardCounts = new Dictionary<string, int>();
                foreach (var cardId in e.Deck.DeckList)
                {
                    if (cardCounts.ContainsKey(cardId))
                        cardCounts[cardId]++;
                    else
                        cardCounts[cardId] = 1;
                }

                Console.WriteLine("  Recent additions:");
                // Show last few unique cards added (simple approach for .NET 4.5)
                var recentCards = cardCounts.Skip(Math.Max(0, cardCounts.Count - 3));
                foreach (var kvp in recentCards)
                {
                    Console.WriteLine($"    {kvp.Value}x {kvp.Key}");
                }
            }
            Console.WriteLine();
        }

        private void ShowCurrentStatus()
        {
            Console.WriteLine("\n=== CURRENT STATUS ===");
            
            try
            {
                if (!monitor.IsInDraftMode())
                {
                    Console.WriteLine("Not currently in Arena draft mode.");
                    Console.WriteLine("Start an Arena draft to see live updates.");
                    return;
                }

                var draftStep = monitor.GetDraftStep();
                Console.WriteLine($"Draft Step: {draftStep}");

                var arenaInfo = monitor.GetArenaInfo();
                if (arenaInfo != null)
                {
                    Console.WriteLine($"Wins: {arenaInfo.Wins}, Losses: {arenaInfo.Losses}");
                    Console.WriteLine($"Hero: {arenaInfo.HeroCardId ?? "Not selected"}");
                }

                var heroOptions = monitor.GetCurrentHeroOptions();
                if (heroOptions != null && heroOptions.Count > 0)
                {
                    Console.WriteLine("Current hero options:");
                    for (int i = 0; i < heroOptions.Count; i++)
                    {
                        Console.WriteLine($"  {i + 1}. {heroOptions[i]}");
                    }
                }

                var cardOptions = monitor.GetCurrentCardOptions();
                if (cardOptions != null && cardOptions.Count > 0)
                {
                    Console.WriteLine("Current card options:");
                    for (int i = 0; i < cardOptions.Count; i++)
                    {
                        Console.WriteLine($"  {i + 1}. {cardOptions[i].CardId}");
                    }
                }

                var deck = monitor.GetCurrentDeck();
                if (deck != null && deck.DeckList != null)
                {
                    Console.WriteLine($"Current deck size: {deck.DeckList.Count}/30");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error getting status: {ex.Message}");
            }
            
            Console.WriteLine("======================\n");
        }

        private void ShowHelp()
        {
            Console.WriteLine("\n=== HELP ===");
            Console.WriteLine("Commands:");
            Console.WriteLine("  q - Quit the program");
            Console.WriteLine("  s - Show current status");
            Console.WriteLine("  h - Show this help");
            Console.WriteLine("\nThis program automatically detects:");
            Console.WriteLine("  • Hero class options (3 choices at start)");
            Console.WriteLine("  • Card draft options (3 choices per pick)");
            Console.WriteLine("  • Card selections and deck building");
            Console.WriteLine("  • Real-time deck composition updates");
            Console.WriteLine("=============\n");
        }
    }
}
