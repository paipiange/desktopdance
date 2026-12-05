import AppKit

/// 从 GitHub Releases 检查更新。
enum Updater {
    static let repo = "paipiange/desktopdance"
    static let releasesURL = URL(string: "https://github.com/\(repo)/releases")!
    /// 官网下载页（控制窗口顶部会显示，可点开也可复制），跟 Windows 版同一个地址。
    static let websiteURL = URL(string: "https://paipiange.com/software/desktopdance.html")!

    /// 当前程序版本（Info.plist 的 CFBundleShortVersionString）。
    static var currentVersion: String {
        Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "1.0.0"
    }

    /// 查最新 Release 的版本号和下载地址；失败返回 nil。
    static func latest() async -> (version: String, url: String)? {
        guard let url = URL(string: "https://api.github.com/repos/\(repo)/releases/latest") else { return nil }
        do {
            var req = URLRequest(url: url)
            req.setValue("DesktopDance-Updater", forHTTPHeaderField: "User-Agent")
            let (data, _) = try await URLSession.shared.data(for: req)
            guard let obj = try JSONSerialization.jsonObject(with: data) as? [String: Any],
                  let version = obj["tag_name"] as? String else { return nil }
            var assetURL = ""
            if let assets = obj["assets"] as? [[String: Any]] {
                for a in assets {
                    if let name = a["name"] as? String, name.hasSuffix(".zip") || name.hasSuffix(".dmg") {
                        assetURL = a["browser_download_url"] as? String ?? ""
                        break
                    }
                }
            }
            return (version, assetURL)
        } catch { return nil }
    }

    /// 打开 GitHub Releases 页面（「GitHub 下载更新」）。
    static func openReleases() {
        NSWorkspace.shared.open(releasesURL)
    }
}
