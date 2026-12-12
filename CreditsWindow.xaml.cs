using System.Diagnostics;
using System.Windows;
using System.Windows.Input;

namespace SteamCleaner
{
    public partial class CreditsWindow : Window
    {
        public CreditsWindow()
        {
            InitializeComponent();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void DiscordLink_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://discord.gg/spinbots",
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }
    }
}
