using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 7: Analyzes legendary/epic/rare value propositions
    /// Provokes: "This legendary is worth the opportunity cost because..."
    /// </summary>
    public class RarityPowerMatrix : IMatrix
    {
        public string MatrixType => "rarity_power";
        public string Purpose => "Analyzes legendary/epic/rare value propositions";

        public RarityOffering RarityOffering { get; set; } = new RarityOffering();
        public Dictionary<string, RarityAnalysis> RarityAnalysis { get; set; } = new Dictionary<string, RarityAnalysis>();
        public OpportunityCost OpportunityCost { get; set; } = new OpportunityCost();
        public LegendaryTracking LegendaryTracking { get; set; } = new LegendaryTracking();
        public PowerLevelAssessment PowerLevelAssessment { get; set; } = new PowerLevelAssessment();

        public object GetData()
        {
            var rarityDict = new Dictionary<string, object>();
            foreach (var kvp in RarityAnalysis)
            {
                rarityDict[kvp.Key.Replace(" ", "_")] = new
                {
                    rarity = kvp.Value.Rarity,
                    power_level = kvp.Value.PowerLevel,
                    replaceability = kvp.Value.Replaceability,
                    unique_effect = kvp.Value.UniqueEffect,
                    build_around = kvp.Value.BuildAround,
                    immediate_impact = kvp.Value.ImmediateImpact,
                    value_threshold = kvp.Value.ValueThreshold,
                    standalone_rating = kvp.Value.StandaloneRating,
                    synergy_rating = kvp.Value.SynergyRating
                };
            }

            return new
            {
                rarity_offering = new
                {
                    contains_legendary = RarityOffering.ContainsLegendary,
                    contains_epic = RarityOffering.ContainsEpic,
                    legendary_count = RarityOffering.LegendaryCount,
                    epic_count = RarityOffering.EpicCount,
                    rare_count = RarityOffering.RareCount,
                    offering_quality = RarityOffering.OfferingQuality,
                    rarity_bonus_active = RarityOffering.RarityBonusActive
                },
                rarity_analysis = rarityDict,
                opportunity_cost = new
                {
                    legendary_picks_remaining = OpportunityCost.LegendaryPicksRemaining,
                    expected_legendary_offerings = OpportunityCost.ExpectedLegendaryOfferings,
                    current_legendary_quality = OpportunityCost.CurrentLegendaryQuality,
                    replacement_difficulty = OpportunityCost.ReplacementDifficulty,
                    power_vs_consistency = OpportunityCost.PowerVsConsistency,
                    risk_assessment = OpportunityCost.RiskAssessment,
                    recommendation = OpportunityCost.Recommendation
                },
                legendary_tracking = new
                {
                    legendaries_seen = LegendaryTracking.LegendariesSeen,
                    legendaries_picked = LegendaryTracking.LegendariesPicked,
                    legendary_groups_encountered = LegendaryTracking.LegendaryGroupsEncountered,
                    pick_numbers = LegendaryTracking.PickNumbers,
                    quality_trend = LegendaryTracking.QualityTrend,
                    package_detection = LegendaryTracking.PackageDetection
                },
                power_level_assessment = new
                {
                    highest_power_card = PowerLevelAssessment.HighestPowerCard,
                    highest_power_level = PowerLevelAssessment.HighestPowerLevel,
                    power_differential = PowerLevelAssessment.PowerDifferential,
                    game_impact_projection = PowerLevelAssessment.GameImpactProjection,
                    win_condition_potential = PowerLevelAssessment.WinConditionPotential,
                    tempo_vs_value = PowerLevelAssessment.TempoVsValue
                }
            };
        }
    }

    public class RarityOffering
    {
        public bool ContainsLegendary { get; set; } = false;
        public bool ContainsEpic { get; set; } = false;
        public int LegendaryCount { get; set; } = 0;
        public int EpicCount { get; set; } = 0;
        public int RareCount { get; set; } = 0;
        public string OfferingQuality { get; set; } = "STANDARD"; // PREMIUM, HIGH, STANDARD, WEAK
        public bool RarityBonusActive { get; set; } = false; // Arena rarity bonus for class cards
    }

    public class RarityAnalysis
    {
        public string Rarity { get; set; } = "common"; // legendary, epic, rare, common
        public double PowerLevel { get; set; } = 5.0; // 1-10 scale
        public string Replaceability { get; set; } = "HIGH"; // IRREPLACEABLE, LOW, MEDIUM, HIGH
        public bool UniqueEffect { get; set; } = false; // Does something no other card can do
        public bool BuildAround { get; set; } = false; // Requires deck to be built around it
        public string ImmediateImpact { get; set; } = "MEDIUM"; // LOW, MEDIUM, HIGH, EXTREME
        public string ValueThreshold { get; set; } = "MET"; // EXCEEDED, MET, BELOW, FAR_BELOW
        public double StandaloneRating { get; set; } = 5.0; // Power in isolation
        public double SynergyRating { get; set; } = 5.0; // Power with deck synergies
    }

    public class OpportunityCost
    {
        public int LegendaryPicksRemaining { get; set; } = 30; // Picks left in draft
        public double ExpectedLegendaryOfferings { get; set; } = 2.5; // Statistical expectation
        public string CurrentLegendaryQuality { get; set; } = "AVERAGE"; // EXCEPTIONAL, GOOD, AVERAGE, POOR
        public string ReplacementDifficulty { get; set; } = "MODERATE"; // IMPOSSIBLE, HARD, MODERATE, EASY
        public string PowerVsConsistency { get; set; } = "BALANCED"; // POWER_FOCUSED, BALANCED, CONSISTENCY_FOCUSED
        public string RiskAssessment { get; set; } = "ACCEPTABLE"; // LOW_RISK, ACCEPTABLE, HIGH_RISK, EXTREME_RISK
        public string Recommendation { get; set; } = "NEUTRAL"; // MUST_PICK, RECOMMENDED, NEUTRAL, AVOID
    }

    public class LegendaryTracking
    {
        public int LegendariesSeen { get; set; } = 0; // Total legendaries offered
        public int LegendariesPicked { get; set; } = 0; // Legendaries in deck
        public int LegendaryGroupsEncountered { get; set; } = 0; // Number of legendary offerings
        public List<int> PickNumbers { get; set; } = new List<int>(); // Which picks had legendaries
        public string QualityTrend { get; set; } = "STABLE"; // IMPROVING, STABLE, DECLINING
        public string PackageDetection { get; set; } = "NONE"; // Detected legendary packages/themes
    }

    public class PowerLevelAssessment
    {
        public string HighestPowerCard { get; set; } = ""; // Name of most powerful option
        public double HighestPowerLevel { get; set; } = 0.0; // Its power rating
        public double PowerDifferential { get; set; } = 0.0; // Gap between best and worst
        public string GameImpactProjection { get; set; } = "MODERATE"; // How much it affects games
        public string WinConditionPotential { get; set; } = "SUPPORT"; // WIN_CONDITION, ENABLER, SUPPORT
        public string TempoVsValue { get; set; } = "BALANCED"; // TEMPO, BALANCED, VALUE, GREED
    }
}