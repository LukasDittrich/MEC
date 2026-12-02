using AmpelLib;
using System.Windows;
using System.Windows.Controls;

namespace AmpelTestWPF
{
    public partial class AmpelOverView : Page
    {
        public AmpelOverView()
        {
            InitializeComponent();

            Loaded += AmpelOverView_Loaded;
            Unloaded += AmpelOverView_Unloaded;
        }

        private void AmpelOverView_Loaded(object sender, RoutedEventArgs e)
        {
            App.AmpelLogic.AmpelChaged += AmpelLogic_AmpelChaged;
            UpdateLights(App.AmpelLogic.Controller.Snapshot);
        }

        private void AmpelOverView_Unloaded(object sender, RoutedEventArgs e)
        {
            App.AmpelLogic.AmpelChaged -= AmpelLogic_AmpelChaged;
        }

        private void AmpelLogic_AmpelChaged(object? sender, AmpelReturnClass e)
        {
            // The controller raises its event from its worker thread.
            // WPF controls must only be updated on the Dispatcher thread.
            Dispatcher.InvokeAsync(() => UpdateLights(e));
        }

        private void UpdateLights(AmpelReturnClass state)
        {
            Ampel1_11.ChangeCollor(state.Ampel1_11);
            Ampel1_12.ChangeCollor(state.Ampel1_12);
            Ampel1_13.ChangeCollor(state.Ampel1_13);
            Ampel1_21.ChangeCollor(state.Ampel1_21);
            Ampel1_22.ChangeCollor(state.Ampel1_22);
            Ampel1_23.ChangeCollor(state.Ampel1_23);

            Ampel2_11.ChangeCollor(state.Ampel2_11);
            Ampel2_12.ChangeCollor(state.Ampel2_12);
            Ampel2_13.ChangeCollor(state.Ampel2_13);
            Ampel2_21.ChangeCollor(state.Ampel2_21);
            Ampel2_22.ChangeCollor(state.Ampel2_22);
            Ampel2_23.ChangeCollor(state.Ampel2_23);
        }
    }
}
