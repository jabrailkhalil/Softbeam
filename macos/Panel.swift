import SwiftUI
import AppKit
import ServiceManagement

private let amber = Color(red: 1, green: 0.765, blue: 0.455)
private let ink = Color(red: 0.098, green: 0.098, blue: 0.118)
private let tile = Color.white.opacity(0.06)
private let muted = Color(white: 0.72)

private struct Pill: ButtonStyle {
    var primary = false
    var selected = false
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.font(.system(size: 13, weight: .semibold))
            .foregroundColor(primary ? ink : selected ? amber : Color(white: 0.95))
            .padding(.horizontal, 12).frame(height: 34)
            .background(primary ? amber : selected ? amber.opacity(0.12) : tile)
            .cornerRadius(10).opacity(configuration.isPressed ? 0.64 : 1)
    }
}

private struct ScreenPreview: View {
    var light: Light
    var mode: Beam
    var body: some View {
        ZStack {
            LinearGradient(colors: [Color(red:0.35,green:0.26,blue:0.34),Color(red:0.95,green:0.57,blue:0.32)],
                           startPoint: .top, endPoint: .bottom)
            // Render the small scene with Core Graphics even on displays without Metal.
            Image(nsImage: NSImage(size:CGSize(width:149,height:85),flipped:false) { rect in
                guard let c = NSGraphicsContext.current?.cgContext else { return false }
                let w = rect.width, h = rect.height
                c.saveGState()
                c.translateBy(x:0,y:h)
                c.scaleBy(x:1,y:-1)
                c.setFillColor(NSColor(srgbRed:1,green:0.765,blue:0.455,alpha:1).cgColor)
                c.fillEllipse(in: CGRect(x:w*0.52, y:h*0.31, width:31, height:31))
                for i in 0...2 {
                    let y = h * [0.46,0.62,0.8][i]
                    c.beginPath()
                    c.move(to: CGPoint(x:0,y:y))
                    c.addCurve(to: CGPoint(x:w,y:y-12), control1: CGPoint(x:w*0.48,y:y+CGFloat(i == 1 ? -33 : 40)),
                               control2: CGPoint(x:w*0.63,y:y+CGFloat(i == 1 ? 41 : -25)))
                    c.addLine(to: CGPoint(x:w,y:h))
                    c.addLine(to: CGPoint(x:0,y:h))
                    c.closePath()
                    c.setFillColor(NSColor(srgbRed:0.10,green:0.10,blue:0.14,alpha:[0.24,0.60,0.90][i]).cgColor)
                    c.fillPath()
                }
                c.restoreGState()
                light.draw(c, in: rect.size, mode: mode, hole: nil, radius: 0)
                return true
            })
        }
        .frame(width: 149, height: 85).cornerRadius(6)
        .padding(4).background(ink).cornerRadius(9)
        .overlay(RoundedRectangle(cornerRadius: 9).stroke(Color.white.opacity(0.32)))
        .shadow(color:.black.opacity(0.5), radius:10, y:6)
        .accessibilityHidden(true)
    }
}

