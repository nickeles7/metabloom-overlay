using System.Windows.Controls;

namespace MetaBloom.AI.ArenaOverlay.Views.ControlPanel.Tabs.Profile
{
    public partial class LoginView : UserControl
    {
        public LoginView()
        {
            InitializeComponent();

            // Wire up PasswordBox (not bindable by default)
            PasswordBox.PasswordChanged += (s, e) =>
            {
                if (DataContext is ViewModels.ControlPanel.Profile.LoginViewModel vm)
                {
                    vm.Password = PasswordBox.Password;
                }
            };
        }
    }
}