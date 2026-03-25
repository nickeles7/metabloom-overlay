using System.Collections.Generic;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Models.Matrices
{
    /// <summary>
    /// Matrix 2: Evaluates picks against deck identity
    /// </summary>
    public class ArchetypeCoherenceMatrix : IMatrix
    {
        public string MatrixType => "archetype_coherence";
        public string Purpose => "Evaluates picks against deck identity";

        public string Hero { get; set; }
        public DetectedArchetype DetectedArchetype { get; set; } = new DetectedArchetype();
        public CoherenceAnalysis CoherenceAnalysis { get; set; } = new CoherenceAnalysis();
        public DeckComposition DeckComposition { get; set; } = new DeckComposition();

        public object GetData()
        {
            return new
            {
                hero = Hero,
                detected_archetype = new
                {
                    primary = DetectedArchetype.Primary,
                    primary_confidence = DetectedArchetype.PrimaryConfidence,
                    secondary = DetectedArchetype.Secondary,
                    secondary_confidence = DetectedArchetype.SecondaryConfidence
                },
                coherence_analysis = new
                {
                    current_coherence = CoherenceAnalysis.CurrentCoherence,
                    choice_impacts = CoherenceAnalysis.ChoiceImpacts
                },
                deck_composition = new
                {
                    cards_supporting_primary = DeckComposition.CardsSupportingPrimary,
                    cards_supporting_secondary = DeckComposition.CardsSupportingSecondary,
                    cards_neutral = DeckComposition.CardsNeutral,
                    recommendation = DeckComposition.Recommendation
                }
            };
        }
    }

    public class DetectedArchetype
    {
        public string Primary { get; set; } = "unknown";
        public double PrimaryConfidence { get; set; } = 0.0;
        public string Secondary { get; set; } = "unknown";
        public double SecondaryConfidence { get; set; } = 0.0;
    }

    public class CoherenceAnalysis
    {
        public double CurrentCoherence { get; set; } = 0.0;
        public List<ChoiceImpact> ChoiceImpacts { get; set; } = new List<ChoiceImpact>();
    }

    public class ChoiceImpact
    {
        public string Card { get; set; }
        public double CoherenceDelta { get; set; }
        public string Reason { get; set; }
    }

    public class DeckComposition
    {
        public int CardsSupportingPrimary { get; set; } = 0;
        public int CardsSupportingSecondary { get; set; } = 0;
        public int CardsNeutral { get; set; } = 0;
        public string Recommendation { get; set; } = "BALANCED";
    }
}