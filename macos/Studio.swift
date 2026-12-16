import AppKit
import SwiftUI
import Carbon.HIToolbox
import ServiceManagement

struct Profile: Codable, Equatable {
    var light = Light()
    var previous: Light?
    var mode: Beam = .frame
    var clearDock = true
    var follow = true
    var radius = 110
}

enum CloseChoice: String, Codable { case hide, quit }
enum LoginMode { case off, panel, menu }

struct Preferences: Codable {
    var display = ""
    var edit = "*"
    var profiles = [String:Profile]()
    var monitors: [String:MonitorOptions]?
    func monitor(_ id:String) -> MonitorOptions { monitors?[id] ?? MonitorOptions() }
    var russian = Locale.preferredLanguages.first?.hasPrefix("ru") ?? false
    var reminders = true
    var nextCheck = Date.distantPast
    var skipped = ""
    var shortcuts = true
    // Absent in older saved profiles. A missing choice always means ask first.
    var closeChoice: CloseChoice?
    var launchInMenu: Bool?
    var loginInMenu: Bool?
    func startsHidden(atLogin: Bool) -> Bool {
        (atLogin ? loginInMenu : launchInMenu) == true
    }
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
        if ids.count < 2 { display = ids.first ?? "" }
        else if display != "*" && !ids.contains(display) { display = ids[0] }
        if edit != "*" && !ids.contains(edit) { edit = "*" }
        if let first = ids.first, profiles[first]?.mode == .softbox {
            profiles[first]?.mode = .frame
        }
    }
    func profile(_ id: String) -> Profile { profiles[id] ?? Profile() }
    var target: String { display == "*" ? edit : display }
    func targets(_ ids:[String]) -> [String] { target == "*" ? ids : [target] }
    mutating func change(_ ids: [String], _ action: (inout Profile) -> Void) {
        for id in targets(ids) {
            var value = profile(id)
            action(&value)
            if id == ids.first && value.mode == .softbox { value.mode = .frame }
            profiles[id] = value
        }
    }
    func shape(on id: String, primary: Bool) -> Beam? {
        guard display == "*" || display == id else { return nil }
        let mode = profile(id).mode
        return mode == .softbox && primary ? .frame : mode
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
                else if prefs.monitors != oldValue.monitors { updateBrightness(force:true) }
            }
        }
    }
    @Published var active = false
    @Published var settings = false { didSet { if running { updateBrightness() } } }
    @Published var tab = 0 { didSet { if running { updateBrightness() } } }
    @Published var inspected = "" { didSet { if running { updateBrightness(force:true) } } }
    @Published var levels=[String:MonitorState]()
    var monitorID:String {
        if ids.contains(inspected) { return inspected }
        return ids.contains(prefs.target) ? prefs.target : ids.first ?? ""
    }
    func monitorBinding<T>(_ field: WritableKeyPath<MonitorOptions,T>) -> Binding<T> {
        let id=monitorID
        return Binding(get:{ self.prefs.monitor(id)[keyPath:field] },set:{ value in
            var options=self.prefs.monitors ?? [:]
            options[id,default:MonitorOptions()][keyPath:field]=value
            self.prefs.monitors=options
        })
    }
    private let hardware=MonitorQueue()
    private var poll:Timer?
    private func shadeLayers() {
        for (id,layer) in layers {
            let config=prefs.monitor(id)
            layer.beam.shade=config.enabled && levels[id]?.boosted == true ? config.shade : 0
        }
    }
    private func updateBrightness(force:Bool=false) {
        guard !testing else { return }
        var targets=[String:Int]()
        for id in layers.keys where active && prefs.monitor(id).enabled {
            targets[id]=prefs.monitor(id).target
        }
        if targets.isEmpty { poll?.invalidate(); poll=nil }
        else if poll == nil {
            poll=Timer.scheduledTimer(withTimeInterval:4,repeats:true) { [weak self] _ in
                self?.updateBrightness(force:true)
            }
        }
        shadeLayers()
        hardware.update(ids:ids,targets:targets,inspect:settings && tab == 3 ? monitorID : nil,force:force) { [weak self] states in
            self?.levels=states
            self?.shadeLayers()
        }
    }
    @Published private(set) var loginMode = LoginMode.off
    @Published private(set) var needsApproval = false
    @Published private(set) var loginError = false
    @Published var checking = false
    @Published var checked = false
    @Published var problem = false
    @Published var update: Release? { didSet { if running { configureMenu() } } }
    private var screens = NSScreen.screens
    @Published var outputs = NSScreen.screens.map { (id: $0.beamID, name: $0.localizedName) }
    var ids: [String] { outputs.map { $0.id } }
    var profiles: [Profile] { prefs.targets(ids).map { prefs.profile($0) } }
    var current: Profile { profiles.first ?? Profile() }
    var allMax: Bool { profiles.allSatisfy { $0.light == .maximum } }
    var selection: Beam? {
        let list = profiles.map { $0.mode }
        if list.count > 1 && list.first == .frame && list.dropFirst().allSatisfy({ $0 == .softbox }) { return .softbox }
        return list.allSatisfy({ $0 == list.first }) ? list.first : nil
    }
    func different<T:Equatable>(_ key: KeyPath<Profile,T>) -> Bool {
        profiles.dropFirst().contains { $0[keyPath:key] != current[keyPath:key] }
    }
    func bind<T>(_ key: WritableKeyPath<Profile,T>) -> Binding<T> {
        Binding(get: { self.current[keyPath:key] }, set: { v in self.prefs.change(self.ids) { $0[keyPath:key] = v } })
    }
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
    func refreshLogin() {
        guard !testing, #available(macOS 13, *) else { return }
        let status = SMAppService.mainApp.status
        needsApproval = status == .requiresApproval
        loginMode = status == .enabled || needsApproval ? (prefs.loginInMenu == true ? .menu : .panel) : .off
        if status == .enabled { loginError = false }
    }
    func setLogin(_ mode: LoginMode) {
        guard !testing, #available(macOS 13, *) else { return }
        let service = SMAppService.mainApp
        loginError = false
        do {
            if mode == .off {
                if service.status != .notRegistered { try service.unregister() }
            } else {
                if service.status != .enabled && service.status != .requiresApproval {
                    try service.register()
                }
                prefs.loginInMenu = mode == .menu
            }
        } catch {
            if mode != .off && service.status == .requiresApproval { prefs.loginInMenu = mode == .menu }
            else { loginError = true }
        }
        refreshLogin()
        if loginMode != mode { loginError = true }
    }
    func applicationDidBecomeActive(_ notification: Notification) {
        if running { refreshLogin() }
    }
    func applicationDidFinishLaunching(_ note: Notification) {
        // The launch Apple event is available only during this callback.
        let event = NSAppleEventManager.shared().currentAppleEvent
        let atLogin = event?.eventID == kAEOpenApplication &&
            event?.paramDescriptor(forKeyword: keyAEPropData)?.enumCodeValue == keyAELaunchedAsLogInItem
        let hidden = prefs.startsHidden(atLogin: atLogin)
        refreshLogin()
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
        updateBrightness(force:true)
        configureMenu()
        registerKeys()
        NSWorkspace.shared.notificationCenter.addObserver(self, selector: #selector(sleeping),
            name: NSWorkspace.willSleepNotification, object: nil)
        NSWorkspace.shared.notificationCenter.addObserver(self, selector: #selector(waking),
            name: NSWorkspace.didWakeNotification, object: nil)
        if !hidden || !item.isVisible { show() }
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
        outputs = next.map { (id: $0.beamID, name: $0.localizedName) }
        prefs.validate(next.map(\.beamID))
        updateBrightness(force:true)
        fit()
    }
    func applicationWillTerminate(_ note: Notification) {
        reminderTimer?.invalidate()
        clearKeys()
        if let ref = handler { RemoveEventHandler(ref) }
        if active { toggle() }
        hardware.finish()
    }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if running { show() }
        return true
    }
    func windowShouldClose(_ sender: NSWindow) -> Bool {
        guard sender === panel else { return true }
        guard sender.attachedSheet == nil else { return false }
        if let action = prefs.closeChoice {
            finishClose(action, remember: false)
            return false
        }
        let alert = NSAlert()
        alert.alertStyle = .informational
        alert.messageText = t("Закрыть Softbeam?", "Close Softbeam?")
        alert.informativeText = t(
            "Скрытую панель можно открыть через значок солнца в строке меню. При выходе свет выключится. Выбор можно изменить в «Настройки → Общие».",
            "Reopen the hidden panel from the sun in the menu bar. Quitting turns off the light. Change this later in Settings → General.")
        alert.addButton(withTitle: t("Скрыть панель", "Hide panel"))
        alert.addButton(withTitle: t("Выйти", "Quit"))
        alert.addButton(withTitle: t("Отмена", "Cancel")).keyEquivalent = "\u{1b}"
        alert.showsSuppressionButton = true
        let remember = alert.suppressionButton
        remember?.title = t("Запомнить выбор", "Remember my choice")
        remember?.state = .off
        alert.beginSheetModal(for: sender) { [weak self] response in
            guard response == .alertFirstButtonReturn || response == .alertSecondButtonReturn else { return }
            self?.finishClose(response == .alertFirstButtonReturn ? .hide : .quit,
                              remember: remember?.state == .on)
        }
        return false
    }
    func finishClose(_ action: CloseChoice, remember: Bool) {
        if remember { prefs.closeChoice = action }
        if action == .hide { panel.orderOut(nil) }
        else { DispatchQueue.main.async { NSApp.terminate(nil) } }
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
    @objc func waking(_ note: Notification) { updateBrightness(force:true) }
    @objc func show() {
        if NSApp.activationPolicy() != .regular { NSApp.setActivationPolicy(.regular) }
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
        if mode == .softbox && p.display == ids.first && ids.count > 1 { p.display = ids[1] }
        p.change(ids) { $0.mode = mode }
        prefs = p
    }
    func boost() {
        let restore = allMax
        prefs.change(ids) { p in
            if restore { p.light = p.previous ?? Light(); p.previous = nil }
            else if p.light != .maximum { p.previous = p.light; p.light = .maximum }
        }
    }
    private func refresh() {
        let selected = active ? screens.filter { prefs.display == "*" || prefs.display == $0.beamID } : []
        for key in Array(layers.keys) where !selected.contains(where: { $0.beamID == key }) {
            layers.removeValue(forKey: key)?.orderOut(nil)
        }
        if active, let here = panel.screen,
           prefs.shape(on: here.beamID, primary: here == screens.first) == .softbox,
           let safe = screens.first(where: { prefs.shape(on: $0.beamID, primary: $0 == screens.first) != .softbox }) {
            panel.setFrameOrigin(NSPoint(x: safe.visibleFrame.midX-panel.frame.width/2,
                                         y: safe.visibleFrame.midY-panel.frame.height/2))
        }
        for screen in selected {
            let id = screen.beamID
            let profile = prefs.profile(id)
            let area = profile.clearDock ? screen.visibleFrame : screen.frame
            let layer = layers[id] ?? LightLayer(area: area)
            layers[id] = layer
            if layer.frame != area { layer.setFrame(area, display: true) }
            layer.beam.light = profile.light
            layer.beam.mode = prefs.shape(on: id, primary: screen == screens.first) ?? .frame
            layer.beam.radius = CGFloat(profile.radius)
            layer.beam.needsDisplay = true
            layer.follow(profile.follow ? NSEvent.mouseLocation : nil)
            if !layer.isVisible { layer.orderFrontRegardless() }
        }
        updateBrightness()
        if !active || !selected.contains(where: { prefs.profile($0.beamID).follow }) {
            pointerTimer?.invalidate()
            pointerTimer = nil
        } else if pointerTimer == nil {
            let timer = Timer(timeInterval: 1/45.0, repeats: true) { [weak self] _ in
                guard let self = self else { return }
                let point = NSEvent.mouseLocation
                for (id,layer) in self.layers where self.prefs.profile(id).follow { layer.follow(point) }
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
            prefs.change(ids) { $0.light.brightness = min(100, max(1, $0.light.brightness + (index == 2 ? 5 : -5))) }
        }
    }
}
