using AmpelLib;
using System.Windows;
using System.Windows.Controls;
using static AmpelLib.AmpelEnum;

namespace AmpelTestWPF
{
    public partial class MainWindow : Window
    {
        private bool _isLoaded;

        public MainWindow()
        {
            InitializeComponent();

            RequestComboBox.ItemsSource = Enum.GetValues<AmpelRequest>()
                .Where(request => request != AmpelRequest.Keine);
            RequestComboBox.SelectedIndex = 0;

            EmergencyRequestComboBox.ItemsSource = Enum.GetValues<AmpelEmergencyRequest>();
            EmergencyRequestComboBox.SelectedIndex = 0;

            ModeComboBox.ItemsSource = Enum.GetValues<AmpelOperationMode>();
            ModeComboBox.SelectedItem = AmpelOperationMode.Abfrage;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = true;
            App.AmpelLogic.AmpelChaged += AmpelLogic_AmpelChaged;

            if (ModeComboBox.SelectedItem is AmpelOperationMode mode)
                App.AmpelLogic.BetribsModusÄndern(mode);

            UpdateRequestLists(App.AmpelLogic.Controller.Snapshot);
            await App.AmpelLogic.StartAsync();
        }

        private void ModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoaded && ModeComboBox.SelectedItem is AmpelOperationMode mode)
                App.AmpelLogic.BetribsModusÄndern(mode);
        }

        private void RequestButton_Click(object sender, RoutedEventArgs e)
        {
            if (RequestComboBox.SelectedItem is AmpelRequest request)
                App.AmpelLogic.Anfrage(request);
        }

        private void EmergencyRequestButton_Click(object sender, RoutedEventArgs e)
        {
            if (EmergencyRequestComboBox.SelectedItem is AmpelEmergencyRequest request)
                App.AmpelLogic.NotfallAnfrage(request);
        }

        private void CancelEmergencyRequestButton_Click(object sender, RoutedEventArgs e)
        {
            if (PendingEmergencyRequestsListView.SelectedItem is AmpelEmergencyRequest request)
                App.AmpelLogic.NotfallAnfrageLöschen(request);
        }

        private void AmpelLogic_AmpelChaged(object? sender, AmpelReturnClass state)
        {
            Dispatcher.InvokeAsync(() => UpdateRequestLists(state));
        }

        private void UpdateRequestLists(AmpelReturnClass state)
        {
            PendingRequestsListView.ItemsSource = state.PendingRequests.ToArray();
            PendingEmergencyRequestsListView.ItemsSource = state.PendingEmergencyRequests.ToArray();
        }

        private async void Window_Closed(object? sender, EventArgs e)
        {
            App.AmpelLogic.AmpelChaged -= AmpelLogic_AmpelChaged;
            await App.AmpelLogic.StopAsync();
        }
    }
}
