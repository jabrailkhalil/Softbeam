import AppKit

struct MonitorOptions: Codable, Equatable {
    var enabled = false
    var target = 45
    var shade = 0
}

struct Reading: Codable, Equatable {
    let value: Int32
    let maximum: Int32
    let route: Int32
    var percent: Int { Int((100 * Double(value)/Double(maximum)).rounded()) }
    func matches(_ other: Reading) -> Bool {
        route == other.route && maximum == other.maximum &&
            abs(value - other.value) <= (route == 1 ? 5 : 0)
    }
}

struct BrightnessPort {
    let read: () -> Reading?
    let set: (Reading) -> Bool
    static func display(_ id: String) -> Self? {
        guard let uuid = CFUUIDCreateFromString(nil,id as CFString) else { return nil }
        let number = CGDisplayGetDisplayIDFromUUID(uuid)
        func stillConnected() -> Bool {
            guard number != 0, let current = CGDisplayCreateUUIDFromDisplayID(number)?.takeRetainedValue() else { return false }
            return CFEqual(current,uuid)
        }
        return Self(read: {
            guard stillConnected() else { return nil }
            var value: Int32 = 0, maximum: Int32 = 0
            let route = SBRead(number,&value,&maximum)
            guard route > 0, maximum > 0, value >= 0, value <= maximum else { return nil }
            return Reading(value:value, maximum:maximum, route:route)
        }, set: { level in
            stillConnected() && SBSet(number,level.route,level.value) != 0
        })
    }
}

enum MonitorState: Equatable {
    case waiting, unavailable, pending, manual(Int), ready(Int), raised(Int,Int)
    var boosted: Bool { if case .raised = self { return true }; return false }
    var editable: Bool {
        switch self { case .ready, .raised: return true; default: return false }
    }
}

// One queue owns all access to DDC, saved levels and the user's manual override.
final class BrightnessSession {
    struct Record: Codable {
        let baseline: Reading
        let last: Reading
    }
    let file: URL
    var previous: Reading?
    var paused = false
    var rejected: Int?
    init(file: URL) { self.file=file }
    var pending: Bool { FileManager.default.fileExists(atPath:file.path) }
    func sync(_ port: BrightnessPort, target: Int?) -> MonitorState {
        if target == nil { paused=false; previous=nil }
        if rejected != target { rejected=nil }
        var record: Record?
        if pending {
            guard let data=try? Data(contentsOf:file),
                  let saved=try? JSONDecoder().decode(Record.self,from:data),
                  saved.baseline.maximum == saved.last.maximum, saved.baseline.route == saved.last.route,
                  saved.baseline.value >= 0, saved.baseline.value < saved.last.value,
                  saved.last.value <= saved.last.maximum else { return .pending }
            record=saved
        }
        let failure: MonitorState = record != nil && target == nil ? .pending : .unavailable
        guard let current=port.read() else { return failure }
        if let prior=record?.last ?? previous, !prior.matches(current) {
            if record != nil { try? FileManager.default.removeItem(at:file) }
            record=nil
            paused = target != nil
        }
        if paused { return .manual(current.percent) }
        let baseline=record?.baseline ?? current
        let requested=Int32((Double(min(100,max(0,target ?? 0))) * Double(current.maximum)/100).rounded())
        let desired=Reading(value:max(requested,baseline.value),maximum:current.maximum,route:current.route)
        let raising = !desired.matches(baseline)
        if !current.matches(desired) {
            if let target=target, rejected == target { return .unavailable }
            if raising {
                do {
                    try FileManager.default.createDirectory(at:file.deletingLastPathComponent(),withIntermediateDirectories:true)
                    try JSONEncoder().encode(Record(baseline:baseline,last:desired)).write(to:file,options:.atomic)
                } catch { return .unavailable }
            }
            let accepted=port.set(desired)
            var reply: Reading?
            for _ in 0..<(accepted ? 3 : 1) {
                Thread.sleep(forTimeInterval:0.09)
                reply=port.read()
                if let level=reply, !level.matches(current) { break }
            }
            guard let actual=reply, actual.matches(desired) else {
                if let level=reply, level.matches(current), raising {
                    if let original=record, let data=try? JSONEncoder().encode(original) {
                        try? data.write(to:file,options:.atomic)
                    } else { try? FileManager.default.removeItem(at:file) }
                }
                rejected=target
                return failure
            }
        }
        if !raising && pending { try? FileManager.default.removeItem(at:file) }
        previous=target == nil ? nil : desired
        return raising ? .raised(desired.percent,baseline.percent) : .ready(baseline.percent)
    }
}

final class MonitorQueue {
    private let queue = DispatchQueue(label:"dev.clickn.softbeam.brightness",qos:.userInitiated)
    private var sessions=[String:BrightnessSession]()
    private var generation=0
    private var deferred: DispatchWorkItem?
    private var last=[String:Int]()
    private var probe:String?
    func update(ids:[String],targets:[String:Int],inspect:String?,force:Bool=false,
                completion:@escaping ([String:MonitorState])->Void) {
        if !force && last == targets && probe == inspect { return }
        let liveSlider = !targets.isEmpty && Set(last.keys) == Set(targets.keys) && targets != last
        last=targets
        probe=inspect
        generation+=1
        let number=generation
        deferred?.cancel()
        let work=DispatchWorkItem { [weak self] in
            guard let self=self else { return }
            var states=[String:MonitorState]()
            let folder=FileManager.default.urls(for:.applicationSupportDirectory,in:.userDomainMask)[0]
                .appendingPathComponent("Softbeam/Restore",isDirectory:true)
            for id in Set(ids) {
                guard UUID(uuidString:id) != nil else { states[id] = .unavailable; continue }
                let session=self.sessions[id] ?? BrightnessSession(file:folder.appendingPathComponent(id+".json"))
                let target=targets[id]
                if target != nil || id == inspect || session.pending {
                    if let port=BrightnessPort.display(id) {
                        states[id]=session.sync(port,target:target)
                    } else { states[id] = .unavailable }
                }
                self.sessions[id] = target == nil && !session.pending ? nil : session
            }
            let result=states
            DispatchQueue.main.async {
                if self.generation == number { completion(result) }
            }
        }
        deferred=work
        if liveSlider { queue.asyncAfter(deadline:.now()+0.28,execute:work) }
        else { queue.async(execute:work) }
    }
    func finish() {
        let done=DispatchSemaphore(value:0)
        queue.async { done.signal() }
        _ = done.wait(timeout:.now()+3)
    }
}
