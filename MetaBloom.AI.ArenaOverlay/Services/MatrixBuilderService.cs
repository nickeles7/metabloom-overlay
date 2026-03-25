using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Models.Matrices;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Builds information matrices for enhanced Claude reasoning
    /// </summary>
    public class MatrixBuilderService : IMatrixBuilder
    {
        private readonly ILogger<MatrixBuilderService> _logger;
        
        // Thresholds for different card counts at various mana costs
        private readonly Dictionary<int, (int min, int max)> _curveThresholds = new Dictionary<int, (int, int)>
        {
            [1] = (2, 4),
            [2] = (6, 8),
            [3] = (4, 6),
            [4] = (3, 5),
            [5] = (2, 4),
            [6] = (2, 3),
            [7] = (1, 2)
        };

        public MatrixBuilderService(ILogger<MatrixBuilderService> logger)
        {
            _logger = logger;
        }

        public async Task<MatrixCollection> BuildMatricesAsync(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context,
            int pickNumber)
        {
            _logger.LogInformation("Building matrices for pick {Pick}", pickNumber);
            
            var collection = new MatrixCollection
            {
                PickNumber = pickNumber,
                Phase = DeterminePhase(pickNumber)
            };

            // ALWAYS include Phase Transition Matrix - it provides context for all others
            collection.Matrices.Add(BuildPhaseTransitionMatrix(scores, cards, context));
            
            // Select additional matrices based on pick phase
            if (pickNumber <= 5)
            {
                // Early picks - focus on raw power and curve
                collection.Matrices.Add(BuildDecisionGradientMatrix(scores, cards, context));
                collection.Matrices.Add(BuildManaEfficiencyMatrix(scores, cards, context));
                collection.Matrices.Add(BuildCoverageSaturationMatrix(scores, cards, context));
            }
            else if (pickNumber <= 15)
            {
                // Mid picks - focus on synergy and coverage
                collection.Matrices.Add(BuildDecisionGradientMatrix(scores, cards, context));
                collection.Matrices.Add(BuildArchetypeCoherenceMatrix(scores, cards, context));
                collection.Matrices.Add(BuildCoverageSaturationMatrix(scores, cards, context));
                collection.Matrices.Add(BuildManaEfficiencyMatrix(scores, cards, context));
            }
            else if (pickNumber <= 25)
            {
                // Late picks - focus on specific needs
                collection.Matrices.Add(BuildDecisionGradientMatrix(scores, cards, context));
                collection.Matrices.Add(BuildArchetypeCoherenceMatrix(scores, cards, context));
                collection.Matrices.Add(BuildCoverageSaturationMatrix(scores, cards, context));
                collection.Matrices.Add(BuildTextSynergyMatrix(scores, cards, context));
                collection.Matrices.Add(BuildWinratePerformanceMatrix(scores, cards, context));
                collection.Matrices.Add(BuildRiskAssessmentMatrix(scores, cards, context));
            }
            else
            {
                // Final picks - composite decision making
                collection.Matrices.Add(BuildDecisionGradientMatrix(scores, cards, context));
                collection.Matrices.Add(BuildCoverageSaturationMatrix(scores, cards, context));
                collection.Matrices.Add(BuildManaEfficiencyMatrix(scores, cards, context));
                collection.Matrices.Add(BuildWinratePerformanceMatrix(scores, cards, context));
                collection.Matrices.Add(BuildRiskAssessmentMatrix(scores, cards, context));
                
                // Always add composite decision matrix for final synthesis
                collection.Matrices.Add(BuildCompositeDecisionMatrix(scores, cards, context, collection));
            }

            // Add rarity power matrix if legendaries/epics are offered
            if (HasHighRarityCards(cards, scores))
            {
                collection.Matrices.Add(BuildRarityPowerMatrix(scores, cards, context));
            }
            
            _logger.LogInformation("Built {Count} matrices for pick {Pick}", 
                collection.Matrices.Count, pickNumber);
            
            return collection;
        }

        private DecisionGradientMatrix BuildDecisionGradientMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context)
        {
            var matrix = new DecisionGradientMatrix
            {
                Cards = cards.CardNames
            };

            // Build score gradient
            if (scores?.Scores != null && scores.Scores.Count > 0)
            {
                matrix.Scores.Raw = cards.CardNames.Select(name => 
                    scores.Scores.ContainsKey(name) ? scores.Scores[name] : 0.0).ToList();
                
                // Calculate contextual scores (adjusted for deck needs)
                matrix.Scores.Contextual = CalculateContextualScores(
                    cards.CardNames, scores, context);
                
                // Determine marginal value
                matrix.Scores.Marginal = CalculateMarginalValues(
                    cards.CardNames, scores, context);
            }

            // Build type distribution analysis
            matrix.TypeDistribution = AnalyzeTypeDistribution(cards, context, scores);

            // Build mana curve impact analysis  
            matrix.CurveImpact = AnalyzeManaCurveImpact(cards, context, scores);

            return matrix;
        }

        private List<double> CalculateContextualScores(
            List<string> cardNames,
            ScoreResult scores,
            DraftContext context)
        {
            var contextualScores = new List<double>();
            
            foreach (var cardName in cardNames)
            {
                var baseScore = scores.Scores.ContainsKey(cardName) ? scores.Scores[cardName] : 0.0;
                var contextMultiplier = 1.0;
                
                // Find enhanced card data
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                if (enhancedCard != null)
                {
                    var manaCost = GetCardManaCost(enhancedCard);
                    
                    // Adjust score based on curve needs
                    if (manaCost >= 0 && context.ManaCurve != null)
                    {
                        var currentAtCost = context.ManaCurve.ContainsKey(manaCost) ? 
                            context.ManaCurve[manaCost] : 0;
                        
                        if (_curveThresholds.ContainsKey(manaCost))
                        {
                            var threshold = _curveThresholds[manaCost];
                            if (currentAtCost < threshold.min)
                                contextMultiplier = 1.3; // Boost needed cards
                            else if (currentAtCost > threshold.max)
                                contextMultiplier = 0.7; // Penalize excess
                        }
                    }
                    
                    // Adjust for coverage needs from deck analysis
                    var coverage = GetCardCoverage(enhancedCard);
                    if (coverage != null && scores.DeckAnalysis != null)
                    {
                        var needs = GetCoverageNeeds(scores.DeckAnalysis);
                        if (needs.Any(need => coverage.Contains(need)))
                            contextMultiplier *= 1.2; // Boost cards that fill needs
                    }
                }
                
                contextualScores.Add(baseScore * contextMultiplier);
            }
            
            return contextualScores;
        }

        private List<string> CalculateMarginalValues(
            List<string> cardNames,
            ScoreResult scores,
            DraftContext context)
        {
            var marginalValues = new List<string>();
            var contextualScores = CalculateContextualScores(cardNames, scores, context);
            
            // Find the best contextual score
            var maxScore = contextualScores.Max();
            
            foreach (var score in contextualScores)
            {
                var differential = maxScore - score;
                
                if (differential <= 3.0)
                    marginalValues.Add("HIGH");
                else if (differential <= 7.0)
                    marginalValues.Add("MEDIUM");
                else
                    marginalValues.Add("LOW");
            }
            
            return marginalValues;
        }

        private TypeDistribution AnalyzeTypeDistribution(
            CardPayload cards,
            DraftContext context,
            ScoreResult scores)
        {
            var distribution = new TypeDistribution();
            
            // Count current deck types
            if (context.CurrentDeck != null)
            {
                foreach (var card in context.CurrentDeck)
                {
                    // We'd need to look up card types from metadata
                    // For now, estimate based on scoring data
                    distribution.CurrentDeck["minion"]++;
                }
            }
            
            // Calculate impact of each choice
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                var cardType = GetCardType(enhancedCard);
                
                var totalCards = context.CurrentDeck?.Count ?? 0;
                var currentRatio = totalCards > 0 ? 
                    distribution.CurrentDeck[cardType] / (double)totalCards : 0;
                var newRatio = totalCards > 0 ? 
                    (distribution.CurrentDeck[cardType] + 1) / (double)(totalCards + 1) : 1;
                
                distribution.ChoiceImpacts.Add(new TypeImpact
                {
                    Adds = cardType,
                    RatioChange = newRatio - currentRatio
                });
            }
            
            return distribution;
        }

        private ManaCurveImpact AnalyzeManaCurveImpact(
            CardPayload cards,
            DraftContext context,
            ScoreResult scores)
        {
            var impact = new ManaCurveImpact();
            
            foreach (var cardName in cards.CardNames)
            {
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                var manaCost = GetCardManaCost(enhancedCard);
                
                impact.ManaSlots.Add(manaCost);
                
                // Get current density at this mana cost
                var currentDensity = context.ManaCurve != null && context.ManaCurve.ContainsKey(manaCost) ?
                    context.ManaCurve[manaCost] : 0;
                impact.CurrentDensity.Add(currentDensity);
                
                // Determine threshold status
                if (_curveThresholds.ContainsKey(manaCost))
                {
                    var threshold = _curveThresholds[manaCost];
                    if (currentDensity < threshold.min)
                    {
                        impact.ThresholdStatus.Add("LACKING");
                        impact.MarginalValue.Add("CRITICAL");
                    }
                    else if (currentDensity > threshold.max)
                    {
                        impact.ThresholdStatus.Add("EXCESS");
                        impact.MarginalValue.Add("NEGATIVE");
                    }
                    else
                    {
                        impact.ThresholdStatus.Add("ADEQUATE");
                        impact.MarginalValue.Add("NEUTRAL");
                    }
                }
                else
                {
                    impact.ThresholdStatus.Add("ADEQUATE");
                    impact.MarginalValue.Add("NEUTRAL");
                }
            }
            
            return impact;
        }

        // Helper methods to extract data from enhanced cards
        private Dictionary<string, object> GetEnhancedCardData(string cardName, ScoreResult scores)
        {
            if (scores?.EnhancedCards == null) return null;
            
            foreach (var card in scores.EnhancedCards)
            {
                if (card is Dictionary<string, object> cardDict)
                {
                    if (cardDict.TryGetValue("name", out var name) && 
                        name?.ToString() == cardName)
                    {
                        return cardDict;
                    }
                }
            }
            return null;
        }

        private int GetCardManaCost(Dictionary<string, object> enhancedCard)
        {
            if (enhancedCard == null) return -1;
            if (enhancedCard.TryGetValue("mana_cost", out var cost))
            {
                return Convert.ToInt32(cost);
            }
            return -1;
        }

        private string GetCardType(Dictionary<string, object> enhancedCard)
        {
            if (enhancedCard == null) return "minion";
            if (enhancedCard.TryGetValue("card_type", out var type))
            {
                var typeStr = type?.ToString()?.ToLower() ?? "minion";
                if (typeStr.Contains("spell")) return "spell";
                if (typeStr.Contains("weapon")) return "weapon";
            }
            return "minion";
        }

        private List<string> GetCardCoverage(Dictionary<string, object> enhancedCard)
        {
            if (enhancedCard == null) return new List<string>();
            if (enhancedCard.TryGetValue("coverage", out var coverage))
            {
                if (coverage is List<string> list) return list;
                if (coverage is List<object> objList)
                    return objList.Select(o => o?.ToString()).Where(s => !string.IsNullOrEmpty(s)).ToList();
            }
            return new List<string>();
        }

        private List<string> GetCoverageNeeds(object deckAnalysis)
        {
            if (deckAnalysis == null) return new List<string>();
            
            if (deckAnalysis is Dictionary<string, object> dictAnalysis)
            {
                if (dictAnalysis.TryGetValue("coverage_needs", out var needs))
                {
                    if (needs is List<string> list) return list;
                    if (needs is List<object> objList)
                        return objList.Select(o => o?.ToString()).Where(s => !string.IsNullOrEmpty(s)).ToList();
                }
            }
            return new List<string>();
        }

        private string DeterminePhase(int pickNumber)
        {
            if (pickNumber == 1) return "legendary_choice";
            if (pickNumber >= 2 && pickNumber <= 10) return "foundation";
            if (pickNumber >= 11 && pickNumber <= 20) return "refinement";
            if (pickNumber >= 21 && pickNumber <= 30) return "completion";
            return "unknown";
        }

        private ArchetypeCoherenceMatrix BuildArchetypeCoherenceMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context)
        {
            var matrix = new ArchetypeCoherenceMatrix
            {
                Hero = context.HeroClass ?? "UNKNOWN"
            };

            // Detect archetype from current deck
            var (primary, primaryConf, secondary, secondaryConf) = DetectArchetype(context, scores);
            matrix.DetectedArchetype = new DetectedArchetype
            {
                Primary = primary,
                PrimaryConfidence = primaryConf,
                Secondary = secondary,
                SecondaryConfidence = secondaryConf
            };

            // Calculate current coherence
            matrix.CoherenceAnalysis.CurrentCoherence = CalculateCurrentCoherence(
                context.CurrentDeck, primary, secondary, scores);

            // Analyze impact of each choice
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                var cardArchetype = ClassifyCardArchetype(enhancedCard, cardName);
                
                var coherenceDelta = CalculateCoherenceDelta(
                    cardArchetype, primary, secondary, primaryConf, secondaryConf);
                
                var reason = GetCoherenceReason(cardArchetype, primary, secondary);
                
                matrix.CoherenceAnalysis.ChoiceImpacts.Add(new ChoiceImpact
                {
                    Card = cardName,
                    CoherenceDelta = coherenceDelta,
                    Reason = reason
                });
            }

            // Analyze deck composition
            matrix.DeckComposition = AnalyzeDeckComposition(
                context.CurrentDeck, primary, secondary, scores);

            return matrix;
        }

        private (string primary, double primaryConf, string secondary, double secondaryConf) 
            DetectArchetype(DraftContext context, ScoreResult scores)
        {
            // Initialize archetype scores
            var archetypeScores = new Dictionary<string, double>
            {
                ["tempo"] = 0.0,
                ["control"] = 0.0,
                ["aggro"] = 0.0,
                ["midrange"] = 0.0,
                ["value"] = 0.0
            };

            // Analyze mana curve
            if (context.ManaCurve != null)
            {
                var avgManaCost = CalculateAverageManaCost(context.ManaCurve);
                
                if (avgManaCost < 2.5)
                {
                    archetypeScores["aggro"] += 0.4;
                    archetypeScores["tempo"] += 0.2;
                }
                else if (avgManaCost < 3.5)
                {
                    archetypeScores["tempo"] += 0.3;
                    archetypeScores["midrange"] += 0.3;
                }
                else if (avgManaCost < 4.5)
                {
                    archetypeScores["midrange"] += 0.3;
                    archetypeScores["value"] += 0.2;
                }
                else
                {
                    archetypeScores["control"] += 0.4;
                    archetypeScores["value"] += 0.2;
                }

                // Check for early game density
                var earlyGameCount = 0;
                for (int i = 1; i <= 3; i++)
                {
                    if (context.ManaCurve.ContainsKey(i))
                        earlyGameCount += context.ManaCurve[i];
                }
                
                var totalCards = context.CurrentDeck?.Count ?? 0;
                if (totalCards > 0)
                {
                    var earlyGameRatio = (double)earlyGameCount / totalCards;
                    if (earlyGameRatio > 0.5)
                    {
                        archetypeScores["aggro"] += 0.3;
                        archetypeScores["tempo"] += 0.2;
                    }
                    else if (earlyGameRatio < 0.3)
                    {
                        archetypeScores["control"] += 0.2;
                        archetypeScores["value"] += 0.2;
                    }
                }
            }

            // Analyze deck composition from enhanced cards
            if (context.CurrentDeck != null && scores?.DeckMetadata != null)
            {
                foreach (var card in context.CurrentDeck)
                {
                    // Look for card in deck metadata
                    var cardData = GetCardFromDeckMetadata(card, scores.DeckMetadata);
                    if (cardData != null)
                    {
                        var cardArchetype = ClassifyCardArchetype(cardData, card);
                        if (!string.IsNullOrEmpty(cardArchetype) && 
                            archetypeScores.ContainsKey(cardArchetype))
                        {
                            archetypeScores[cardArchetype] += 0.1;
                        }
                    }
                }
            }

            // Normalize scores and find primary/secondary
            var totalScore = archetypeScores.Values.Sum();
            if (totalScore > 0)
            {
                foreach (var key in archetypeScores.Keys.ToList())
                {
                    archetypeScores[key] /= totalScore;
                }
            }

            var sortedArchetypes = archetypeScores.OrderByDescending(kvp => kvp.Value).ToList();
            
            return (
                primary: sortedArchetypes[0].Key,
                primaryConf: Math.Min(sortedArchetypes[0].Value, 0.95),
                secondary: sortedArchetypes[1].Key,
                secondaryConf: Math.Min(sortedArchetypes[1].Value, 0.5)
            );
        }

        private string ClassifyCardArchetype(Dictionary<string, object> cardData, string cardName)
        {
            if (cardData == null) return "neutral";

            // Get card text if available
            var text = cardData.ContainsKey("text") ? cardData["text"]?.ToString()?.ToLower() : "";
            var manaCost = GetCardManaCost(cardData);
            var cardType = GetCardType(cardData);

            // Check for aggro indicators
            if (text.Contains("charge") || text.Contains("divine shield") || 
                text.Contains("windfury") || text.Contains("face"))
            {
                return "aggro";
            }

            // Check for control indicators
            if (text.Contains("taunt") || text.Contains("destroy") || 
                text.Contains("remove") || text.Contains("board clear") ||
                text.Contains("freeze") || cardType == "spell" && manaCost >= 5)
            {
                return "control";
            }

            // Check for tempo indicators
            if (text.Contains("battlecry") && manaCost <= 4 || 
                text.Contains("combo") || text.Contains("rush"))
            {
                return "tempo";
            }

            // Check for value indicators
            if (text.Contains("discover") || text.Contains("draw") || 
                text.Contains("generate") || text.Contains("copy"))
            {
                return "value";
            }

            // Default based on mana cost
            if (manaCost <= 2) return "aggro";
            if (manaCost <= 4) return "tempo";
            if (manaCost <= 6) return "midrange";
            return "control";
        }

        private double CalculateCurrentCoherence(
            List<string> currentDeck,
            string primary,
            string secondary,
            ScoreResult scores)
        {
            if (currentDeck == null || currentDeck.Count == 0) return 0.5;

            int primaryCount = 0;
            int secondaryCount = 0;
            int totalCount = currentDeck.Count;

            foreach (var card in currentDeck)
            {
                var cardData = GetCardFromDeckMetadata(card, scores?.DeckMetadata);
                var cardArchetype = ClassifyCardArchetype(cardData, card);
                
                if (cardArchetype == primary) primaryCount++;
                else if (cardArchetype == secondary) secondaryCount++;
            }

            // Calculate coherence (0-1 scale)
            var primaryRatio = (double)primaryCount / totalCount;
            var secondaryRatio = (double)secondaryCount / totalCount;
            
            // Higher coherence when deck strongly aligns with primary archetype
            var coherence = (primaryRatio * 0.7) + (secondaryRatio * 0.2) + 0.1;
            return Math.Min(coherence, 1.0);
        }

        private double CalculateCoherenceDelta(
            string cardArchetype,
            string primary,
            string secondary,
            double primaryConf,
            double secondaryConf)
        {
            if (cardArchetype == primary)
            {
                // Reinforces primary archetype
                return 0.08 * primaryConf;
            }
            else if (cardArchetype == secondary)
            {
                // Supports secondary archetype (smaller positive)
                return 0.03 * secondaryConf;
            }
            else if (cardArchetype == "neutral")
            {
                // Neutral impact
                return 0.0;
            }
            else
            {
                // Dilutes deck identity
                return -0.05;
            }
        }

        private string GetCoherenceReason(string cardArchetype, string primary, string secondary)
        {
            if (cardArchetype == primary)
                return $"{primary}_aligned";
            if (cardArchetype == secondary)
                return $"{secondary}_support";
            if (cardArchetype == "neutral")
                return "neutral_value";
            
            return $"{cardArchetype}_drift";
        }

        private DeckComposition AnalyzeDeckComposition(
            List<string> currentDeck,
            string primary,
            string secondary,
            ScoreResult scores)
        {
            var composition = new DeckComposition();
            
            if (currentDeck == null || currentDeck.Count == 0)
            {
                composition.Recommendation = "BUILD_FOUNDATION";
                return composition;
            }

            foreach (var card in currentDeck)
            {
                var cardData = GetCardFromDeckMetadata(card, scores?.DeckMetadata);
                var cardArchetype = ClassifyCardArchetype(cardData, card);
                
                if (cardArchetype == primary)
                    composition.CardsSupportingPrimary++;
                else if (cardArchetype == secondary)
                    composition.CardsSupportingSecondary++;
                else
                    composition.CardsNeutral++;
            }

            // Determine recommendation
            var primaryRatio = (double)composition.CardsSupportingPrimary / currentDeck.Count;
            var secondaryRatio = (double)composition.CardsSupportingSecondary / currentDeck.Count;

            if (primaryRatio > 0.6)
                composition.Recommendation = "REINFORCE_PRIMARY";
            else if (primaryRatio < 0.3)
                composition.Recommendation = "NEEDS_IDENTITY";
            else if (secondaryRatio > 0.3)
                composition.Recommendation = "DUAL_ARCHETYPE";
            else
                composition.Recommendation = "BALANCED";

            return composition;
        }

        private double CalculateAverageManaCost(Dictionary<int, int> manaCurve)
        {
            if (manaCurve == null || manaCurve.Count == 0) return 3.0;

            int totalCost = 0;
            int totalCards = 0;

            foreach (var kvp in manaCurve)
            {
                totalCost += kvp.Key * kvp.Value;
                totalCards += kvp.Value;
            }

            return totalCards > 0 ? (double)totalCost / totalCards : 3.0;
        }

        private Dictionary<string, object> GetCardFromDeckMetadata(
            string cardName,
            List<object> deckMetadata)
        {
            if (deckMetadata == null) return null;

            foreach (var item in deckMetadata)
            {
                if (item is Dictionary<string, object> cardDict)
                {
                    if (cardDict.ContainsKey("name") && 
                        cardDict["name"]?.ToString() == cardName)
                    {
                        return cardDict;
                    }
                }
            }
            return null;
        }

        private CoverageSaturationMatrix BuildCoverageSaturationMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context)
        {
            var matrix = new CoverageSaturationMatrix();

            // Define coverage targets based on deck archetype and hero class
            var coverageTargets = GetCoverageTargets(context.HeroClass);
            
            // Count current coverage from deck
            var currentCoverage = CountCurrentCoverage(context.CurrentDeck, scores);
            
            // Build coverage buckets with status
            foreach (var target in coverageTargets)
            {
                var current = currentCoverage.ContainsKey(target.Key) ? currentCoverage[target.Key] : 0;
                var bucket = new CoverageBucket
                {
                    Current = current,
                    Target = target.Value,
                    Status = DetermineCoverageStatus(current, target.Value),
                    Priority = DeterminePriority(target.Key, current, target.Value, context.PickNumber)
                };
                matrix.CoverageBuckets[target.Key] = bucket;
            }

            // Analyze what each card choice provides
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                var coverage = GetCardCoverage(enhancedCard);
                
                var cardCoverage = new CardCoverage
                {
                    Provides = coverage
                };

                // Find highest priority need this card addresses
                int highestPriority = 10;
                double redundancySum = 0.0;
                int redundancyCount = 0;

                foreach (var bucket in coverage)
                {
                    if (matrix.CoverageBuckets.ContainsKey(bucket))
                    {
                        var bucketData = matrix.CoverageBuckets[bucket];
                        if (bucketData.Priority < highestPriority)
                        {
                            highestPriority = bucketData.Priority;
                        }

                        // Calculate redundancy based on how much we already have
                        if (bucketData.Current >= bucketData.Target[1]) // Over max
                        {
                            redundancySum += 1.0;
                        }
                        else if (bucketData.Current >= bucketData.Target[0]) // In range
                        {
                            redundancySum += 0.5;
                        }
                        else // Under min
                        {
                            redundancySum += 0.0;
                        }
                        redundancyCount++;
                    }
                }

                cardCoverage.AddressesPriority = highestPriority;
                cardCoverage.RedundancyScore = redundancyCount > 0 ? redundancySum / redundancyCount : 0.5;
                
                // Determine value rating
                if (highestPriority <= 2 && cardCoverage.RedundancyScore < 0.3)
                    cardCoverage.ValueRating = "CRITICAL";
                else if (highestPriority <= 4 && cardCoverage.RedundancyScore < 0.5)
                    cardCoverage.ValueRating = "IMPORTANT";
                else if (highestPriority <= 6 && cardCoverage.RedundancyScore < 0.7)
                    cardCoverage.ValueRating = "USEFUL";
                else if (cardCoverage.RedundancyScore > 0.8)
                    cardCoverage.ValueRating = "REDUNDANT";
                else
                    cardCoverage.ValueRating = "MARGINAL";

                matrix.ChoiceCoverage[cardName] = cardCoverage;
            }

            return matrix;
        }

        private Dictionary<string, int[]> GetCoverageTargets(string heroClass)
        {
            // Base targets that apply to all classes
            var targets = new Dictionary<string, int[]>
            {
                ["removal"] = new[] { 3, 5 },
                ["card_draw"] = new[] { 2, 4 },
                ["aoe"] = new[] { 1, 3 },
                ["taunt"] = new[] { 2, 4 },
                ["heal"] = new[] { 0, 2 },
                ["reach"] = new[] { 1, 3 },
                ["early_game"] = new[] { 6, 9 },
                ["late_game"] = new[] { 3, 5 },
                ["initiative"] = new[] { 2, 4 },
                ["value_generation"] = new[] { 1, 3 }
            };

            // Class-specific adjustments
            switch (heroClass?.ToUpper())
            {
                case "WARRIOR":
                    targets["weapon"] = new[] { 1, 3 };
                    targets["taunt"][0] = 3; // Warriors want more taunts
                    break;
                case "MAGE":
                    targets["spell"] = new[] { 5, 8 };
                    targets["aoe"][0] = 2; // Mages want more AoE
                    break;
                case "PRIEST":
                    targets["heal"][0] = 1; // Priests want some heal
                    targets["buff"] = new[] { 2, 4 };
                    break;
                case "ROGUE":
                    targets["combo"] = new[] { 2, 4 };
                    targets["removal"][0] = 4; // Rogues need more removal
                    break;
                case "PALADIN":
                    targets["buff"] = new[] { 3, 5 };
                    targets["divine_shield"] = new[] { 1, 3 };
                    break;
                case "HUNTER":
                    targets["beast"] = new[] { 4, 7 };
                    targets["reach"][0] = 2; // Hunters want more reach
                    break;
                case "DRUID":
                    targets["ramp"] = new[] { 1, 3 };
                    targets["big_minion"] = new[] { 3, 5 };
                    break;
                case "SHAMAN":
                    targets["overload"] = new[] { 1, 3 };
                    targets["spell_damage"] = new[] { 1, 2 };
                    break;
                case "WARLOCK":
                    targets["self_damage"] = new[] { 1, 3 };
                    targets["demon"] = new[] { 2, 4 };
                    break;
                case "DEMONHUNTER":
                case "DEMON HUNTER":
                    targets["attack_buff"] = new[] { 2, 4 };
                    targets["initiative"][0] = 3; // DH wants more initiative
                    break;
                case "DEATHKNIGHT":
                case "DEATH KNIGHT":
                    targets["corpse"] = new[] { 2, 4 };
                    targets["undead"] = new[] { 3, 5 };
                    break;
            }

            return targets;
        }

        private Dictionary<string, int> CountCurrentCoverage(List<string> currentDeck, ScoreResult scores)
        {
            var coverage = new Dictionary<string, int>();
            
            if (currentDeck == null || scores?.DeckMetadata == null)
                return coverage;

            foreach (var cardName in currentDeck)
            {
                var cardData = GetCardFromDeckMetadata(cardName, scores.DeckMetadata);
                var buckets = GetCardCoverage(cardData);
                
                foreach (var bucket in buckets)
                {
                    if (!coverage.ContainsKey(bucket))
                        coverage[bucket] = 0;
                    coverage[bucket]++;
                }
            }

            // Also count mana curve coverage
            if (scores.DeckMetadata != null)
            {
                int earlyGame = 0, lateGame = 0;
                foreach (var item in scores.DeckMetadata)
                {
                    if (item is Dictionary<string, object> card)
                    {
                        var manaCost = GetCardManaCost(card);
                        if (manaCost >= 0 && manaCost <= 3) earlyGame++;
                        if (manaCost >= 6) lateGame++;
                    }
                }
                coverage["early_game"] = earlyGame;
                coverage["late_game"] = lateGame;
            }

            return coverage;
        }

        private string DetermineCoverageStatus(int current, int[] target)
        {
            if (current == 0 && target[0] > 0)
                return "CRITICAL_NEED";
            if (current < target[0])
                return "MAJOR_NEED";
            if (current <= target[1])
                return "SATISFIED";
            if (current > target[1] * 1.5)
                return "EXCESS";
            return "ADEQUATE";
        }

        private int DeterminePriority(string bucket, int current, int[] target, int pickNumber)
        {
            // Base priority on how far we are from target
            int basePriority = 5;
            
            // Critical buckets always have high priority
            var criticalBuckets = new[] { "removal", "early_game", "card_draw", "aoe" };
            if (criticalBuckets.Contains(bucket))
                basePriority = 3;

            // Adjust based on current vs target
            if (current == 0 && target[0] > 0)
                return Math.Max(1, basePriority - 2); // Highest priority
            if (current < target[0])
                return Math.Max(2, basePriority - 1);
            if (current > target[1])
                return Math.Min(10, basePriority + 3); // Low priority
                
            // Adjust based on pick phase
            if (pickNumber <= 10 && bucket == "early_game")
                return 2; // Early game critical in foundation
            if (pickNumber >= 20 && bucket == "late_game" && current < target[0])
                return 3; // Late game important in completion phase
                
            return basePriority;
        }

        private ManaEfficiencyMatrix BuildManaEfficiencyMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context)
        {
            var matrix = new ManaEfficiencyMatrix();

            // Build curve distribution
            matrix.CurveAnalysis.Distribution = BuildCurveDistribution(context.ManaCurve);
            
            // Calculate dead draw probabilities
            matrix.CurveAnalysis.DeadDrawProbability = CalculateDeadDrawProbabilities(
                matrix.CurveAnalysis.Distribution, context.CurrentDeck?.Count ?? 0);
            
            // Analyze curve health
            var (health, gaps, smoothness) = AnalyzeCurveHealth(matrix.CurveAnalysis.Distribution);
            matrix.CurveAnalysis.CurveHealth = health;
            matrix.CurveAnalysis.CriticalGaps = gaps;
            matrix.CurveAnalysis.CurveSmoothness = smoothness;

            // Analyze stats per mana for each card choice
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                var statsData = CalculateStatsPerMana(enhancedCard, cardName);
                matrix.StatsPerMana[cardName] = statsData;
            }

            // Analyze tempo
            matrix.TempoAnalysis = AnalyzeTempo(cards, scores, context, matrix.StatsPerMana);

            return matrix;
        }

        private List<int> BuildCurveDistribution(Dictionary<int, int> manaCurve)
        {
            var distribution = new List<int>();
            
            // Build 0-7+ distribution
            for (int i = 0; i <= 7; i++)
            {
                if (manaCurve != null && manaCurve.ContainsKey(i))
                {
                    distribution.Add(manaCurve[i]);
                }
                else
                {
                    distribution.Add(0);
                }
            }
            
            // Add 8+ mana cards to the 7+ slot
            if (manaCurve != null)
            {
                int highCostCount = 0;
                foreach (var kvp in manaCurve)
                {
                    if (kvp.Key >= 8)
                    {
                        highCostCount += kvp.Value;
                    }
                }
                if (highCostCount > 0)
                {
                    distribution[7] += highCostCount;
                }
            }
            
            return distribution;
        }

        private List<double> CalculateDeadDrawProbabilities(List<int> distribution, int deckSize)
        {
            var probabilities = new List<double>();
            
            if (deckSize == 0)
            {
                // No deck yet, return neutral probabilities
                return new List<double> { 0.5, 0.3, 0.2, 0.15 };
            }
            
            // Calculate probability of having no playable cards on turns 1-4
            for (int turn = 1; turn <= 4; turn++)
            {
                int playableCards = 0;
                for (int cost = 0; cost <= turn && cost < distribution.Count; cost++)
                {
                    playableCards += distribution[cost];
                }
                
                // Simplified probability calculation
                // In reality, this would consider mulligan and card draw
                double probability = 1.0 - ((double)playableCards / deckSize);
                probabilities.Add(Math.Max(0, Math.Min(1, probability)));
            }
            
            return probabilities;
        }

        private (string health, List<int> gaps, double smoothness) AnalyzeCurveHealth(List<int> distribution)
        {
            var gaps = new List<int>();
            double smoothness = 0.0;
            
            // Find critical gaps (mana costs with 0 or 1 cards)
            for (int i = 1; i <= 5; i++) // Focus on turns 1-5
            {
                if (i < distribution.Count && distribution[i] <= 1)
                {
                    gaps.Add(i);
                }
            }
            
            // Calculate smoothness (variance in the curve)
            if (distribution.Count >= 6)
            {
                var relevantCosts = distribution.Skip(1).Take(5).ToList(); // 1-5 mana
                if (relevantCosts.Count > 0 && relevantCosts.Sum() > 0)
                {
                    double avg = relevantCosts.Average();
                    double variance = relevantCosts.Select(x => Math.Pow(x - avg, 2)).Average();
                    smoothness = 1.0 / (1.0 + variance); // Higher smoothness = lower variance
                }
            }
            
            // Determine health based on early game and gaps
            int earlyGameCount = distribution.Take(4).Sum(); // 0-3 mana
            int totalCards = distribution.Sum();
            double earlyGameRatio = totalCards > 0 ? (double)earlyGameCount / totalCards : 0;
            
            string health;
            if (gaps.Count == 0 && earlyGameRatio >= 0.3 && earlyGameRatio <= 0.5)
                health = "EXCELLENT";
            else if (gaps.Count <= 1 && earlyGameRatio >= 0.25)
                health = "GOOD";
            else if (gaps.Count <= 2 || earlyGameRatio < 0.2)
                health = "POOR";
            else
                health = "CRITICAL";
            
            return (health, gaps, smoothness);
        }

        private StatsPerMana CalculateStatsPerMana(Dictionary<string, object> enhancedCard, string cardName)
        {
            var statsData = new StatsPerMana();
            
            if (enhancedCard == null)
            {
                // Default values for unknown cards
                statsData.Cost = 3;
                statsData.Stats = 6;
                statsData.Efficiency = 2.0;
                statsData.TempoValue = "NEUTRAL";
                return statsData;
            }
            
            statsData.Cost = GetCardManaCost(enhancedCard);
            
            // Get attack and health
            int attack = 0, health = 0;
            if (enhancedCard.TryGetValue("attack", out var attackObj))
                attack = Convert.ToInt32(attackObj ?? 0);
            if (enhancedCard.TryGetValue("health", out var healthObj))
                health = Convert.ToInt32(healthObj ?? 0);
            
            statsData.Stats = attack + health;
            
            // Calculate efficiency
            if (statsData.Cost > 0)
            {
                statsData.Efficiency = (double)statsData.Stats / statsData.Cost;
            }
            else
            {
                statsData.Efficiency = statsData.Stats > 0 ? 10.0 : 0.0; // 0-cost cards with stats are highly efficient
            }
            
            // Determine tempo value based on efficiency and cost
            var cardType = GetCardType(enhancedCard);
            if (cardType == "spell" || cardType == "weapon")
            {
                // Spells and weapons have different tempo evaluation
                statsData.TempoValue = statsData.Cost <= 3 ? "GOOD" : "NEUTRAL";
            }
            else
            {
                // Minion tempo evaluation
                if (statsData.Efficiency >= 2.5 && statsData.Cost <= 4)
                    statsData.TempoValue = "HIGH";
                else if (statsData.Efficiency >= 2.0)
                    statsData.TempoValue = "GOOD";
                else if (statsData.Efficiency >= 1.5)
                    statsData.TempoValue = "NEUTRAL";
                else
                    statsData.TempoValue = "POOR";
            }
            
            // Check for tempo keywords
            if (enhancedCard.TryGetValue("text", out var textObj))
            {
                var text = textObj?.ToString()?.ToLower() ?? "";
                if (text.Contains("charge") || text.Contains("rush") || text.Contains("divine shield"))
                {
                    // Boost tempo value for immediate impact cards
                    if (statsData.TempoValue == "NEUTRAL") statsData.TempoValue = "GOOD";
                    if (statsData.TempoValue == "GOOD") statsData.TempoValue = "HIGH";
                }
                else if (text.Contains("battlecry") && statsData.Cost <= 4)
                {
                    // Early battlecries are tempo positive
                    if (statsData.TempoValue == "POOR") statsData.TempoValue = "NEUTRAL";
                    if (statsData.TempoValue == "NEUTRAL") statsData.TempoValue = "GOOD";
                }
            }
            
            return statsData;
        }

        private TempoAnalysis AnalyzeTempo(
            CardPayload cards,
            ScoreResult scores,
            DraftContext context,
            Dictionary<string, StatsPerMana> statsPerMana)
        {
            var analysis = new TempoAnalysis();
            
            // Calculate current tempo score based on deck composition
            analysis.CurrentTempoScore = CalculateCurrentTempoScore(context, scores);
            
            // Calculate tempo impact of each choice
            foreach (var cardName in cards.CardNames)
            {
                double impact = 0.0;
                
                if (statsPerMana.ContainsKey(cardName))
                {
                    var stats = statsPerMana[cardName];
                    
                    // Base impact on efficiency and cost
                    if (stats.Cost <= 3 && stats.TempoValue == "HIGH")
                        impact = 0.15;
                    else if (stats.Cost <= 4 && stats.TempoValue == "GOOD")
                        impact = 0.08;
                    else if (stats.TempoValue == "NEUTRAL")
                        impact = 0.0;
                    else if (stats.TempoValue == "POOR")
                        impact = -0.05;
                    
                    // Adjust based on curve needs
                    if (context.ManaCurve != null)
                    {
                        var currentAtCost = context.ManaCurve.ContainsKey(stats.Cost) ? 
                            context.ManaCurve[stats.Cost] : 0;
                        
                        // If we're lacking at this cost, tempo impact is higher
                        if (stats.Cost <= 4 && currentAtCost < 3)
                        {
                            impact += 0.05;
                        }
                        // If we have too many at this cost, reduce impact
                        else if (currentAtCost > 5)
                        {
                            impact -= 0.03;
                        }
                    }
                }
                
                analysis.ChoiceTempoImpact.Add(impact);
            }
            
            // Determine recommendation based on current tempo score
            if (analysis.CurrentTempoScore < 0.4)
                analysis.Recommendation = "PRIORITIZE_TEMPO";
            else if (analysis.CurrentTempoScore > 0.7)
                analysis.Recommendation = "PRIORITIZE_VALUE";
            else
                analysis.Recommendation = "BALANCED";
            
            // Identify tempo-critical turns (usually 1-4)
            analysis.TempoCriticalTurns = new List<int> { 1, 2, 3, 4 };
            
            // Add turn 5 if we're lacking 5-drops
            if (context.ManaCurve != null && 
                (!context.ManaCurve.ContainsKey(5) || context.ManaCurve[5] < 2))
            {
                analysis.TempoCriticalTurns.Add(5);
            }
            
            return analysis;
        }

        private double CalculateCurrentTempoScore(DraftContext context, ScoreResult scores)
        {
            if (context.CurrentDeck == null || context.CurrentDeck.Count == 0)
                return 0.5; // Neutral starting point
            
            double tempoScore = 0.5;
            
            // Factor 1: Early game density
            if (context.ManaCurve != null)
            {
                int earlyGame = 0;
                for (int i = 1; i <= 3; i++)
                {
                    if (context.ManaCurve.ContainsKey(i))
                        earlyGame += context.ManaCurve[i];
                }
                
                double earlyRatio = (double)earlyGame / context.CurrentDeck.Count;
                if (earlyRatio >= 0.4)
                    tempoScore += 0.2;
                else if (earlyRatio >= 0.3)
                    tempoScore += 0.1;
                else if (earlyRatio < 0.2)
                    tempoScore -= 0.2;
            }
            
            // Factor 2: Average mana cost
            var avgCost = CalculateAverageManaCost(context.ManaCurve);
            if (avgCost < 3.0)
                tempoScore += 0.15;
            else if (avgCost < 3.5)
                tempoScore += 0.05;
            else if (avgCost > 4.0)
                tempoScore -= 0.15;
            
            // Factor 3: Check for tempo cards in deck
            if (scores?.DeckMetadata != null)
            {
                int tempoCards = 0;
                foreach (var item in scores.DeckMetadata)
                {
                    if (item is Dictionary<string, object> card)
                    {
                        if (card.TryGetValue("text", out var textObj))
                        {
                            var text = textObj?.ToString()?.ToLower() ?? "";
                            if (text.Contains("charge") || text.Contains("rush") || 
                                text.Contains("divine shield") || text.Contains("weapon"))
                            {
                                tempoCards++;
                            }
                        }
                    }
                }
                
                double tempoCardRatio = (double)tempoCards / context.CurrentDeck.Count;
                tempoScore += tempoCardRatio * 0.3;
            }
            
            return Math.Max(0, Math.Min(1, tempoScore));
        }

        private WinratePerformanceMatrix BuildWinratePerformanceMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context)
        {
            var matrix = new WinratePerformanceMatrix();

            // Build deck winrate trajectory
            matrix.DeckWinrateTrajectory = CalculateDeckTrajectory(context, scores);

            // Build card performance data for each choice
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var performance = BuildCardPerformance(cardName, context, scores);
                matrix.CardPerformanceData[cardName] = performance;
            }

            // Build metadata enrichment stats
            matrix.MetadataEnrichment = AnalyzeMetadataQuality(cards, scores, matrix.CardPerformanceData);

            // Analyze alignment between scorer and winrate recommendations
            matrix.RecommendationsAlignment = AnalyzeRecommendationAlignment(
                cards, scores, matrix.CardPerformanceData);

            return matrix;
        }

        private DeckWinrateTrajectory CalculateDeckTrajectory(DraftContext context, ScoreResult scores)
        {
            var trajectory = new DeckWinrateTrajectory();
            
            // Get class average from metadata (if available)
            trajectory.ClassAverage = GetClassAverageWinrate(context.HeroClass);
            
            // Calculate current deck's estimated winrate
            double totalWinrate = 0.0;
            int cardCount = 0;
            int aboveAverage = 0;
            int belowAverage = 0;
            
            if (context.CurrentDeck != null && scores?.DeckMetadata != null)
            {
                foreach (var cardName in context.CurrentDeck)
                {
                    var cardData = GetCardFromDeckMetadata(cardName, scores.DeckMetadata);
                    if (cardData != null && cardData.ContainsKey("winrate"))
                    {
                        var winrate = Convert.ToDouble(cardData["winrate"]);
                        totalWinrate += winrate;
                        cardCount++;
                        
                        if (winrate > trajectory.ClassAverage)
                            aboveAverage++;
                        else if (winrate < trajectory.ClassAverage)
                            belowAverage++;
                    }
                }
            }
            
            // Calculate average winrate of current deck
            if (cardCount > 0)
            {
                trajectory.CurrentEstimated = totalWinrate / cardCount;
            }
            else
            {
                trajectory.CurrentEstimated = trajectory.ClassAverage;
            }
            
            trajectory.PicksAboveAverage = aboveAverage;
            trajectory.PicksBelowAverage = belowAverage;
            
            // Determine tier position
            var differential = trajectory.CurrentEstimated - trajectory.ClassAverage;
            if (differential > 5.0)
                trajectory.TierPosition = "EXCELLENT";
            else if (differential > 2.0)
                trajectory.TierPosition = "ABOVE_AVERAGE";
            else if (differential > -2.0)
                trajectory.TierPosition = "AVERAGE";
            else if (differential > -5.0)
                trajectory.TierPosition = "BELOW_AVERAGE";
            else
                trajectory.TierPosition = "POOR";
            
            // Determine trajectory trend based on recent picks
            trajectory.TrajectoryTrend = DetermineTrajectoryTrend(context, scores);
            
            // Calculate confidence interval (simplified)
            double stdDev = Math.Min(5.0, Math.Max(1.0, 10.0 / Math.Sqrt(cardCount + 1)));
            trajectory.ConfidenceInterval = new double[] 
            { 
                trajectory.CurrentEstimated - (1.96 * stdDev),
                trajectory.CurrentEstimated + (1.96 * stdDev)
            };
            
            return trajectory;
        }

        private CardPerformance BuildCardPerformance(string cardName, DraftContext context, ScoreResult scores)
        {
            var performance = new CardPerformance();
            
            // Try to get winrate data from enhanced cards
            var enhancedCard = GetEnhancedCardData(cardName, scores);
            if (enhancedCard != null)
            {
                // Get standalone winrate
                if (enhancedCard.TryGetValue("winrate", out var winrateObj))
                {
                    performance.StandaloneWinrate = Convert.ToDouble(winrateObj);
                }
                
                // Get class-specific winrate
                if (enhancedCard.TryGetValue("class_winrate", out var classWrObj))
                {
                    performance.InClassWinrate = Convert.ToDouble(classWrObj);
                }
                else
                {
                    // Use standalone as fallback
                    performance.InClassWinrate = performance.StandaloneWinrate;
                }
                
                // Get archetype winrate (if available)
                if (enhancedCard.TryGetValue("archetype_winrate", out var archWrObj))
                {
                    performance.InArchetypeWinrate = Convert.ToDouble(archWrObj);
                }
                else
                {
                    // Estimate based on card type and archetype
                    performance.InArchetypeWinrate = EstimateArchetypeWinrate(
                        cardName, enhancedCard, context, scores);
                }
                
                // Calculate synergy bonus
                performance.SynergyBonus = CalculateSynergyBonus(
                    cardName, enhancedCard, context, scores);
                
                // Get games played for confidence
                if (enhancedCard.TryGetValue("games_played", out var gamesObj))
                {
                    performance.GamesPlayed = Convert.ToInt32(gamesObj);
                }
                
                // Determine confidence based on sample size
                if (performance.GamesPlayed >= 10000)
                    performance.Confidence = "HIGH";
                else if (performance.GamesPlayed >= 1000)
                    performance.Confidence = "MEDIUM";
                else
                    performance.Confidence = "LOW";
                
                // Get tier score
                if (enhancedCard.TryGetValue("tier_score", out var tierObj))
                {
                    performance.TierScore = tierObj.ToString();
                }
                else
                {
                    performance.TierScore = WinrateToTier(performance.InClassWinrate);
                }
                
                // Get situational winrates
                if (enhancedCard.TryGetValue("mulligan_winrate", out var mullObj))
                    performance.MulliganWinrate = Convert.ToDouble(mullObj);
                else
                    performance.MulliganWinrate = performance.StandaloneWinrate;
                
                if (enhancedCard.TryGetValue("drawn_winrate", out var drawnObj))
                    performance.DrawnWinrate = Convert.ToDouble(drawnObj);
                else
                    performance.DrawnWinrate = performance.StandaloneWinrate;
                
                if (enhancedCard.TryGetValue("played_winrate", out var playedObj))
                    performance.PlayedWinrate = Convert.ToDouble(playedObj);
                else
                    performance.PlayedWinrate = performance.StandaloneWinrate + 1.0; // Slightly better when played
            }
            else
            {
                // No data available - use defaults
                performance.StandaloneWinrate = 50.0;
                performance.InClassWinrate = 50.0;
                performance.InArchetypeWinrate = 50.0;
                performance.SynergyBonus = "+0.0%";
                performance.Confidence = "LOW";
                performance.GamesPlayed = 0;
                performance.TierScore = "C";
                performance.MulliganWinrate = 50.0;
                performance.DrawnWinrate = 50.0;
                performance.PlayedWinrate = 50.0;
            }
            
            return performance;
        }

        private double EstimateArchetypeWinrate(
            string cardName,
            Dictionary<string, object> enhancedCard,
            DraftContext context,
            ScoreResult scores)
        {
            // Start with class winrate
            double baseWinrate = 50.0;
            if (enhancedCard.TryGetValue("class_winrate", out var classWr))
                baseWinrate = Convert.ToDouble(classWr);
            else if (enhancedCard.TryGetValue("winrate", out var wr))
                baseWinrate = Convert.ToDouble(wr);
            
            // Detect archetype
            var (primary, _, _, _) = DetectArchetype(context, scores);
            
            // Classify card archetype
            var cardArchetype = ClassifyCardArchetype(enhancedCard, cardName);
            
            // Adjust based on alignment
            if (cardArchetype == primary)
            {
                // Card aligns with archetype - boost winrate
                return baseWinrate + 2.5;
            }
            else if (cardArchetype == "neutral")
            {
                // Neutral card - use base
                return baseWinrate;
            }
            else
            {
                // Card conflicts with archetype - reduce winrate
                return baseWinrate - 1.5;
            }
        }

        private string CalculateSynergyBonus(
            string cardName,
            Dictionary<string, object> enhancedCard,
            DraftContext context,
            ScoreResult scores)
        {
            double synergyBonus = 0.0;
            
            if (context.CurrentDeck == null || context.CurrentDeck.Count == 0)
                return "+0.0%";
            
            // Check for tribal synergies
            if (enhancedCard != null && enhancedCard.TryGetValue("race", out var raceObj))
            {
                var race = raceObj?.ToString();
                if (!string.IsNullOrEmpty(race))
                {
                    // Count cards of same race in deck
                    int sameRaceCount = 0;
                    if (scores?.DeckMetadata != null)
                    {
                        foreach (var item in scores.DeckMetadata)
                        {
                            if (item is Dictionary<string, object> card &&
                                card.TryGetValue("race", out var cardRace) &&
                                cardRace?.ToString() == race)
                            {
                                sameRaceCount++;
                            }
                        }
                    }
                    
                    if (sameRaceCount >= 3)
                        synergyBonus += 1.5;
                    else if (sameRaceCount >= 1)
                        synergyBonus += 0.5;
                }
            }
            
            // Check for keyword synergies
            if (enhancedCard != null && enhancedCard.TryGetValue("text", out var textObj))
            {
                var text = textObj?.ToString()?.ToLower() ?? "";
                
                // Battlecry synergies
                if (text.Contains("battlecry"))
                {
                    if (CountKeywordInDeck("battlecry", scores) >= 3)
                        synergyBonus += 1.0;
                }
                
                // Deathrattle synergies
                if (text.Contains("deathrattle"))
                {
                    if (CountKeywordInDeck("deathrattle", scores) >= 2)
                        synergyBonus += 1.2;
                }
                
                // Spell synergies
                if (text.Contains("spell") && GetCardType(enhancedCard) == "minion")
                {
                    int spellCount = CountCardTypeInDeck("spell", context, scores);
                    if (spellCount >= 5)
                        synergyBonus += 1.5;
                }
            }
            
            return synergyBonus >= 0 ? $"+{synergyBonus:F1}%" : $"{synergyBonus:F1}%";
        }

        private int CountKeywordInDeck(string keyword, ScoreResult scores)
        {
            int count = 0;
            if (scores?.DeckMetadata != null)
            {
                foreach (var item in scores.DeckMetadata)
                {
                    if (item is Dictionary<string, object> card &&
                        card.TryGetValue("text", out var textObj))
                    {
                        var text = textObj?.ToString()?.ToLower() ?? "";
                        if (text.Contains(keyword))
                            count++;
                    }
                }
            }
            return count;
        }

        private int CountCardTypeInDeck(string cardType, DraftContext context, ScoreResult scores)
        {
            int count = 0;
            if (scores?.DeckMetadata != null)
            {
                foreach (var item in scores.DeckMetadata)
                {
                    if (item is Dictionary<string, object> card)
                    {
                        var type = GetCardType(card);
                        if (type == cardType)
                            count++;
                    }
                }
            }
            return count;
        }

        private string WinrateToTier(double winrate)
        {
            if (winrate >= 58) return "S";
            if (winrate >= 55) return "A";
            if (winrate >= 52) return "B";
            if (winrate >= 48) return "C";
            if (winrate >= 45) return "D";
            return "F";
        }

        private double GetClassAverageWinrate(string heroClass)
        {
            // These would normally come from data, but we'll use reasonable estimates
            switch (heroClass?.ToUpper())
            {
                case "DEMONHUNTER":
                case "DEMON HUNTER":
                    return 52.5; // Usually strong in arena
                case "PALADIN":
                    return 51.8;
                case "ROGUE":
                    return 51.5;
                case "MAGE":
                    return 51.2;
                case "HUNTER":
                    return 50.8;
                case "DRUID":
                    return 50.5;
                case "WARRIOR":
                    return 50.2;
                case "SHAMAN":
                    return 49.8;
                case "PRIEST":
                    return 49.5;
                case "WARLOCK":
                    return 49.2;
                case "DEATHKNIGHT":
                case "DEATH KNIGHT":
                    return 51.0;
                default:
                    return 50.0;
            }
        }

        private string DetermineTrajectoryTrend(DraftContext context, ScoreResult scores)
        {
            if (context.CurrentDeck == null || context.CurrentDeck.Count < 5)
                return "STABLE"; // Not enough data
            
            // Look at last 5 picks
            int recentPicks = Math.Min(5, context.CurrentDeck.Count);
            double recentAverage = 0.0;
            double olderAverage = 0.0;
            int recentCount = 0;
            int olderCount = 0;
            
            if (scores?.DeckMetadata != null)
            {
                var deckList = scores.DeckMetadata.ToList();
                
                // Calculate recent picks average
                for (int i = deckList.Count - recentPicks; i < deckList.Count; i++)
                {
                    if (i >= 0 && deckList[i] is Dictionary<string, object> card &&
                        card.TryGetValue("winrate", out var wr))
                    {
                        recentAverage += Convert.ToDouble(wr);
                        recentCount++;
                    }
                }
                
                // Calculate older picks average
                for (int i = 0; i < deckList.Count - recentPicks; i++)
                {
                    if (deckList[i] is Dictionary<string, object> card &&
                        card.TryGetValue("winrate", out var wr))
                    {
                        olderAverage += Convert.ToDouble(wr);
                        olderCount++;
                    }
                }
            }
            
            if (recentCount > 0 && olderCount > 0)
            {
                recentAverage /= recentCount;
                olderAverage /= olderCount;
                
                if (recentAverage > olderAverage + 2.0)
                    return "IMPROVING";
                else if (recentAverage < olderAverage - 2.0)
                    return "DECLINING";
            }
            
            return "STABLE";
        }

        private MetadataEnrichment AnalyzeMetadataQuality(
            CardPayload cards,
            ScoreResult scores,
            Dictionary<string, CardPerformance> cardPerformance)
        {
            var enrichment = new MetadataEnrichment();
            
            int cardsWithData = 0;
            int totalGames = 0;
            
            foreach (var kvp in cardPerformance)
            {
                if (kvp.Value.GamesPlayed > 0)
                {
                    cardsWithData++;
                    totalGames += kvp.Value.GamesPlayed;
                }
            }
            
            enrichment.CardsWithData = cardsWithData;
            enrichment.CardsWithoutData = cards.CardNames.Count - cardsWithData;
            
            // Calculate reliability based on data coverage
            enrichment.ReliabilityScore = (double)cardsWithData / cards.CardNames.Count;
            
            // Adjust reliability based on sample sizes
            if (totalGames > 30000)
                enrichment.ReliabilityScore = Math.Min(1.0, enrichment.ReliabilityScore * 1.2);
            else if (totalGames < 3000)
                enrichment.ReliabilityScore *= 0.7;
            
            enrichment.DataSource = "cloud_metadata";
            enrichment.LastUpdated = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd"); // Assume daily updates
            enrichment.TotalGamesAnalyzed = totalGames;
            
            return enrichment;
        }

        private RecommendationsAlignment AnalyzeRecommendationAlignment(
            CardPayload cards,
            ScoreResult scores,
            Dictionary<string, CardPerformance> cardPerformance)
        {
            var alignment = new RecommendationsAlignment();
            
            // Get scorer recommendation
            if (scores != null && scores.RecommendedIndex >= 0 && scores.RecommendedIndex < cards.CardNames.Count)
            {
                alignment.ScorerPick = cards.CardNames[scores.RecommendedIndex];
            }
            
            // Find winrate-based recommendation
            double bestWinrate = 0.0;
            string winratePick = "";
            
            foreach (var kvp in cardPerformance)
            {
                // Use archetype-adjusted winrate for better accuracy
                double effectiveWinrate = kvp.Value.InArchetypeWinrate;
                
                // Parse synergy bonus and add it
                if (!string.IsNullOrEmpty(kvp.Value.SynergyBonus))
                {
                    var bonusStr = kvp.Value.SynergyBonus.Replace("%", "").Replace("+", "");
                    if (double.TryParse(bonusStr, out var bonus))
                    {
                        effectiveWinrate += bonus;
                    }
                }
                
                if (effectiveWinrate > bestWinrate)
                {
                    bestWinrate = effectiveWinrate;
                    winratePick = kvp.Key;
                }
            }
            
            alignment.WinratePick = winratePick;
            
            // Analyze divergence
            if (alignment.ScorerPick == alignment.WinratePick)
            {
                alignment.DivergenceReason = "Scorer and winrate agree";
                alignment.ConfidenceInDivergence = 1.0;
            }
            else
            {
                // Find why they differ
                if (scores != null && scores.Scores != null)
                {
                    var scorerScore = scores.Scores.ContainsKey(alignment.ScorerPick) ? 
                        scores.Scores[alignment.ScorerPick] : 0.0;
                    var winrateScore = scores.Scores.ContainsKey(alignment.WinratePick) ? 
                        scores.Scores[alignment.WinratePick] : 0.0;
                    
                    if (Math.Abs(scorerScore - winrateScore) < 3.0)
                    {
                        alignment.DivergenceReason = "Marginal difference - both are good picks";
                        alignment.ConfidenceInDivergence = 0.3;
                    }
                    else if (scorerScore > winrateScore)
                    {
                        alignment.DivergenceReason = "Scorer values curve fit or coverage over raw winrate";
                        alignment.ConfidenceInDivergence = 0.6;
                    }
                    else
                    {
                        alignment.DivergenceReason = "Winrate data shows hidden strength scorer missed";
                        alignment.ConfidenceInDivergence = 0.7;
                    }
                }
                else
                {
                    alignment.DivergenceReason = "Different evaluation criteria";
                    alignment.ConfidenceInDivergence = 0.5;
                }
            }
            
            // Historical accuracy (simplified - would need tracking over time)
            alignment.HistoricalAccuracy = 0.68; // Winrate typically accurate 68% of the time
            
            return alignment;
        }

        private TextSynergyMatrix BuildTextSynergyMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context)
        {
            var matrix = new TextSynergyMatrix();

            // Analyze keywords in current deck
            matrix.KeywordAnalysis = AnalyzeKeywords(context, scores, cards);

            // Build synergy connections for each card choice
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var connections = AnalyzeSynergyConnections(cardName, context, scores);
                matrix.SynergyConnections[cardName] = connections;
                
                var complexity = AnalyzeTextComplexity(cardName, scores);
                matrix.TextComplexityAnalysis[cardName] = complexity;
            }

            // Identify combos
            matrix.ComboIdentification = IdentifyCombos(cards, context, scores);

            // Analyze mechanical themes
            matrix.MechanicalThemes = AnalyzeMechanicalThemes(context, scores, matrix.KeywordAnalysis);

            return matrix;
        }

        private KeywordAnalysis AnalyzeKeywords(DraftContext context, ScoreResult scores, CardPayload cards)
        {
            var analysis = new KeywordAnalysis();
            
            // Keywords to track
            var trackedKeywords = new List<string> 
            {
                "battlecry", "deathrattle", "taunt", "divine shield", "lifesteal",
                "rush", "charge", "windfury", "discover", "secret", "spell damage",
                "combo", "overload", "inspire", "adapt", "echo", "magnetic",
                "reborn", "quest", "sidequest", "outcast", "spellburst", "corrupt",
                "frenzy", "tradeable", "honorable kill", "colossal", "dredge",
                "infuse", "finale", "overheal", "forge", "mini", "quickdraw",
                "excavate", "manathirst", "undead", "corpse", "blood rune"
            };

            // Count keywords in current deck
            if (scores?.DeckMetadata != null)
            {
                foreach (var item in scores.DeckMetadata)
                {
                    if (item is Dictionary<string, object> card)
                    {
                        var text = GetCardText(card);
                        foreach (var keyword in trackedKeywords)
                        {
                            if (text.Contains(keyword))
                            {
                                if (!analysis.DeckKeywords.ContainsKey(keyword))
                                    analysis.DeckKeywords[keyword] = 0;
                                analysis.DeckKeywords[keyword]++;
                            }
                        }
                    }
                }
            }

            // Analyze keywords on card choices
            foreach (var cardName in cards.CardNames)
            {
                var keywords = new List<string>();
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                if (enhancedCard != null)
                {
                    var text = GetCardText(enhancedCard);
                    foreach (var keyword in trackedKeywords)
                    {
                        if (text.Contains(keyword))
                        {
                            keywords.Add(keyword);
                        }
                    }
                }
                analysis.ChoiceKeywords[cardName] = keywords;
            }

            // Calculate keyword density
            int totalCards = context.CurrentDeck?.Count ?? 0;
            if (totalCards > 0)
            {
                foreach (var kvp in analysis.DeckKeywords)
                {
                    analysis.KeywordDensity[kvp.Key] = (double)kvp.Value / totalCards;
                }
            }

            // Identify dominant mechanics (keywords with 3+ cards)
            foreach (var kvp in analysis.DeckKeywords)
            {
                if (kvp.Value >= 3)
                {
                    analysis.DominantMechanics.Add(kvp.Key);
                }
            }

            // Identify missing enablers
            analysis.MissingEnablers = IdentifyMissingEnablers(analysis.DeckKeywords, context.HeroClass);

            // Identify keyword chains
            analysis.KeywordChains = IdentifyKeywordChains(analysis.DeckKeywords, context, scores);

            return analysis;
        }

        private List<string> IdentifyMissingEnablers(Dictionary<string, int> deckKeywords, string heroClass)
        {
            var missing = new List<string>();

            // Check for keywords that need enablers
            if (deckKeywords.ContainsKey("secret") && deckKeywords["secret"] >= 2)
            {
                if (!deckKeywords.ContainsKey("secret synergy"))
                    missing.Add("secret_synergy_cards");
            }

            if (deckKeywords.ContainsKey("deathrattle") && deckKeywords["deathrattle"] >= 3)
            {
                if (!deckKeywords.ContainsKey("deathrattle trigger"))
                    missing.Add("deathrattle_triggers");
            }

            if (deckKeywords.ContainsKey("spell damage") && deckKeywords["spell damage"] >= 2)
            {
                if (!deckKeywords.ContainsKey("damage spell"))
                    missing.Add("damage_spells");
            }

            if (deckKeywords.ContainsKey("battlecry") && deckKeywords["battlecry"] >= 5)
            {
                missing.Add("battlecry_multipliers"); // Cards like Brann
            }

            // Class-specific enablers
            if (heroClass?.ToUpper() == "ROGUE" && deckKeywords.ContainsKey("combo") && deckKeywords["combo"] >= 2)
            {
                if (!deckKeywords.ContainsKey("cheap spell"))
                    missing.Add("cheap_combo_activators");
            }

            return missing;
        }

        private List<KeywordChain> IdentifyKeywordChains(
            Dictionary<string, int> deckKeywords,
            DraftContext context,
            ScoreResult scores)
        {
            var chains = new List<KeywordChain>();

            // Battlecry chains
            if (deckKeywords.ContainsKey("battlecry") && deckKeywords["battlecry"] >= 3)
            {
                chains.Add(new KeywordChain
                {
                    Chain = new List<string> { "battlecry", "bounce", "battlecry" },
                    Strength = deckKeywords["battlecry"] * 0.3,
                    Description = "Battlecry value through bounce effects"
                });
            }

            // Deathrattle chains
            if (deckKeywords.ContainsKey("deathrattle") && deckKeywords["deathrattle"] >= 2)
            {
                chains.Add(new KeywordChain
                {
                    Chain = new List<string> { "deathrattle", "trigger", "value" },
                    Strength = deckKeywords["deathrattle"] * 0.4,
                    Description = "Deathrattle value generation"
                });
            }

            // Spell synergy chains
            int spellCount = CountCardTypeInDeck("spell", context, scores);
            if (spellCount >= 5)
            {
                chains.Add(new KeywordChain
                {
                    Chain = new List<string> { "spell", "spell_damage", "removal" },
                    Strength = Math.Min(1.0, spellCount * 0.15),
                    Description = "Spell-based control"
                });
            }

            // Divine Shield chains
            if (deckKeywords.ContainsKey("divine shield") && deckKeywords["divine shield"] >= 2)
            {
                chains.Add(new KeywordChain
                {
                    Chain = new List<string> { "divine_shield", "buff", "trade" },
                    Strength = deckKeywords["divine shield"] * 0.35,
                    Description = "Divine shield tempo"
                });
            }

            return chains;
        }

        private SynergyConnections AnalyzeSynergyConnections(
            string cardName,
            DraftContext context,
            ScoreResult scores)
        {
            var connections = new SynergyConnections();
            var enhancedCard = GetEnhancedCardData(cardName, scores);
            
            if (enhancedCard == null)
                return connections;

            var cardText = GetCardText(enhancedCard);
            var cardType = GetCardType(enhancedCard);
            var cardRace = GetCardRace(enhancedCard);

            // Find cards that synergize
            if (context.CurrentDeck != null && scores?.DeckMetadata != null)
            {
                foreach (var deckCard in context.CurrentDeck)
                {
                    var deckCardData = GetCardFromDeckMetadata(deckCard, scores.DeckMetadata);
                    if (deckCardData != null)
                    {
                        var synergy = CalculateCardSynergy(
                            cardText, cardType, cardRace,
                            GetCardText(deckCardData), 
                            GetCardType(deckCardData),
                            GetCardRace(deckCardData),
                            deckCard);
                        
                        if (synergy.score > 0.2)
                        {
                            connections.SynergizesWith.Add(deckCard);
                            connections.NetSynergy += synergy.score;
                            
                            if (synergy.isCombo)
                                connections.ComboPieces.Add(deckCard);
                        }
                        else if (synergy.score < -0.2)
                        {
                            connections.AntiSynergy.Add(deckCard);
                            connections.NetSynergy += synergy.score;
                        }
                    }
                }
            }

            // Normalize net synergy to -1 to +1 scale
            int deckSize = context.CurrentDeck?.Count ?? 1;
            connections.NetSynergy = Math.Max(-1.0, Math.Min(1.0, connections.NetSynergy / Math.Max(1, deckSize / 5)));

            // Determine synergy type
            if (cardRace != "none" && connections.SynergizesWith.Count > 0)
            {
                connections.SynergyType = "TRIBAL";
            }
            else if (cardText.Contains("battlecry") || cardText.Contains("deathrattle") || 
                     cardText.Contains("spell damage"))
            {
                connections.SynergyType = "KEYWORD";
            }
            else if (connections.ComboPieces.Count > 0)
            {
                connections.SynergyType = "COMBO";
            }
            else if (connections.SynergizesWith.Count > 0)
            {
                connections.SynergyType = "MECHANICAL";
            }

            // Determine power level
            if (connections.NetSynergy > 0.7)
                connections.PowerLevel = "EXTREME";
            else if (connections.NetSynergy > 0.5)
                connections.PowerLevel = "HIGH";
            else if (connections.NetSynergy > 0.2)
                connections.PowerLevel = "MEDIUM";
            else
                connections.PowerLevel = "LOW";

            return connections;
        }

        private (double score, bool isCombo) CalculateCardSynergy(
            string card1Text, string card1Type, string card1Race,
            string card2Text, string card2Type, string card2Race,
            string card2Name)
        {
            double synergy = 0.0;
            bool isCombo = false;

            // Tribal synergies
            if (card1Race != "none" && card1Race == card2Race)
            {
                synergy += 0.3;
            }

            // Battlecry synergies
            if (card1Text.Contains("battlecry"))
            {
                if (card2Text.Contains("battlecry"))
                    synergy += 0.2;
                if (card2Text.Contains("your battlecries trigger twice"))
                {
                    synergy += 0.8;
                    isCombo = true;
                }
            }

            // Deathrattle synergies
            if (card1Text.Contains("deathrattle"))
            {
                if (card2Text.Contains("deathrattle"))
                    synergy += 0.25;
                if (card2Text.Contains("trigger") && card2Text.Contains("deathrattle"))
                {
                    synergy += 0.7;
                    isCombo = true;
                }
            }

            // Spell synergies
            if (card1Type == "spell")
            {
                if (card2Text.Contains("whenever you cast a spell"))
                {
                    synergy += 0.4;
                    isCombo = true;
                }
                if (card2Text.Contains("spell damage"))
                    synergy += 0.3;
                if (card2Text.Contains("costs (1) less") && card2Text.Contains("spell"))
                    synergy += 0.35;
            }

            // Secret synergies
            if (card1Text.Contains("secret"))
            {
                if (card2Text.Contains("secret"))
                    synergy += 0.3;
                if (card2Text.Contains("whenever a secret"))
                {
                    synergy += 0.6;
                    isCombo = true;
                }
            }

            // Divine Shield synergies
            if (card1Text.Contains("divine shield"))
            {
                if (card2Text.Contains("divine shield"))
                    synergy += 0.2;
                if (card2Text.Contains("give") && card2Text.Contains("divine shield"))
                    synergy += 0.4;
            }

            // Taunt synergies
            if (card1Text.Contains("taunt"))
            {
                if (card2Text.Contains("taunt"))
                    synergy += 0.15;
                if (card2Text.Contains("give") && card2Text.Contains("taunt"))
                    synergy += 0.25;
            }

            // Buff synergies
            if (card1Type == "minion" && card2Text.Contains("give a minion"))
            {
                synergy += 0.2;
            }

            // Anti-synergies
            if (card1Text.Contains("the only") && card2Type == card1Type)
            {
                synergy -= 0.5; // "If this is the only X" cards
            }
            
            if (card1Text.Contains("no duplicates") && card2Name == card1Text)
            {
                synergy -= 1.0; // Highlander anti-synergy
            }

            return (synergy, isCombo);
        }

        private TextComplexity AnalyzeTextComplexity(string cardName, ScoreResult scores)
        {
            var complexity = new TextComplexity();
            var enhancedCard = GetEnhancedCardData(cardName, scores);
            
            if (enhancedCard == null)
            {
                complexity.Complexity = "simple";
                complexity.SetupDifficulty = "EASY";
                complexity.ReliabilityScore = 0.9;
                return complexity;
            }

            var text = GetCardText(enhancedCard);
            
            // Count conditions
            var conditions = new List<string>();
            
            if (text.Contains("if you"))
                conditions.Add("conditional_trigger");
            if (text.Contains("while"))
                conditions.Add("state_requirement");
            if (text.Contains("for each"))
                conditions.Add("scaling_effect");
            if (text.Contains("whenever"))
                conditions.Add("reactive_trigger");
            if (text.Contains("after"))
                conditions.Add("timing_requirement");
            if (text.Contains("costs (") && text.Contains(") less"))
                conditions.Add("cost_reduction");
            if (text.Contains("holding"))
                conditions.Add("hand_requirement");
            if (text.Contains("if you control"))
                conditions.Add("board_requirement");
            if (text.Contains("at the end of"))
                conditions.Add("delayed_effect");
            if (text.Contains("choose one"))
                conditions.Add("modal_choice");
            
            complexity.ConditionsRequired = conditions;

            // Determine complexity level
            if (conditions.Count == 0)
            {
                complexity.Complexity = "simple";
                complexity.SetupDifficulty = "EASY";
                complexity.ReliabilityScore = 0.95;
            }
            else if (conditions.Count == 1)
            {
                complexity.Complexity = "conditional";
                complexity.SetupDifficulty = "MODERATE";
                complexity.ReliabilityScore = 0.7;
            }
            else if (conditions.Count <= 3)
            {
                complexity.Complexity = "complex";
                complexity.SetupDifficulty = "HARD";
                complexity.ReliabilityScore = 0.5;
            }
            else
            {
                complexity.Complexity = "convoluted";
                complexity.SetupDifficulty = "EXTREME";
                complexity.ReliabilityScore = 0.3;
            }

            // Adjust for specific easy conditions
            if (text.Contains("battlecry") && conditions.Count <= 1)
            {
                complexity.ReliabilityScore += 0.2; // Battlecries are reliable
                complexity.SetupDifficulty = "EASY";
            }
            
            if (text.Contains("deathrattle") && conditions.Count <= 1)
            {
                complexity.ReliabilityScore += 0.15; // Deathrattles usually trigger
            }

            // Evaluate payoff
            if (text.Contains("destroy") || text.Contains("deal") && text.Contains("damage"))
                complexity.PayoffRating = "HIGH";
            else if (text.Contains("draw") || text.Contains("discover"))
                complexity.PayoffRating = "MEDIUM";
            else if (text.Contains("give") || text.Contains("+"))
                complexity.PayoffRating = "MEDIUM";
            else
                complexity.PayoffRating = "LOW";

            // Extreme payoffs
            if (text.Contains("destroy all") || text.Contains("win the game") || 
                text.Contains("summon") && text.Contains("copy"))
                complexity.PayoffRating = "EXTREME";

            return complexity;
        }

        private ComboIdentification IdentifyCombos(CardPayload cards, DraftContext context, ScoreResult scores)
        {
            var combos = new ComboIdentification();
            
            // Look for existing combos in deck
            if (context.CurrentDeck != null && scores?.DeckMetadata != null)
            {
                // Check for battlecry combos
                var battlecries = new List<string>();
                var deathrattles = new List<string>();
                var spells = new List<string>();
                var secrets = new List<string>();
                
                foreach (var cardName in context.CurrentDeck)
                {
                    var cardData = GetCardFromDeckMetadata(cardName, scores.DeckMetadata);
                    if (cardData != null)
                    {
                        var text = GetCardText(cardData);
                        if (text.Contains("battlecry"))
                            battlecries.Add(cardName);
                        if (text.Contains("deathrattle"))
                            deathrattles.Add(cardName);
                        if (GetCardType(cardData) == "spell")
                            spells.Add(cardName);
                        if (text.Contains("secret"))
                            secrets.Add(cardName);
                    }
                }

                // Identify battlecry combos
                if (battlecries.Count >= 3)
                {
                    combos.ExistingCombos.Add(new IdentifiedCombo
                    {
                        Name = "Battlecry Value Chain",
                        Cards = battlecries.Take(3).ToList(),
                        Type = "ENGINE",
                        PowerLevel = Math.Min(7.0, battlecries.Count * 1.5),
                        Consistency = 0.7,
                        Description = "Multiple battlecries for consistent value"
                    });
                }

                // Identify spell synergy combos
                if (spells.Count >= 5)
                {
                    combos.ExistingCombos.Add(new IdentifiedCombo
                    {
                        Name = "Spell Synergy Package",
                        Cards = spells.Take(5).ToList(),
                        Type = "ENGINE",
                        PowerLevel = Math.Min(8.0, spells.Count * 1.2),
                        Consistency = 0.6,
                        Description = "Critical mass of spells for synergies"
                    });
                }
            }

            // Check what combos card choices would enable
            foreach (var cardName in cards.CardNames)
            {
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                if (enhancedCard != null)
                {
                    var text = GetCardText(enhancedCard);
                    
                    // Check for combo enablers
                    if (text.Contains("your battlecries trigger twice"))
                    {
                        combos.PotentialCombos.Add(new IdentifiedCombo
                        {
                            Name = "Double Battlecry Engine",
                            Cards = new List<string> { cardName },
                            Type = "ENGINE",
                            PowerLevel = 8.5,
                            Consistency = 0.8,
                            Description = "Doubles all battlecry value"
                        });
                    }
                    
                    if (text.Contains("whenever you cast a spell") && text.Contains("draw"))
                    {
                        combos.PotentialCombos.Add(new IdentifiedCombo
                        {
                            Name = "Spell Draw Engine",
                            Cards = new List<string> { cardName },
                            Type = "ENGINE",
                            PowerLevel = 7.0,
                            Consistency = 0.6,
                            Description = "Card draw through spells"
                        });
                    }
                }
            }

            // Calculate combo density
            int comboCards = combos.ExistingCombos.Sum(c => c.Cards.Count);
            int deckSize = context.CurrentDeck?.Count ?? 1;
            combos.ComboDensity = Math.Min(1.0, (double)comboCards / deckSize);

            // Determine reliability
            if (combos.ExistingCombos.Count > 0)
            {
                var avgConsistency = combos.ExistingCombos.Average(c => c.Consistency);
                if (avgConsistency > 0.7)
                    combos.ComboReliability = "HIGH";
                else if (avgConsistency > 0.5)
                    combos.ComboReliability = "MODERATE";
                else
                    combos.ComboReliability = "LOW";
            }

            // Identify missing pieces
            if (context.CurrentDeck != null)
            {
                // Check for incomplete combos
                var hasBattlecries = context.CurrentDeck.Count(c => 
                {
                    var data = GetCardFromDeckMetadata(c, scores?.DeckMetadata);
                    return data != null && GetCardText(data).Contains("battlecry");
                }) >= 3;
                
                if (hasBattlecries)
                {
                    combos.MissingPieces.Add("battlecry_multiplier");
                }
                
                var hasSpells = context.CurrentDeck.Count(c =>
                {
                    var data = GetCardFromDeckMetadata(c, scores?.DeckMetadata);
                    return data != null && GetCardType(data) == "spell";
                }) >= 4;
                
                if (hasSpells)
                {
                    combos.MissingPieces.Add("spell_payoff_card");
                }
            }

            return combos;
        }

        private MechanicalThemes AnalyzeMechanicalThemes(
            DraftContext context,
            ScoreResult scores,
            KeywordAnalysis keywordAnalysis)
        {
            var themes = new MechanicalThemes();
            
            // Identify primary theme from dominant keywords
            if (keywordAnalysis.DominantMechanics.Count > 0)
            {
                themes.PrimaryTheme = keywordAnalysis.DominantMechanics[0];
                themes.CardsSupportingPrimary = keywordAnalysis.DeckKeywords.ContainsKey(themes.PrimaryTheme) ?
                    keywordAnalysis.DeckKeywords[themes.PrimaryTheme] : 0;
            }
            
            if (keywordAnalysis.DominantMechanics.Count > 1)
            {
                themes.SecondaryTheme = keywordAnalysis.DominantMechanics[1];
                themes.CardsSupportingSecondary = keywordAnalysis.DeckKeywords.ContainsKey(themes.SecondaryTheme) ?
                    keywordAnalysis.DeckKeywords[themes.SecondaryTheme] : 0;
            }

            // Calculate theme coherence
            int totalCards = context.CurrentDeck?.Count ?? 0;
            if (totalCards > 0)
            {
                int themeCards = themes.CardsSupportingPrimary + themes.CardsSupportingSecondary;
                themes.ThemeCoherence = Math.Min(1.0, (double)themeCards / totalCards);
            }

            // Identify theme gaps
            if (themes.PrimaryTheme == "battlecry" && themes.CardsSupportingPrimary >= 3)
            {
                themes.ThemeGaps.Add("battlecry_multiplier");
                themes.ThemeGaps.Add("bounce_effects");
            }
            
            if (themes.PrimaryTheme == "deathrattle" && themes.CardsSupportingPrimary >= 3)
            {
                themes.ThemeGaps.Add("deathrattle_triggers");
                themes.ThemeGaps.Add("resurrection_effects");
            }
            
            if (themes.PrimaryTheme == "spell damage" && themes.CardsSupportingPrimary >= 2)
            {
                themes.ThemeGaps.Add("damage_spells");
                themes.ThemeGaps.Add("spell_generation");
            }
            
            if (themes.PrimaryTheme == "divine shield" && themes.CardsSupportingPrimary >= 2)
            {
                themes.ThemeGaps.Add("buff_cards");
                themes.ThemeGaps.Add("divine_shield_synergy");
            }

            return themes;
        }

        private string GetCardText(Dictionary<string, object> card)
        {
            if (card != null && card.TryGetValue("text", out var textObj))
                return textObj?.ToString()?.ToLower() ?? "";
            return "";
        }

        private string GetCardRace(Dictionary<string, object> card)
        {
            if (card != null && card.TryGetValue("race", out var raceObj))
                return raceObj?.ToString()?.ToLower() ?? "none";
            return "none";
        }

        private bool HasHighRarityCards(CardPayload cards, ScoreResult scores)
        {
            if (scores?.EnhancedCards == null)
                return false;

            foreach (var cardName in cards.CardNames)
            {
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                if (enhancedCard != null)
                {
                    var rarity = GetCardRarity(enhancedCard);
                    if (rarity == "legendary" || rarity == "epic")
                        return true;
                }
            }
            return false;
        }

        private string GetCardRarity(Dictionary<string, object> card)
        {
            if (card != null && card.TryGetValue("rarity", out var rarityObj))
                return rarityObj?.ToString()?.ToLower() ?? "common";
            return "common";
        }

        private RarityPowerMatrix BuildRarityPowerMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context)
        {
            var matrix = new RarityPowerMatrix();

            // Analyze rarity offering
            matrix.RarityOffering = AnalyzeRarityOffering(cards, scores, context);

            // Analyze each card's rarity value
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var analysis = AnalyzeRarityValue(cardName, scores, context);
                matrix.RarityAnalysis[cardName] = analysis;
            }

            // Calculate opportunity cost
            matrix.OpportunityCost = CalculateOpportunityCost(
                cards, scores, context, matrix.RarityOffering, matrix.RarityAnalysis);

            // Track legendary history
            matrix.LegendaryTracking = TrackLegendaryHistory(context, cards, scores);

            // Assess power levels
            matrix.PowerLevelAssessment = AssessPowerLevels(
                cards, scores, matrix.RarityAnalysis);

            return matrix;
        }

        private RarityOffering AnalyzeRarityOffering(
            CardPayload cards,
            ScoreResult scores,
            DraftContext context)
        {
            var offering = new RarityOffering();

            foreach (var cardName in cards.CardNames)
            {
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                if (enhancedCard != null)
                {
                    var rarity = GetCardRarity(enhancedCard);
                    
                    switch (rarity)
                    {
                        case "legendary":
                            offering.ContainsLegendary = true;
                            offering.LegendaryCount++;
                            break;
                        case "epic":
                            offering.ContainsEpic = true;
                            offering.EpicCount++;
                            break;
                        case "rare":
                            offering.RareCount++;
                            break;
                    }

                    // Check for class card rarity bonus
                    if (enhancedCard.TryGetValue("card_class", out var classObj))
                    {
                        var cardClass = classObj?.ToString();
                        if (cardClass == context.HeroClass && rarity != "common")
                        {
                            offering.RarityBonusActive = true;
                        }
                    }
                }
            }

            // Determine offering quality
            if (offering.LegendaryCount >= 2)
                offering.OfferingQuality = "PREMIUM";
            else if (offering.LegendaryCount >= 1 || offering.EpicCount >= 2)
                offering.OfferingQuality = "HIGH";
            else if (offering.EpicCount >= 1 || offering.RareCount >= 2)
                offering.OfferingQuality = "STANDARD";
            else
                offering.OfferingQuality = "WEAK";

            return offering;
        }

        private RarityAnalysis AnalyzeRarityValue(
            string cardName,
            ScoreResult scores,
            DraftContext context)
        {
            var analysis = new RarityAnalysis();
            var enhancedCard = GetEnhancedCardData(cardName, scores);
            
            if (enhancedCard == null)
                return analysis;

            analysis.Rarity = GetCardRarity(enhancedCard);
            
            // Get power level from scores or winrate
            if (scores?.Scores != null && scores.Scores.ContainsKey(cardName))
            {
                // Convert score to 1-10 scale
                var score = scores.Scores[cardName];
                analysis.PowerLevel = Math.Max(1, Math.Min(10, score / 10.0));
            }
            else if (enhancedCard.TryGetValue("winrate", out var wrObj))
            {
                var winrate = Convert.ToDouble(wrObj);
                analysis.PowerLevel = (winrate - 45) / 5.0; // 50% = 5.0, 55% = 6.0, etc.
            }

            // Analyze replaceability based on rarity and effect
            var text = GetCardText(enhancedCard);
            analysis.UniqueEffect = HasUniqueEffect(text, analysis.Rarity);
            
            if (analysis.Rarity == "legendary")
            {
                if (analysis.UniqueEffect || text.Contains("start of game") || 
                    text.Contains("quest") || text.Contains("hero power"))
                {
                    analysis.Replaceability = "IRREPLACEABLE";
                }
                else if (analysis.PowerLevel >= 8.0)
                {
                    analysis.Replaceability = "LOW";
                }
                else
                {
                    analysis.Replaceability = "MEDIUM";
                }
            }
            else if (analysis.Rarity == "epic")
            {
                analysis.Replaceability = analysis.UniqueEffect ? "LOW" : "MEDIUM";
            }
            else
            {
                analysis.Replaceability = "HIGH";
            }

            // Check if build-around card
            analysis.BuildAround = IsBuildAroundCard(text, analysis.Rarity);

            // Assess immediate impact
            if (text.Contains("battlecry") || text.Contains("charge") || 
                text.Contains("rush") || text.Contains("taunt"))
            {
                analysis.ImmediateImpact = "HIGH";
            }
            else if (text.Contains("deathrattle") || text.Contains("end of turn"))
            {
                analysis.ImmediateImpact = "MEDIUM";
            }
            else if (text.Contains("start of your turn") || text.Contains("inspire"))
            {
                analysis.ImmediateImpact = "LOW";
            }
            
            if (text.Contains("destroy") || text.Contains("deal") && text.Contains("damage"))
            {
                analysis.ImmediateImpact = "HIGH";
            }

            // Value threshold assessment
            if (analysis.Rarity == "legendary")
            {
                if (analysis.PowerLevel >= 7.5)
                    analysis.ValueThreshold = "EXCEEDED";
                else if (analysis.PowerLevel >= 6.0)
                    analysis.ValueThreshold = "MET";
                else if (analysis.PowerLevel >= 4.5)
                    analysis.ValueThreshold = "BELOW";
                else
                    analysis.ValueThreshold = "FAR_BELOW";
            }
            else if (analysis.Rarity == "epic")
            {
                if (analysis.PowerLevel >= 6.5)
                    analysis.ValueThreshold = "EXCEEDED";
                else if (analysis.PowerLevel >= 5.0)
                    analysis.ValueThreshold = "MET";
                else
                    analysis.ValueThreshold = "BELOW";
            }
            else
            {
                // Commons and rares have lower thresholds
                if (analysis.PowerLevel >= 5.5)
                    analysis.ValueThreshold = "EXCEEDED";
                else if (analysis.PowerLevel >= 4.0)
                    analysis.ValueThreshold = "MET";
                else
                    analysis.ValueThreshold = "BELOW";
            }

            // Standalone vs synergy rating
            analysis.StandaloneRating = analysis.PowerLevel;
            
            // Check for synergies with deck
            double synergyBonus = 0.0;
            if (context.CurrentDeck != null)
            {
                // Check tribal synergies
                var cardRace = GetCardRace(enhancedCard);
                if (cardRace != "none")
                {
                    int tribeCount = CountTribalCardsInDeck(cardRace, context, scores);
                    if (tribeCount >= 3)
                        synergyBonus += 1.5;
                    else if (tribeCount >= 1)
                        synergyBonus += 0.5;
                }

                // Check keyword synergies
                if (text.Contains("battlecry"))
                {
                    int battlecryCount = CountKeywordInDeck("battlecry", scores);
                    if (battlecryCount >= 3)
                        synergyBonus += 1.0;
                }
                
                if (text.Contains("spell") && GetCardType(enhancedCard) == "minion")
                {
                    int spellCount = CountCardTypeInDeck("spell", context, scores);
                    if (spellCount >= 5)
                        synergyBonus += 1.2;
                }
            }
            
            analysis.SynergyRating = Math.Min(10.0, analysis.StandaloneRating + synergyBonus);

            return analysis;
        }

        private bool HasUniqueEffect(string text, string rarity)
        {
            // Unique effects that can't be replicated
            var uniqueKeywords = new List<string>
            {
                "start of game", "quest", "hero power", "costs (0)",
                "destroy all", "summon a copy", "shuffle", "transform",
                "recruit", "can't be targeted", "immune", "dormant",
                "invoke", "double", "triple", "infinite", "permanent"
            };

            foreach (var keyword in uniqueKeywords)
            {
                if (text.Contains(keyword))
                    return true;
            }

            // Legendaries often have unique effects
            if (rarity == "legendary" && 
                (text.Contains("all") || text.Contains("every") || text.Contains("whenever")))
            {
                return true;
            }

            return false;
        }

        private bool IsBuildAroundCard(string text, string rarity)
        {
            // Cards that require deck building consideration
            var buildAroundKeywords = new List<string>
            {
                "quest", "if your deck has no duplicates", "start of game",
                "costs (1) less", "whenever you", "after you", "for each",
                "all your", "your hero power", "secrets", "spells"
            };

            foreach (var keyword in buildAroundKeywords)
            {
                if (text.Contains(keyword))
                    return true;
            }

            // High-cost legendaries often need deck support
            if (rarity == "legendary" && text.Contains("costs (8)") || 
                text.Contains("costs (9)") || text.Contains("costs (10)"))
            {
                return true;
            }

            return false;
        }

        private int CountTribalCardsInDeck(string race, DraftContext context, ScoreResult scores)
        {
            int count = 0;
            if (scores?.DeckMetadata != null)
            {
                foreach (var item in scores.DeckMetadata)
                {
                    if (item is Dictionary<string, object> card &&
                        card.TryGetValue("race", out var raceObj) &&
                        raceObj?.ToString()?.ToLower() == race)
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        private OpportunityCost CalculateOpportunityCost(
            CardPayload cards,
            ScoreResult scores,
            DraftContext context,
            RarityOffering offering,
            Dictionary<string, RarityAnalysis> rarityAnalysis)
        {
            var cost = new OpportunityCost();
            
            // Calculate remaining picks
            cost.LegendaryPicksRemaining = 30 - context.PickNumber;
            
            // Expected legendary offerings (roughly 1 per 10 picks, with 3 choices each)
            cost.ExpectedLegendaryOfferings = Math.Max(0, (cost.LegendaryPicksRemaining / 10.0) * 0.85);
            
            // Assess current legendary quality
            string bestLegendary = null;
            double bestLegendaryPower = 0.0;
            
            foreach (var kvp in rarityAnalysis)
            {
                if (kvp.Value.Rarity == "legendary")
                {
                    if (kvp.Value.PowerLevel > bestLegendaryPower)
                    {
                        bestLegendaryPower = kvp.Value.PowerLevel;
                        bestLegendary = kvp.Key;
                    }
                }
            }
            
            if (bestLegendaryPower >= 8.0)
                cost.CurrentLegendaryQuality = "EXCEPTIONAL";
            else if (bestLegendaryPower >= 6.5)
                cost.CurrentLegendaryQuality = "GOOD";
            else if (bestLegendaryPower >= 5.0)
                cost.CurrentLegendaryQuality = "AVERAGE";
            else
                cost.CurrentLegendaryQuality = "POOR";
            
            // Assess replacement difficulty
            if (offering.ContainsLegendary)
            {
                var legendary = rarityAnalysis.Values.FirstOrDefault(r => r.Rarity == "legendary");
                if (legendary != null)
                {
                    if (legendary.Replaceability == "IRREPLACEABLE")
                        cost.ReplacementDifficulty = "IMPOSSIBLE";
                    else if (legendary.UniqueEffect || legendary.BuildAround)
                        cost.ReplacementDifficulty = "HARD";
                    else if (legendary.PowerLevel >= 7.0)
                        cost.ReplacementDifficulty = "MODERATE";
                    else
                        cost.ReplacementDifficulty = "EASY";
                }
            }
            
            // Determine power vs consistency tradeoff
            int legendariesInDeck = GetLegendaryCountInDeck(context, scores);
            if (legendariesInDeck >= 3)
            {
                cost.PowerVsConsistency = "CONSISTENCY_FOCUSED";
            }
            else if (legendariesInDeck >= 2)
            {
                cost.PowerVsConsistency = "BALANCED";
            }
            else
            {
                cost.PowerVsConsistency = "POWER_FOCUSED";
            }
            
            // Risk assessment
            if (offering.ContainsLegendary)
            {
                var legendary = rarityAnalysis.Values.FirstOrDefault(r => r.Rarity == "legendary");
                if (legendary != null)
                {
                    if (legendary.BuildAround && context.PickNumber > 15)
                    {
                        cost.RiskAssessment = "HIGH_RISK"; // Hard to build around late
                    }
                    else if (legendary.ImmediateImpact == "LOW" && legendary.PowerLevel < 6.0)
                    {
                        cost.RiskAssessment = "HIGH_RISK";
                    }
                    else if (legendary.PowerLevel >= 7.0 && legendary.ImmediateImpact != "LOW")
                    {
                        cost.RiskAssessment = "LOW_RISK";
                    }
                    else
                    {
                        cost.RiskAssessment = "ACCEPTABLE";
                    }
                }
            }
            
            // Final recommendation
            if (offering.ContainsLegendary)
            {
                if (cost.CurrentLegendaryQuality == "EXCEPTIONAL" || 
                    (cost.CurrentLegendaryQuality == "GOOD" && cost.RiskAssessment != "HIGH_RISK"))
                {
                    cost.Recommendation = "MUST_PICK";
                }
                else if (cost.CurrentLegendaryQuality == "GOOD" || 
                    (cost.CurrentLegendaryQuality == "AVERAGE" && legendariesInDeck < 2))
                {
                    cost.Recommendation = "RECOMMENDED";
                }
                else if (cost.CurrentLegendaryQuality == "POOR" || cost.RiskAssessment == "HIGH_RISK")
                {
                    cost.Recommendation = "AVOID";
                }
                else
                {
                    cost.Recommendation = "NEUTRAL";
                }
            }
            else if (offering.ContainsEpic)
            {
                var epic = rarityAnalysis.Values.FirstOrDefault(r => r.Rarity == "epic");
                if (epic != null && epic.PowerLevel >= 6.5)
                    cost.Recommendation = "RECOMMENDED";
                else
                    cost.Recommendation = "NEUTRAL";
            }
            
            return cost;
        }

        private int GetLegendaryCountInDeck(DraftContext context, ScoreResult scores)
        {
            int count = 0;
            if (context.CurrentDeck != null && scores?.DeckMetadata != null)
            {
                foreach (var cardName in context.CurrentDeck)
                {
                    var cardData = GetCardFromDeckMetadata(cardName, scores.DeckMetadata);
                    if (cardData != null && GetCardRarity(cardData) == "legendary")
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        private LegendaryTracking TrackLegendaryHistory(
            DraftContext context,
            CardPayload cards,
            ScoreResult scores)
        {
            var tracking = new LegendaryTracking();
            
            // Count legendaries in current offering
            foreach (var cardName in cards.CardNames)
            {
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                if (enhancedCard != null && GetCardRarity(enhancedCard) == "legendary")
                {
                    tracking.LegendariesSeen++;
                }
            }
            
            // Count legendaries in deck
            tracking.LegendariesPicked = GetLegendaryCountInDeck(context, scores);
            
            // Track legendary group encounters (simplified - would need session tracking)
            if (tracking.LegendariesSeen > 0)
            {
                tracking.LegendaryGroupsEncountered = 1; // Current offering
                tracking.PickNumbers.Add(context.PickNumber);
            }
            
            // Estimate total groups encountered based on picks and probability
            int totalPicks = context.PickNumber;
            tracking.LegendaryGroupsEncountered += (int)(totalPicks / 10.0 * 0.85);
            
            // Determine quality trend
            if (context.CurrentDeck != null && context.CurrentDeck.Count >= 10)
            {
                // Look at recent legendary quality (simplified)
                tracking.QualityTrend = "STABLE";
                
                // Check if we have high-quality legendaries
                if (tracking.LegendariesPicked > 0 && scores?.DeckMetadata != null)
                {
                    double avgLegendaryWinrate = 0;
                    int legendaryCount = 0;
                    
                    foreach (var item in scores.DeckMetadata)
                    {
                        if (item is Dictionary<string, object> card)
                        {
                            if (GetCardRarity(card) == "legendary" && 
                                card.TryGetValue("winrate", out var wrObj))
                            {
                                avgLegendaryWinrate += Convert.ToDouble(wrObj);
                                legendaryCount++;
                            }
                        }
                    }
                    
                    if (legendaryCount > 0)
                    {
                        avgLegendaryWinrate /= legendaryCount;
                        if (avgLegendaryWinrate > 55)
                            tracking.QualityTrend = "IMPROVING";
                        else if (avgLegendaryWinrate < 50)
                            tracking.QualityTrend = "DECLINING";
                    }
                }
            }
            
            // Detect legendary packages/themes
            if (tracking.LegendariesPicked >= 2)
            {
                tracking.PackageDetection = DetectLegendaryPackage(context, scores);
            }
            
            return tracking;
        }

        private string DetectLegendaryPackage(DraftContext context, ScoreResult scores)
        {
            if (scores?.DeckMetadata == null)
                return "NONE";
            
            var legendaryThemes = new List<string>();
            
            foreach (var item in scores.DeckMetadata)
            {
                if (item is Dictionary<string, object> card && GetCardRarity(card) == "legendary")
                {
                    var text = GetCardText(card);
                    
                    // Detect themes
                    if (text.Contains("dragon"))
                        legendaryThemes.Add("DRAGON");
                    if (text.Contains("quest"))
                        legendaryThemes.Add("QUEST");
                    if (text.Contains("hero power"))
                        legendaryThemes.Add("HERO_POWER");
                    if (text.Contains("battlecry"))
                        legendaryThemes.Add("BATTLECRY");
                    if (text.Contains("deathrattle"))
                        legendaryThemes.Add("DEATHRATTLE");
                    if (text.Contains("spell"))
                        legendaryThemes.Add("SPELL");
                }
            }
            
            // Return most common theme
            if (legendaryThemes.Count > 0)
            {
                var mostCommon = legendaryThemes.GroupBy(x => x)
                    .OrderByDescending(g => g.Count())
                    .First().Key;
                return mostCommon + "_PACKAGE";
            }
            
            return "NONE";
        }

        private PowerLevelAssessment AssessPowerLevels(
            CardPayload cards,
            ScoreResult scores,
            Dictionary<string, RarityAnalysis> rarityAnalysis)
        {
            var assessment = new PowerLevelAssessment();
            
            // Find highest power card
            double maxPower = 0.0;
            string bestCard = "";
            double minPower = 10.0;
            
            foreach (var kvp in rarityAnalysis)
            {
                double effectivePower = Math.Max(kvp.Value.StandaloneRating, kvp.Value.SynergyRating);
                
                if (effectivePower > maxPower)
                {
                    maxPower = effectivePower;
                    bestCard = kvp.Key;
                }
                
                if (effectivePower < minPower)
                {
                    minPower = effectivePower;
                }
            }
            
            assessment.HighestPowerCard = bestCard;
            assessment.HighestPowerLevel = maxPower;
            assessment.PowerDifferential = maxPower - minPower;
            
            // Project game impact
            if (maxPower >= 8.0)
                assessment.GameImpactProjection = "EXTREME";
            else if (maxPower >= 6.5)
                assessment.GameImpactProjection = "HIGH";
            else if (maxPower >= 5.0)
                assessment.GameImpactProjection = "MODERATE";
            else
                assessment.GameImpactProjection = "LOW";
            
            // Determine win condition potential
            if (rarityAnalysis.ContainsKey(bestCard))
            {
                var bestAnalysis = rarityAnalysis[bestCard];
                
                if (bestAnalysis.Rarity == "legendary" && bestAnalysis.PowerLevel >= 8.0)
                {
                    assessment.WinConditionPotential = "WIN_CONDITION";
                }
                else if (bestAnalysis.BuildAround || bestAnalysis.UniqueEffect)
                {
                    assessment.WinConditionPotential = "ENABLER";
                }
                else
                {
                    assessment.WinConditionPotential = "SUPPORT";
                }
            }
            
            // Tempo vs Value assessment
            if (rarityAnalysis.ContainsKey(bestCard))
            {
                var bestAnalysis = rarityAnalysis[bestCard];
                var card = GetEnhancedCardData(bestCard, scores);
                
                if (card != null && card.TryGetValue("cost", out var costObj))
                {
                    int cost = Convert.ToInt32(costObj);
                    
                    if (cost >= 8 && bestAnalysis.Rarity == "legendary")
                    {
                        assessment.TempoVsValue = "GREED";
                    }
                    else if (cost >= 6)
                    {
                        assessment.TempoVsValue = "VALUE";
                    }
                    else if (cost <= 3 && bestAnalysis.ImmediateImpact == "HIGH")
                    {
                        assessment.TempoVsValue = "TEMPO";
                    }
                    else
                    {
                        assessment.TempoVsValue = "BALANCED";
                    }
                }
            }
            
            return assessment;
        }

        private CompositeDecisionMatrix BuildCompositeDecisionMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context,
            MatrixCollection collection)
        {
            var matrix = new CompositeDecisionMatrix();

            // Analyze each card with unified scoring
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var analysis = BuildUnifiedAnalysis(cardName, i, scores, context, collection);
                matrix.UnifiedAnalysis[cardName] = analysis;
            }

            // Build consensus recommendation
            matrix.ConsensusRecommendation = BuildConsensusRecommendation(
                matrix.UnifiedAnalysis, scores, cards);

            // Identify decision factors
            matrix.DecisionFactors = IdentifyDecisionFactors(
                context, collection, matrix.UnifiedAnalysis);

            // Analyze tradeoffs
            matrix.TradeoffAnalysis = AnalyzeTradeoffs(
                matrix.UnifiedAnalysis, matrix.ConsensusRecommendation, context);

            // Generate final verdict
            matrix.FinalVerdict = GenerateFinalVerdict(
                matrix.UnifiedAnalysis, matrix.ConsensusRecommendation, 
                matrix.TradeoffAnalysis, context);

            // Calculate confidence metrics
            matrix.ConfidenceMetrics = CalculateConfidenceMetrics(
                matrix.UnifiedAnalysis, collection, matrix.ConsensusRecommendation);

            return matrix;
        }

        private UnifiedAnalysis BuildUnifiedAnalysis(
            string cardName,
            int cardIndex,
            ScoreResult scores,
            DraftContext context,
            MatrixCollection collection)
        {
            var analysis = new UnifiedAnalysis();
            var scoreComponents = new Dictionary<string, double>();

            // Base score from scorer
            if (scores?.Scores != null && scores.Scores.ContainsKey(cardName))
            {
                scoreComponents["base_score"] = scores.Scores[cardName];
            }

            // Extract signals from each matrix type
            foreach (var matrix in collection.Matrices)
            {
                var matrixData = matrix.GetData();
                var matrixScore = ExtractMatrixSignal(matrix.MatrixType, cardName, matrixData);
                if (matrixScore.HasValue)
                {
                    scoreComponents[matrix.MatrixType] = matrixScore.Value;
                }
            }

            // Calculate composite score with contextual weights
            analysis.CompositeScore = CalculateCompositeScore(scoreComponents, context);
            analysis.ScoreComponents = scoreComponents;

            // Identify strengths
            analysis.Strengths = IdentifyStrengths(cardName, scores, scoreComponents, context);

            // Identify weaknesses
            analysis.Weaknesses = IdentifyWeaknesses(cardName, scores, scoreComponents, context);

            // Find unique advantages
            analysis.UniqueAdvantages = FindUniqueAdvantages(cardName, scores, collection);

            // Assess risk factors
            analysis.RiskFactors = AssessRiskFactors(cardName, scores, collection, context);

            // Calculate opportunity value
            analysis.OpportunityValue = CalculateOpportunityValue(
                cardName, scores, context, scoreComponents);

            // Determine certainty level
            analysis.CertaintyLevel = DetermineCertaintyLevel(scoreComponents, analysis);

            return analysis;
        }

        private double? ExtractMatrixSignal(string matrixType, string cardName, object matrixData)
        {
            // Extract relevant signal for this card from each matrix type
            // This is simplified - in reality would parse the matrix data structure
            
            if (matrixData == null)
                return null;

            // Convert matrix data to dictionary for easier access
            var dataDict = matrixData as Dictionary<string, object>;
            if (dataDict == null)
                return null;

            switch (matrixType)
            {
                case "decision_gradient":
                    // Extract marginal value signal
                    return ExtractDecisionGradientSignal(cardName, dataDict);
                    
                case "archetype_coherence":
                    // Extract coherence score
                    return ExtractArchetypeCoherenceSignal(cardName, dataDict);
                    
                case "coverage_saturation":
                    // Extract coverage value
                    return ExtractCoverageSaturationSignal(cardName, dataDict);
                    
                case "phase_transition":
                    // Extract phase-adjusted score
                    return ExtractPhaseTransitionSignal(cardName, dataDict);
                    
                case "winrate_performance":
                    // Extract winrate signal
                    return ExtractWinratePerformanceSignal(cardName, dataDict);
                    
                case "mana_efficiency":
                    // Extract tempo/efficiency score
                    return ExtractManaEfficiencySignal(cardName, dataDict);
                    
                case "text_synergy":
                    // Extract synergy score
                    return ExtractTextSynergySignal(cardName, dataDict);
                    
                case "rarity_power":
                    // Extract rarity-adjusted power
                    return ExtractRarityPowerSignal(cardName, dataDict);
                    
                case "risk_assessment":
                    // Extract risk-adjusted value
                    return ExtractRiskAssessmentSignal(cardName, dataDict);
                    
                default:
                    return null;
            }
        }

        private double? ExtractDecisionGradientSignal(string cardName, Dictionary<string, object> data)
        {
            // Simplified extraction - would parse actual matrix structure
            return 50.0; // Placeholder
        }

        private double? ExtractArchetypeCoherenceSignal(string cardName, Dictionary<string, object> data)
        {
            return 50.0; // Placeholder
        }

        private double? ExtractCoverageSaturationSignal(string cardName, Dictionary<string, object> data)
        {
            return 50.0; // Placeholder
        }

        private double? ExtractPhaseTransitionSignal(string cardName, Dictionary<string, object> data)
        {
            return 50.0; // Placeholder
        }

        private double? ExtractWinratePerformanceSignal(string cardName, Dictionary<string, object> data)
        {
            return 50.0; // Placeholder
        }

        private double? ExtractManaEfficiencySignal(string cardName, Dictionary<string, object> data)
        {
            return 50.0; // Placeholder
        }

        private double? ExtractTextSynergySignal(string cardName, Dictionary<string, object> data)
        {
            return 50.0; // Placeholder
        }

        private double? ExtractRarityPowerSignal(string cardName, Dictionary<string, object> data)
        {
            return 50.0; // Placeholder
        }

        private double? ExtractRiskAssessmentSignal(string cardName, Dictionary<string, object> data)
        {
            return 50.0; // Placeholder
        }

        private double CalculateCompositeScore(
            Dictionary<string, double> components,
            DraftContext context)
        {
            // Dynamic weighting based on context
            var weights = GetContextualWeights(context);
            double totalScore = 0.0;
            double totalWeight = 0.0;

            foreach (var component in components)
            {
                double weight = weights.ContainsKey(component.Key) ? weights[component.Key] : 1.0;
                totalScore += component.Value * weight;
                totalWeight += weight;
            }

            return totalWeight > 0 ? totalScore / totalWeight : 50.0;
        }

        private Dictionary<string, double> GetContextualWeights(DraftContext context)
        {
            var weights = new Dictionary<string, double>();
            int pickNumber = context.PickNumber;

            // Base weights
            weights["base_score"] = 2.0;
            weights["winrate_performance"] = 1.5;
            weights["decision_gradient"] = 1.2;

            // Phase-based adjustments
            if (pickNumber <= 10)
            {
                // Early picks - prioritize curve and quality
                weights["mana_efficiency"] = 1.8;
                weights["coverage_saturation"] = 1.5;
                weights["archetype_coherence"] = 0.8;
            }
            else if (pickNumber <= 20)
            {
                // Mid picks - balance everything
                weights["archetype_coherence"] = 1.5;
                weights["text_synergy"] = 1.3;
                weights["coverage_saturation"] = 1.2;
            }
            else
            {
                // Late picks - specific needs and risk management
                weights["coverage_saturation"] = 2.0;
                weights["risk_assessment"] = 1.5;
                weights["text_synergy"] = 1.2;
            }

            // Always consider phase transition
            weights["phase_transition"] = 1.3;

            // Rarity power when relevant
            weights["rarity_power"] = 1.8;

            return weights;
        }

        private List<string> IdentifyStrengths(
            string cardName,
            ScoreResult scores,
            Dictionary<string, double> scoreComponents,
            DraftContext context)
        {
            var strengths = new List<string>();

            // Check for high scores in components
            foreach (var component in scoreComponents)
            {
                if (component.Value >= 70)
                {
                    strengths.Add($"high_{component.Key}");
                }
            }

            // Check enhanced card data
            var enhancedCard = GetEnhancedCardData(cardName, scores);
            if (enhancedCard != null)
            {
                // Check for premium stats
                if (enhancedCard.TryGetValue("winrate", out var wrObj))
                {
                    var winrate = Convert.ToDouble(wrObj);
                    if (winrate >= 55)
                        strengths.Add("proven_performer");
                }

                // Check for keywords
                var text = GetCardText(enhancedCard);
                if (text.Contains("taunt"))
                    strengths.Add("defensive_utility");
                if (text.Contains("rush") || text.Contains("charge"))
                    strengths.Add("immediate_board_impact");
                if (text.Contains("draw"))
                    strengths.Add("card_advantage");
            }

            return strengths;
        }

        private List<string> IdentifyWeaknesses(
            string cardName,
            ScoreResult scores,
            Dictionary<string, double> scoreComponents,
            DraftContext context)
        {
            var weaknesses = new List<string>();

            // Check for low scores
            foreach (var component in scoreComponents)
            {
                if (component.Value <= 30)
                {
                    weaknesses.Add($"poor_{component.Key}");
                }
            }

            // Check enhanced card data
            var enhancedCard = GetEnhancedCardData(cardName, scores);
            if (enhancedCard != null)
            {
                // Check for poor stats
                if (enhancedCard.TryGetValue("winrate", out var wrObj))
                {
                    var winrate = Convert.ToDouble(wrObj);
                    if (winrate <= 45)
                        weaknesses.Add("historically_weak");
                }

                // Check for conditional effects
                var text = GetCardText(enhancedCard);
                if (text.Contains("if you") || text.Contains("while"))
                    weaknesses.Add("conditional_value");
                if (text.Contains("at the end of"))
                    weaknesses.Add("slow_payoff");
            }

            return weaknesses;
        }

        private List<string> FindUniqueAdvantages(
            string cardName,
            ScoreResult scores,
            MatrixCollection collection)
        {
            var advantages = new List<string>();
            var enhancedCard = GetEnhancedCardData(cardName, scores);
            
            if (enhancedCard != null)
            {
                var text = GetCardText(enhancedCard);
                var rarity = GetCardRarity(enhancedCard);

                // Unique effects
                if (rarity == "legendary")
                    advantages.Add("legendary_power_spike");
                if (text.Contains("destroy all"))
                    advantages.Add("board_clear_potential");
                if (text.Contains("discover"))
                    advantages.Add("flexible_value_generation");
                if (text.Contains("your hero power"))
                    advantages.Add("hero_power_synergy");
                if (text.Contains("costs (0)"))
                    advantages.Add("tempo_explosion");
            }

            return advantages;
        }

        private List<string> AssessRiskFactors(
            string cardName,
            ScoreResult scores,
            MatrixCollection collection,
            DraftContext context)
        {
            var risks = new List<string>();
            var enhancedCard = GetEnhancedCardData(cardName, scores);
            
            if (enhancedCard != null)
            {
                // High cost risks
                if (enhancedCard.TryGetValue("cost", out var costObj))
                {
                    int cost = Convert.ToInt32(costObj);
                    if (cost >= 8)
                        risks.Add("very_expensive");
                    else if (cost >= 6)
                        risks.Add("expensive");
                }

                // Conditional risks
                var text = GetCardText(enhancedCard);
                if (text.Contains("if your deck has no duplicates"))
                    risks.Add("highlander_requirement");
                if (text.Contains("if you control"))
                    risks.Add("board_state_dependent");
                if (text.Contains("random"))
                    risks.Add("rng_variance");

                // Situational value
                if (text.Contains("secret"))
                    risks.Add("requires_secret_support");
                if (text.Contains("spell damage"))
                    risks.Add("needs_damage_spells");
            }

            // Deck fit risks
            int pickNumber = context.PickNumber;
            if (pickNumber >= 25)
                risks.Add("limited_deck_adaptation");

            return risks;
        }

        private double CalculateOpportunityValue(
            string cardName,
            ScoreResult scores,
            DraftContext context,
            Dictionary<string, double> scoreComponents)
        {
            double opportunityValue = 0.0;

            // Base opportunity from score
            if (scoreComponents.ContainsKey("base_score"))
            {
                opportunityValue = scoreComponents["base_score"];
            }

            // Adjust for rarity opportunity
            var enhancedCard = GetEnhancedCardData(cardName, scores);
            if (enhancedCard != null)
            {
                var rarity = GetCardRarity(enhancedCard);
                if (rarity == "legendary")
                    opportunityValue *= 1.3; // Rare opportunity
                else if (rarity == "epic")
                    opportunityValue *= 1.15;
            }

            // Adjust for pick timing
            int pickNumber = context.PickNumber;
            if (pickNumber <= 5)
                opportunityValue *= 1.2; // Foundation picks matter more
            else if (pickNumber >= 26)
                opportunityValue *= 0.9; // Less room for impact

            return opportunityValue;
        }

        private string DetermineCertaintyLevel(
            Dictionary<string, double> scoreComponents,
            UnifiedAnalysis analysis)
        {
            // Calculate variance in signals
            if (scoreComponents.Count == 0)
                return "LOW";

            var values = new List<double>(scoreComponents.Values);
            double mean = values.Average();
            double variance = values.Sum(v => Math.Pow(v - mean, 2)) / values.Count;
            
            // High agreement = high certainty
            if (variance < 100)
                return "VERY_HIGH";
            else if (variance < 200)
                return "HIGH";
            else if (variance < 400)
                return "MODERATE";
            else
                return "LOW";
        }

        private ConsensusRecommendation BuildConsensusRecommendation(
            Dictionary<string, UnifiedAnalysis> unifiedAnalysis,
            ScoreResult scores,
            CardPayload cards)
        {
            var consensus = new ConsensusRecommendation();

            // Sort by composite score
            var sortedCards = unifiedAnalysis.OrderByDescending(kvp => kvp.Value.CompositeScore).ToList();
            
            if (sortedCards.Count > 0)
            {
                consensus.PrimaryChoice = sortedCards[0].Key;
                
                if (sortedCards.Count > 1)
                {
                    consensus.SecondaryChoice = sortedCards[1].Key;
                    
                    // Check consensus strength
                    double scoreDiff = sortedCards[0].Value.CompositeScore - sortedCards[1].Value.CompositeScore;
                    if (scoreDiff > 20)
                        consensus.ConsensusStrength = "STRONG";
                    else if (scoreDiff > 10)
                        consensus.ConsensusStrength = "MODERATE";
                    else
                        consensus.ConsensusStrength = "WEAK";
                }
                
                if (sortedCards.Count > 2)
                {
                    consensus.AvoidChoice = sortedCards[sortedCards.Count - 1].Key;
                }
            }

            // Check for dissenting signals
            if (scores?.RecommendedIndex >= 0 && scores.RecommendedIndex < cards.CardNames.Count)
            {
                string scorerChoice = cards.CardNames[scores.RecommendedIndex];
                if (scorerChoice != consensus.PrimaryChoice)
                {
                    consensus.DissentingSignals.Add("base_scorer");
                }
            }

            // Calculate alignment score
            double totalVariance = 0;
            foreach (var analysis in unifiedAnalysis.Values)
            {
                var components = analysis.ScoreComponents.Values.ToList();
                if (components.Count > 0)
                {
                    double mean = components.Average();
                    double variance = components.Sum(v => Math.Pow(v - mean, 2)) / components.Count;
                    totalVariance += variance;
                }
            }
            
            consensus.AlignmentScore = Math.Max(0, Math.Min(1, 1.0 - (totalVariance / 1000)));

            return consensus;
        }

        private DecisionFactors IdentifyDecisionFactors(
            DraftContext context,
            MatrixCollection collection,
            Dictionary<string, UnifiedAnalysis> unifiedAnalysis)
        {
            var factors = new DecisionFactors();
            int pickNumber = context.PickNumber;

            // Identify most important factors based on pick phase
            if (pickNumber <= 10)
            {
                factors.MostImportant = new List<string> { "curve_fit", "card_quality", "tempo_potential" };
                factors.SecondaryFactors = new List<string> { "winrate", "flexibility" };
                factors.IgnoredFactors = new List<string> { "specific_synergies", "win_conditions" };
            }
            else if (pickNumber <= 20)
            {
                factors.MostImportant = new List<string> { "archetype_fit", "coverage_gaps", "synergy_potential" };
                factors.SecondaryFactors = new List<string> { "curve_balance", "power_level" };
                factors.IgnoredFactors = new List<string> { "greed_cards" };
            }
            else
            {
                factors.MostImportant = new List<string> { "specific_needs", "consistency", "curve_completion" };
                factors.SecondaryFactors = new List<string> { "win_conditions", "tech_cards" };
                factors.IgnoredFactors = new List<string> { "build_arounds", "slow_value" };
            }

            // Set contextual weights
            factors.ContextualWeights = GetContextualWeights(context);

            // Phase adjustments
            if (pickNumber <= 10)
                factors.PhaseAdjustments["phase"] = "foundation_building";
            else if (pickNumber <= 20)
                factors.PhaseAdjustments["phase"] = "deck_refinement";
            else
                factors.PhaseAdjustments["phase"] = "final_optimization";

            return factors;
        }

        private TradeoffAnalysis AnalyzeTradeoffs(
            Dictionary<string, UnifiedAnalysis> unifiedAnalysis,
            ConsensusRecommendation consensus,
            DraftContext context)
        {
            var tradeoffs = new TradeoffAnalysis();

            if (!unifiedAnalysis.ContainsKey(consensus.PrimaryChoice))
                return tradeoffs;

            var primaryCard = unifiedAnalysis[consensus.PrimaryChoice];
            var secondaryCard = unifiedAnalysis.ContainsKey(consensus.SecondaryChoice) ? 
                unifiedAnalysis[consensus.SecondaryChoice] : null;

            // Identify primary tradeoff
            if (secondaryCard != null)
            {
                // Compare strengths and weaknesses
                var primaryStrengths = primaryCard.Strengths;
                var secondaryStrengths = secondaryCard.Strengths;
                
                if (primaryStrengths.Contains("immediate_board_impact") && 
                    secondaryStrengths.Contains("card_advantage"))
                {
                    tradeoffs.PrimaryTradeoff = "tempo_vs_value";
                }
                else if (primaryStrengths.Contains("high_power") && 
                    secondaryStrengths.Contains("consistent"))
                {
                    tradeoffs.PrimaryTradeoff = "power_vs_consistency";
                }
                else
                {
                    tradeoffs.PrimaryTradeoff = "quality_vs_fit";
                }
            }

            // What we gain
            tradeoffs.WhatWeGain = primaryCard.Strengths.Concat(primaryCard.UniqueAdvantages).ToList();

            // What we sacrifice
            if (secondaryCard != null)
            {
                tradeoffs.WhatWeSacrifice = secondaryCard.Strengths
                    .Where(s => !primaryCard.Strengths.Contains(s)).ToList();
            }

            // Acceptable compromises
            if (primaryCard.RiskFactors.Count <= 2)
            {
                tradeoffs.AcceptableCompromises.Add("minor_risk_for_major_reward");
            }
            if (context.PickNumber <= 10)
            {
                tradeoffs.AcceptableCompromises.Add("flexibility_for_power");
            }

            // Unacceptable compromises
            if (primaryCard.RiskFactors.Contains("highlander_requirement") && context.PickNumber > 20)
            {
                tradeoffs.UnacceptableCompromises.Add("build_around_too_late");
            }
            if (primaryCard.Weaknesses.Contains("historically_weak"))
            {
                tradeoffs.UnacceptableCompromises.Add("proven_underperformer");
            }

            // Net value assessment
            if (primaryCard.CompositeScore >= 70 && primaryCard.RiskFactors.Count <= 1)
                tradeoffs.NetValue = "HIGHLY_POSITIVE";
            else if (primaryCard.CompositeScore >= 55)
                tradeoffs.NetValue = "POSITIVE";
            else if (primaryCard.CompositeScore >= 45)
                tradeoffs.NetValue = "NEUTRAL";
            else
                tradeoffs.NetValue = "NEGATIVE";

            return tradeoffs;
        }

        private FinalVerdict GenerateFinalVerdict(
            Dictionary<string, UnifiedAnalysis> unifiedAnalysis,
            ConsensusRecommendation consensus,
            TradeoffAnalysis tradeoffs,
            DraftContext context)
        {
            var verdict = new FinalVerdict();

            verdict.Recommendation = consensus.PrimaryChoice;
            
            // Calculate confidence
            if (consensus.ConsensusStrength == "STRONG")
                verdict.Confidence = 85.0;
            else if (consensus.ConsensusStrength == "MODERATE")
                verdict.Confidence = 70.0;
            else
                verdict.Confidence = 55.0;

            // Adjust for data quality
            if (unifiedAnalysis.ContainsKey(consensus.PrimaryChoice))
            {
                var card = unifiedAnalysis[consensus.PrimaryChoice];
                if (card.CertaintyLevel == "VERY_HIGH")
                    verdict.Confidence += 10;
                else if (card.CertaintyLevel == "LOW")
                    verdict.Confidence -= 10;
            }

            // Build reasoning chain
            verdict.ReasoningChain.Add($"Pick {context.PickNumber}: Evaluating {unifiedAnalysis.Count} options");
            verdict.ReasoningChain.Add($"Primary factors: curve, synergy, power level");
            verdict.ReasoningChain.Add($"Best option scores {unifiedAnalysis[consensus.PrimaryChoice].CompositeScore:F1}");
            verdict.ReasoningChain.Add($"Key tradeoff: {tradeoffs.PrimaryTradeoff}");
            verdict.ReasoningChain.Add($"Decision: {consensus.PrimaryChoice} with {verdict.Confidence:F0}% confidence");

            // Key insight
            if (unifiedAnalysis[consensus.PrimaryChoice].UniqueAdvantages.Count > 0)
            {
                verdict.KeyInsight = $"Unique advantage: {unifiedAnalysis[consensus.PrimaryChoice].UniqueAdvantages[0]}";
            }
            else if (tradeoffs.NetValue == "HIGHLY_POSITIVE")
            {
                verdict.KeyInsight = "Clear best option with minimal downside";
            }
            else
            {
                verdict.KeyInsight = "Balanced choice for current deck needs";
            }

            // Decision type
            if (verdict.Confidence >= 80)
                verdict.DecisionType = "OBVIOUS";
            else if (verdict.Confidence >= 65)
                verdict.DecisionType = "STANDARD";
            else if (verdict.Confidence >= 50)
                verdict.DecisionType = "DIFFICULT";
            else
                verdict.DecisionType = "COINFLIP";

            // Complexity rating
            int factorCount = 0;
            foreach (var analysis in unifiedAnalysis.Values)
            {
                factorCount += analysis.ScoreComponents.Count;
            }
            
            if (factorCount <= 15)
                verdict.ComplexityRating = "SIMPLE";
            else if (factorCount <= 25)
                verdict.ComplexityRating = "MODERATE";
            else if (factorCount <= 35)
                verdict.ComplexityRating = "COMPLEX";
            else
                verdict.ComplexityRating = "EXTREME";

            // Regret potential
            if (tradeoffs.UnacceptableCompromises.Count > 0)
                verdict.RegretPotential = "HIGH";
            else if (consensus.ConsensusStrength == "WEAK")
                verdict.RegretPotential = "MODERATE";
            else
                verdict.RegretPotential = "LOW";

            return verdict;
        }

        private ConfidenceMetrics CalculateConfidenceMetrics(
            Dictionary<string, UnifiedAnalysis> unifiedAnalysis,
            MatrixCollection collection,
            ConsensusRecommendation consensus)
        {
            var metrics = new ConfidenceMetrics();

            // Data completeness
            int totalDataPoints = 0;
            int filledDataPoints = 0;
            
            foreach (var analysis in unifiedAnalysis.Values)
            {
                totalDataPoints += 10; // Expected components
                filledDataPoints += analysis.ScoreComponents.Count;
            }
            
            metrics.DataCompleteness = totalDataPoints > 0 ? 
                (double)filledDataPoints / totalDataPoints : 0.0;

            // Signal agreement
            metrics.SignalAgreement = consensus.AlignmentScore;

            // Historical accuracy (simplified)
            metrics.HistoricalAccuracy = 0.68; // Baseline accuracy

            // Uncertainty sources
            if (metrics.DataCompleteness < 0.5)
                metrics.UncertaintySources.Add("incomplete_data");
            if (metrics.SignalAgreement < 0.5)
                metrics.UncertaintySources.Add("conflicting_signals");
            if (consensus.DissentingSignals.Count > 0)
                metrics.UncertaintySources.Add("matrix_disagreement");

            // Confidence interval
            double confidence = 0.7;
            double margin = 0.15 * (1.0 - metrics.SignalAgreement);
            metrics.ConfidenceInterval = new double[] 
            { 
                Math.Max(0, confidence - margin),
                Math.Min(1, confidence + margin)
            };

            // Decision quality
            if (metrics.DataCompleteness >= 0.8 && metrics.SignalAgreement >= 0.7)
                metrics.DecisionQuality = "EXCELLENT";
            else if (metrics.DataCompleteness >= 0.6 && metrics.SignalAgreement >= 0.5)
                metrics.DecisionQuality = "GOOD";
            else if (metrics.DataCompleteness >= 0.4)
                metrics.DecisionQuality = "FAIR";
            else
                metrics.DecisionQuality = "POOR";

            return metrics;
        }

        private RiskAssessmentMatrix BuildRiskAssessmentMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context)
        {
            var matrix = new RiskAssessmentMatrix();

            // Analyze current deck consistency
            matrix.DeckConsistency = AnalyzeDeckConsistency(context, scores);

            // Analyze risk profile for each card choice
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                var riskProfile = AnalyzeCardRisk(enhancedCard, cardName, context, matrix.DeckConsistency);
                matrix.ChoiceRiskProfiles[cardName] = riskProfile;
            }

            // Analyze failure modes
            matrix.FailureModes = AnalyzeFailureModes(context, scores, matrix.DeckConsistency);

            return matrix;
        }

        private DeckConsistency AnalyzeDeckConsistency(DraftContext context, ScoreResult scores)
        {
            var consistency = new DeckConsistency();
            
            if (context.CurrentDeck == null || context.CurrentDeck.Count == 0)
            {
                // Default values for empty deck
                consistency.CurrentVariance = 0.3;
                consistency.Status = "BALANCED";
                consistency.ReliabilityScore = 0.7;
                consistency.DrawDependency = "LOW";
                return consistency;
            }

            // Calculate variance based on multiple factors
            double variance = 0.0;
            double reliabilityScore = 0.5;
            
            // Factor 1: Mana curve variance
            if (context.ManaCurve != null)
            {
                var distribution = BuildCurveDistribution(context.ManaCurve);
                if (distribution.Count > 0 && distribution.Sum() > 0)
                {
                    var relevantCosts = distribution.Skip(1).Take(6).ToList(); // 1-6 mana
                    if (relevantCosts.Count > 0)
                    {
                        double avg = relevantCosts.Average();
                        double curveVariance = relevantCosts.Select(x => Math.Pow(x - avg, 2)).Average();
                        variance += curveVariance / 100; // Normalize
                    }
                }
            }

            // Factor 2: Count high-risk cards in deck
            int conditionalCards = 0;
            int highCostCards = 0;
            int rngCards = 0;
            int comboCards = 0;
            
            if (scores?.DeckMetadata != null)
            {
                foreach (var item in scores.DeckMetadata)
                {
                    if (item is Dictionary<string, object> card)
                    {
                        var manaCost = GetCardManaCost(card);
                        if (manaCost >= 7) highCostCards++;
                        
                        if (card.TryGetValue("text", out var textObj))
                        {
                            var text = textObj?.ToString()?.ToLower() ?? "";
                            
                            // Check for RNG keywords
                            if (text.Contains("random") || text.Contains("discover") || 
                                text.Contains("adapt") || text.Contains("evolve"))
                                rngCards++;
                            
                            // Check for conditional keywords
                            if (text.Contains("if you") || text.Contains("while") || 
                                text.Contains("for each") || text.Contains("whenever"))
                                conditionalCards++;
                            
                            // Check for combo keywords
                            if (text.Contains("combo") || text.Contains("after you") || 
                                text.Contains("played") || text.Contains("this turn"))
                                comboCards++;
                        }
                    }
                }
            }
            
            int totalCards = context.CurrentDeck.Count;
            double rngRatio = (double)rngCards / totalCards;
            double conditionalRatio = (double)conditionalCards / totalCards;
            double highCostRatio = (double)highCostCards / totalCards;
            double comboRatio = (double)comboCards / totalCards;
            
            // Add to variance based on ratios
            variance += rngRatio * 0.3;
            variance += conditionalRatio * 0.2;
            variance += highCostRatio * 0.15;
            variance += comboRatio * 0.15;
            
            // Calculate reliability (inverse of risk factors)
            reliabilityScore = 1.0 - (rngRatio * 0.3 + conditionalRatio * 0.3 + 
                                      highCostRatio * 0.2 + comboRatio * 0.2);
            
            // Determine draw dependency
            if (comboRatio > 0.3 || conditionalRatio > 0.4)
                consistency.DrawDependency = "CRITICAL";
            else if (comboRatio > 0.2 || conditionalRatio > 0.25)
                consistency.DrawDependency = "HIGH";
            else if (comboRatio > 0.1 || conditionalRatio > 0.15)
                consistency.DrawDependency = "MODERATE";
            else
                consistency.DrawDependency = "LOW";
            
            // Set final values
            consistency.CurrentVariance = Math.Min(1.0, variance);
            consistency.TargetVariance = 0.35;
            consistency.ReliabilityScore = Math.Max(0, Math.Min(1, reliabilityScore));
            
            // Determine status
            if (consistency.CurrentVariance < 0.3)
                consistency.Status = "CONSISTENT";
            else if (consistency.CurrentVariance < 0.45)
                consistency.Status = "BALANCED";
            else if (consistency.CurrentVariance < 0.6)
                consistency.Status = "VOLATILE";
            else
                consistency.Status = "TOO_VOLATILE";
            
            return consistency;
        }

        private ChoiceRiskProfile AnalyzeCardRisk(
            Dictionary<string, object> enhancedCard,
            string cardName,
            DraftContext context,
            DeckConsistency deckConsistency)
        {
            var profile = new ChoiceRiskProfile();
            
            if (enhancedCard == null)
            {
                profile.RiskType = "UNKNOWN";
                profile.RiskLevel = "MEDIUM";
                profile.Acceptable = true;
                return profile;
            }
            
            var manaCost = GetCardManaCost(enhancedCard);
            var cardType = GetCardType(enhancedCard);
            var text = "";
            
            if (enhancedCard.TryGetValue("text", out var textObj))
                text = textObj?.ToString()?.ToLower() ?? "";
            
            // Determine primary risk type
            if (text.Contains("random") || text.Contains("discover"))
            {
                profile.RiskType = "RNG";
                profile.RiskLevel = text.Contains("random") ? "HIGH" : "MEDIUM";
                profile.HighrollPotential = 0.6;
                profile.ConsistencyImpact = -0.3;
            }
            else if (text.Contains("if you") || text.Contains("while") || 
                     text.Contains("for each") || text.Contains("holding"))
            {
                profile.RiskType = "CONDITIONAL";
                profile.RiskLevel = "MEDIUM";
                profile.ConsistencyImpact = -0.2;
                
                // Check if condition is easy to meet
                if (text.Contains("if you control") || text.Contains("if you have"))
                {
                    profile.Mitigation = "board_presence_likely";
                    profile.RiskLevel = "LOW";
                }
            }
            else if (text.Contains("combo") || text.Contains("after you played"))
            {
                profile.RiskType = "COMBO_DEPENDENT";
                profile.RiskLevel = "MEDIUM";
                profile.ConsistencyImpact = -0.25;
                
                // Check if we have enough cheap cards for combos
                if (context.ManaCurve != null)
                {
                    int cheapCards = 0;
                    for (int i = 0; i <= 2; i++)
                    {
                        if (context.ManaCurve.ContainsKey(i))
                            cheapCards += context.ManaCurve[i];
                    }
                    if (cheapCards >= 6)
                    {
                        profile.Mitigation = "sufficient_cheap_cards";
                        profile.RiskLevel = "LOW";
                    }
                }
            }
            else if (manaCost >= 7)
            {
                profile.RiskType = "HIGH_COST";
                profile.RiskLevel = manaCost >= 9 ? "HIGH" : "MEDIUM";
                profile.ConsistencyImpact = -0.15;
                profile.HighrollPotential = 0.7;
                
                // Check if we have ramp or cost reduction
                if (context.HeroClass == "DRUID" || text.Contains("costs") || text.Contains("less"))
                {
                    profile.Mitigation = "cost_reduction_available";
                    profile.RiskLevel = "LOW";
                }
            }
            else if (text.Contains("secret") || text.Contains("quest") || 
                     text.Contains("dormant") || text.Contains("start of game"))
            {
                profile.RiskType = "SITUATIONAL";
                profile.RiskLevel = "MEDIUM";
                profile.ConsistencyImpact = -0.2;
            }
            else
            {
                // Low risk vanilla or simple effect card
                profile.RiskType = "STANDARD";
                profile.RiskLevel = "LOW";
                profile.ConsistencyImpact = 0.1; // Improves consistency
            }
            
            // Determine if risk is acceptable based on deck state
            profile.Acceptable = DetermineRiskAcceptability(
                profile, deckConsistency, context.PickNumber);
            
            // Special case: High risk but high reward
            if (profile.HighrollPotential > 0.6 && deckConsistency.Status == "CONSISTENT")
            {
                profile.Acceptable = true; // Can afford some risk in consistent deck
                profile.Mitigation = "deck_consistency_allows_risk";
            }
            
            return profile;
        }

        private bool DetermineRiskAcceptability(
            ChoiceRiskProfile profile,
            DeckConsistency consistency,
            int pickNumber)
        {
            // Early picks: Accept more risk
            if (pickNumber <= 5)
                return profile.RiskLevel != "EXTREME";
            
            // Deck already too volatile: Reject high risk
            if (consistency.Status == "TOO_VOLATILE")
                return profile.RiskLevel == "LOW";
            
            // Volatile deck: Only accept low-medium risk
            if (consistency.Status == "VOLATILE")
                return profile.RiskLevel == "LOW" || profile.RiskLevel == "MEDIUM";
            
            // Consistent deck: Can accept some high risk for highroll potential
            if (consistency.Status == "CONSISTENT" && profile.HighrollPotential > 0.5)
                return true;
            
            // Default: Accept if mitigation exists
            return !string.IsNullOrEmpty(profile.Mitigation) && profile.Mitigation != "none";
        }

        private FailureModes AnalyzeFailureModes(
            DraftContext context,
            ScoreResult scores,
            DeckConsistency consistency)
        {
            var failures = new FailureModes();
            failures.CriticalWeaknesses = new List<string>();
            failures.MitigationAvailable = new List<string>();
            
            // Analyze curve for failure modes
            if (context.ManaCurve != null)
            {
                int earlyGame = 0;
                int lateGame = 0;
                
                for (int i = 1; i <= 3; i++)
                {
                    if (context.ManaCurve.ContainsKey(i))
                        earlyGame += context.ManaCurve[i];
                }
                
                for (int i = 6; i <= 10; i++)
                {
                    if (context.ManaCurve.ContainsKey(i))
                        lateGame += context.ManaCurve[i];
                }
                
                if (earlyGame < 5)
                {
                    failures.CriticalWeaknesses.Add("insufficient_early_game");
                    failures.WorstCaseScenario = "No early game, lose board permanently";
                    failures.Probability = 0.35;
                    failures.MitigationAvailable.Add("prioritize_2-3_drops");
                }
                else if (lateGame < 2)
                {
                    failures.CriticalWeaknesses.Add("no_late_game_power");
                    failures.WorstCaseScenario = "Run out of steam, can't close games";
                    failures.Probability = 0.25;
                    failures.MitigationAvailable.Add("add_value_generation");
                }
                else
                {
                    failures.WorstCaseScenario = "Bad draw sequence";
                    failures.Probability = 0.15;
                }
            }
            
            // Check for removal weakness
            var currentCoverage = CountCurrentCoverage(context.CurrentDeck, scores);
            if (!currentCoverage.ContainsKey("removal") || currentCoverage["removal"] < 2)
            {
                failures.CriticalWeaknesses.Add("no_removal");
                if (failures.Probability < 0.3)
                {
                    failures.WorstCaseScenario = "Can't answer threats, lose to single big minion";
                    failures.Probability = 0.3;
                }
                failures.MitigationAvailable.Add("prioritize_removal_spells");
            }
            
            // Check for card draw weakness
            if (!currentCoverage.ContainsKey("card_draw") || currentCoverage["card_draw"] < 1)
            {
                failures.CriticalWeaknesses.Add("no_card_draw");
                failures.MitigationAvailable.Add("add_draw_or_discover");
            }
            
            // Check consistency issues
            if (consistency.Status == "TOO_VOLATILE")
            {
                failures.CriticalWeaknesses.Add("excessive_variance");
                failures.WorstCaseScenario = "Inconsistent performance, RNG determines games";
                failures.Probability = 0.4;
                failures.RecoveryPossible = false;
                failures.MitigationAvailable.Add("avoid_rng_cards");
            }
            
            // Determine recovery possibility
            failures.RecoveryPossible = failures.Probability < 0.3 && 
                                       failures.MitigationAvailable.Count > 0 &&
                                       context.PickNumber < 20;
            
            return failures;
        }

        private PhaseTransitionMatrix BuildPhaseTransitionMatrix(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context)
        {
            var matrix = new PhaseTransitionMatrix
            {
                Pick = context.PickNumber,
                Phase = DeterminePhase(context.PickNumber)
            };

            // Set phase priorities based on current phase
            SetPhasePriorities(matrix, context, scores);

            // Analyze transition state
            matrix.TransitionAnalysis = AnalyzeTransition(context, matrix.Phase);

            // Calculate phase-adjusted scoring
            matrix.PhaseAdjustedScoring = CalculatePhaseAdjustedScores(
                cards, scores, context, matrix);

            return matrix;
        }

        private void SetPhasePriorities(PhaseTransitionMatrix matrix, DraftContext context, ScoreResult scores)
        {
            // Determine current priorities based on phase
            switch (matrix.Phase)
            {
                case "legendary_choice":
                    matrix.PhasePriorities.CurrentPriorities = new List<string> 
                    { 
                        "power_level", "win_condition", "flexibility" 
                    };
                    matrix.PhasePriorities.PriorityWeights = new Dictionary<string, double>
                    {
                        ["power_level"] = 0.5,
                        ["win_condition"] = 0.3,
                        ["flexibility"] = 0.2
                    };
                    break;
                    
                case "foundation":
                    matrix.PhasePriorities.CurrentPriorities = matrix.PhasePriorities.Foundation;
                    matrix.PhasePriorities.PriorityWeights = new Dictionary<string, double>
                    {
                        ["curve"] = 0.35,
                        ["quality"] = 0.35,
                        ["tempo"] = 0.2,
                        ["early_game"] = 0.1
                    };
                    
                    // Adjust based on what we're lacking
                    if (context.ManaCurve != null)
                    {
                        int earlyCards = 0;
                        for (int i = 1; i <= 3; i++)
                        {
                            if (context.ManaCurve.ContainsKey(i))
                                earlyCards += context.ManaCurve[i];
                        }
                        
                        // If we lack early game, boost its priority
                        if (earlyCards < 3)
                        {
                            matrix.PhasePriorities.PriorityWeights["early_game"] = 0.4;
                            matrix.PhasePriorities.PriorityWeights["quality"] = 0.2;
                        }
                    }
                    break;
                    
                case "refinement":
                    matrix.PhasePriorities.CurrentPriorities = matrix.PhasePriorities.Refinement;
                    matrix.PhasePriorities.PriorityWeights = new Dictionary<string, double>
                    {
                        ["synergy"] = 0.25,
                        ["coverage"] = 0.35,
                        ["coherence"] = 0.25,
                        ["win_conditions"] = 0.15
                    };
                    
                    // Check what we're missing most
                    var coverage = CountCurrentCoverage(context.CurrentDeck, scores);
                    bool hasRemoval = coverage.ContainsKey("removal") && coverage["removal"] >= 2;
                    bool hasCardDraw = coverage.ContainsKey("card_draw") && coverage["card_draw"] >= 1;
                    
                    if (!hasRemoval || !hasCardDraw)
                    {
                        matrix.PhasePriorities.PriorityWeights["coverage"] = 0.5;
                        matrix.PhasePriorities.PriorityWeights["synergy"] = 0.15;
                    }
                    break;
                    
                case "completion":
                    matrix.PhasePriorities.CurrentPriorities = matrix.PhasePriorities.Completion;
                    matrix.PhasePriorities.PriorityWeights = new Dictionary<string, double>
                    {
                        ["specific_needs"] = 0.45,
                        ["win_condition"] = 0.25,
                        ["counters"] = 0.15,
                        ["polish"] = 0.15
                    };
                    
                    // In final picks, specific needs become critical
                    if (context.PickNumber >= 28)
                    {
                        matrix.PhasePriorities.PriorityWeights["specific_needs"] = 0.7;
                        matrix.PhasePriorities.PriorityWeights["polish"] = 0.05;
                    }
                    break;
                    
                default:
                    matrix.PhasePriorities.CurrentPriorities = new List<string> { "quality" };
                    matrix.PhasePriorities.PriorityWeights = new Dictionary<string, double> 
                    { 
                        ["quality"] = 1.0 
                    };
                    break;
            }
        }

        private TransitionAnalysis AnalyzeTransition(DraftContext context, string currentPhase)
        {
            var analysis = new TransitionAnalysis();
            
            // Calculate picks until next phase
            int currentPick = context.PickNumber;
            if (currentPick == 1)
            {
                analysis.PicksUntilNextPhase = 1; // Next pick starts foundation
            }
            else if (currentPick >= 2 && currentPick <= 10)
            {
                analysis.PicksUntilNextPhase = 11 - currentPick;
            }
            else if (currentPick >= 11 && currentPick <= 20)
            {
                analysis.PicksUntilNextPhase = 21 - currentPick;
            }
            else
            {
                analysis.PicksUntilNextPhase = 31 - currentPick; // Picks until draft ends
            }
            
            // Determine current and upcoming focus
            switch (currentPhase)
            {
                case "legendary_choice":
                    analysis.CurrentFocus = "CHOOSING_POWER";
                    analysis.UpcomingFocus = "BUILDING_BASE";
                    break;
                case "foundation":
                    analysis.CurrentFocus = "BUILDING_BASE";
                    analysis.UpcomingFocus = "FILLING_GAPS";
                    break;
                case "refinement":
                    analysis.CurrentFocus = "FILLING_GAPS";
                    analysis.UpcomingFocus = "FINALIZING_STRATEGY";
                    break;
                case "completion":
                    analysis.CurrentFocus = "FINALIZING_STRATEGY";
                    analysis.UpcomingFocus = "DRAFT_COMPLETE";
                    break;
            }
            
            // Calculate flexibility remaining
            int picksRemaining = 30 - currentPick;
            if (picksRemaining >= 20)
                analysis.FlexibilityRemaining = "HIGH";
            else if (picksRemaining >= 10)
                analysis.FlexibilityRemaining = "MODERATE";
            else if (picksRemaining >= 5)
                analysis.FlexibilityRemaining = "LOW";
            else
                analysis.FlexibilityRemaining = "CRITICAL";
            
            // Calculate phase completion
            switch (currentPhase)
            {
                case "foundation":
                    analysis.PhaseCompletion = (currentPick - 2) / 9.0; // Picks 2-10
                    break;
                case "refinement":
                    analysis.PhaseCompletion = (currentPick - 11) / 10.0; // Picks 11-20
                    break;
                case "completion":
                    analysis.PhaseCompletion = (currentPick - 21) / 10.0; // Picks 21-30
                    break;
                default:
                    analysis.PhaseCompletion = 0.0;
                    break;
            }
            
            // Count critical decisions remaining (high-impact picks)
            if (currentPick <= 5)
                analysis.CriticalDecisionsRemaining = 5 - currentPick + 3; // Early picks + some mid
            else if (currentPick <= 15)
                analysis.CriticalDecisionsRemaining = Math.Max(0, 15 - currentPick);
            else
                analysis.CriticalDecisionsRemaining = Math.Max(0, (30 - currentPick) / 3); // Few critical picks late
            
            return analysis;
        }

        private PhaseAdjustedScoring CalculatePhaseAdjustedScores(
            CardPayload cards,
            ScoreResult scores,
            DraftContext context,
            PhaseTransitionMatrix matrix)
        {
            var adjustedScoring = new PhaseAdjustedScoring();
            
            // Get raw scores
            foreach (var cardName in cards.CardNames)
            {
                double rawScore = scores.Scores.ContainsKey(cardName) ? scores.Scores[cardName] : 50.0;
                adjustedScoring.RawScores.Add(rawScore);
            }
            
            // Calculate phase multipliers for each card
            for (int i = 0; i < cards.CardNames.Count; i++)
            {
                var cardName = cards.CardNames[i];
                var enhancedCard = GetEnhancedCardData(cardName, scores);
                double multiplier = CalculatePhaseMultiplier(
                    enhancedCard, cardName, context, matrix, i);
                
                adjustedScoring.PhaseMultipliers.Add(multiplier);
                adjustedScoring.AdjustedScores.Add(adjustedScoring.RawScores[i] * multiplier);
                
                // Add explanation for significant multipliers
                if (multiplier > 1.2)
                {
                    adjustedScoring.MultiplierExplanations.Add(
                        $"{cardName}: Boosted ({multiplier:F2}x) - addresses phase priority");
                }
                else if (multiplier < 0.8)
                {
                    adjustedScoring.MultiplierExplanations.Add(
                        $"{cardName}: Reduced ({multiplier:F2}x) - not phase appropriate");
                }
                else
                {
                    adjustedScoring.MultiplierExplanations.Add(
                        $"{cardName}: Neutral ({multiplier:F2}x)");
                }
            }
            
            // Generate phase reasoning
            adjustedScoring.PhaseReasoning = GeneratePhaseReasoning(matrix, context);
            
            return adjustedScoring;
        }

        private double CalculatePhaseMultiplier(
            Dictionary<string, object> enhancedCard,
            string cardName,
            DraftContext context,
            PhaseTransitionMatrix matrix,
            int cardIndex)
        {
            double multiplier = 1.0;
            
            if (enhancedCard == null) return multiplier;
            
            var manaCost = GetCardManaCost(enhancedCard);
            var cardType = GetCardType(enhancedCard);
            var coverage = GetCardCoverage(enhancedCard);
            
            // Phase-specific adjustments
            switch (matrix.Phase)
            {
                case "legendary_choice":
                    // Pick 1 - prioritize power and flexibility
                    if (enhancedCard.TryGetValue("rarity", out var rarity) && 
                        rarity?.ToString() == "LEGENDARY")
                    {
                        multiplier = 1.1; // Slight boost for being legendary
                    }
                    break;
                    
                case "foundation":
                    // Picks 2-10: Focus on curve and quality
                    if (manaCost >= 1 && manaCost <= 3)
                    {
                        // Boost early game cards
                        multiplier *= 1.3;
                        
                        // Extra boost if we're lacking early game
                        if (context.ManaCurve != null)
                        {
                            int earlyCount = 0;
                            for (int i = 1; i <= 3; i++)
                            {
                                if (context.ManaCurve.ContainsKey(i))
                                    earlyCount += context.ManaCurve[i];
                            }
                            if (earlyCount < 3) multiplier *= 1.2;
                        }
                    }
                    else if (manaCost >= 7)
                    {
                        // Penalize expensive cards in foundation
                        multiplier *= 0.7;
                    }
                    
                    // Boost quality minions
                    if (cardType == "minion")
                    {
                        var stats = CalculateStatsPerMana(enhancedCard, cardName);
                        if (stats.Efficiency >= 2.0)
                            multiplier *= 1.1;
                    }
                    break;
                    
                case "refinement":
                    // Picks 11-20: Focus on synergy and coverage
                    
                    // Boost cards that fill coverage gaps
                    var currentCoverage = CountCurrentCoverage(context.CurrentDeck, null);
                    foreach (var bucket in coverage)
                    {
                        if (bucket == "removal" && (!currentCoverage.ContainsKey("removal") || currentCoverage["removal"] < 2))
                        {
                            multiplier *= 1.4; // Critical need
                            break;
                        }
                        else if (bucket == "card_draw" && (!currentCoverage.ContainsKey("card_draw") || currentCoverage["card_draw"] < 1))
                        {
                            multiplier *= 1.3;
                            break;
                        }
                        else if (bucket == "aoe" && (!currentCoverage.ContainsKey("aoe") || currentCoverage["aoe"] < 1))
                        {
                            multiplier *= 1.25;
                            break;
                        }
                    }
                    
                    // Boost cards that fit archetype
                    if (enhancedCard.TryGetValue("text", out var textObj))
                    {
                        var text = textObj?.ToString()?.ToLower() ?? "";
                        
                        // Check if it fits our detected archetype
                        // This is simplified - in reality we'd use the archetype from ArchetypeCoherenceMatrix
                        if (context.CurrentDeck?.Count > 10)
                        {
                            // If we have many cheap cards, boost aggro/tempo cards
                            if (text.Contains("charge") || text.Contains("divine shield"))
                                multiplier *= 1.15;
                        }
                    }
                    break;
                    
                case "completion":
                    // Picks 21-30: Focus on specific needs
                    
                    // Heavily boost cards that address critical weaknesses
                    var needs = CountCurrentCoverage(context.CurrentDeck, null);
                    
                    // Check for critical missing pieces
                    if (!needs.ContainsKey("removal") || needs["removal"] == 0)
                    {
                        if (coverage.Contains("removal"))
                            multiplier *= 1.6; // Desperate need
                    }
                    
                    // Check curve gaps
                    if (context.ManaCurve != null)
                    {
                        // Find the biggest gap in our curve
                        for (int cost = 2; cost <= 5; cost++)
                        {
                            int count = context.ManaCurve.ContainsKey(cost) ? context.ManaCurve[cost] : 0;
                            if (count <= 1 && manaCost == cost)
                            {
                                multiplier *= 1.35; // Fill curve gap
                                break;
                            }
                        }
                    }
                    
                    // Penalize redundant cards heavily
                    if (context.CurrentDeck?.Count > 20)
                    {
                        // If we have enough of this type already
                        if (cardType == "minion" && manaCost >= 5)
                        {
                            int lateGameCount = 0;
                            for (int i = 5; i <= 10; i++)
                            {
                                if (context.ManaCurve.ContainsKey(i))
                                    lateGameCount += context.ManaCurve[i];
                            }
                            if (lateGameCount >= 5)
                                multiplier *= 0.6; // Too many expensive cards
                        }
                    }
                    
                    // In very late picks, prioritize any glaring weakness
                    if (context.PickNumber >= 28)
                    {
                        // Extreme boost for critical needs
                        if (coverage.Contains("removal") && needs["removal"] < 2)
                            multiplier *= 2.0;
                        else if (coverage.Contains("card_draw") && needs["card_draw"] == 0)
                            multiplier *= 1.8;
                    }
                    break;
            }
            
            return Math.Max(0.3, Math.Min(2.0, multiplier)); // Cap multipliers
        }

        private string GeneratePhaseReasoning(PhaseTransitionMatrix matrix, DraftContext context)
        {
            switch (matrix.Phase)
            {
                case "legendary_choice":
                    return "Legendary choice: Prioritizing power level and deck-defining potential";
                    
                case "foundation":
                    return $"Foundation phase ({matrix.TransitionAnalysis.PhaseCompletion:P0} complete): " +
                           "Building core curve and establishing tempo. Quality and early game critical.";
                    
                case "refinement":
                    return $"Refinement phase ({matrix.TransitionAnalysis.PhaseCompletion:P0} complete): " +
                           $"Filling coverage gaps and building synergies. {matrix.TransitionAnalysis.PicksUntilNextPhase} picks until completion phase.";
                    
                case "completion":
                    return $"Completion phase ({matrix.TransitionAnalysis.PhaseCompletion:P0} complete): " +
                           $"Addressing specific weaknesses with {matrix.TransitionAnalysis.PicksUntilNextPhase} picks remaining. " +
                           $"Flexibility: {matrix.TransitionAnalysis.FlexibilityRemaining}";
                    
                default:
                    return "Unknown phase";
            }
        }
    }
}