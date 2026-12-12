using CommunityToolkit.Mvvm.ComponentModel;
using MKC.Desktop.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using static MKC.Desktop.Models.MSLFrpModel;

namespace MKC.Desktop.ViewModels
{
    public partial class TunnelListPageViewModel : ViewModelBase
    {
        [ObservableProperty]
        private ObservableCollection<TunnelModel> _tunnels = new();
    }
}
