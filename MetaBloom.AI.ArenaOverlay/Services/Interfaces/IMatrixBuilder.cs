using System.Collections.Generic;
using System.Threading.Tasks;
using MetaBloom.AI.ArenaOverlay.Models;

namespace MetaBloom.AI.ArenaOverlay.Services.Interfaces
{
    /// <summary>
    /// Service that builds information matrices for enhanced Claude reasoning
    /// </summary>
    public interface IMatrixBuilder
    {
        /// <summary>
        /// Builds appropriate matrices based on draft phase and context
        /// </summary>
        Task<MatrixCollection> BuildMatricesAsync(
            ScoreResult scores,
            CardPayload cards,
            DraftContext context,
            int pickNumber);
    }

    /// <summary>
    /// Base interface for all matrix types
    /// </summary>
    public interface IMatrix
    {
        string MatrixType { get; }
        string Purpose { get; }
        object GetData();
    }

    /// <summary>
    /// Collection of matrices for a specific pick
    /// </summary>
    public class MatrixCollection
    {
        public List<IMatrix> Matrices { get; set; } = new List<IMatrix>();
        public int PickNumber { get; set; }
        public string Phase { get; set; }
        
        public Dictionary<string, object> ToDictionary()
        {
            var result = new Dictionary<string, object>
            {
                ["pick_context"] = new
                {
                    pick_number = PickNumber,
                    phase = Phase
                }
            };
            
            foreach (var matrix in Matrices)
            {
                result[matrix.MatrixType.ToLower()] = matrix.GetData();
            }
            
            return result;
        }
    }
}