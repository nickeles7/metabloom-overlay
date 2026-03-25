using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 6: Evaluates tempo and curve considerations
    /// Provokes: "This enables better curve plays"
    /// </summary>
    public class ManaEfficiencyMatrix : IMatrix
    {
        public string MatrixType => "mana_efficiency";
        public string Purpose => "Evaluates tempo and curve considerations";

        public CurveAnalysis CurveAnalysis { get; set; } = new CurveAnalysis();
        public Dictionary<string, StatsPerMana> StatsPerMana { get; set; } = new Dictionary<string, StatsPerMana>();
        public TempoAnalysis TempoAnalysis { get; set; } = new TempoAnalysis();

        public object GetData()
        {
            var statsDict = new Dictionary<string, object>();
            foreach (var kvp in StatsPerMana)
            {
                statsDict[kvp.Key.Replace(" ", "_")] = new
                {
                    cost = kvp.Value.Cost,
                    stats = kvp.Value.Stats,
                    efficiency = kvp.Value.Efficiency,
                    tempo_value = kvp.Value.TempoValue
                };
            }

            return new
            {
                curve_analysis = new
                {
                    distribution = CurveAnalysis.Distribution,
                    dead_draw_probability = new
                    {
                        turn_1 = CurveAnalysis.DeadDrawProbability[0],
                        turn_2 = CurveAnalysis.DeadDrawProbability[1],
                        turn_3 = CurveAnalysis.DeadDrawProbability[2],
                        turn_4 = CurveAnalysis.DeadDrawProbability[3]
                    },
                    curve_health = CurveAnalysis.CurveHealth,
                    critical_gaps = CurveAnalysis.CriticalGaps,
                    curve_smoothness = CurveAnalysis.CurveSmoothness
                },
                stats_per_mana = statsDict,
                tempo_analysis = new
                {
                    current_tempo_score = TempoAnalysis.CurrentTempoScore,
                    choice_tempo_impact = TempoAnalysis.ChoiceTempoImpact,
                    recommendation = TempoAnalysis.Recommendation,
                    tempo_critical_turns = TempoAnalysis.TempoCriticalTurns
                }
            };
        }
    }

    public class CurveAnalysis
    {
        public List<int> Distribution { get; set; } = new List<int>(); // 0-7+ mana slot counts
        public List<double> DeadDrawProbability { get; set; } = new List<double>(); // Turn 1-4
        public string CurveHealth { get; set; } = "UNKNOWN"; // EXCELLENT, GOOD, POOR, CRITICAL
        public List<int> CriticalGaps { get; set; } = new List<int>(); // Mana costs with no/few cards
        public double CurveSmoothness { get; set; } = 0.0; // 0-1, higher = smoother
    }

    public class StatsPerMana
    {
        public int Cost { get; set; } = 0;
        public int Stats { get; set; } = 0; // Combined attack + health
        public double Efficiency { get; set; } = 0.0; // Stats per mana
        public string TempoValue { get; set; } = "NEUTRAL"; // HIGH, GOOD, NEUTRAL, POOR
    }

    public class TempoAnalysis
    {
        public double CurrentTempoScore { get; set; } = 0.0; // 0-1 scale
        public List<double> ChoiceTempoImpact { get; set; } = new List<double>(); // Per card choice
        public string Recommendation { get; set; } = "BALANCED"; // PRIORITIZE_TEMPO, BALANCED, PRIORITIZE_VALUE
        public List<int> TempoCriticalTurns { get; set; } = new List<int>(); // Turns where tempo matters most
    }
}