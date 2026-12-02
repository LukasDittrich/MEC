using AmpelLib;
using System.Configuration;
using System.Data;
using System.Windows;

namespace AmpelTestWPF
{
	/// <summary>
	/// Interaction logic for App.xaml
	/// </summary>
	/// 
	public partial class App : Application
	{
		public static AmpelLogic AmpelLogic { get; set; }
		public App()
		{
			AmpelLogic = new AmpelLogic(CancellationToken.None);
		}








	}

}
