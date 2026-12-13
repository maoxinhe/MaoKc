using Material.Icons;
using Material.Icons.Avalonia;
using MaioKc.Desktop.Views;
using MaioKc.Desktop.Views.CreateInstance;
using MaioKc.Desktop.Views.LinkDaemon;
using SukiUI.Controls;
using System.Collections.ObjectModel;

namespace MaioKc.Desktop.Models
{
    internal class PageStore
    {
        public static ObservableCollection<SukiSideMenuItem> MainPages { get; set; } = new ObservableCollection<SukiSideMenuItem>
        {
            new SukiSideMenuItem
            {
                Header = "欢迎",
                Icon = new MaterialIcon()
                {
                    Kind = MaterialIconKind.HandWave,
                },
                PageContent = new WelcomePage(),
            },
            new() {
                Header = "主页",
                Icon = new MaterialIcon()
                {
                    Kind = MaterialIconKind.Home,
                },
                PageContent = new HomePage(),
            },
            new() {
                Header = "服务器列表",
                Icon = new MaterialIcon()
                {
                    Kind = MaterialIconKind.ViewList,
                },
                PageContent = new InstanceListPage(),
            },
            new() {
                Header = "网页面板",
                Icon = new MaterialIcon()
                {
                    Kind = MaterialIconKind.Web,
                },
                PageContent = new WebPanelPage(),
            },
            new() {
                Header = "设置",
                Icon = new MaterialIcon()
                {
                    Kind = MaterialIconKind.Settings,
                },
                PageContent = new SettingsPage(),
            },
            new() {
                Header = "关于",
                Icon = new MaterialIcon()
                {
                    Kind = MaterialIconKind.Info,
                },
                PageContent =new AboutPage(),
            }
        };

        public static SukiSideMenuItem CreateMCServerMenuItem = new SukiSideMenuItem
        {
            Header = "创建实例",
            Icon = new MaterialIcon()
            {
                Kind = MaterialIconKind.AddCircle,
            },
            IsContentMovable = false,
            PageContent = new CreateMCServer()
        };
    }
}
