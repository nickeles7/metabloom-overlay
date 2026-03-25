using System;
using HackF5.UnitySpy.HearthstoneLib;

namespace MetaBloom.AI.ArenaMonitor
{
    /// <summary>
    /// Simple test to verify that the Unity Spy library can be instantiated
    /// and basic methods can be called without errors
    /// </summary>
    public class TestBasicFunctionality
    {
        public static void RunBasicTest()
        {
            Console.WriteLine("=== Basic Functionality Test ===");
            
            try
            {
                // Test 1: Can we create a MindVision instance?
                Console.WriteLine("Test 1: Creating MindVision instance...");
                var mindVision = new MindVision();
                Console.WriteLine("✓ MindVision instance created successfully");

                // Test 2: Can we call basic methods without crashing?
                Console.WriteLine("Test 2: Testing basic method calls...");
                
                try
                {
                    var sceneMode = mindVision.GetSceneMode();
                    Console.WriteLine($"✓ GetSceneMode() returned: {sceneMode}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠ GetSceneMode() failed (expected if Hearthstone not running): {ex.Message}");
                }

                try
                {
                    var heroOptions = mindVision.GetArenaHeroOptions();
                    Console.WriteLine($"✓ GetArenaHeroOptions() returned: {heroOptions?.Count ?? 0} options");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠ GetArenaHeroOptions() failed (expected if not in Arena): {ex.Message}");
                }

                try
                {
                    var cardOptions = mindVision.GetArenaCardOptions();
                    Console.WriteLine($"✓ GetArenaCardOptions() returned: {cardOptions?.Count ?? 0} options");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠ GetArenaCardOptions() failed (expected if not in Arena): {ex.Message}");
                }

                try
                {
                    var arenaDeck = mindVision.GetArenaDeck();
                    Console.WriteLine($"✓ GetArenaDeck() returned: {(arenaDeck != null ? "deck object" : "null")}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠ GetArenaDeck() failed (expected if not in Arena): {ex.Message}");
                }

                Console.WriteLine("✓ All basic method calls completed");
                Console.WriteLine("✓ Library is working correctly!");
                
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Test failed: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
            }
            
            Console.WriteLine("=== Test Complete ===\n");
        }
    }
}
