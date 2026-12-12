using CommunityToolkit.Mvvm.ComponentModel;
using MaioKc.Desktop.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using static MaioKc.Desktop.Models.MSLFrpModel;

namespace MaioKc.Desktop.ViewModels
{
    public partial class TunnelListPageViewModel : ViewModelBase
    {
        [ObservableProperty]
        private ObservableCollection<TunnelModel> _tunnels = new();
    }
}
