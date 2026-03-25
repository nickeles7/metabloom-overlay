using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HackF5.UnitySpy.HearthstoneLib;
using HackF5.UnitySpy.HearthstoneLib.Detail.CardTranslation;

namespace MetaBloom.AI.ArenaMonitor
{
    /// <summary>
    /// Example demonstrating arena draft monitoring with card name translation
    /// This shows how to convert card IDs like "BT_717" to user-friendly names like "Flamewreathed Faceless"
    /// </summary>
    public class TranslatedArenaExample
    {
        private static HSCardTranslator cardTranslator;
        private static List<ArenaCardOption> lastCardOptions;
        private static List<string> lastHeroOptions;

        public static async Task RunAsync()
        {
            Console.WriteLine("=== Arena Draft Monitor with Card Translation ===");
            Console.WriteLine("This example shows card names instead of raw IDs like BT_717, EDR_494");
            Console.WriteLine();

            // Initialize the card translator
            Console.WriteLine("Initializing card database...");
            cardTranslator = new HSCardTranslator("enUS"); // You can change locale to other languages
            
            try
            {
                await cardTranslator.InitializeAsync();
                Console.WriteLine("✓ Card database loaded successfully!");
                Console.WriteLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Failed to load card database: {ex.Message}");
                Console.WriteLine("Continuing with raw card IDs...");
                Console.WriteLine();
            }

            // Test the translator with some example cards
            if (cardTranslator.IsInitialized)
            {
                Console.WriteLine("=== Testing Card Translation ===");
                var testCards = new[] { "BT_717", "EDR_494", "CS2_235" };
                foreach (var cardId in testCards)
                {
                    var cardInfo = cardTranslator.Lookup(cardId);
                    if (cardInfo != null)
                    {
                        Console.WriteLine($"{cardId} → {cardInfo}");
                    }
                    else
                    {
                        Console.WriteLine($"{cardId} → Not found");
                    }
                }
                Console.WriteLine();
            }

            var mindVision = new MindVision();
            Console.WriteLine("Monitoring arena draft... Press Ctrl+C to exit");
            Console.WriteLine();

            while (true)
            {
                try
                {
                    // 1. CHECK FOR HERO OPTIONS
                    var heroOptions = mindVision.GetArenaHeroOptions();
                    if (heroOptions != null && heroOptions.Count > 0 && !AreEqual(lastHeroOptions, heroOptions))
                    {
                        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] === HERO CLASS OPTIONS ===");
                        for (int i = 0; i < heroOptions.Count; i++)
                        {
                            Console.WriteLine($"  Option {i + 1}: {heroOptions[i]}");
                        }
                        Console.WriteLine("Choose your hero class!");
                        Console.WriteLine();
                        lastHeroOptions = heroOptions;
                    }

                    // 2. CHECK FOR CARD DRAFT OPTIONS WITH TRANSLATION
                    var cardOptions = mindVision.GetArenaCardOptions();
                    if (cardOptions != null && cardOptions.Count > 0 && !AreEqual(lastCardOptions, cardOptions))
                    {
                        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] === CARD DRAFT OPTIONS ===");
                        
                        if (cardTranslator.IsInitialized)
                        {
                            // Show translated card names
                            var translatedOptions = cardTranslator.TranslateCardOptions(cardOptions);
                            for (int i = 0; i < translatedOptions.Count; i++)
                            {
                                var option = translatedOptions[i];
                                Console.WriteLine($"  Option {i + 1}: {option}");
                                
                                // Show raw ID for reference
                                Console.WriteLine($"    Raw ID: {option.OriginalOption.CardId}");
                            }
                        }
                        else
                        {
                            // Fallback to raw IDs if translation failed
                            for (int i = 0; i < cardOptions.Count; i++)
                            {
                                var option = cardOptions[i];
                                Console.WriteLine($"  Option {i + 1}: {option.CardId}");
                                
                                if (option.PackageCardIds != null && option.PackageCardIds.Count > 0)
                                {
                                    Console.WriteLine($"    Package: {string.Join(", ", option.PackageCardIds)}");
                                }
                            }
                        }
                        
                        Console.WriteLine("Make your pick!");
                        Console.WriteLine();
                        lastCardOptions = cardOptions;
                    }

                    // 3. CHECK FOR CARD PICKS
                    var latestPick = mindVision.GetArenaLatestCardPick();
                    if (latestPick != null)
                    {
                        var cardName = cardTranslator?.GetCardName(latestPick.CardId) ?? latestPick.CardId;
                        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ✓ Picked: {cardName} (Pick #{latestPick.PickNumber})");
                    }

                    // 4. CHECK CURRENT DECK SIZE
                    var deckInfo = mindVision.GetNumberOfCardsInArenaDraftDeck();
                    if (deckInfo != null)
                    {
                        var cardCount = deckInfo.Item1;
                        var heroCardId = deckInfo.Item2;
                        
                        if (cardCount > 0)
                        {
                            Console.Title = $"Arena Draft - {cardCount}/30 cards";
                        }
                    }

                    Thread.Sleep(500); // Check every 500ms
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error: {ex.Message}");
                    Thread.Sleep(1000);
                }
            }
        }

        private static bool AreEqual<T>(List<T> list1, List<T> list2)
        {
            if (list1 == null && list2 == null) return true;
            if (list1 == null || list2 == null) return false;
            if (list1.Count != list2.Count) return false;

            for (int i = 0; i < list1.Count; i++)
            {
                if (!list1[i].Equals(list2[i]))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Simple method to test card translation without arena monitoring
        /// </summary>
        public static async Task TestCardTranslationAsync()
        {
            Console.WriteLine("=== Testing Card Translation ===");
            
            var translator = new HSCardTranslator();
            await translator.InitializeAsync();
            
            var testCardIds = new[] 
            { 
                "BT_717",    // Example card
                "EDR_494",   // Example card  
                "CS2_235",   // Example card
                "INVALID_ID" // Test invalid ID
            };

            foreach (var cardId in testCardIds)
            {
                var cardInfo = translator.Lookup(cardId);
                if (cardInfo != null)
                {
                    Console.WriteLine($"{cardId}:");
                    Console.WriteLine($"  Name: {cardInfo.Name}");
                    Console.WriteLine($"  Cost: {cardInfo.Cost ?? 0} mana");
                    Console.WriteLine($"  Type: {cardInfo.Type ?? "Unknown"}");
                    Console.WriteLine($"  Class: {cardInfo.CardClass ?? "Neutral"}");
                    if (cardInfo.Attack.HasValue || cardInfo.Health.HasValue)
                    {
                        Console.WriteLine($"  Stats: {cardInfo.Attack ?? 0}/{cardInfo.Health ?? 0}");
                    }
                    Console.WriteLine();
                }
                else
                {
                    Console.WriteLine($"{cardId}: Not found");
                    Console.WriteLine();
                }
            }
        }
    }
}
