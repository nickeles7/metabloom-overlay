using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    public interface IHearthstoneLogReader
    {
        string GetCurrentHeroClass();
        string GetLatestDraftHero();
    }

    public class HearthstoneLogReader : IHearthstoneLogReader
    {
        private readonly ILogger<HearthstoneLogReader> _logger;
        private readonly string _hearthstoneLogsPath = @"C:\Program Files (x86)\Hearthstone\Logs";
        private static readonly Regex HeroCardRegex = new Regex(@"Hero Card = (HERO_\d+[a-z]?)", RegexOptions.Compiled);
        private static readonly Regex ClientChooseHeroRegex = new Regex(@"Client chooses: .* \((HERO_\d+[a-z]?)\)", RegexOptions.Compiled);

        public HearthstoneLogReader(ILogger<HearthstoneLogReader> logger)
        {
            _logger = logger;
        }

        public string GetCurrentHeroClass()
        {
            try
            {
                var latestLogDir = GetLatestLogDirectory();
                if (latestLogDir == null)
                {
                    _logger.LogWarning("No Hearthstone log directory found");
                    return "";
                }

                var arenaLogPath = Path.Combine(latestLogDir, "Arena.log");
                if (!File.Exists(arenaLogPath))
                {
                    _logger.LogWarning($"Arena.log not found in {latestLogDir}");
                    return "";
                }

                // Read the file from the end to find the most recent hero
                var lines = File.ReadAllLines(arenaLogPath);
                
                // Look for the most recent hero card entry
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    var line = lines[i];
                    
                    // Check for "Hero Card = HERO_XX" pattern
                    var heroMatch = HeroCardRegex.Match(line);
                    if (heroMatch.Success)
                    {
                        var heroCard = heroMatch.Groups[1].Value;
                        var heroClass = GetHeroClassFromCardId(heroCard);
                        _logger.LogInformation($"Found hero class from log: {heroClass} (card: {heroCard})");
                        return heroClass;
                    }
                    
                    // Also check for "Client chooses: Malfurion Stormrage (HERO_06)" pattern
                    var clientChooseMatch = ClientChooseHeroRegex.Match(line);
                    if (clientChooseMatch.Success)
                    {
                        var heroCard = clientChooseMatch.Groups[1].Value;
                        var heroClass = GetHeroClassFromCardId(heroCard);
                        _logger.LogInformation($"Found hero class from client choice: {heroClass} (card: {heroCard})");
                        return heroClass;
                    }
                }
                
                _logger.LogWarning("No hero class found in Arena.log");
                return "";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reading Hearthstone logs");
                return "";
            }
        }

        public string GetLatestDraftHero()
        {
            // This is an alias for GetCurrentHeroClass
            return GetCurrentHeroClass();
        }

        private string GetLatestLogDirectory()
        {
            try
            {
                if (!Directory.Exists(_hearthstoneLogsPath))
                {
                    _logger.LogWarning($"Hearthstone logs directory not found: {_hearthstoneLogsPath}");
                    return null;
                }

                // Get all directories that match the Hearthstone log pattern
                var logDirs = Directory.GetDirectories(_hearthstoneLogsPath, "Hearthstone_*")
                    .OrderByDescending(d => Directory.GetCreationTime(d))
                    .FirstOrDefault();

                if (logDirs != null)
                {
                    _logger.LogInformation($"Using log directory: {logDirs}");
                }

                return logDirs;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error finding latest log directory");
                return null;
            }
        }

        private string GetHeroClassFromCardId(string heroCardId)
        {
            // Map hero card IDs to class names
            var heroMap = new Dictionary<string, string>
            {
                { "HERO_01", "WARRIOR" },
                { "HERO_01a", "WARRIOR" },
                { "HERO_02", "SHAMAN" },
                { "HERO_03", "ROGUE" },
                { "HERO_04", "PALADIN" },
                { "HERO_05", "HUNTER" },
                { "HERO_05a", "HUNTER" },
                { "HERO_06", "DRUID" },
                { "HERO_07", "WARLOCK" },
                { "HERO_08", "MAGE" },
                { "HERO_08a", "MAGE" },
                { "HERO_09", "PRIEST" },
                { "HERO_10", "DEMON_HUNTER" },
                { "HERO_10a", "DEMON_HUNTER" },
                { "HERO_11", "DEATH_KNIGHT" }
            };

            return heroMap.TryGetValue(heroCardId, out var heroClass) ? heroClass : "";
        }
    }
}