using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SteamCleaner.Models
{
    public class CleanerCategory : INotifyPropertyChanged
    {
        private bool _isSelected;
        private string _name;
        private string _description;
        private string _tooltip;

        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                OnPropertyChanged();
            }
        }

        public string Description
        {
            get => _description;
            set
            {
                _description = value;
                OnPropertyChanged();
            }
        }

        public string Tooltip
        {
            get => _tooltip;
            set
            {
                _tooltip = value;
                OnPropertyChanged();
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }

        public CleanerType Type { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public enum CleanerType
    {
        Steam,
        Faceit,
        Vanguard,
        EAC,
        BattlEye,
        GenericWindows
    }
}
