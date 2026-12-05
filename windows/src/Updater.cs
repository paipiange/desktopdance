using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace DesktopDance
{
    /// <summary>从 GitHub Releases 检查 / 下载更新。</summary>
    public static class Updater
    {
        public const string Repo = "paipiange/desktopdance";
        public const string ReleasesUrl = "https://github.com/" + Repo + "/releases";
        /// <summary>官网下载页（控制窗口顶部会显示，可点开也可复制）。</summary>
        public const string WebsiteUrl = "https://paipiange.com/software/desktopdance.html";

        /// <summary>当前程序版本（csproj 的 Version，如 1.0.0）。</summary>
        public static string CurrentVersion =>
            Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

        /// <summary>查最新 Release 的版本号和 exe 下载地址；失败返回 null。</summary>
        public static async Task<(string version, string exeUrl)?> LatestAsync()
        {
            try
            {
                using var client = new HttpClient();
                client.DefaultRequestHeaders.UserAgent.ParseAdd("DesktopDance-Updater");
                string json = await client.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest");
                using var doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;
                string version = root.TryGetProperty("tag_name", out var t) ? (t.GetString() ?? "") : "";
                string exeUrl = "";
                if (root.TryGetProperty("assets", out var assets))
                {
                    foreach (var a in assets.EnumerateArray())
                    {
                        string name = a.TryGetProperty("name", out var n) ? (n.GetString() ?? "") : "";
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            exeUrl = a.TryGetProperty("browser_download_url", out var u) ? (u.GetString() ?? "") : "";
                            break;
                        }
                    }
                }
                if (version.Length == 0) return null;
                return (version, exeUrl);
            }
            catch { return null; }
        }

        /// <summary>打开 GitHub Releases 页面（「GitHub 下载更新」）。</summary>
        public static void OpenReleases()
        {
            try { Process.Start(new ProcessStartInfo(ReleasesUrl) { UseShellExecute = true }); }
            catch (Exception ex) { Log.Write("打开更新页失败：" + ex.Message); }
        }

        /// <summary>
        /// 「在线更新」：下载最新 exe，写一个替换脚本（等本进程退出后覆盖 exe 并重启）。
        /// 成功返回 null，失败返回错误说明。
        /// </summary>
        public static async Task<string?> OnlineUpdateAsync()
        {
            var latest = await LatestAsync();
            if (latest == null) return "查不到更新信息（可能是网络问题，或仓库未公开）";
            if (latest.Value.exeUrl.Length == 0) return "最新 Release 里没有 exe 文件";

            string curPath = Environment.ProcessPath ?? "";
            if (curPath.Length == 0) return "找不到当前程序的路径";
            string newPath = curPath + ".new.exe";
            try
            {
                using var client = new HttpClient();
                client.DefaultRequestHeaders.UserAgent.ParseAdd("DesktopDance-Updater");
                byte[] data = await client.GetByteArrayAsync(latest.Value.exeUrl);
                File.WriteAllBytes(newPath, data);
            }
            catch (Exception ex) { return "下载失败：" + ex.Message; }

            string bat = curPath + ".update.bat";
            string script =
                "@echo off\r\n" +
                "timeout /t 1 /nobreak >nul\r\n" +
                "move /y \"" + newPath + "\" \"" + curPath + "\"\r\n" +
                "start \"\" \"" + curPath + "\"\r\n" +
                "del \"%~f0\"\r\n";
            try
            {
                File.WriteAllText(bat, script);
                Process.Start(new ProcessStartInfo(bat) { UseShellExecute = true, CreateNoWindow = true });
                return null;
            }
            catch (Exception ex) { return "写更新脚本失败：" + ex.Message; }
        }
    }
}
