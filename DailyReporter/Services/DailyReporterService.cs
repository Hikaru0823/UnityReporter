using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DailyReporter.Services
{
    public class DailyReportService
    {
        public string ReportBaseDir { get; set; }
        public string OllamaModel { get; set; }

        public DailyReportService(string reportBaseDir, string ollamaModel)
        {
            ReportBaseDir = reportBaseDir;
            OllamaModel = ollamaModel;
        }

        public async Task<string> GenerateReportAsync(string repoPath)
        {
            if (string.IsNullOrWhiteSpace(repoPath) || !Directory.Exists(repoPath))
                throw new DirectoryNotFoundException($"指定されたパスが存在しません: {repoPath}");

            string projectName = Path.GetFileName(
                repoPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            );

            string projectDir = Path.Combine(ReportBaseDir, projectName);
            Directory.CreateDirectory(projectDir);

            // 1) git diff 取得
            string diff = await GetGitDiffAsync(repoPath);
            if (string.IsNullOrWhiteSpace(diff))
            {
                // 差分がない場合は Python と同じ挙動にするなら
                return "";
            }

            // 2) 過去の「今後の目標」を取得
            string previousGoals = LoadLatestPastGoals(projectDir);
            if (string.IsNullOrWhiteSpace(previousGoals))
            {
                previousGoals = "（過去の日報が見つかりませんでした）";
            }

            // 3) ollama に投げて日報生成
            string reportText = await CallOllamaAsync(diff, previousGoals);


            // 画面にはテキストだけ返す（保存パスは別で返したければプロパティ化してもOK）
            return reportText + Environment.NewLine;
        }

        private async Task<string> GetGitDiffAsync(string repoPath)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = "diff origin/main..HEAD --stat --unified=0",
                    WorkingDirectory = repoPath,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                using var proc = Process.Start(psi);
                if (proc == null) return string.Empty;

                string output = await proc.StandardOutput.ReadToEndAsync();
                string error = await proc.StandardError.ReadToEndAsync();
                await proc.WaitForExitAsync();

                // 必要なら error ログをどこかに表示
                return output;
            }
            catch (Exception ex)
            {
                return $"git 実行時にエラーが発生しました: {ex.Message}";
            }
        }

        private async Task<string> CallOllamaAsync(string diffText, string prevGoalPart)
        {
            if (string.IsNullOrWhiteSpace(diffText))
            {
                return "本日はコードの変更はありませんでした。";
            }

            string prompt = $@"
あなたは Unity ゲーム開発者の日報を作成するアシスタントです。
以下の Git の差分情報と【過去の目標】をもとに、今日行った作業内容を日本語で要約してください。

【重要な禁止事項】
- Markdown 記法は一切使わない。
- 行頭に **, *, -, +, #, 数字+ドット（1. など）を絶対に付けない。
- 見出しを太字にしない。**見出し** のような書き方は禁止。
- 箇条書きにアスタリスク (*) やハイフン (-) を使わない。

【出力形式（絶対に守ること）】
- 日本語で書く。
- 見出しは必ず次の3つだけをこの順番で使う：
〇今日の目標
〇作業内容
〇今後の目標
- 見出しの行は、行頭に「〇」を付け、その後に見出し名を書く（例：〇作業内容）。
- 見出しの前後に空行を1行ずつ入れる。
- 箇条書きには、行頭に全角の「・」だけを使う（例：・～～～～）。
- 変更したファイルのパス（Assets/～ など）は書かない。
- ChatGPT や AI アシスタントなど、自分が AI であることを示す文を書かない。

【目標の扱いルール（ここが重要）】
1. 下に与える【過去の目標】は、前回の日報の「〇今後の目標」に書かれていた内容である。
2. まず、【過去の目標】の各項目について、今日の Git diff から見て
   - 「達成された」
   - 「一部進んだが継続が必要」
   - 「まだ手つかず」
   のどれかをあなたの中で判断する（判断結果はそのまま出力しない）。
3. 〇今日の目標には、
   - 【過去の目標】のうち「今日フォーカスした／着手した」と考えられる項目
   - もしくは今日新たに発生した目標
   を、自然な形でまとめて書く。
4. 〇作業内容には、Git diff から読み取れる実際の作業内容を書く。
5. 〇今後の目標には、
   - 【過去の目標】のうち「一部進んだが継続が必要」または「手つかず」と判断したもの
   を中心に、継続すべきタスクとして書く。
   - 必要に応じて、新しく発生した継続タスクを追加してもよい。
6. 〇今後の目標には、【過去の目標】に含まれていた内容を出来るだけ活かしつつ、
   表現を少し整えて書き直すことは許可するが、意味が変わるように書き換えない。

【出力例（形式のサンプル）】
〇今日の目標
・ブラシ設定 UI の仕様整理と実装方針の確認
・描画処理まわりの負荷軽減の方向性を検討する

〇作業内容
・ブラシサイズ選択 UI のレイアウトを調整し、クリックしやすい配置に変更した
・描画処理のパラメータを見直し、不要な処理を削除して軽量化した

〇今後の目標
・ブラシ設定 UI の細部調整と実機テスト
・描画負荷の継続的な計測と最適化

【過去の目標】
{prevGoalPart}

【Git diff】
{diffText}
";

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "ollama",
                    Arguments = $"run {OllamaModel}",
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardInputEncoding = Encoding.UTF8,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                using var proc = Process.Start(psi);
                if (proc == null)
                    return "ollama の起動に失敗しました。";

                await proc.StandardInput.WriteAsync(prompt);
                proc.StandardInput.Close();

                string output = await proc.StandardOutput.ReadToEndAsync();
                string error = await proc.StandardError.ReadToEndAsync();
                await proc.WaitForExitAsync();

                if (proc.ExitCode != 0)
                {
                    return $"ollama 実行時にエラーが発生しました:\n{error}";
                }

                return output;
            }
            catch (FileNotFoundException)
            {
                return "ollama コマンドが見つかりません。インストールと PATH 設定を確認してください。";
            }
            catch (Exception ex)
            {
                return $"ollama 呼び出し中に例外が発生しました: {ex.Message}";
            }
        }

        public string SaveReport(string projectName, string text)
        {
            string today = DateTime.Today.ToString("yyyyMMdd");
            string today2 = DateTime.Today.ToString("yyyy/MM/dd");
            string projectDir = Path.Combine(ReportBaseDir, projectName);
            Directory.CreateDirectory(projectDir);

            string filename = Path.Combine(projectDir, $"日報[{today}].txt");

            var sb = new StringBuilder();
            sb.AppendLine($"[{today2} 日報]");
            sb.AppendLine();
            sb.AppendLine(text.Trim());
            sb.AppendLine();

            File.WriteAllText(filename, sb.ToString(), Encoding.UTF8);
            return filename;
        }

        private string LoadLatestPastGoals(string projectDir)
        {
            if (!Directory.Exists(projectDir)) return string.Empty;

            DateTime today = DateTime.Today;
            var reportFiles = Directory.GetFiles(projectDir, "日報[*.txt");

            var datedReports = new List<(DateTime date, string path)>();

            foreach (var file in Directory.GetFiles(projectDir, "日報[*.txt"))
            {
                string name = Path.GetFileName(file);
                // 日報[YYYYMMDD].txt
                var m = Regex.Match(name, @"日報\[(\d{4})(\d{2})(\d{2})\]\.txt$");
                if (!m.Success) continue;

                int y = int.Parse(m.Groups[1].Value);
                int mth = int.Parse(m.Groups[2].Value);
                int d = int.Parse(m.Groups[3].Value);
                var date = new DateTime(y, mth, d);

                if (date < today)
                {
                    datedReports.Add((date, file));
                }
            }

            if (!datedReports.Any()) return string.Empty;

            var latest = datedReports.OrderByDescending(t => t.date).First();
            string text = File.ReadAllText(latest.path, Encoding.UTF8);

            // 「〇今後の目標」以降を正規表現で抜き出す
            var match = Regex.Match(text, @"〇今後の目標\s*(.*?)\s*〇", RegexOptions.Singleline);
            if (!match.Success)
            {
                match = Regex.Match(text, @"〇今後の目標\s*(.*)$", RegexOptions.Singleline);
            }

            if (!match.Success) return string.Empty;

            return match.Groups[1].Value.Trim();
        }
    }
}
