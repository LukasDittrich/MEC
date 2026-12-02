using AmpelLib;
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
	/// Interaction logic for MainWindow.xaml
	/// </summary>
	public partial class MainWindow : Window
	{
		public MainWindow()
		{
			InitializeComponent();

			foreach (AmpelStateEnum txt in Enum.GetValues< AmpelStateEnum>())
			{
				ComboBox.Items.Add(txt);
			}


		}

		private void ComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			AmpelStateEnum variable = (AmpelStateEnum)ComboBox.SelectedItem;
			Ampel1.ChangeCollor(variable);
		}
	}
}