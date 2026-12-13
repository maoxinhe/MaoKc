using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MaioKc.Desktop.Models;
using MaioKc.Desktop.Utils;
using MaioKc.Desktop.Utils.API;
using NativeWebView.Core;
using NativeWebView.Controls;
using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace MaioKc.Desktop.Views;

public partial class WebPanelPage : UserControl
{
    private bool _loading;
    private bool _initialized;
    private string? _launchUrl;

    public WebPanelPage()
    {
        InitializeComponent();
        this.Loaded += OnLoaded;
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        await InitAsync();
    }

    private async Task InitAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            HideFallback();
            StatusText.Text = "正在连接本地后端…";

            if (string.IsNullOrWhiteSpace(ConfigStore.DaemonAddress))
            {
                ShowFallback("尚未连接本地后端，请先在欢迎页完成链接后再打开网页面板。");
                return;
            }

            // 注册当前平台网页后端（Linux 走 WebKitGTK，Windows 走 WebView2）
            NativeWebViewRuntime.EnsureCurrentPlatformRegistered();

            _launchUrl = await ResolveLaunchUrlAsync();
            if (string.IsNullOrWhiteSpace(_launchUrl))
            {
                ShowFallback("无法获取网页面板登录令牌，请确认后端正常运行。");
                return;
            }

            if (!WebView.IsInitialized)
            {
                await WebView.InitializeAsync();
            }

            WebView.Navigate(new Uri(_launchUrl));
            _initialized = true;
            StatusText.Text = "";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[WebPanel] 初始化失败: {ex.Message}");
            ShowFallback($"网页面板加载失败：{ex.Message}");
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>向后端申请浏览器一次性登录令牌，拼出免登录打开地址。</summary>
    private async Task<string?> ResolveLaunchUrlAsync()
    {
        var response = await DaemonAPIService.PostApiAsync(
            "/api/auth/browser-launch",
            null,
            HttpService.PostContentType.Json,
            null);

        if (!response.IsSuccess || string.IsNullOrWhiteSpace(response.Content))
        {
            return null;
        }

        var result = JObject.Parse(response.Content);
        if (result["code"]?.Value<int>() != 200)
        {
            return null;
        }

        string? launchToken = result["data"]?["token"]?.Value<string>();
        if (string.IsNullOrWhiteSpace(launchToken))
        {
            return null;
        }

        string address = ConfigStore.DaemonAddress.TrimEnd('/');
        return $"{address}/api/auth/browser-launch?token={Uri.EscapeDataString(launchToken)}";
    }

    private async void ReloadBtn_Click(object? sender, RoutedEventArgs e)
    {
        if (_initialized && WebView.IsInitialized && !string.IsNullOrWhiteSpace(_launchUrl))
        {
            WebView.Navigate(new Uri(_launchUrl));
        }
        else
        {
            await InitAsync();
        }
    }

    private async void RetryBtn_Click(object? sender, RoutedEventArgs e)
    {
        await InitAsync();
    }

    private void ShowFallback(string message)
    {
        StatusText.Text = "";
        FallbackText.Text = message;
        FallbackPanel.IsVisible = true;
        WebView.IsVisible = false;
    }

    private void HideFallback()
    {
        FallbackPanel.IsVisible = false;
        WebView.IsVisible = true;
    }
}
