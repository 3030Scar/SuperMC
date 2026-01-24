using Emerald.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace Emerald.UserControls;

public sealed partial class ServerStatusCard : UserControl
{
    public ServerStatusViewModel ViewModel { get; }

    public ServerStatusCard()
    {
        ViewModel = new ServerStatusViewModel();
        this.InitializeComponent();
        this.DataContext = ViewModel;
    }
}
