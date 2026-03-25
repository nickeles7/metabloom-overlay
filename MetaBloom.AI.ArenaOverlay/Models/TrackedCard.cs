using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MetaBloom.AI.ArenaOverlay.Models
{
    public class TrackedCard : INotifyPropertyChanged
    {
        private bool _inDeck = true;
        private string _name;
        
        public string OriginalId { get; set; }
        
        public string Name 
        { 
            get => _name;
            set
            {
                if (_name != value)
                {
                    _name = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public int Count { get; set; }
        public string ManaCost { get; set; }
        public int ManaCostValue { get; set; }
        
        public bool InDeck
        {
            get => _inDeck;
            set
            {
                if (_inDeck != value)
                {
                    _inDeck = value;
                    OnPropertyChanged();
                }
            }
        }
        
        public TrackedCard(string name, int manaCost, int count = 1, string originalId = null)
        {
            Name = name;
            OriginalId = originalId ?? name; // If no original ID provided, assume name is the ID
            ManaCostValue = manaCost;
            ManaCost = $"({manaCost})";
            Count = count;
            InDeck = true;
        }
        
        public event PropertyChangedEventHandler PropertyChanged;
        
        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}