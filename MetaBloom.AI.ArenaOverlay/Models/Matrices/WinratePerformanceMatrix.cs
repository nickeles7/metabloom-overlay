using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 5: Historical performance context for cards
    /// Provokes: "Statistically, this performs well/poorly"
    /// </summary>
    public class WinratePerformanceMatrix : IMatrix
    {
        public string MatrixType => "winrate_performance";
        public string Purpose => "Historical performance context";

        public DeckWinrateTrajectory DeckWinrateTrajectory { get; set; } = new DeckWinrateTrajectory();
        public Dictionary<string, CardPerformance> CardPerformanceData { get; set; } = new Dictionary<string, CardPerformance>();
        public MetadataEnrichment MetadataEnrichment { get; set; } = new MetadataEnrichment();
        public RecommendationsAlignment RecommendationsAlignment { get; set; } = new RecommendationsAlignment();

        public object GetData()
        {
            var cardPerf = new Dictionary<string, object>();
            foreach (var kvp in CardPerformanceData)
            {
                cardPerf[kvp.Key.Replace(" ", "_")] = new
                {
                    standalone_winrate = kvp.Value.StandaloneWinrate,
                    in_class_winrate = kvp.Value.InClassWinrate,
                    in_archetype_winrate = kvp.Value.InArchetypeWinrate,
                    synergy_bonus = kvp.Value.SynergyBonus,
                    confidence = kvp.Value.Confidence,
                    games_played = kvp.Value.GamesPlayed,
                    tier_score = kvp.Value.TierScore,
                    mulligan_winrate = kvp.Value.MulliganWinrate,
                    drawn_winrate = kvp.Value.DrawnWinrate,
                    played_winrate = kvp.Value.PlayedWinrate
                };
            }

            return new
            {
                deck_winrate_trajectory = new
                {
                    current_estimated = DeckWinrateTrajectory.CurrentEstimated,
                    class_average = DeckWinrateTrajectory.ClassAverage,
                    tier_position = DeckWinrateTrajectory.TierPosition,
                    trajectory_trend = DeckWinrateTrajectory.TrajectoryTrend,
                    confidence_interval = DeckWinrateTrajectory.ConfidenceInterval,
                    picks_above_average = DeckWinrateTrajectory.PicksAboveAverage,
                    picks_below_average = DeckWinrateTrajectory.PicksBelowAverage
                },
                card_performance = cardPerf,
                metadata_enrichment = new
                {
                    cards_with_data = MetadataEnrichment.CardsWithData,
                    cards_without_data = MetadataEnrichment.CardsWithoutData,
                    reliability_score = MetadataEnrichment.ReliabilityScore,
                    data_source = MetadataEnrichment.DataSource,
                    last_updated = MetadataEnrichment.LastUpdated,
                    total_games_analyzed = MetadataEnrichment.TotalGamesAnalyzed
                },
                recommendations_alignment = new
                {
                    scorer_pick = RecommendationsAlignment.ScorerPick,
                    winrate_pick = RecommendationsAlignment.WinratePick,
                    divergence_reason = RecommendationsAlignment.DivergenceReason,
                    confidence_in_divergence = RecommendationsAlignment.ConfidenceInDivergence,
                    historical_accuracy = RecommendationsAlignment.HistoricalAccuracy
                }
            };
        }
    }

    public class DeckWinrateTrajectory
    {
        public double CurrentEstimated { get; set; } = 50.0;  // Estimated deck winrate so far
        public double ClassAverage { get; set; } = 50.0;      // Average winrate for this class
        public string TierPosition { get; set; } = "AVERAGE"; // EXCELLENT, ABOVE_AVERAGE, AVERAGE, BELOW_AVERAGE, POOR
        public string TrajectoryTrend { get; set; } = "STABLE"; // IMPROVING, STABLE, DECLINING
        public double[] ConfidenceInterval { get; set; } = new double[] { 48.0, 52.0 }; // 95% confidence
        public int PicksAboveAverage { get; set; } = 0;       // Count of above-average picks
        public int PicksBelowAverage { get; set; } = 0;       // Count of below-average picks
    }

    public class CardPerformance
    {
        public double StandaloneWinrate { get; set; } = 50.0;     // Card's overall winrate
        public double InClassWinrate { get; set; } = 50.0;        // Winrate in this hero class
        public double InArchetypeWinrate { get; set; } = 50.0;    // Winrate in detected archetype
        public string SynergyBonus { get; set; } = "+0.0%";       // Bonus from deck synergies
        public string Confidence { get; set; } = "MEDIUM";        // HIGH, MEDIUM, LOW based on sample size
        public int GamesPlayed { get; set; } = 0;                 // Sample size for this card
        public string TierScore { get; set; } = "C";              // S, A, B, C, D, F tier rating
        public double MulliganWinrate { get; set; } = 50.0;       // Winrate when in mulligan
        public double DrawnWinrate { get; set; } = 50.0;          // Winrate when drawn
        public double PlayedWinrate { get; set; } = 50.0;         // Winrate when played
    }

    public class MetadataEnrichment
    {
        public int CardsWithData { get; set; } = 0;              // Cards we have winrate data for
        public int CardsWithoutData { get; set; } = 0;           // Cards missing data
        public double ReliabilityScore { get; set; } = 0.0;      // 0-1, quality of data
        public string DataSource { get; set; } = "hsreplay";     // Source of winrate data
        public string LastUpdated { get; set; } = "unknown";     // When data was last updated
        public int TotalGamesAnalyzed { get; set; } = 0;         // Total games in dataset
    }

    public class RecommendationsAlignment
    {
        public string ScorerPick { get; set; } = "";             // What the scorer recommends
        public string WinratePick { get; set; } = "";            // What pure winrate suggests
        public string DivergenceReason { get; set; } = "";       // Why they differ
        public double ConfidenceInDivergence { get; set; } = 0.0; // How confident in the difference
        public double HistoricalAccuracy { get; set; } = 0.0;    // How often winrate beats scorer
    }
}