using System.Configuration;
using System.Data;
using System.Windows;

namespace InstrumentBridge.GUI
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public static SimSpecRuntime Runtime { get; } = SimSpecRuntime.GetInstance();

        protected override void OnExit(ExitEventArgs e)
        {
            SimSpecRuntime.Shutdown();
            base.OnExit(e);
        }
    }

}
