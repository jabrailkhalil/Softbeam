import Foundation
import AppKit

struct Release: Decodable {
    let tag_name: String
    let prerelease: Bool
    let draft: Bool
    struct Asset: Decodable { let name: String; let state: String }
    let assets: [Asset]
    static let file = "Softbeam-macOS.zip"
    static let current = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as! String
    static let feed = URL(string: "https://api.github.com/repos/jabrailkhalil/Softbeam/releases/latest")!
    var download: URL? {
        guard !draft, !prerelease, tag_name.range(of: #"^v(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})\z"#, options: .regularExpression) != nil,
              assets.contains(where: { $0.name == Self.file && $0.state == "uploaded" }) else { return nil }
        return URL(string: "https://github.com/jabrailkhalil/Softbeam/releases/download/\(tag_name)/\(Self.file)")
    }
    var newer: Bool {
        String(tag_name.dropFirst()).compare(Self.current, options: .numeric) == .orderedDescending
    }
}

extension Studio {
    func check(manual: Bool) {
        guard !checking, manual || (prefs.reminders && prefs.nextCheck <= Date()) else { return }
        checking = true
        if manual { problem = false }
        var request = URLRequest(url: Release.feed, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 12)
        request.setValue("Softbeam/\(Release.current)", forHTTPHeaderField: "User-Agent")
        request.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        URLSession.shared.dataTask(with: request) { [weak self] data, response, _ in
            let status = (response as? HTTPURLResponse)?.statusCode
            let parsed = data.flatMap { try? JSONDecoder().decode(Release.self, from: $0) }
            DispatchQueue.main.async {
                guard let self = self else { return }
                self.checking = false
                guard manual || self.prefs.reminders else { return }
                guard status == 200, let release = parsed, release.download != nil || !release.newer else {
                    if manual { self.problem = true }
                    self.prefs.nextCheck = Date().addingTimeInterval(3600)
                    return
                }
                self.problem = false
                self.checked = true
                self.prefs.nextCheck = Date().addingTimeInterval(86400)
                self.update = release.newer && (manual || release.tag_name != self.prefs.skipped) ? release : nil
            }
        }.resume()
    }
    func later(skip: Bool) {
        guard let latest = update else { return }
        if skip { prefs.skipped = latest.tag_name }
        else if prefs.skipped == latest.tag_name { prefs.skipped = "" }
        prefs.nextCheck = Date().addingTimeInterval(86400)
        update = nil
        checked = false
    }
    func download() {
        guard let url = update?.download else { return }
        if NSWorkspace.shared.open(url) { later(skip: false) }
    }
}
