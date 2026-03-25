using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 4: Adjusts strategy based on draft progress
    /// Provokes: "At this stage, we prioritize X over Y"
    /// </summary>
    public class PhaseTransitionMatrix : IMatrix
    {
        public string MatrixType => "phase_transition";
        public string Purpose => "Adjusts strategy based on draft progress";

        public int Pick { get; set; }
        public string Phase { get; set; } = "unknown";
        public PhasePriorities PhasePriorities { get; set; } = new PhasePriorities();
        public TransitionAnalysis TransitionAnalysis { get; set; } = new TransitionAnalysis();
        public PhaseAdjustedScoring PhaseAdjustedScoring { get; set; } = new PhaseAdjustedScoring();

        public object GetData()
        {
            return new
            {
                pick = Pick,
                phase = Phase,
                phase_priorities = new
                {
                    foundation = PhasePriorities.Foundation,
                    refinement = PhasePriorities.Refinement,
                    completion = PhasePriorities.Completion,
                    current_priorities = PhasePriorities.CurrentPriorities,
                    priority_weights = PhasePriorities.PriorityWeights
                },
                transition_analysis = new
                {
                    picks_until_next_phase = TransitionAnalysis.PicksUntilNextPhase,
                    current_focus = TransitionAnalysis.CurrentFocus,
                    upcoming_focus = TransitionAnalysis.UpcomingFocus,
                    flexibility_remaining = TransitionAnalysis.FlexibilityRemaining,
                    phase_completion = TransitionAnalysis.PhaseCompletion,
                    critical_decisions_remaining = TransitionAnalysis.CriticalDecisionsRemaining
                },
                phase_adjusted_scoring = new
                {
                    raw_scores = PhaseAdjustedScoring.RawScores,
                    phase_multipliers = PhaseAdjustedScoring.PhaseMultipliers,
                    adjusted_scores = PhaseAdjustedScoring.AdjustedScores,
                    phase_reasoning = PhaseAdjustedScoring.PhaseReasoning,
                    multiplier_explanations = PhaseAdjustedScoring.MultiplierExplanations
                }
            };
        }
    }

    public class PhasePriorities
    {
        // Static phase definitions
        public List<string> Foundation { get; set; } = new List<string> 
        { 
            "curve", "quality", "tempo", "early_game" 
        };
        
        public List<string> Refinement { get; set; } = new List<string> 
        { 
            "synergy", "coverage", "coherence", "win_conditions" 
        };
        
        public List<string> Completion { get; set; } = new List<string> 
        { 
            "specific_needs", "win_condition", "counters", "polish" 
        };
        
        // Dynamic for current phase
        public List<string> CurrentPriorities { get; set; } = new List<string>();
        public Dictionary<string, double> PriorityWeights { get; set; } = new Dictionary<string, double>();
    }

    public class TransitionAnalysis
    {
        public int PicksUntilNextPhase { get; set; } = 0;
        public string CurrentFocus { get; set; } = "UNKNOWN"; // BUILDING_BASE, FILLING_GAPS, FINALIZING_STRATEGY
        public string UpcomingFocus { get; set; } = "UNKNOWN";
        public string FlexibilityRemaining { get; set; } = "HIGH"; // HIGH, MODERATE, LOW, CRITICAL
        public double PhaseCompletion { get; set; } = 0.0; // 0-1, how complete is current phase
        public int CriticalDecisionsRemaining { get; set; } = 0; // High-impact picks left
    }

    public class PhaseAdjustedScoring
    {
        public List<double> RawScores { get; set; } = new List<double>();
        public List<double> PhaseMultipliers { get; set; } = new List<double>();
        public List<double> AdjustedScores { get; set; } = new List<double>();
        public string PhaseReasoning { get; set; } = "";
        public List<string> MultiplierExplanations { get; set; } = new List<string>();
    }
}