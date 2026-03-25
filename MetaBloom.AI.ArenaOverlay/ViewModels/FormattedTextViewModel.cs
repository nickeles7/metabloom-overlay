using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Input;
using MetaBloom.AI.ArenaOverlay.Models;
using MetaBloom.AI.ArenaOverlay.Services.Interfaces;
using MetaBloom.AI.ArenaOverlay.Services.TextFormatting;

namespace MetaBloom.AI.ArenaOverlay.ViewModels
{
    /// <summary>
    /// ViewModel for the FormattedTextView control, supporting MVVM binding and streaming updates.
    /// </summary>
    public class FormattedTextViewModel : INotifyPropertyChanged
    {
        private readonly ITextFormatterService _formatterService;
        private FormattedContent _content;
        private string _rawText;
        private TextType _textType;
        private TextTheme _theme;
        private bool _isStreaming;
        private StringBuilder _streamingBuffer;
        private string _placeholderText;

        #region Properties

        /// <summary>
        /// Gets or sets the formatted content to display.
        /// </summary>
        public FormattedContent Content
        {
            get => _content;
            set
            {
                _content = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasContent));
            }
        }

        /// <summary>
        /// Gets or sets the raw text (alternative to FormattedContent).
        /// </summary>
        public string RawText
        {
            get => _rawText;
            set
            {
                _rawText = value;
                ProcessRawText();
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets or sets the text type for contextual styling.
        /// </summary>
        public TextType TextType
        {
            get => _textType;
            set
            {
                _textType = value;
                OnPropertyChanged();
                RefreshContent();
            }
        }

        /// <summary>
        /// Gets or sets the current theme.
        /// </summary>
        public TextTheme Theme
        {
            get => _theme;
            set
            {
                _theme = value;
                _formatterService.CurrentTheme = value;
                OnPropertyChanged();
                RefreshContent();
            }
        }

        /// <summary>
        /// Gets or sets whether content is currently streaming.
        /// </summary>
        public bool IsStreaming
        {
            get => _isStreaming;
            set
            {
                _isStreaming = value;
                OnPropertyChanged();
                
                if (value)
                {
                    StartStreaming();
                }
                else
                {
                    EndStreaming();
                }
            }
        }

        /// <summary>
        /// Gets or sets the placeholder text when no content is available.
        /// </summary>
        public string PlaceholderText
        {
            get => _placeholderText ?? "No content to display";
            set
            {
                _placeholderText = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets whether there is content to display.
        /// </summary>
        public bool HasContent => Content?.Segments?.Count > 0;

        #endregion

        #region Commands

        /// <summary>
        /// Command to clear all content.
        /// </summary>
        public ICommand ClearCommand { get; }

        /// <summary>
        /// Command to copy content to clipboard.
        /// </summary>
        public ICommand CopyCommand { get; }

        /// <summary>
        /// Command to change theme.
        /// </summary>
        public ICommand ChangeThemeCommand { get; }

        #endregion

        public FormattedTextViewModel() : this(new TextFormatterService())
        {
        }

        public FormattedTextViewModel(ITextFormatterService formatterService)
        {
            _formatterService = formatterService ?? throw new ArgumentNullException(nameof(formatterService));
            _streamingBuffer = new StringBuilder();
            _textType = TextType.Plain;
            _theme = TextTheme.Dark;
            
            ClearCommand = new RelayCommand(ExecuteClear);
            CopyCommand = new RelayCommand(ExecuteCopy, CanExecuteCopy);
            ChangeThemeCommand = new RelayCommand<TextTheme>(ExecuteChangeTheme);
            
            _formatterService.ThemeChanged += OnFormatterThemeChanged;
        }

        #region Public Methods

        /// <summary>
        /// Sets formatted content directly.
        /// </summary>
        public void SetContent(FormattedContent content)
        {
            Content = content;
        }

        /// <summary>
        /// Sets plain text that will be formatted.
        /// </summary>
        public void SetText(string text, TextType? type = null)
        {
            if (type.HasValue)
            {
                TextType = type.Value;
            }
            
            RawText = text;
        }

        /// <summary>
        /// Appends text to existing content (for streaming).
        /// </summary>
        public void AppendText(string chunk)
        {
            if (string.IsNullOrEmpty(chunk))
                return;

            if (!IsStreaming)
            {
                IsStreaming = true;
            }

            _streamingBuffer.Append(chunk);
            
            Content = _formatterService.FormatStreamingChunk(chunk, Content);
            OnPropertyChanged(nameof(Content));
            OnPropertyChanged(nameof(HasContent));
        }

        /// <summary>
        /// Formats a card name with rarity.
        /// </summary>
        public void SetCardName(string cardName, CardRarity rarity)
        {
            Content = _formatterService.FormatCardName(cardName, rarity);
        }

        /// <summary>
        /// Formats a system message.
        /// </summary>
        public void SetSystemMessage(string message, SystemMessageType type)
        {
            Content = _formatterService.FormatSystemMessage(message, type);
        }

        /// <summary>
        /// Formats pick information.
        /// </summary>
        public void SetPickInfo(int pickNumber, string heroClass, string phase)
        {
            Content = _formatterService.FormatPickInfo(pickNumber, heroClass, phase);
        }

        /// <summary>
        /// Formats a score display.
        /// </summary>
        public void SetScore(string cardName, double score, RecommendationLevel? recommendation = null)
        {
            Content = _formatterService.FormatScore(cardName, score, recommendation);
        }

        /// <summary>
        /// Clears all content.
        /// </summary>
        public void Clear()
        {
            Content = null;
            RawText = null;
            _streamingBuffer.Clear();
            _formatterService.ClearStreamingState();
            IsStreaming = false;
        }

        #endregion

        #region Private Methods

        private void ProcessRawText()
        {
            if (string.IsNullOrWhiteSpace(_rawText))
            {
                Content = null;
                return;
            }

            FormattedContent content;

            switch (TextType)
            {
                case TextType.AiResponse:
                    content = _formatterService.DetectAndFormatCards(_rawText);
                    break;
                
                case TextType.SystemMessage:
                    content = _formatterService.FormatSystemMessage(_rawText, SystemMessageType.Info);
                    break;
                
                case TextType.CardName:
                    content = _formatterService.FormatCardName(_rawText, CardRarity.Common);
                    break;
                
                default:
                    content = _formatterService.FormatMarkdown(_rawText);
                    break;
            }

            content.Type = TextType;
            Content = _formatterService.ApplyTheme(content, Theme);
        }

        private void RefreshContent()
        {
            if (Content != null)
            {
                Content.Type = TextType;
                Content = _formatterService.ApplyTheme(Content, Theme);
            }
            else if (!string.IsNullOrWhiteSpace(_rawText))
            {
                ProcessRawText();
            }
        }

        private void StartStreaming()
        {
            _streamingBuffer.Clear();
            _formatterService.ClearStreamingState();
            
            if (Content == null)
            {
                Content = new FormattedContent
                {
                    Type = TextType,
                    Theme = Theme,
                    IsStreaming = true
                };
            }
            else
            {
                Content.IsStreaming = true;
            }
        }

        private void EndStreaming()
        {
            if (Content != null)
            {
                Content.IsStreaming = false;
                
                if (_streamingBuffer.Length > 0)
                {
                    var finalText = _streamingBuffer.ToString();
                    _streamingBuffer.Clear();
                    
                    Content = _formatterService.FormatMarkdown(finalText);
                    Content = _formatterService.ApplyTheme(Content, Theme);
                }
            }
        }

        private void OnFormatterThemeChanged(object sender, TextTheme e)
        {
            Theme = e;
        }

        #endregion

        #region Command Implementations

        private void ExecuteClear(object parameter)
        {
            Clear();
        }

        private bool CanExecuteCopy(object parameter)
        {
            return HasContent;
        }

        private void ExecuteCopy(object parameter)
        {
            if (Content != null)
            {
                var plainText = Content.GetPlainText();
                if (!string.IsNullOrWhiteSpace(plainText))
                {
                    System.Windows.Clipboard.SetText(plainText);
                }
            }
        }

        private void ExecuteChangeTheme(TextTheme theme)
        {
            Theme = theme;
        }

        #endregion

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        #endregion
    }

    /// <summary>
    /// Simple relay command implementation.
    /// </summary>
    public class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Predicate<object> _canExecute;

        public RelayCommand(Action<object> execute, Predicate<object> canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public bool CanExecute(object parameter)
        {
            return _canExecute?.Invoke(parameter) ?? true;
        }

        public void Execute(object parameter)
        {
            _execute(parameter);
        }
    }

    /// <summary>
    /// Generic relay command implementation.
    /// </summary>
    public class RelayCommand<T> : ICommand
    {
        private readonly Action<T> _execute;
        private readonly Predicate<T> _canExecute;

        public RelayCommand(Action<T> execute, Predicate<T> canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public bool CanExecute(object parameter)
        {
            return _canExecute?.Invoke((T)parameter) ?? true;
        }

        public void Execute(object parameter)
        {
            _execute((T)parameter);
        }
    }
}