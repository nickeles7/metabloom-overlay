using System.Windows.Controls;

namespace MetaBloom.AI.ArenaOverlay.Views.Dashboard
{
    /// <summary>
    /// Placeholder view for features under development
    /// </summary>
    public partial class ComingSoonView : UserControl
    {
        public ComingSoonView(string featureName = "This feature")
        {
            InitializeComponent();
            FeatureNameText.Text = featureName;
        }
    }
}