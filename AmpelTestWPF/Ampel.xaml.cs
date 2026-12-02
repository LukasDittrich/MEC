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
using static AmpelLib.AmpelEnum;

namespace AmpelTestWPF
{
	/// <summary>
	/// Interaction logic for Ampel.xaml
	/// </summary>
	public partial class Ampel : UserControl
	{
		private static SolidColorBrush RotAus = new SolidColorBrush(Color.FromArgb(255, 100, 0, 0));
		private static SolidColorBrush GelbAus = new SolidColorBrush(Color.FromArgb(255, 100, 100, 0));
		private static SolidColorBrush GrünAus = new SolidColorBrush(Color.FromArgb(255, 0, 100, 0));
		private static SolidColorBrush RotAn = new SolidColorBrush(Color.FromArgb(255, 255, 0, 0));
		private static SolidColorBrush GelbAn = new SolidColorBrush(Color.FromArgb(255, 255, 255, 0));
		private static SolidColorBrush GrünAn = new SolidColorBrush(Color.FromArgb(255, 0, 255, 0));



		public Ampel()
		{
			InitializeComponent();
			RED.Fill = RotAus;
			YELLOW.Fill = GelbAus;
			GREEN.Fill = GrünAus;



		}


		public void ChangeCollor(AmpelStateEnum state)
		{
			//default
			SolidColorBrush Rot = RotAus;
			SolidColorBrush Gelb = GelbAus;
			SolidColorBrush Grün = GrünAus;
			//switch
			switch (state)
			{
				case AmpelStateEnum.Aus:
					break;
				case AmpelStateEnum.Rot:
					Rot = RotAn;
					break;
				case AmpelStateEnum.RotGelb:
					Rot = RotAn;
					Gelb = GelbAn;
					break;
				case AmpelStateEnum.Gelb:
					Gelb = GelbAn;
					break;
				case AmpelStateEnum.Grün:
					Grün = GrünAn;
					break;


			}
			//Apply
			RED.Fill = Rot;
			YELLOW.Fill = Gelb;
			GREEN.Fill = Grün;


		}



	}
}
