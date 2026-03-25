using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HackF5.UnitySpy.HearthstoneLib;

namespace MetaBloom.AI.ArenaMonitor
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Hearthstone Arena Draft Spy ===");
            Console.WriteLine("Choose monitoring mode:");
            Console.WriteLine("1. Basic polling example");
            Console.WriteLine("2. Real-time event-based monitoring (recommended)");
            Console.WriteLine("3. Arena monitoring with card name translation (NEW!)");
            Console.WriteLine("4. Show available methods");
            Console.WriteLine("5. Test basic functionality");
            Console.WriteLine("6. Test card translation only");
            Console.Write("\nEnter choice (1-6): ");

            var choice = Console.ReadKey().KeyChar;
            Console.WriteLine("\n");

            switch (choice)
            {
                case '1':
                    RunBasicExample();
                    break;
                case '2':
                    RunRealTimeExample();
                    break;
                case '3':
                    RunTranslatedExample();
                    break;
                case '4':
                    ShowAvailableMethods();
                    break;
                case '5':
                    TestBasicFunctionality.RunBasicTest();
                    break;
                case '6':
                    TestCardTranslation();
                    break;
                default:
                    Console.WriteLine("Invalid choice. Running real-time example...");
                    RunRealTimeExample();
                    break;
            }
        }

        static void RunRealTimeExample()
        {
            var example = new RealTimeExample();
            example.Run();
        }

        static void RunTranslatedExample()
        {
            try
            {
                TranslatedArenaExample.RunAsync().Wait();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error running translated example: {ex.Message}");
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
            }
        }

        static void TestCardTranslation()
        {
            try
            {
                TranslatedArenaExample.TestCardTranslationAsync().Wait();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error testing card translation: {ex.Message}");
            }
            Console.WriteLine("Press any key to exit...");
            Console.ReadKey();
        }

        static void RunBasicExample()
        {
            var basicExample = new BasicArenaExample();
            basicExample.Run();
        }

        static void ShowAvailableMethods()
        {
            Console.WriteLine("=== Available Arena Draft Methods ===");
            Console.WriteLine("Hero Selection:");
            Console.WriteLine("  • GetArenaHeroOptions() - Returns List<string> of 3 hero class options");
            Console.WriteLine();
            Console.WriteLine("Card Drafting:");
            Console.WriteLine("  • GetArenaCardOptions() - Returns List<ArenaCardOption> of 3 card choices");
            Console.WriteLine("  • GetArenaLatestCardPick() - Returns ArenaCardPick with pick details");
            Console.WriteLine("  • GetArenaCurrentDraftSlot() - Returns current draft position");
            Console.WriteLine();
            Console.WriteLine("Deck Tracking:");
            Console.WriteLine("  • GetArenaDeck() - Returns IDeck with current deck composition");
            Console.WriteLine("  • GetNumberOfCardsInArenaDraftDeck() - Returns (count, heroId)");
            Console.WriteLine();
            Console.WriteLine("Draft State:");
            Console.WriteLine("  • GetArenaDraftStep() - Returns DraftSlotType (HERO/CARD)");
            Console.WriteLine("  • GetArenaDraftMode() - Returns DraftMode (DRAFTING/REDRAFTING)");
            Console.WriteLine("  • GetArenaClientState() - Returns ArenaClientStateType");
            Console.WriteLine("  • IsArenaDraftScreenHidden() - Returns bool");
            Console.WriteLine();
            Console.WriteLine("Arena Info:");
            Console.WriteLine("  • GetArenaInfo() - Returns IArenaInfo with wins/losses/rewards");
            Console.WriteLine("  • GetArenaGameMode() - Returns GameType (ARENA/UNDERGROUND_ARENA)");
            Console.WriteLine();
            Console.WriteLine("Real-time Monitoring:");
            Console.WriteLine("  • ListenForChanges() - Efficient event-based monitoring");
            Console.WriteLine("  • GetMemoryChanges() - Manual memory update checking");
            Console.WriteLine("=====================================");

            Console.WriteLine("\nPress any key to exit...");
            Console.ReadKey();
        }

    }

    // Basic polling example class
    public class BasicArenaExample
    {
        private static MindVision mindVision;
        private static bool isRunning = true;

        public void Run()
        {
            Console.WriteLine("=== Basic Arena Draft Monitoring ===");
            Console.WriteLine("This example uses simple polling to check Arena draft data.");
            Console.WriteLine("Make sure Hearthstone is running and you're in Arena draft mode.");
            Console.WriteLine("Press 'q' to quit.\n");

            try
            {
                // Initialize MindVision to connect to Hearthstone process
                mindVision = new MindVision();
                Console.WriteLine("Successfully connected to Hearthstone!\n");

                // Start monitoring in a separate thread
                var monitoringThread = new Thread(MonitorArenaDraft);
                monitoringThread.Start();

                // Wait for user input to quit
                while (isRunning)
                {
                    var key = Console.ReadKey(true);
                    if (key.KeyChar == 'q' || key.KeyChar == 'Q')
                    {
                        isRunning = false;
                        Console.WriteLine("\nShutting down...");
                    }
                }

                monitoringThread.Join();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine("Make sure Hearthstone is running and try again.");
            }

            Console.WriteLine("Press any key to exit...");
            Console.ReadKey();
        }



        static void MonitorArenaDraft()
        {
            List<string> lastHeroOptions = null;
            List<ArenaCardOption> lastCardOptions = null;
            IDeck lastDeck = null;
            int lastDeckSize = 0;

            while (isRunning)
            {
                try
                {
                    // Check if we're in Arena draft mode
                    var sceneMode = mindVision.GetSceneMode();
                    if (sceneMode != SceneModeEnum.DRAFT)
                    {
                        Thread.Sleep(1000);
                        continue;
                    }

                    // Check Arena draft state
                    var draftStep = mindVision.GetArenaDraftStep();
                    var clientState = mindVision.GetArenaClientState();
                    
                    Console.WriteLine($"[DRAFT STATE] Step: {draftStep}, Client State: {clientState}");

                    // 1. READ HERO CLASS OPTIONS
                    var heroOptions = mindVision.GetArenaHeroOptions();
                    if (heroOptions != null && heroOptions.Count > 0 && !AreEqual(lastHeroOptions, heroOptions))
                    {
                        Console.WriteLine("\n=== HERO CLASS OPTIONS ===");
                        for (int i = 0; i < heroOptions.Count; i++)
                        {
                            Console.WriteLine($"Option {i + 1}: {heroOptions[i]}");
                        }
                        Console.WriteLine("===========================\n");
                        lastHeroOptions = heroOptions;
                    }

                    // 2. READ CARD DRAFT OPTIONS
                    var cardOptions = mindVision.GetArenaCardOptions();
                    if (cardOptions != null && cardOptions.Count > 0 && !AreEqual(lastCardOptions, cardOptions))
                    {
                        Console.WriteLine("\n=== CARD DRAFT OPTIONS ===");
                        for (int i = 0; i < cardOptions.Count; i++)
                        {
                            var option = cardOptions[i];
                            Console.WriteLine($"Option {i + 1}: {option.CardId}");
                            
                            // Show package cards if any (for card bundles)
                            if (option.PackageCardIds != null && option.PackageCardIds.Count > 0)
                            {
                                Console.WriteLine($"  Package Cards: {string.Join(", ", option.PackageCardIds)}");
                            }
                        }
                        Console.WriteLine("===========================\n");
                        lastCardOptions = cardOptions;
                    }

                    // 3. READ CURRENT DECK COMPOSITION
                    var currentDeck = mindVision.GetArenaDeck();
                    if (currentDeck != null)
                    {
                        var deckInfo = mindVision.GetNumberOfCardsInArenaDraftDeck();
                        int currentDeckSize = deckInfo?.Item1 ?? 0;
                        
                        // Only show deck updates when size changes
                        if (currentDeckSize != lastDeckSize)
                        {
                            Console.WriteLine("\n=== CURRENT ARENA DECK ===");
                            Console.WriteLine($"Cards in deck: {currentDeckSize}/30");
                            Console.WriteLine($"Hero: {deckInfo?.Item2 ?? "Unknown"}");
                            
                            if (currentDeck.DeckList != null && currentDeck.DeckList.Count > 0)
                            {
                                Console.WriteLine("Deck composition:");
                                var cardCounts = new Dictionary<string, int>();

                                foreach (var cardId in currentDeck.DeckList)
                                {
                                    if (cardCounts.ContainsKey(cardId))
                                        cardCounts[cardId]++;
                                    else
                                        cardCounts[cardId] = 1;
                                }
                                
                                foreach (var kvp in cardCounts.OrderBy(x => x.Key))
                                {
                                    Console.WriteLine($"  {kvp.Value}x {kvp.Key}");
                                }
                            }
                            Console.WriteLine("===========================\n");
                            lastDeckSize = currentDeckSize;
                        }
                    }

                    // Show latest card pick if available
                    var latestPick = mindVision.GetArenaLatestCardPick();
                    if (latestPick != null)
                    {
                        Console.WriteLine($"[LATEST PICK] Pick #{latestPick.PickNumber}: {latestPick.CardId}");
                    }

                    // Check if draft screen is hidden
                    var isHidden = mindVision.IsArenaDraftScreenHidden();
                    if (isHidden)
                    {
                        Console.WriteLine("[INFO] Draft screen is currently hidden");
                    }

                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ERROR] {ex.Message}");
                }

                Thread.Sleep(500); // Check every 500ms
            }
        }

        // Helper method to compare lists
        static bool AreEqual<T>(List<T> list1, List<T> list2)
        {
            if (list1 == null && list2 == null) return true;
            if (list1 == null || list2 == null) return false;
            if (list1.Count != list2.Count) return false;
            
            for (int i = 0; i < list1.Count; i++)
            {
                if (!list1[i].Equals(list2[i])) return false;
            }
            return true;
        }
    }
}
