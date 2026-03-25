using System;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MetaBloom.AI.ArenaOverlay.Views.Dashboard.Arena
{
    /// <summary>
    /// Placeholder view for arena statistics (to be implemented)
    /// </summary>
    public partial class StatsView : UserControl
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<StatsView> _logger;

        public StatsView(IServiceProvider serviceProvider)
        {
            InitializeComponent();
            
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _logger = _serviceProvider.GetService<ILogger<StatsView>>();
            
            _logger?.LogDebug("StatsView initialized (placeholder)");
        }
        
        // Future implementation will include:
        // - Tracking overlay show counts
        // - AI recommendation accuracy
        // - Win/loss records by class
        // - Card pick statistics
        // - Performance over time
    }
}