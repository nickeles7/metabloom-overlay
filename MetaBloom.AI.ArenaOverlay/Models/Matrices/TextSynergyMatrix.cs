using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 8: Analyzes card text interactions and keyword synergies
    /// Provokes: "The battlecry/deathrattle synergizes with..."
    /// </summary>
    public class TextSynergyMatrix : IMatrix
    {
        public string MatrixType => "text_synergy";
        public string Purpose => "Analyzes card text interactions";

        public KeywordAnalysis KeywordAnalysis { get; set; } = new KeywordAnalysis();
        public Dictionary<string, SynergyConnections> SynergyConnections { get; set; } = new Dictionary<string, SynergyConnections>();
        public Dictionary<string, TextComplexity> TextComplexityAnalysis { get; set; } = new Dictionary<string, TextComplexity>();
        public ComboIdentification ComboIdentification { get; set; } = new ComboIdentification();
        public MechanicalThemes MechanicalThemes { get; set; } = new MechanicalThemes();

        public object GetData()
        {
            var synergyDict = new Dictionary<string, object>();
            foreach (var kvp in SynergyConnections)
            {
                synergyDict[kvp.Key.Replace(" ", "_")] = new
                {
                    synergizes_with = kvp.Value.SynergizesWith,
                    anti_synergy = kvp.Value.AntiSynergy,
                    net_synergy = kvp.Value.NetSynergy,
                    combo_pieces = kvp.Value.ComboPieces,
                    synergy_type = kvp.Value.SynergyType,
                    power_level = kvp.Value.PowerLevel
                };
            }

            var complexityDict = new Dictionary<string, object>();
            foreach (var kvp in TextComplexityAnalysis)
            {
                complexityDict[kvp.Key.Replace(" ", "_")] = new
                {
                    complexity = kvp.Value.Complexity,
                    conditions_required = kvp.Value.ConditionsRequired,
                    setup_difficulty = kvp.Value.SetupDifficulty,
                    reliability_score = kvp.Value.ReliabilityScore,
                    payoff_rating = kvp.Value.PayoffRating
                };
            }

            return new
            {
                keyword_analysis = new
                {
                    deck_keywords = KeywordAnalysis.DeckKeywords,
                    choice_keywords = KeywordAnalysis.ChoiceKeywords,
                    keyword_density = KeywordAnalysis.KeywordDensity,
                    dominant_mechanics = KeywordAnalysis.DominantMechanics,
                    missing_enablers = KeywordAnalysis.MissingEnablers,
                    keyword_chains = KeywordAnalysis.KeywordChains
                },
                synergy_connections = synergyDict,
                text_complexity = complexityDict,
                combo_identification = new
                {
                    existing_combos = ComboIdentification.ExistingCombos,
                    potential_combos = ComboIdentification.PotentialCombos,
                    combo_density = ComboIdentification.ComboDensity,
                    combo_reliability = ComboIdentification.ComboReliability,
                    missing_pieces = ComboIdentification.MissingPieces
                },
                mechanical_themes = new
                {
                    primary_theme = MechanicalThemes.PrimaryTheme,
                    secondary_theme = MechanicalThemes.SecondaryTheme,
                    theme_coherence = MechanicalThemes.ThemeCoherence,
                    cards_supporting_primary = MechanicalThemes.CardsSupportingPrimary,
                    cards_supporting_secondary = MechanicalThemes.CardsSupportingSecondary,
                    theme_gaps = MechanicalThemes.ThemeGaps
                }
            };
        }
    }

    public class KeywordAnalysis
    {
        // Keywords currently in deck
        public Dictionary<string, int> DeckKeywords { get; set; } = new Dictionary<string, int>();
        
        // Keywords on card choices
        public Dictionary<string, List<string>> ChoiceKeywords { get; set; } = new Dictionary<string, List<string>>();
        
        // Density metrics
        public Dictionary<string, double> KeywordDensity { get; set; } = new Dictionary<string, double>();
        
        // Dominant mechanical themes
        public List<string> DominantMechanics { get; set; } = new List<string>();
        
        // Keywords that need enablers we're missing
        public List<string> MissingEnablers { get; set; } = new List<string>();
        
        // Keyword interaction chains (e.g., Battlecry -> Bounce -> Battlecry)
        public List<KeywordChain> KeywordChains { get; set; } = new List<KeywordChain>();
    }

    public class KeywordChain
    {
        public List<string> Chain { get; set; } = new List<string>();
        public double Strength { get; set; } = 0.0;
        public string Description { get; set; } = "";
    }

    public class SynergyConnections
    {
        public List<string> SynergizesWith { get; set; } = new List<string>();
        public List<string> AntiSynergy { get; set; } = new List<string>();
        public double NetSynergy { get; set; } = 0.0; // -1 to +1 scale
        public List<string> ComboPieces { get; set; } = new List<string>();
        public string SynergyType { get; set; } = "NONE"; // TRIBAL, KEYWORD, MECHANICAL, COMBO
        public string PowerLevel { get; set; } = "MEDIUM"; // LOW, MEDIUM, HIGH, EXTREME
    }

    public class TextComplexity
    {
        public string Complexity { get; set; } = "simple"; // simple, conditional, complex, convoluted
        public List<string> ConditionsRequired { get; set; } = new List<string>();
        public string SetupDifficulty { get; set; } = "EASY"; // EASY, MODERATE, HARD, EXTREME
        public double ReliabilityScore { get; set; } = 0.5; // 0-1, how often effect triggers
        public string PayoffRating { get; set; } = "MEDIUM"; // LOW, MEDIUM, HIGH, EXTREME
    }

    public class ComboIdentification
    {
        // Combos already in deck
        public List<IdentifiedCombo> ExistingCombos { get; set; } = new List<IdentifiedCombo>();
        
        // Combos that card choices would enable
        public List<IdentifiedCombo> PotentialCombos { get; set; } = new List<IdentifiedCombo>();
        
        // How many cards participate in combos
        public double ComboDensity { get; set; } = 0.0; // 0-1 scale
        
        // How reliable are the combos
        public string ComboReliability { get; set; } = "MODERATE"; // LOW, MODERATE, HIGH
        
        // Key pieces we're missing for powerful combos
        public List<string> MissingPieces { get; set; } = new List<string>();
    }

    public class IdentifiedCombo
    {
        public string Name { get; set; } = "";
        public List<string> Cards { get; set; } = new List<string>();
        public string Type { get; set; } = ""; // TWO_CARD, MULTI_CARD, ENGINE, INFINITE
        public double PowerLevel { get; set; } = 0.0; // 0-10 scale
        public double Consistency { get; set; } = 0.0; // 0-1 scale
        public string Description { get; set; } = "";
    }

    public class MechanicalThemes
    {
        public string PrimaryTheme { get; set; } = "none"; // battlecry, deathrattle, spell_damage, etc.
        public string SecondaryTheme { get; set; } = "none";
        public double ThemeCoherence { get; set; } = 0.0; // 0-1 scale
        public int CardsSupportingPrimary { get; set; } = 0;
        public int CardsSupportingSecondary { get; set; } = 0;
        public List<string> ThemeGaps { get; set; } = new List<string>(); // What's missing for theme
    }
}