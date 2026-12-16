import AppKit
import SwiftUI
import Carbon.HIToolbox

struct Preferences: Codable {
    var light = Light()
    var previous: Light?
    var mode: Beam = .frame
    var display = ""
    var clearDock = true
    var follow = true
    var radius = 110
    var russian = Locale.preferredLanguages.first?.hasPrefix("ru") ?? false
    var reminders = true
    var nextCheck = Date.distantPast
    var skipped = ""
    var shortcuts = true
    static let key = "Softbeam.Lighting.v1"
    static func read() -> Self {
        guard let data = UserDefaults.standard.data(forKey: key),
              let saved = try? JSONDecoder().decode(Self.self, from: data) else { return Self() }
        return saved
    }
    func save() {
        if let data = try? JSONEncoder().encode(self) { UserDefaults.standard.set(data, forKey: Self.key) }
    }
    mutating func validate(_ ids: [String]) {
        if ids.count < 2 { if mode == .softbox { mode = .frame }; display = ids.first ?? "" }
        else if display != "*" && !ids.contains(display) { display = ids[0] }
        radius = min(200, max(50, radius))
    }
    func shape(on id: String, primary: Bool) -> Beam? {
        guard display == "*" || display == id else { return nil }
        return mode == .softbox && display == "*" && primary ? .frame : mode
    }
}

