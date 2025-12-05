using Microsoft.UI;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace DailyReporter
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();

            MainPage = new NavigationPage(new MainPage());
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var window = base.CreateWindow(activationState);

#if WINDOWS
            window.Created += (s, e) =>
            {
                var mauiWin = (MauiWinUIWindow)window.Handler.PlatformView;
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(mauiWin);
                var winId = Win32Interop.GetWindowIdFromWindow(hwnd);

                var appWindow = AppWindow.GetFromWindowId(winId);

                // 固定したいウィンドウサイズ（例：幅800px × 高さ600px）
                int width = 1000;
                int height = 700;

                appWindow.Resize(new SizeInt32(width, height));
                appWindow.SetPresenter(AppWindowPresenterKind.Overlapped);

                // 最小最大サイズを固定
                var presenter = appWindow.Presenter as OverlappedPresenter;
                if (presenter != null)
                {
                    presenter.IsResizable = false;        // サイズ変更を禁止
                    presenter.IsMaximizable = false;      // 最大化ボタン禁止
                    presenter.IsMinimizable = true;       // 最小化は許可（必要なら false）
                }
            };
#endif

            return window;
        }
    }
}