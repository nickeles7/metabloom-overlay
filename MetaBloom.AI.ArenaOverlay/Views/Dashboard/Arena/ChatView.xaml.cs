using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MetaBloom.AI.ArenaOverlay.ViewModels.Dashboard;

namespace MetaBloom.AI.ArenaOverlay.Views.Dashboard.Arena
{
    public partial class ChatView : UserControl
    {
        private ChatDashboardViewModel _viewModel;
        
        public ChatView()
        {
            InitializeComponent();
            Loaded += OnLoaded;
        }
        
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _viewModel = DataContext as ChatDashboardViewModel;
            
            // Subscribe to collection changes to auto-scroll
            if (_viewModel?.ChatMessages != null)
            {
                _viewModel.ChatMessages.CollectionChanged += (s, args) =>
                {
                    // Auto-scroll to bottom when new messages are added
                    if (args.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add)
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            ChatScrollViewer.ScrollToEnd();
                        }));
                    }
                };
            }
        }
        
        private void OnChatInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true;
                SendMessage();
            }
        }
        
        private void OnSendClicked(object sender, RoutedEventArgs e)
        {
            SendMessage();
        }
        
        private void SendMessage()
        {
            if (_viewModel != null && !string.IsNullOrWhiteSpace(ChatInput.Text))
            {
                _viewModel.SendMessage(ChatInput.Text);
                ChatInput.Clear();
                ChatInput.Focus();
                
                // Scroll to bottom
                ChatScrollViewer.ScrollToEnd();
            }
        }
        
        private void ScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Handle mouse wheel scrolling manually to ensure it works anywhere in the ScrollViewer
            if (sender is ScrollViewer scrollViewer)
            {
                scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - e.Delta);
                e.Handled = true;
            }
        }
    }
}