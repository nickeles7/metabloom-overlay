using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 3: Identifies needs vs redundancies in deck coverage
    /// Provokes: "We desperately need X, have enough Y"
    /// </summary>
    public class CoverageSaturationMatrix : IMatrix
    {
        public string MatrixType => "coverage_saturation";
        public string Purpose => "Identifies needs vs redundancies in deck coverage";

        public Dictionary<string, CoverageBucket> CoverageBuckets { get; set; } = new Dictionary<string, CoverageBucket>();
        public Dictionary<string, CardCoverage> ChoiceCoverage { get; set; } = new Dictionary<string, CardCoverage>();

        public object GetData()
        {
            var buckets = new Dictionary<string, object>();
            foreach (var kvp in CoverageBuckets)
            {
                buckets[kvp.Key.ToLower().Replace(" ", "_")] = new
                {
                    current = kvp.Value.Current,
                    target = kvp.Value.Target,
                    status = kvp.Value.Status,
                    priority = kvp.Value.Priority
                };
            }

            var choices = new Dictionary<string, object>();
            foreach (var kvp in ChoiceCoverage)
            {
                choices[kvp.Key.Replace(" ", "_")] = new
                {
                    provides = kvp.Value.Provides,
                    addresses_priority = kvp.Value.AddressesPriority,
                    redundancy_score = kvp.Value.RedundancyScore,
                    value_rating = kvp.Value.ValueRating
                };
            }

            return new
            {
                coverage_buckets = buckets,
                choice_coverage = choices
            };
        }
    }

    public class CoverageBucket
    {
        public int Current { get; set; } = 0;
        public int[] Target { get; set; } = new[] { 0, 0 }; // Min, Max
        public string Status { get; set; } = "UNKNOWN"; // CRITICAL_NEED, MAJOR_NEED, ADEQUATE, SATISFIED, EXCESS
        public int Priority { get; set; } = 10; // 1 = highest priority
    }

    public class CardCoverage
    {
        public List<string> Provides { get; set; } = new List<string>();
        public int AddressesPriority { get; set; } = 10;
        public double RedundancyScore { get; set; } = 0.0; // 0 = unique, 1 = completely redundant
        public string ValueRating { get; set; } = "UNKNOWN"; // CRITICAL, IMPORTANT, USEFUL, MARGINAL, REDUNDANT
    }
}