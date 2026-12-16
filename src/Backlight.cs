using System;
using System.Collections.Generic;
using System.IO;

namespace Softbeam
{
    internal sealed class BacklightPreference
    {
        internal bool Enabled;
        internal int Target=45, Shade=0;
        internal static BacklightPreference Parse(string line)
        {
            string[] p=line.Split(',');
            int target,shade;
            if (p.Length!=3 || (p[0]!="0" && p[0]!="1") || !Int32.TryParse(p[1],out target) ||
                !Int32.TryParse(p[2],out shade) || target<1 || target>100 || shade<0 || shade>70) return null;
            return new BacklightPreference { Enabled=p[0]=="1", Target=target, Shade=shade };
        }
        public override string ToString() { return String.Join(",",Enabled ? 1:0,Target,Shade); }
    }

    internal enum PanelStatus { Idle, Raised, Manual, Unavailable, RestorePending }

    internal sealed class PanelReport
    {
        public PanelStatus State;
        public int Value, Original;
    }

    // One instance per device. All access, including DDC/CI calls, is serialized off the UI thread.
    internal sealed class Backlight
    {
        readonly string record;
        bool manual,observing;
        int observed,refusedTarget;
        int original,last,minimum,maximum;
        bool owned;
        public Backlight(string directory,string key)
        {
            record=Path.Combine(directory,"brightness-"+key+".txt");
        }

        public bool Pending { get { return owned || File.Exists(record); } }

        void Remember(int before,int target,int low,int high)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(record));
            string temp=record+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temp,String.Join(",",before,target,low,high));
                if (File.Exists(record)) File.Replace(temp,record,null);
                else File.Move(temp,record);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            original=before; last=target; minimum=low; maximum=high; owned=true;
        }

        void Forget()
        {
            owned=false;
            if (File.Exists(record)) File.Delete(record);
        }

        bool Load()
        {
            if (owned || !File.Exists(record)) return false;
            var parts=File.ReadAllText(record).Split(',');
            if (parts.Length!=4 || !Int32.TryParse(parts[0],out original) || !Int32.TryParse(parts[1],out last) ||
                !Int32.TryParse(parts[2],out minimum) || !Int32.TryParse(parts[3],out maximum) ||
                minimum<0 || maximum>65535 || minimum>original || original>=last || last>maximum)
            {
                Forget();
                return false;
            }
            owned=true;
            return true;
        }

        static int Percent(int current,int low,int high)
        {
            return (int)Math.Round(100.0*(current-low)/(high-low));
        }

        public PanelReport Sync(PanelEndpoint device,int target)
        {
            var result=new PanelReport { State=PanelStatus.Unavailable };
            if (target==0) manual=observing=false;
            if (target!=refusedTarget) refusedTarget=0;
            try
            {
                bool recovering=Load();
                if (owned && target==0) result.State=PanelStatus.RestorePending;
                using (var port=device.Open())
                {
                    int low,value,high;
                    if (port==null || !port.Read(out low,out value,out high) ||
                        low<0 || high<=low || high>65535 || value<low || value>high) return result;
                    result.Value=Percent(value,low,high);
                    // Never overwrite a change made via Monitorian or the monitor's own controls.
                    if (owned && (value!=last || low!=minimum || high!=maximum))
                    {
                        Forget();
                        manual=target!=0 && !recovering;
                    }
                    else if (!owned && observing && observed!=value) manual=true;
                    if (manual) { result.State=PanelStatus.Manual; return result; }
                    int baseline=owned ? original:value;
                    result.Original=Percent(baseline,low,high);
                    int desired=target==0 ? baseline:Math.Max(baseline,port.Supported(low+(int)Math.Round((high-low)*target/100.0)));
                    if (desired!=value)
                    {
                        // Do not repeatedly send the same unsupported command on each poll.
                        if (target!=0 && refusedTarget==target) return result;
                        bool raising=desired>baseline;
                        int oldRequest=last;
                        if (raising) Remember(baseline,desired,low,high);
                        // A driver can acknowledge a write without applying it. Read it back.
                        bool accepted=port.Set(desired);
                        int readLow,readValue,readHigh;
                        for (int attempt=0;;attempt++)
                        {
                            // Some monitors report the previous value for one DDC/CI read.
                            if (attempt>0) System.Threading.Thread.Sleep(90);
                            bool read=port.Read(out readLow,out readValue,out readHigh);
                            if (accepted && attempt<2 && (!read || readValue==value)) continue;
                            if (!read || readLow!=low || readHigh!=high || readValue<low || readValue>high)
                                return result;
                            break;
                        }
                        result.Value=Percent(readValue,low,high);
                        if (readValue!=desired)
                        {
                            if (readValue==baseline) Forget();
                            else if (raising && readValue==value && value!=baseline)
                                Remember(baseline,oldRequest,low,high);
                            if (target!=0) refusedTarget=target;
                            return result;
                        }
                    }
                    refusedTarget=0;
                    if (desired==baseline && owned) Forget();
                    observing=target!=0;
                    observed=desired;
                    result.State=owned ? PanelStatus.Raised:PanelStatus.Idle;
                    return result;
                }
            }
            catch (Exception)
            {
                // Inaccessible settings storage or a failed driver must leave the ordinary light usable.
                return result;
            }
        }
    }

    internal sealed class BacklightSessions
    {
        readonly string directory;
        readonly Dictionary<string,Backlight> sessions=new Dictionary<string,Backlight>();
        internal BacklightSessions(string directory) { this.directory=directory; }
        internal Dictionary<string,PanelReport> Update(PanelEndpoint[] devices,Dictionary<string,int> requests,string probe)
        {
            var results=new Dictionary<string,PanelReport>();
            foreach (var device in devices)
            {
                Backlight session;
                if (!sessions.TryGetValue(device.Key,out session))
                    sessions[device.Key]=session=new Backlight(directory,device.Key);
                int target;
                if (!requests.TryGetValue(device.Key,out target)) target=0;
                if (target!=0 || session.Pending || device.Key==probe)
                    results[device.Key]=session.Sync(device,target);
                if (target==0 && !session.Pending) sessions.Remove(device.Key);
            }
            return results;
        }
    }
}
