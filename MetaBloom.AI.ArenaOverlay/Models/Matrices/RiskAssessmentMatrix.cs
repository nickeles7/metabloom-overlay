using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 9: Evaluates variance and consistency
    /// Provokes: "The risk is acceptable because..."
    /// </summary>
    public class RiskAssessmentMatrix : IMatrix
    {
        public string MatrixType => "risk_assessment";
        public string Purpose => "Evaluates variance and consistency";

        public DeckConsistency DeckConsistency { get; set; } = new DeckConsistency();
        public Dictionary<string, ChoiceRiskProfile> ChoiceRiskProfiles { get; set; } = new Dictionary<string, ChoiceRiskProfile>();
        public FailureModes FailureModes { get; set; } = new FailureModes();

        public object GetData()
        {
            var profiles = new Dictionary<string, object>();
            foreach (var kvp in ChoiceRiskProfiles)
            {
                profiles[kvp.Key.Replace(" ", "_")] = new
                {
                    risk_type = kvp.Value.RiskType,
                    risk_level = kvp.Value.RiskLevel,
                    mitigation = kvp.Value.Mitigation,
                    acceptable = kvp.Value.Acceptable,
                    consistency_impact = kvp.Value.ConsistencyImpact,
                    highroll_potential = kvp.Value.HighrollPotential
                };
            }

            return new
            {
                deck_consistency = new
                {
                    current_variance = DeckConsistency.CurrentVariance,
                    target_variance = DeckConsistency.TargetVariance,
                    status = DeckConsistency.Status,
                    reliability_score = DeckConsistency.ReliabilityScore,
                    draw_dependency = DeckConsistency.DrawDependency
                },
                choice_risk_profile = profiles,
                failure_modes = new
                {
                    worst_case_scenario = FailureModes.WorstCaseScenario,
                    probability = FailureModes.Probability,
                    recovery_possible = FailureModes.RecoveryPossible,
                    critical_weaknesses = FailureModes.CriticalWeaknesses,
                    mitigation_available = FailureModes.MitigationAvailable
                }
            };
        }
    }

    public class DeckConsistency
    {
        public double CurrentVariance { get; set; } = 0.5; // 0-1 scale, lower is better
        public double TargetVariance { get; set; } = 0.35; // Ideal target
        public string Status { get; set; } = "UNKNOWN"; // CONSISTENT, BALANCED, VOLATILE, TOO_VOLATILE
        public double ReliabilityScore { get; set; } = 0.5; // 0-1, higher = more reliable
        public string DrawDependency { get; set; } = "MODERATE"; // LOW, MODERATE, HIGH, CRITICAL
    }

    public class ChoiceRiskProfile
    {
        public string RiskType { get; set; } = "UNKNOWN"; // RNG, CONDITIONAL, HIGH_COST, SITUATIONAL, COMBO_DEPENDENT
        public string RiskLevel { get; set; } = "MEDIUM"; // LOW, MEDIUM, HIGH, EXTREME
        public string Mitigation { get; set; } = "none"; // Description of what mitigates the risk
        public bool Acceptable { get; set; } = true;
        public double ConsistencyImpact { get; set; } = 0.0; // -1 to +1, negative = reduces consistency
        public double HighrollPotential { get; set; } = 0.0; // 0-1, potential for game-winning plays
    }

    public class FailureModes
    {
        public string WorstCaseScenario { get; set; } = "Unknown failure mode";
        public double Probability { get; set; } = 0.15; // 0-1 scale
        public bool RecoveryPossible { get; set; } = true;
        public List<string> CriticalWeaknesses { get; set; } = new List<string>();
        public List<string> MitigationAvailable { get; set; } = new List<string>();
    }
}