struct PanelView: View {
    @ObservedObject var s: Studio
    private func tr(_ ru: String, _ en: String) -> String { s.t(ru,en) }
    var body: some View {
        GeometryReader { geo in
            VStack(spacing: 16) {
                HStack(spacing: 9) {
                    Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 34,height: 34)
                    Text("Softbeam").font(.system(size: 21,weight:.semibold))
                    Spacer()
                    if s.update != nil && !(s.settings && s.tab == 1) {
                        Button(tr("Обновление","Update")) { s.settings = true; s.tab = 1 }
                            .buttonStyle(Pill(selected: true))
                    }
                    Button { s.tab = 0; s.settings.toggle() } label: {
                        Image(systemName: s.settings ? "arrow.left" : "slider.horizontal.3")
                            .font(.system(size: 17)).frame(width: 32,height: 32).contentShape(Rectangle())
                    }.buttonStyle(.plain).help(s.settings ? tr("Назад","Back") : tr("Настройки","Settings"))
                }.padding(.top, 29)
                if s.settings { preferences } else { lighting }
            }
            .padding(.horizontal,24).padding(.bottom,18)
            .frame(width:460,height:688,alignment:.top)
            .foregroundColor(Color(white:0.96)).accentColor(amber)
            .background(ink).environment(\.colorScheme,.dark)
            .scaleEffect(min(geo.size.width/460,geo.size.height/688), anchor:.top)
            .frame(width: geo.size.width,height:geo.size.height, alignment:.top)
        }
        .onExitCommand {
            if s.settings { s.settings = false }
            else if s.active { s.toggle() } else { NSApp.keyWindow?.miniaturize(nil) }
        }
    }

    private var editRow: some View {
        HStack(spacing:10) {
            Text(tr("Настроить","Adjust")).font(.system(size:13,weight:.medium))
            Picker(tr("Настроить","Adjust"),selection:$s.prefs.edit) {
                Text(tr("Вместе","Together")).tag("*")
                ForEach(s.outputs.indices,id:\.self) { i in
                    Text("№ \(i+1)").tag(s.outputs[i].id).help(s.outputs[i].name)
                }
            }.pickerStyle(.segmented).labelsHidden().frame(maxWidth:275)
        }.frame(maxWidth:.infinity,alignment:.trailing)
        .help(tr("Выбери экран для настройки. Свет на остальных останется включённым.",
                 "Choose which display to edit while all displays stay lit."))
    }

    private var lighting: some View {
        VStack(spacing: s.prefs.display == "*" ? 10 : 16) {
            HStack {
                VStack(alignment:.leading,spacing:15) {
                    HStack(spacing:8) {
                        Circle().fill(s.active ? Color.mint : muted).frame(width:8,height:8)
                        Text(s.active ? tr("Свет включён","Light on") : tr("Свет выключен","Light off")).font(.headline)
                    }
                    Button(action:s.toggle) {
                        Label(s.active ? tr("Выключить","Turn off") : tr("Включить","Turn on"),systemImage:"power")
                            .frame(width:117)
                    }.buttonStyle(Pill(primary: !s.active))
                }
                Spacer()
                if s.prefs.display == "*" && s.outputs.count > 1 {
                    let other = max(1,s.ids.firstIndex(of:s.prefs.edit) ?? 1)
                    ZStack {
                        ForEach([other,0],id:\.self) { i in
                            let id = s.outputs[i].id
                            let p = s.prefs.profile(id)
                            ScreenPreview(light:p.light, mode:p.mode)
                                .overlay(RoundedRectangle(cornerRadius:9).stroke(s.prefs.edit == id ? amber : Color.clear,lineWidth:3))
                                .scaleEffect(0.69).offset(x:i == 0 ? -46:46,y:i == 0 ? 9:-9)
                        }
                    }.frame(width:203)
                } else { ScreenPreview(light:s.current.light, mode:s.current.mode) }
            }
            .padding(.horizontal,23).frame(height:127)
            .background(LinearGradient(colors:[Color.white.opacity(0.07),Color(s.current.light.color).opacity(0.26)],
                startPoint:.leading,endPoint:.trailing)).cornerRadius(17)
            Picker(tr("Экран","Display"),selection:$s.prefs.display) {
                ForEach(s.outputs.indices,id:\.self) { i in
                    Text((s.outputs.count > 3 ? "№ " : tr("Экран ","Screen ")) + "\(i+1)").tag(s.outputs[i].id)
                        .help(s.outputs[i].name)
                }
                if s.outputs.count > 1 { Text(s.outputs.count == 2 ? tr("Оба экрана","Both") : tr("Все","All")).tag("*") }
            }.pickerStyle(.segmented).labelsHidden().controlSize(.large)
            if s.prefs.display == "*" { editRow }
            HStack {
                Text(tr("Форма света","Light shape")).font(.headline)
                Spacer()
                Button(action:s.boost) {
                    Label(s.allMax ? tr("Вернуть","Restore") : tr("Максимум","Max light"),
                          systemImage:s.allMax ? "arrow.uturn.backward" : "bolt")
                }.buttonStyle(Pill(selected:true))
            }
            HStack(spacing:9) {
                ForEach(Beam.allCases,id:\.rawValue) { mode in modeButton(mode) }
            }
            controls
            Spacer(minLength:0)
            Divider()
            HStack {
                Button { s.settings = true; s.tab = 0 } label: {
                    Label(tr("Настройки","Settings"),systemImage:"slider.horizontal.3")
                }
                Spacer()
                Button { s.inspected=""; s.tab=3; s.settings=true } label: {
                    Label(tr("Монитор","Monitor"),systemImage:"display")
                }.help(tr("Яркость выбранного экрана во время звонка","Temporary brightness for one display"))
                Spacer()
                Button {
                    s.prefs.change(s.ids) { $0.light = Light(); $0.previous = nil; $0.mode = .frame }
                } label: { Label(tr("Сбросить","Reset"),systemImage:"arrow.counterclockwise") }
            }.buttonStyle(.plain).foregroundColor(muted)
        }
    }
    private func modeButton(_ mode: Beam) -> some View {
        let studio = s.prefs.target == "*"
        let titles = [tr("Рамка","Frame"),tr("Сверху","Top"),tr("По бокам","Sides"),
                      studio ? tr("Студия","Studio") : tr("Софтбокс","Softbox")]
        let selected = s.selection == mode
        let disabled = mode == .softbox && (s.outputs.count < 2 || (s.prefs.display == "*" && s.prefs.edit == s.ids.first))
        return Button { s.setMode(mode) } label: {
            VStack(spacing:6) {
                Image(systemName:["rectangle.inset.filled","rectangle.topthird.inset.filled",
                                  "rectangle.split.3x1","rectangle.fill"][mode.rawValue]).font(.system(size:18))
                Text(titles[mode.rawValue]).font(.system(size:12.5,weight:.medium))
            }.frame(maxWidth:.infinity).frame(height:60)
                .foregroundColor(selected ? amber : Color(white:0.87))
                .background(selected ? amber.opacity(0.12) : tile).cornerRadius(12)
                .overlay(RoundedRectangle(cornerRadius:12).stroke(selected ? amber : Color.white.opacity(0.07)))
        }.buttonStyle(.plain).disabled(disabled).opacity(disabled ? 0.4 : 1)
         .help(disabled ? tr("Выбери дополнительный экран для софтбокса.","Select a secondary display for Softbox.") : titles[mode.rawValue])
    }
    private func slider(_ label: String, _ icon: String, _ field: WritableKeyPath<Profile,Int>, _ range: ClosedRange<Double>,
                        step: Double = 1, suffix: String = "%") -> some View {
        let value = s.bind(field)
        let values = s.profiles.map { $0[keyPath:field] }
        let summary = s.different(field) ? "\(values.min() ?? 0)–\(values.max() ?? 0)" : "\(value.wrappedValue)"
        return VStack(spacing:4) {
            HStack {
                Image(systemName:icon).frame(width:19).foregroundColor(muted)
                Text(label).font(.system(size:14,weight:.medium))
                Spacer()
                Text(summary + suffix).monospacedDigit().foregroundColor(amber)
            }
            Slider(value:Binding(get:{ Double(value.wrappedValue) },set:{ v in
                let rounded = Int(range.lowerBound + ((v-range.lowerBound)/step).rounded()*step)
                if rounded != value.wrappedValue { value.wrappedValue = rounded }
            }), in:range).accessibilityLabel(label)
                .accessibilityValue(summary + suffix)
                .accessibilityAdjustableAction { direction in
                    let delta = direction == .increment ? step : -step
                    value.wrappedValue = Int(min(range.upperBound,max(range.lowerBound,Double(value.wrappedValue)+delta)))
                }
        }
    }
    private var controls: some View {
        let box = s.current.mode == .softbox && s.prefs.target != "*"
        return VStack(spacing:13) {
            slider(tr("Яркость","Brightness"),"sun.max",\.light.brightness,1...100)
            slider(tr("Температура","Temperature"),"thermometer",\.light.kelvin,2500...8500,step:100,suffix:" K")
            Group {
                slider(tr("Ширина","Width"),"arrow.left.and.right",\.light.width,2...36)
                slider(tr("Мягкость","Softness"),"drop",\.light.softness,0...100)
            }.disabled(box).opacity(box ? 0.45 : 1)
        }
    }
    private func option(_ title: String, _ hint: String, _ flag: Binding<Bool>) -> some View {
        HStack(alignment:.top,spacing: 20) {
            VStack(alignment:.leading,spacing:4) {
                Text(title).font(.headline)
                Text(hint).foregroundColor(muted).fixedSize(horizontal:false, vertical:true)
            }
            Spacer(minLength:0)
            Toggle(title,isOn:flag).labelsHidden().toggleStyle(.switch).help(hint)
        }
    }
    private var closePreferences: some View {
        HStack(spacing: 8) {
            Toggle(tr("Спрашивать при закрытии","Ask when closing"), isOn:Binding(
                get:{ s.prefs.closeChoice == nil },
                set:{ s.prefs.closeChoice = $0 ? nil : .hide }))
                .toggleStyle(.checkbox)
                .help(tr("Выбрать, скрыть панель или выйти, при нажатии на ×.",
                         "When you close the window, choose whether to hide the panel or quit."))
            Spacer(minLength:0)
            Button(tr("Скрыть","Hide")) { s.prefs.closeChoice = .hide }
                .buttonStyle(Pill(selected:s.prefs.closeChoice == .hide))
                .help(tr("Всегда скрывать панель, сохраняя свет.","Always hide the panel and keep the light as it is."))
            Button(tr("Выйти","Quit")) { s.prefs.closeChoice = .quit }
                .buttonStyle(Pill(selected:s.prefs.closeChoice == .quit))
                .help(tr("Всегда выключать свет и выходить при закрытии.","Always turn off the light and quit when closing."))
        }
    }
    private var preferences: some View {
        VStack(alignment:.leading,spacing: s.prefs.display == "*" ? 10 : 15) {
            Text(tr("Настройки","Settings")).font(.system(size:23,weight:.semibold))
            Picker("",selection:$s.tab) {
                Text(tr("Общие","General")).tag(0)
                Text(tr("Экран","Display")).tag(3)
                Text(tr("Запуск","Startup")).tag(2)
                Text(tr("Обновления","Updates")).tag(1)
            }.labelsHidden().pickerStyle(.segmented).controlSize(.large)
            if s.tab == 0 {
                HStack {
                    Text(tr("Язык","Language")).font(.headline)
                    Spacer()
                    Picker("",selection:$s.prefs.russian) {
                        Text("Русский").tag(true)
                        Text("English").tag(false)
                    }.labelsHidden().pickerStyle(.segmented).frame(width:220)
                }
                closePreferences
                if s.prefs.display == "*" { editRow }
                option(tr("Оставлять Dock открытым","Keep the Dock clear") + (s.different(\.clearDock) ? "  ±" : ""),
                    tr("Свет доходит только до Dock и строки меню. Отключи, чтобы продлить свет до края.",
                       "Leave the Dock and menu bar outside the light. Turn off to extend to the screen edges."), s.bind(\.clearDock))
                option(tr("Просвет вокруг курсора","Clear area around pointer") + (s.different(\.follow) ? "  ±" : ""),
                    tr("Свет отступает от указателя, чтобы было видно, куда нажать.",
                       "The light fades around the pointer so you can see what you’re clicking."),s.bind(\.follow))
                slider(tr("Радиус","Radius"),"cursorarrow",\.radius,50...200,step:5,suffix:" pt")
                    .disabled(!s.profiles.contains(where:{$0.follow})).opacity(s.profiles.contains(where:{$0.follow}) ? 1 : 0.45)
                option(tr("Горячие клавиши","Global shortcuts"),
                    tr("Работают и со свёрнутой панелью.","Work even when Softbeam is minimized."),$s.prefs.shortcuts)
                VStack(spacing:7) {
                    ForEach(0..<4,id:\.self) { i in
                        HStack {
                            Text([tr("Вкл. или выкл.","Toggle light"),tr("Показать панель","Show panel"),"+5%","−5%"][i])
                            Spacer()
                            if s.prefs.shortcuts && !s.keyOK[i] { Text(tr("Занято","Busy")).foregroundColor(.orange) }
                            Text("⌃ ⌥ " + ["L","K","↑","↓"][i]).foregroundColor(amber)
                        }
                    }
                }.padding(14).background(tile).cornerRadius(12).opacity(s.prefs.shortcuts ? 1 : 0.5)
            } else if s.tab == 2 { startup } else if s.tab == 3 { monitorSettings } else { updates }
            Spacer(minLength:0)
            HStack {
                Text("Softbeam   /   " + Release.current).foregroundColor(muted)
                Spacer()
                Button(tr("Готово","Done")) { s.settings = false }.buttonStyle(Pill(primary:true))
            }
        }
    }
    private func levelText(_ status:MonitorState) -> String {
        switch status {
        case .waiting: return tr("Проверяю управление яркостью…","Checking brightness controls…")
        case .unavailable: return tr("Управление яркостью недоступно. Проверь DDC/CI на мониторе и подключение. Обычная рамка работает.",
                                "Brightness control unavailable. Check DDC/CI and the connection. The regular frame still works.")
        case .pending: return tr("Не удалось вернуть яркость. Проверь настройки монитора.","Couldn’t restore brightness. Check your monitor.")
        case let .manual(n): return tr("Сохраню выбранные вручную \(n)%. Для повтора выключи и снова включи усиление.",
                                       "Keeping the manual setting of \(n)%. Turn boost off and on to resume.")
        case let .ready(n): return tr("Текущая яркость монитора \(n)%.","Current monitor brightness is \(n)%.")
        case let .raised(n,base): return tr("Сейчас \(n)%. После выключения света вернётся \(base)%.",
                                           "Now \(n)%. Turning off the light restores \(base)%.")
        }
    }
    private func screenSlider(_ name:String,_ field:WritableKeyPath<MonitorOptions,Int>,_ low:Double,_ high:Double) -> some View {
        let binding=s.monitorBinding(field)
        return VStack(spacing:4) {
            HStack {
                Image(systemName:"sun.max").frame(width:19).foregroundColor(muted)
                Text(name).font(.system(size:14,weight:.medium))
                Spacer()
                Text("\(binding.wrappedValue)%").monospacedDigit().foregroundColor(amber)
            }
            Slider(value:Binding(get:{ Double(binding.wrappedValue) },set:{ level in
                let rounded=Int(level.rounded())
                if rounded != binding.wrappedValue { binding.wrappedValue=rounded }
            }),in:low...high).accessibilityLabel(name).accessibilityValue("\(binding.wrappedValue)%")
                .accessibilityAdjustableAction { direction in
                    let delta = direction == .increment ? 1 : -1
                    binding.wrappedValue=min(Int(high),max(Int(low),binding.wrappedValue+delta))
                }.help(name)
        }
    }
    private var monitorSettings: some View {
        let id=s.monitorID
        let value=s.prefs.monitor(id)
        let state=s.levels[id] ?? .waiting
        let title=s.outputs.first(where: {$0.id == id})?.name ?? ""
        let canEdit=value.enabled && state.editable
        return VStack(alignment:.leading,spacing:18) {
            if s.ids.count > 3 {
                Button(tr("Следующий экран","Next display") + "   ›") {
                    s.inspected=s.ids[((s.ids.firstIndex(of:id) ?? 0)+1)%s.ids.count]
                }.buttonStyle(Pill()).help(tr("Перейти к настройкам следующего экрана","Show settings for the next display"))
            } else {
                Picker("",selection:Binding(get:{ s.monitorID },set:{ s.inspected=$0 })) {
                    ForEach(s.ids.indices,id:\.self) { i in
                        Text(tr("Экран ","Display ")+String(i+1)).tag(s.ids[i])
                    }
                }.pickerStyle(.segmented).labelsHidden().controlSize(.large).help(tr("Выбрать монитор","Select a display"))
            }
            VStack(alignment:.leading,spacing:5) {
                Text(title).lineLimit(1).font(.headline).help(title.isEmpty ? tr("Монитор","Display"):title)
                Text(levelText(state)).foregroundColor(state.editable ? muted : amber).fixedSize(horizontal:false, vertical:true)
            }
            option(tr("Усилить свет на этом экране","Boost light on this display"),
                   tr("Временно повысить яркость только при включённом свете. При выключении вернётся прежнее значение.",
                      "Temporarily raise brightness while the light is on. Turning it off restores the original value."),
                   s.monitorBinding(\.enabled)).disabled(!value.enabled && !state.editable)
            VStack(spacing:17) {
                screenSlider(tr("Яркость монитора","Monitor brightness"),\.target,1,100)
                screenSlider(tr("Затемнение рабочего стола","Desktop dimming"),\.shade,0,70)
            }.disabled(!canEdit).opacity(canEdit ? 1:0.5)
            Text(tr("При 0% рабочий стол остаётся без затемнения. Если изменить яркость вручную, Softbeam сохранит твой выбор.",
                    "At 0% your desktop stays undimmed. If you adjust the monitor manually, Softbeam keeps your choice."))
                .foregroundColor(muted).fixedSize(horizontal:false,vertical:true)
        }
    }
    private var startup: some View {
        VStack(alignment:.leading,spacing:22) {
            VStack(alignment:.leading,spacing:12) {
                Label(tr("При входе в macOS","At login"),systemImage:"power").font(.headline)
                if #available(macOS 13, *) {
                    Picker(tr("Автозапуск","Start at login"),selection:Binding(
                        get:{ s.loginMode },set:{ s.setLogin($0) })) {
                        Text(tr("Выкл.","Off")).tag(LoginMode.off)
                        Text(tr("С окном","Show panel")).tag(LoginMode.panel)
                        Text(tr("В меню","Menu bar")).tag(LoginMode.menu)
                    }.labelsHidden().pickerStyle(.segmented).controlSize(.large)
                    if s.needsApproval || s.loginError {
                        Text(s.needsApproval ?
                             tr("Разреши автозапуск Softbeam в системных настройках.","Allow Softbeam in Login Items in System Settings.") :
                             tr("Не удалось изменить автозапуск. Проверь, что Softbeam в папке «Программы».","Couldn’t change login settings. Check that Softbeam is in Applications."))
                            .foregroundColor(amber).fixedSize(horizontal:false,vertical:true)
                        Button(tr("Открыть настройки входа","Open Login Items")) {
                            SMAppService.openSystemSettingsLoginItems()
                        }.buttonStyle(Pill())
                    } else {
                        Text(tr("Выбери, запускать ли Softbeam при входе в свою учётную запись.",
                                "Choose whether to start Softbeam when you sign in."))
                            .foregroundColor(muted).fixedSize(horizontal:false,vertical:true)
                    }
                } else {
                    Text(tr("Для настройки автозапуска из Softbeam нужна macOS 13 или новее.",
                            "Setting up login items in Softbeam requires macOS 13 or later."))
                        .foregroundColor(muted).fixedSize(horizontal:false,vertical:true)
                }
            }.padding(16).frame(maxWidth:.infinity,alignment:.leading).background(tile).cornerRadius(14)
            VStack(alignment:.leading,spacing:12) {
                Label(tr("Обычный запуск","Manual launch"),systemImage:"cursorarrow.click").font(.headline)
                Picker(tr("Обычный запуск","Manual launch"),selection:Binding(
                    get:{ s.prefs.launchInMenu == true },set:{ s.prefs.launchInMenu = $0 })) {
                    Text(tr("С окном","Show panel")).tag(false)
                    Text(tr("В строке меню","Menu bar only")).tag(true)
                }.labelsHidden().pickerStyle(.segmented).controlSize(.large)
                Text(tr("Когда ты сам открываешь приложение из Finder или Dock.",
                        "When you open the app yourself from Finder or the Dock."))
                    .foregroundColor(muted).fixedSize(horizontal:false,vertical:true)
            }.padding(16).background(tile).cornerRadius(14)
            Label(tr("При запуске свет выключен. Открой панель через значок солнца в строке меню.",
                     "The light starts off. Use the sun in the menu bar to open the panel."),systemImage:"sun.max")
                .foregroundColor(muted).fixedSize(horizontal:false,vertical:true)
        }.onAppear { s.refreshLogin() }
    }
    private var updates: some View {
        Group {
            option(tr("Напоминать о новых версиях","Remind me about updates"),
                   tr("Раз в сутки Softbeam проверяет релизы на GitHub. Загрузка и установка остаются за тобой.",
                      "Check GitHub once a day. You choose when to download and install."), $s.prefs.reminders)
            Divider()
            if let release = s.update {
                VStack(alignment:.leading,spacing:16) {
                    Text(tr("Доступна версия ","Available now ") + release.tag_name).font(.title2.bold())
                    Button(tr("Скачать с GitHub","Download from GitHub"),action:s.download).buttonStyle(Pill(primary:true))
                    HStack {
                        Button(tr("Напомнить завтра","Remind me tomorrow")) { s.later(skip:false) }
                        Button(tr("Пропустить версию","Skip this version")) { s.later(skip:true) }
                    }.buttonStyle(Pill())
                }.padding(16).frame(maxWidth:.infinity,alignment:.leading).background(tile).cornerRadius(14)
            } else {
                Text(updateText).foregroundColor(muted)
                Button(s.checking ? tr("Проверяю…","Checking…") : tr("Проверить сейчас","Check now")) {
                    s.check(manual:true)
                }.buttonStyle(Pill(selected:true)).disabled(s.checking)
            }
        }
    }
    private var updateText: String {
        if s.problem { return tr("GitHub недоступен. Попробуй позже.","GitHub is unavailable. Try again later.") }
        if s.prefs.skipped.compare("v"+Release.current, options:.numeric) == .orderedDescending {
            return tr("Пропущена версия ","Skipped ") + s.prefs.skipped
        }
        if s.checked { return tr("Новых версий нет.","You’re up to date.") }
        return tr("Можно проверить вручную в любое время.","Check manually at any time.")
    }
}