final class Studio: NSObject, ObservableObject, NSApplicationDelegate, NSWindowDelegate {
    @Published var prefs = Preferences.read() {
        didSet {
            if !testing { prefs.save() }
            if running {
                if prefs.shortcuts != oldValue.shortcuts { registerKeys() }
                if prefs.russian != oldValue.russian { configureMenu() }
                if active { refresh() }
            }
        }
    }
    @Published var active = false
    @Published var settings = false
    @Published var tab = 0
    @Published var checking = false
    @Published var checked = false
    @Published var problem = false
    @Published var update: Release? { didSet { if running { configureMenu() } } }
    @Published var screens = NSScreen.screens
    @Published var keyOK = [Bool](repeating: false, count: 4)
    var testing = false
    private var running = false
    private(set) var panel: NSWindow!
    private var item: NSStatusItem!
    private(set) var layers: [String: LightLayer] = [:]
    private var pointerTimer: Timer?
    private var reminderTimer: Timer?
    private var hotkeys = [EventHotKeyRef]()
    private var handler: EventHandlerRef?
    func t(_ ru: String, _ en: String) -> String { prefs.russian ? ru : en }
    func applicationDidFinishLaunching(_ note: Notification) {
        prefs.validate(screens.map(\.beamID))
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        panel = NSWindow(contentRect: NSRect(x:0,y:0,width:460,height:688),
            styleMask: [.titled,.closable,.miniaturizable,.fullSizeContentView], backing: .buffered, defer: false)
        panel.title = "Softbeam"
        panel.titleVisibility = .hidden
        panel.titlebarAppearsTransparent = true
        panel.backgroundColor = NSColor(srgbRed: 0.098, green: 0.098, blue: 0.118, alpha: 1)
        panel.appearance = NSAppearance(named: .darkAqua)
        panel.isReleasedWhenClosed = false
        panel.isMovableByWindowBackground = true
        panel.delegate = self
        panel.level = NSWindow.Level(rawValue: NSWindow.Level.floating.rawValue + 1)
        panel.collectionBehavior = [.moveToActiveSpace, .fullScreenAuxiliary]
        panel.contentView = NSHostingView(rootView: PanelView(s: self).ignoresSafeArea())
        fit()
        panel.center()
        running = true
        configureMenu()
        registerKeys()
        NSWorkspace.shared.notificationCenter.addObserver(self, selector: #selector(sleeping),
            name: NSWorkspace.willSleepNotification, object: nil)
        show()
        if testing {
            DispatchQueue.main.asyncAfter(deadline:.now()+0.35) {
                checkMac(self)
                NSApp.terminate(nil)
            }
            return
        }
        check(manual: false)
        reminderTimer = Timer.scheduledTimer(withTimeInterval: 900, repeats: true) { [weak self] _ in self?.check(manual: false) }
    }
    func applicationDidChangeScreenParameters(_ notification: Notification) {
        guard running else { return }
        let next = NSScreen.screens
        if next.map(\.beamID) != screens.map(\.beamID) && active { toggle() }
        screens = next
        prefs.validate(next.map(\.beamID))
        fit()
    }
    func applicationWillTerminate(_ note: Notification) {
        reminderTimer?.invalidate()
        clearKeys()
        if let ref = handler { RemoveEventHandler(ref) }
        if active { toggle() }
    }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if running { show() }
        return true
    }
    func windowShouldClose(_ sender: NSWindow) -> Bool {
        if active { toggle() }
        NSApp.terminate(nil)
        return true
    }
    func windowDidChangeScreen(_ notification: Notification) { if running { fit() } }
    func fit() {
        guard let screen = panel.screen ?? screens.first else { return }
        let a = screen.visibleFrame
        let ratio = min(1, (a.height-12)/688, (a.width-12)/460)
        let size = CGSize(width: floor(460*ratio), height: floor(688*ratio))
        if panel.frame.size != size { panel.setContentSize(size) }
        let frame = panel.constrainFrameRect(panel.frame, to: screen)
        if panel.frame != frame { panel.setFrame(frame, display: true) }
    }
    @objc func sleeping(_ note: Notification) { if active { toggle() } }
    @objc func show() {
        if panel.isMiniaturized { panel.deminiaturize(nil) }
        fit()
        panel.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }
    @objc func toggle() {
        active.toggle()
        refresh()
        configureMenu()
    }
    @objc func openUpdates() {
        settings = true
        tab = 1
        show()
    }
    func configureMenu() {
        let name = active ? "sun.max.fill" : "sun.max"
        item.button?.image = NSImage(systemSymbolName: name, accessibilityDescription: "Softbeam")
        item.button?.title = update == nil ? "" : " •"
        item.button?.toolTip = active ? t("Свет включён","Light on") : t("Свет выключен","Light off")
        let menu = NSMenu()
        func add(_ name: String, _ action: Selector, _ key: String = "") {
            let cmd = menu.addItem(withTitle: name, action: action, keyEquivalent: key)
            cmd.target = self
        }
        add(t("Открыть Softbeam","Show Softbeam"), #selector(show))
        add(active ? t("Выключить свет","Turn off") : t("Включить свет","Turn on"), #selector(toggle))
        if let u = update { add(t("Доступна версия ","Update available ") + u.tag_name, #selector(openUpdates)) }
        menu.addItem(.separator())
        menu.addItem(withTitle: t("Выйти из Softbeam","Quit Softbeam"), action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        item.menu = menu
        let main = NSMenu()
        let appMenu = main.addItem(withTitle: "Softbeam", action: nil, keyEquivalent: "")
        appMenu.submenu = menu.copy() as? NSMenu
        NSApp.mainMenu = main
    }
    func setMode(_ mode: Beam) {
        var p = prefs
        p.mode = mode
        if mode == .softbox && p.display == screens.first?.beamID && screens.count > 1 { p.display = screens[1].beamID }
        prefs = p
    }
    func boost() {
        var p = prefs
        if p.light == .maximum { p.light = p.previous ?? Light(); p.previous = nil }
        else { p.previous = p.light; p.light = .maximum }
        prefs = p
    }
    private func refresh() {
        let selected = active ? screens.filter { prefs.display == "*" || prefs.display == $0.beamID } : []
        for key in Array(layers.keys) where !selected.contains(where: { $0.beamID == key }) {
            layers.removeValue(forKey: key)?.orderOut(nil)
        }
        if active && prefs.mode == .softbox, let here = panel.screen,
           prefs.shape(on: here.beamID, primary: here == screens.first) == .softbox,
           let safe = screens.first(where: { prefs.shape(on: $0.beamID, primary: $0 == screens.first) != .softbox }) {
            panel.setFrameOrigin(NSPoint(x: safe.visibleFrame.midX-panel.frame.width/2,
                                         y: safe.visibleFrame.midY-panel.frame.height/2))
        }
        for screen in selected {
            let id = screen.beamID
            let area = prefs.clearDock ? screen.visibleFrame : screen.frame
            let layer = layers[id] ?? LightLayer(area: area)
            layers[id] = layer
            if layer.frame != area { layer.setFrame(area, display: true) }
            layer.beam.light = prefs.light
            layer.beam.mode = prefs.shape(on: id, primary: screen == screens.first) ?? .frame
            layer.beam.radius = CGFloat(prefs.radius)
            layer.beam.needsDisplay = true
            layer.follow(prefs.follow ? NSEvent.mouseLocation : nil)
            if !layer.isVisible { layer.orderFrontRegardless() }
        }
        if !active || !prefs.follow {
            pointerTimer?.invalidate()
            pointerTimer = nil
        } else if pointerTimer == nil {
            let timer = Timer(timeInterval: 1/45.0, repeats: true) { [weak self] _ in
                guard let self = self else { return }
                let point = NSEvent.mouseLocation
                for layer in self.layers.values { layer.follow(point) }
            }
            RunLoop.main.add(timer, forMode: .common)
            pointerTimer = timer
        }
    }
    private func clearKeys() {
        for k in hotkeys { UnregisterEventHotKey(k) }
        hotkeys.removeAll()
        keyOK = Array(repeating: false, count: 4)
    }
    private func registerKeys() {
        clearKeys()
        guard prefs.shortcuts else { return }
        if handler == nil {
            var spec = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
            InstallEventHandler(GetApplicationEventTarget(), { _, event, user in
                guard let user = user else { return OSStatus(eventNotHandledErr) }
                var key = EventHotKeyID()
                let result = GetEventParameter(event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID),
                    nil, MemoryLayout<EventHotKeyID>.size, nil, &key)
                guard result == noErr, key.signature == 0x5342454D else { return OSStatus(eventNotHandledErr) }
                let studio = Unmanaged<Studio>.fromOpaque(user).takeUnretainedValue()
                let id = Int(key.id)
                DispatchQueue.main.async { studio.command(id) }
                return noErr
            }, 1, &spec, Unmanaged.passUnretained(self).toOpaque(), &handler)
        }
        guard handler != nil else { return }
        for (i,key) in [kVK_ANSI_L, kVK_ANSI_K, kVK_UpArrow, kVK_DownArrow].enumerated() {
            var ref: EventHotKeyRef?
            let id = EventHotKeyID(signature: 0x5342454D, id: UInt32(i))
            let status = RegisterEventHotKey(UInt32(key), UInt32(controlKey | optionKey), id,
                                              GetApplicationEventTarget(), 0, &ref)
            if status == noErr, let ref = ref { hotkeys.append(ref); keyOK[i] = true }
        }
    }
    func command(_ index: Int) {
        if index == 0 { toggle() }
        if index == 1 { show() }
        if index == 2 || index == 3 {
            prefs.light.brightness = min(100, max(1, prefs.light.brightness + (index == 2 ? 5 : -5)))
        }
    }
}
