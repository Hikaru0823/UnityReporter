using DailyReporter.Services;
using System.Reflection;

namespace DailyReporter
{
    public partial class MainPage : ContentPage
    {
        private DailyReportService? _service;

        public MainPage()
        {
            InitializeComponent();

            ModelPicker.ItemsSource = new List<string>
            {
                "llama3",
                "llama3:8b",
                "mistral",
                "codellama",
                "phi3",
                "neural-chat",
                "starcoder2",
            };
            ModelPicker.SelectedIndex = 0;
        }

        private async void OnGenerateReportClicked(object sender, EventArgs e)
        {
            string repoPath = RepoPathEntry.Text?.Trim() ?? string.Empty;
            string baseDir = BaseDirEntry.Text?.Trim() ?? string.Empty;
            string model = ModelPicker.SelectedItem?.ToString() ?? ModelPicker.ItemsSource[0]?.ToString() ?? "llama3";

            if (string.IsNullOrWhiteSpace(repoPath))
            {
                await DisplayAlert("エラー", "Unity プロジェクトのパスを入力してください。", "OK");
                return;
            }

            if (string.IsNullOrWhiteSpace(baseDir))
            {
                await DisplayAlert("エラー", "日報ベースフォルダを入力してください。", "OK");
                return;
            }

            try
            {
                _service = new DailyReportService(baseDir, model);

                StatusLabel.Text = "日報生成中...(git diff & ollama)";
                ReportEditor.Text = string.Empty;
                ((Button)sender).IsEnabled = false;
                SaveButton.IsEnabled = false;
                RepoPathBtn.IsEnabled = false;
                BasePathBtn.IsEnabled = false;
                ModelPicker.IsEnabled = false;
                RepoPathEntry.IsEnabled = false;
                BaseDirEntry.IsEnabled = false;

                string report = await _service.GenerateReportAsync(repoPath);

                string projectName = Path.GetFileName(
                repoPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                );

                ReportEditor.Text = report;
                StatusLabel.Text = "生成終了";
            }
            catch (Exception ex)
            {
                StatusLabel.Text = "エラーが発生しました。";
                await DisplayAlert("エラー", ex.Message, "OK");
            }
            finally
            {
                if (sender is Button btn) btn.IsEnabled = true;
                SaveButton.IsEnabled = true;
                RepoPathBtn.IsEnabled = true;
                BasePathBtn.IsEnabled = true;
                ModelPicker.IsEnabled = true;
                RepoPathEntry.IsEnabled = true;
                BaseDirEntry.IsEnabled = true;
            }
        }

        private async void OnSaveButtonClicked(object sender, EventArgs e)
        {
            string repoPath = RepoPathEntry.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(repoPath))
            {
                await DisplayAlert("エラー", "Unity プロジェクトのパスを入力してください。", "OK");
                return;
            }

            try
            {
                ((Button)sender).IsEnabled = false;

                string projectName = Path.GetFileName(
                repoPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                );

                var saveFile = _service.SaveReport(projectName, ReportEditor.Text);
                StatusLabel.Text = $"保存完了 [{saveFile}]";
            }
            catch (Exception ex)
            {
                StatusLabel.Text = "エラーが発生しました。";
                await DisplayAlert("エラー", ex.Message, "OK");
            }
            finally
            {
                if (sender is Button btn) btn.IsEnabled = true;
            }
        }

        private async void OnPickFolderClicked(object sender, EventArgs e)
        {
            if (sender is Button btn)
            {
                // どの Entry に反映するか識別する文字列
                string entryName = btn.CommandParameter as string;

                // pick
                var folder = await PickFolderAsync();
                if (folder == null) return;

                // 対象 Entry を探す（x:Name でマッチ）
                var targetEntry = this.FindByName<Entry>(entryName);
                if (targetEntry != null)
                {
                    targetEntry.Text = folder;
                }
                else
                {
                    await DisplayAlert("エラー", $"{entryName} が見つかりませんでした。", "OK");
                }
            }
        }

        public async Task<string?> PickFolderAsync()
        {
#if WINDOWS
            var folderPicker = new Windows.Storage.Pickers.FolderPicker();

            // WinUI で動かすためのおまじない（超重要）
            var hwnd = ((MauiWinUIWindow)App.Current.Windows[0].Handler.PlatformView).WindowHandle;
            WinRT.Interop.InitializeWithWindow.Initialize(folderPicker, hwnd);

            folderPicker.FileTypeFilter.Add("*");

            var folder = await folderPicker.PickSingleFolderAsync();
            return folder?.Path;
    #else
        await DisplayAlert("未対応", "この機能は現在 Windows のみ対応です。", "OK");
        return null;
    #endif
        }
    }
}
