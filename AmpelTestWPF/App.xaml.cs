using AmpelLib;
using System.Windows;

namespace AmpelTestWPF
{
    public partial class App : Application
    {
        public static AmpelLogic AmpelLogic { get; } = new();
    }
}
