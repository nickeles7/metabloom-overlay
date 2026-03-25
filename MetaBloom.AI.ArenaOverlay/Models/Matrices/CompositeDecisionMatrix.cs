using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 10: Final synthesis of all decision factors
    /// Provokes: "Considering everything, the clear choice is..."
    /// </summary>
    public class CompositeDecisionMatrix : IMatrix
    {
        public string MatrixType => "composite_decision";
        public string Purpose => "Final synthesis of all decision factors";

        public Dictionary<string, UnifiedAnalysis> UnifiedAnalysis { get; set; } = new Dictionary<string, UnifiedAnalysis>();
        public ConsensusRecommendation ConsensusRecommendation { get; set; } = new ConsensusRecommendation();
        public DecisionFactors DecisionFactors { get; set; } = new DecisionFactors();
        public TradeoffAnalysis TradeoffAnalysis { get; set; } = new TradeoffAnalysis();
        public FinalVerdict FinalVerdict { get; set; } = new FinalVerdict();
        public ConfidenceMetrics ConfidenceMetrics { get; set; } = new ConfidenceMetrics();

        public object GetData()
        {
            var unifiedDict = new Dictionary<string, object>();
            foreach (var kvp in UnifiedAnalysis)
            {
                unifiedDict[kvp.Key.Replace(" ", "_")] = new
                {
                    composite_score = kvp.Value.CompositeScore,
                    score_components = kvp.Value.ScoreComponents,
                    strengths = kvp.Value.Strengths,
                    weaknesses = kvp.Value.Weaknesses,
                    unique_advantages = kvp.Value.UniqueAdvantages,
                    risk_factors = kvp.Value.RiskFactors,
                    opportunity_value = kvp.Value.OpportunityValue,
                    certainty_level = kvp.Value.CertaintyLevel
                };
            }

            return new
            {
                unified_analysis = unifiedDict,
                consensus_recommendation = new
                {
                    primary_choice = ConsensusRecommendation.PrimaryChoice,
                    secondary_choice = ConsensusRecommendation.SecondaryChoice,
                    avoid_choice = ConsensusRecommendation.AvoidChoice,
                    consensus_strength = ConsensusRecommendation.ConsensusStrength,
                    dissenting_signals = ConsensusRecommendation.DissentingSignals,
                    alignment_score = ConsensusRecommendation.AlignmentScore
                },
                decision_factors = new
                {
                    most_important = DecisionFactors.MostImportant,
                    secondary_factors = DecisionFactors.SecondaryFactors,
                    ignored_factors = DecisionFactors.IgnoredFactors,
                    contextual_weights = DecisionFactors.ContextualWeights,
                    phase_adjustments = DecisionFactors.PhaseAdjustments
                },
                tradeoff_analysis = new
                {
                    primary_tradeoff = TradeoffAnalysis.PrimaryTradeoff,
                    what_we_gain = TradeoffAnalysis.WhatWeGain,
                    what_we_sacrifice = TradeoffAnalysis.WhatWeSacrifice,
                    acceptable_compromises = TradeoffAnalysis.AcceptableCompromises,
                    unacceptable_compromises = TradeoffAnalysis.UnacceptableCompromises,
                    net_value = TradeoffAnalysis.NetValue
                },
                final_verdict = new
                {
                    recommendation = FinalVerdict.Recommendation,
                    confidence = FinalVerdict.Confidence,
                    reasoning_chain = FinalVerdict.ReasoningChain,
                    key_insight = FinalVerdict.KeyInsight,
                    decision_type = FinalVerdict.DecisionType,
                    complexity_rating = FinalVerdict.ComplexityRating,
                    regret_potential = FinalVerdict.RegretPotential
                },
                confidence_metrics = new
                {
                    data_completeness = ConfidenceMetrics.DataCompleteness,
                    signal_agreement = ConfidenceMetrics.SignalAgreement,
                    historical_accuracy = ConfidenceMetrics.HistoricalAccuracy,
                    uncertainty_sources = ConfidenceMetrics.UncertaintySources,
                    confidence_interval = ConfidenceMetrics.ConfidenceInterval,
                    decision_quality = ConfidenceMetrics.DecisionQuality
                }
            };
        }
    }

    public class UnifiedAnalysis
    {
        public double CompositeScore { get; set; } = 0.0; // Weighted aggregate of all signals
        public Dictionary<string, double> ScoreComponents { get; set; } = new Dictionary<string, double>();
        public List<string> Strengths { get; set; } = new List<string>();
        public List<string> Weaknesses { get; set; } = new List<string>();
        public List<string> UniqueAdvantages { get; set; } = new List<string>();
        public List<string> RiskFactors { get; set; } = new List<string>();
        public double OpportunityValue { get; set; } = 0.0; // What we gain by picking this
        public string CertaintyLevel { get; set; } = "MODERATE"; // LOW, MODERATE, HIGH, VERY_HIGH
    }

    public class ConsensusRecommendation
    {
        public string PrimaryChoice { get; set; } = "";
        public string SecondaryChoice { get; set; } = "";
        public string AvoidChoice { get; set; } = "";
        public string ConsensusStrength { get; set; } = "MODERATE"; // WEAK, MODERATE, STRONG, UNANIMOUS
        public List<string> DissentingSignals { get; set; } = new List<string>(); // Which matrices disagree
        public double AlignmentScore { get; set; } = 0.0; // 0-1, how aligned are all signals
    }

    public class DecisionFactors
    {
        public List<string> MostImportant { get; set; } = new List<string>(); // Top 3 factors
        public List<string> SecondaryFactors { get; set; } = new List<string>(); // Next tier
        public List<string> IgnoredFactors { get; set; } = new List<string>(); // Not relevant this pick
        public Dictionary<string, double> ContextualWeights { get; set; } = new Dictionary<string, double>();
        public Dictionary<string, string> PhaseAdjustments { get; set; } = new Dictionary<string, string>();
    }

    public class TradeoffAnalysis
    {
        public string PrimaryTradeoff { get; set; } = ""; // Main decision tension
        public List<string> WhatWeGain { get; set; } = new List<string>();
        public List<string> WhatWeSacrifice { get; set; } = new List<string>();
        public List<string> AcceptableCompromises { get; set; } = new List<string>();
        public List<string> UnacceptableCompromises { get; set; } = new List<string>();
        public string NetValue { get; set; } = "POSITIVE"; // NEGATIVE, NEUTRAL, POSITIVE, HIGHLY_POSITIVE
    }

    public class FinalVerdict
    {
        public string Recommendation { get; set; } = ""; // The card to pick
        public double Confidence { get; set; } = 0.0; // 0-100% confidence
        public List<string> ReasoningChain { get; set; } = new List<string>(); // Step by step logic
        public string KeyInsight { get; set; } = ""; // Most important realization
        public string DecisionType { get; set; } = "STANDARD"; // OBVIOUS, STANDARD, DIFFICULT, COINFLIP
        public string ComplexityRating { get; set; } = "MODERATE"; // SIMPLE, MODERATE, COMPLEX, EXTREME
        public string RegretPotential { get; set; } = "LOW"; // LOW, MODERATE, HIGH - chance we'll regret this
    }

    public class ConfidenceMetrics
    {
        public double DataCompleteness { get; set; } = 0.0; // 0-1, how much data we have
        public double SignalAgreement { get; set; } = 0.0; // 0-1, how aligned are matrices
        public double HistoricalAccuracy { get; set; } = 0.0; // 0-1, how often we're right
        public List<string> UncertaintySources { get; set; } = new List<string>();
        public double[] ConfidenceInterval { get; set; } = new double[] { 0.0, 0.0 }; // 95% CI
        public string DecisionQuality { get; set; } = "GOOD"; // POOR, FAIR, GOOD, EXCELLENT
    }
}