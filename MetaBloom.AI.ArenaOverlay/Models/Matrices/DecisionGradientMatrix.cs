using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 1: Forces comparative evaluation between choices
    /// </summary>
    public class DecisionGradientMatrix : IMatrix
    {
        public string MatrixType => "decision_gradient";
        public string Purpose => "Forces comparative evaluation between choices";

        public List<string> Cards { get; set; } = new List<string>();
        public ScoreGradient Scores { get; set; } = new ScoreGradient();
        public TypeDistribution TypeDistribution { get; set; } = new TypeDistribution();
        public ManaCurveImpact CurveImpact { get; set; } = new ManaCurveImpact();

        public object GetData()
        {
            return new
            {
                cards = Cards,
                scores = new
                {
                    raw = Scores.Raw,
                    contextual = Scores.Contextual,
                    marginal = Scores.Marginal
                },
                type_distribution = new
                {
                    current_deck = TypeDistribution.CurrentDeck,
                    choice_impact = TypeDistribution.ChoiceImpacts
                },
                cost_curve_impact = new
                {
                    mana_slot = CurveImpact.ManaSlots,
                    current_density = CurveImpact.CurrentDensity,
                    threshold_status = CurveImpact.ThresholdStatus,
                    marginal_value = CurveImpact.MarginalValue
                }
            };
        }
    }

    public class ScoreGradient
    {
        public List<double> Raw { get; set; } = new List<double>();
        public List<double> Contextual { get; set; } = new List<double>();
        public List<string> Marginal { get; set; } = new List<string>(); // HIGH, MEDIUM, LOW
    }

    public class TypeDistribution
    {
        public Dictionary<string, int> CurrentDeck { get; set; } = new Dictionary<string, int>
        {
            ["minion"] = 0,
            ["spell"] = 0,
            ["weapon"] = 0
        };
        
        public List<TypeImpact> ChoiceImpacts { get; set; } = new List<TypeImpact>();
    }

    public class TypeImpact
    {
        public string Adds { get; set; } // minion, spell, weapon
        public double RatioChange { get; set; }
    }

    public class ManaCurveImpact
    {
        public List<int> ManaSlots { get; set; } = new List<int>();
        public List<int> CurrentDensity { get; set; } = new List<int>();
        public List<string> ThresholdStatus { get; set; } = new List<string>(); // EXCESS, LACKING, ADEQUATE
        public List<string> MarginalValue { get; set; } = new List<string>(); // CRITICAL, NEGATIVE, NEUTRAL
    }
}