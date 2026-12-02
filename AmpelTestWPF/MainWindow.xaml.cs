using System.Windows;
using static AmpelLib.AmpelEnum;

namespace AmpelTestWPF
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            RequestComboBox.ItemsSource = Enum.GetValues<AmpelRequest>()
                .Where(request => request != AmpelRequest.Keine);

            RequestComboBox.SelectedIndex = 0;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            App.AmpelLogic.BetribsModusÄndern(AmpelOperationMode.Abfrage);
            await App.AmpelLogic.StartAsync();
        }

        private void RequestButton_Click(object sender, RoutedEventArgs e)
        {
            if (RequestComboBox.SelectedItem is AmpelRequest request)
                App.AmpelLogic.Anfrage(request);
        }

        private async void Window_Closed(object? sender, EventArgs e)
        {
            await App.AmpelLogic.StopAsync();
        }
    }
}
