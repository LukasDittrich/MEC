using AmpelLib;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace AmpelTestWPF
{
	/// <summary>
	/// Interaction logic for AmpelOverView.xaml
	/// </summary>
	public partial class AmpelOverView : Page
	{
		public AmpelOverView()
		{
			InitializeComponent();
			App.AmpelLogic.AmpelChaged += AmpelLogic_AmpelChaged;
		}

		private void AmpelLogic_AmpelChaged(object? sender, AmpelReturnClass e)
		{
			Ampel1_11.ChangeCollor(e.Ampel1_11);
			Ampel1_12.ChangeCollor(e.Ampel1_12);
			Ampel1_13.ChangeCollor(e.Ampel1_13);
			Ampel1_21.ChangeCollor(e.Ampel1_21);
			Ampel1_22.ChangeCollor(e.Ampel1_22);
			Ampel1_23.ChangeCollor(e.Ampel1_23);

			Ampel2_11.ChangeCollor(e.Ampel2_11);
			Ampel2_12.ChangeCollor(e.Ampel2_12);
			Ampel2_13.ChangeCollor(e.Ampel2_13);
			Ampel2_21.ChangeCollor(e.Ampel2_21);
			Ampel2_22.ChangeCollor(e.Ampel2_22);
			Ampel2_23.ChangeCollor(e.Ampel2_23);



		}
	}
}
