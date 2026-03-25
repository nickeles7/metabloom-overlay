using System;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Extensions.Logging;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;

namespace MetaBloom.AI.ArenaOverlay.Services
{
    /// <summary>
    /// Logs Claude's initial and re-analysis responses for comparison
    /// </summary>
    public class ResponseComparisonLogger : IResponseComparisonLogger, IDisposable
    {
        private readonly ILogger<ResponseComparisonLogger> _logger;
        private readonly object _lockObj = new object();
        private readonly string _comparisonLogPath;
        private StreamWriter _writer;
        private int _currentPickNumber = 0;
        private string _currentHeroClass = "";
        private bool _hasInitialResponse = false;
        private DateTime _draftStartTime;

        public ResponseComparisonLogger(ILogger<ResponseComparisonLogger> logger)
        {
            _logger = logger;
            
            // Create comparison log in a dedicated folder
            var logsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs", "response_comparison");
            Directory.CreateDirectory(logsDir);
            
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            _comparisonLogPath = Path.Combine(logsDir, $"claude_responses_{timestamp}.log");
            
            InitializeLogFile();
            _logger.LogInformation("Response comparison logger initialized: {Path}", _comparisonLogPath);
        }

        private void InitializeLogFile()
        {
            try
            {
                _writer = new StreamWriter(_comparisonLogPath, append: true, encoding: Encoding.UTF8)
                {
                    AutoFlush = true
                };
                
                _writer.WriteLine("==============================================");
                _writer.WriteLine($"CLAUDE RESPONSE COMPARISON LOG");
                _writer.WriteLine($"Started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                _writer.WriteLine("==============================================");
                _writer.WriteLine();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize comparison log file");
            }
        }

        public void StartNewDraft(string heroClass)
        {
            lock (_lockObj)
            {
                _currentHeroClass = heroClass;
                _currentPickNumber = 0;
                _draftStartTime = DateTime.Now;
                _hasInitialResponse = false;
                
                _writer?.WriteLine($"\n>>> NEW DRAFT STARTED <<<");
                _writer?.WriteLine($"Hero Class: {heroClass}");
                _writer?.WriteLine($"Start Time: {_draftStartTime:HH:mm:ss}");
                _writer?.WriteLine(new string('-', 50));
            }
        }

        public void LogInitialResponse(int pickNumber, string heroClass, string[] cardNames, 
            string recommendation, string response, double[] scores)
        {
            lock (_lockObj)
            {
                _currentPickNumber = pickNumber;
                _currentHeroClass = heroClass;
                _hasInitialResponse = true;
                
                _writer?.WriteLine($"\n=== TURN {pickNumber} - INITIAL RESPONSE ===");
                _writer?.WriteLine($"Time: {DateTime.Now:HH:mm:ss}");
                _writer?.WriteLine($"Cards: {string.Join(", ", cardNames)}");
                _writer?.WriteLine($"Scores: {string.Join(", ", scores.Select(s => s.ToString("F1")))}");
                _writer?.WriteLine($"Recommendation: {recommendation}");
                _writer?.WriteLine($"Response:");
                _writer?.WriteLine(response);
                _writer?.WriteLine();
                
                _logger.LogDebug("Logged initial response for turn {Turn}", pickNumber);
            }
        }

        public void LogReAnalysisResponse(int pickNumber, string heroClass, string[] cardNames,
            string originalRecommendation, string newRecommendation, string response)
        {
            lock (_lockObj)
            {
                if (pickNumber != _currentPickNumber)
                {
                    _logger.LogWarning("Re-analysis pick number mismatch: expected {Expected}, got {Actual}", 
                        _currentPickNumber, pickNumber);
                }
                
                // Extract if the recommendation changed
                bool recommendationChanged = !string.Equals(originalRecommendation, newRecommendation, 
                    StringComparison.OrdinalIgnoreCase);
                
                _writer?.WriteLine($"=== TURN {pickNumber} - RE-ANALYSIS ===");
                _writer?.WriteLine($"Time: {DateTime.Now:HH:mm:ss}");
                _writer?.WriteLine($"Cards: {string.Join(", ", cardNames)}");
                _writer?.WriteLine($"Original Recommendation: {originalRecommendation}");
                _writer?.WriteLine($"New Recommendation: {newRecommendation}");
                _writer?.WriteLine($"CHANGED: {(recommendationChanged ? "YES" : "NO")}");
                _writer?.WriteLine($"Response:");
                _writer?.WriteLine(response);
                _writer?.WriteLine();
                
                // Log summary
                if (recommendationChanged)
                {
                    _writer?.WriteLine($"*** RECOMMENDATION CHANGED: {originalRecommendation} -> {newRecommendation} ***");
                }
                else
                {
                    _writer?.WriteLine($"*** RECOMMENDATION REINFORCED: {newRecommendation} ***");
                }
                _writer?.WriteLine(new string('-', 50));
                
                _logger.LogInformation("Re-analysis for turn {Turn}: {Change}", 
                    pickNumber, recommendationChanged ? "CHANGED" : "REINFORCED");
            }
        }

        public void EndTurn(int pickNumber)
        {
            lock (_lockObj)
            {
                if (!_hasInitialResponse)
                {
                    _writer?.WriteLine($"\n=== TURN {pickNumber} ENDED (No responses logged) ===");
                }
                _writer?.WriteLine($"Turn {pickNumber} completed at {DateTime.Now:HH:mm:ss}");
                _writer?.WriteLine(new string('=', 50));
                _writer?.WriteLine();
                
                _hasInitialResponse = false;
            }
        }

        public void Flush()
        {
            lock (_lockObj)
            {
                _writer?.Flush();
            }
        }

        public void Dispose()
        {
            lock (_lockObj)
            {
                if (_writer != null)
                {
                    _writer.WriteLine($"\n=== LOG CLOSED: {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
                    _writer.Dispose();
                    _writer = null;
                }
            }
            
            _logger.LogInformation("Response comparison logger disposed");
        }
    }
}