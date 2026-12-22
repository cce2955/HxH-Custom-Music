using System;
using System.IO;
using NLayer;
using NVorbis;
using System.Threading.Tasks;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Henley.Audio;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

[BepInPlugin("local.hxh.custommusic", "HxH Custom Music", "0.6.0")]
public sealed class HxHCustomMusic : BasePlugin {
    static ManualLogSource logger;
    static string folder;
    static bool enabled;
    static readonly Dictionary<string, Task<Decoded>> pending = new Dictionary<string, Task<Decoded>>(StringComparer.OrdinalIgnoreCase);
    
    static long cachedBytes;
    static string diskCache;
    static bool diskEnabled;
    const long DiskBudget=1024L*1024*1024;
    static void Warm(string key) {
        string path;
        if(chosen.TryGetValue(key,out path)) Queue(path);
    }
    static void Predict(string name) {
        if(name=="MenuBGM_Title") Warm("MenuBGM_MainM");
        else if(name=="MenuBGM_MainM") { Warm("MenuBGM_OnlineM"); Warm("MenuBGM_ChrSel"); }
        else if(name=="MenuBGM_ChrSel") Warm("MenuBGM_VS");
        else if(name.StartsWith("BattleBGM_")) Warm("MenuBGM_Winner");
        else if(name=="MenuBGM_Winner") Warm("MenuBGM_MainM");
    }
    static Decoded DecodeCached(string path) {
        var watch=System.Diagnostics.Stopwatch.StartNew();
        string target=null;
        if(diskEnabled) try {
            var f=new FileInfo(path);
            string identity=path+"|"+f.Length+"|"+f.LastWriteTimeUtc.Ticks+"|pcm1";
            string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(identity)));
            target=Path.Combine(diskCache,hash+".pcm");
            if(File.Exists(target)) {
                using(var r=new BinaryReader(File.OpenRead(target))) {
                    int ch=r.ReadInt32(), rate=r.ReadInt32(), n=r.ReadInt32();
                    if(ch<1||ch>2||rate<8000||rate>96000||n<=0||n>MaxSamples||n%ch!=0||r.BaseStream.Length!=12L+n*4L) throw new InvalidDataException("Invalid PCM cache");
                    byte[] raw=r.ReadBytes(n*4); var data=new float[n]; Buffer.BlockCopy(raw,0,data,0,raw.Length);
                    try { File.SetLastWriteTimeUtc(target,DateTime.UtcNow); } catch {}
                    logger.LogInfo("PCM hit: "+watch.ElapsedMilliseconds+" ms | "+Path.GetFileName(path));
                    return new Decoded {Data=data,Channels=ch,Rate=rate};
                }
            }
        } catch(Exception e) { logger.LogWarning("PCM read fallback: "+e.Message); }
        var decoded=Decode(path);
        logger.LogInfo("Decode: "+watch.ElapsedMilliseconds+" ms | "+Path.GetFileName(path));
        if(target!=null) try {
            var raw=new byte[decoded.Data.Length*4]; Buffer.BlockCopy(decoded.Data,0,raw,0,raw.Length);
            var entries=new List<FileInfo>(new DirectoryInfo(diskCache).GetFiles("*.pcm"));
            entries.Sort((a,b)=>a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
            long total=0; foreach(var f in entries) total+=f.Length;
            foreach(var f in entries) { if(total+raw.Length+12<=DiskBudget) break; long size=f.Length; f.Delete(); total-=size; }
            string temp=target+".tmp";
            try { using(var w=new BinaryWriter(File.Create(temp))) {w.Write(decoded.Channels);w.Write(decoded.Rate);w.Write(decoded.Data.Length);w.Write(raw);} File.Move(temp,target,true); }
            finally {if(File.Exists(temp)) File.Delete(temp);}
        } catch(Exception e) {logger.LogWarning("PCM write fallback: "+e.Message);}
        return decoded;
    }


    const long Budget = 256L * 1024 * 1024;
    const int MaxSamples = 44100 * 2 * 300;
    

    static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> seen = new HashSet<string>();
    static readonly Dictionary<string,string> folders = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
        {"MenuBGM_Title", "Menus/Title"},
        {"MenuBGM_MainM", "Menus/Main Menu"},
        {"MenuBGM_OnlineM", "Menus/Online"},
        {"MenuBGM_Room", "Menus/Player Room"},
        {"MenuBGM_StoryM", "Menus/Story"},
        {"MenuBGM_Colle", "Menus/Collection"},
        {"MenuBGM_Rank", "Menus/Replay"},
        {"MenuBGM_ChrSel", "Menus/Character Select"},
        {"MenuBGM_VS", "Menus/Versus"},
        {"MenuBGM_Winner", "Menus/Winner"},
        {"BattleBGM_001", "Stages/Heavens Arena"},
        {"BattleBGM_002", "Stages/Forest (Day)"},
        {"BattleBGM_003", "Stages/Wasteland (Day)"},
        {"BattleBGM_004", "Stages/Weapons Testing Site B1"},
        {"BattleBGM_005", "Stages/Razor's Hideout"},
        {"BattleBGM_006", "Stages/Masadora"},
        {"BattleBGM_007", "Stages/Hide and Seek"},
        {"BattleBGM_008", "Stages/Forest (Night)"},
        {"BattleBGM_009", "Stages/Wasteland (Night)"},
        {"BattleBGM_010", "Stages/Testing Gate"},
        {"BattleBGM_011", "Stages/East Gorteau Palace - Garden"},
        {"BattleBGM_012", "Stages/Cemetery Building Interior"},
        {"Story_Normal", "Story/Story_Normal"},
        {"Story_Calm", "Story/Story_Calm"},
        {"Story_Danger_01", "Story/Story_Danger_01"},
        {"Story_Danger_02", "Story/Story_Danger_02"},
        {"Story_Danger_03", "Story/Story_Danger_03"},
        {"Story_March", "Story/Story_March"},
        {"Story_Unrest_01", "Story/Story_Unrest_01"},
        {"Story_Unrest_02", "Story/Story_Unrest_02"},
        {"Story_Sad_02", "Story/Story_Sad_02"},
    };
    static readonly Dictionary<string,List<string>> files = new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string,string> chosen = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string,string> next = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string,long> sizes = new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string,DateTime> touched = new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static readonly List<string> requests = new List<string>();
    static readonly System.Random rng = new System.Random();
    static bool stageDumped;
    sealed class LateRequest {
        public BGMCtrl Ctrl; public string Name, Path; public bool Flag, Fade; public float Vol, Time; public int Index; public DateTime Created;
    }
    static readonly Dictionary<int,LateRequest> late = new Dictionary<int,LateRequest>();
    static bool replaying;
    static DateTime retryAfter;
    public static void CancelLate(BGMCtrl __instance) { if(!replaying && __instance!=null) late.Remove(__instance.GetInstanceID()); }
    public static void WarmStage(Henley.UI.StageSelect __0) {
        try {
            string id=__0.ToString(); int n;
            if(!id.StartsWith("Stage") || !Int32.TryParse(id.Substring(5),out n) || n<1 || n>12) return;
            string key="BattleBGM_"+n.ToString("000"), path;
            if(chosen.TryGetValue(key,out path)) { Queue(path); StartDecode(); }
        } catch(Exception e) { logger.LogWarning("Stage warm: "+e.Message); }
    }
    static void ApplyLate() {
        foreach(var pair in new List<KeyValuePair<int,LateRequest>>(late)) {
            var r=pair.Value;
            if(r.Ctrl==null || failed.Contains(r.Path) || (DateTime.UtcNow-r.Created).TotalSeconds>30) { late.Remove(pair.Key); continue; }
            AudioClip clip;
            if(!cache.TryGetValue(r.Path,out clip) || clip==null) continue;
            if(!r.Ctrl.IsPlaying(r.Index) || !String.Equals(r.Ctrl.GetCurrentBgmName(),r.Name,StringComparison.OrdinalIgnoreCase)) continue;
            late.Remove(pair.Key); replaying=true;
            try {
                if(r.Fade) r.Ctrl.FadeIn(clip,r.Flag,r.Vol,r.Index,r.Time);
                else r.Ctrl.Play(clip,r.Flag,r.Vol,r.Index);
                touched[r.Path]=DateTime.UtcNow;
                logger.LogInfo("BGM late replacement: "+r.Name+" | "+Path.GetFileName(r.Path));
                next[r.Name]=Pick(r.Name,r.Path); Queue(next[r.Name]);
            } finally { replaying=false; }
        }
    }
    public static void PlayPrefix(BGMCtrl __instance,ref AudioClip __0,bool __1,float __2,int __3) { Replace(__instance,ref __0,__1,__2,__3,false,0); }
    public static void FadePrefix(BGMCtrl __instance,ref AudioClip __0,bool __1,float __2,int __3,float __4) { Replace(__instance,ref __0,__1,__2,__3,true,__4); }

    static bool IsAudio(string path) {
        string ext=Path.GetExtension(path).ToLowerInvariant();
        return ext==".wav" || ext==".mp3" || ext==".ogg";
    }
    static void AddFiles(string key,string dir) {
        if(!Directory.Exists(dir)) return;
        foreach(string path in Directory.GetFiles(dir)) if(IsAudio(path)) AddFile(key,path);
    }
    static void AddFile(string key,string path) {
        List<string> list;
        if(!files.TryGetValue(key,out list)) files[key]=list=new List<string>();
        if(!list.Contains(path)) list.Add(path);
    }
    static string Pick(string key,string previous) {
        List<string> list;
        if(!files.TryGetValue(key,out list)) return null;
        var choices=new List<string>();
        foreach(var path in list) if(!failed.Contains(path) && path!=previous) choices.Add(path);
        if(choices.Count==0) return previous!=null && !failed.Contains(previous)?previous:null;
        return choices[rng.Next(choices.Count)];
    }
    static void Queue(string path) {
        if(!enabled || path==null || cache.ContainsKey(path) || pending.ContainsKey(path) || failed.Contains(path)) return;
        requests.Remove(path); requests.Insert(0,path);
    }
    static string FindNativeKey(string path) {
        foreach(var pair in files) if(pair.Value.Contains(path)) return pair.Key;
        return Path.GetFileNameWithoutExtension(path);
    }
    static void StartDecode() {
        if(pending.Count!=0) return;
        while(requests.Count>0) {
            string path=requests[0]; requests.RemoveAt(0);
            if(cache.ContainsKey(path)||failed.Contains(path)) continue;
            pending[path]=Task.Run(()=>DecodeCached(path));
            logger.LogInfo("Queued audio: "+path); break;
        }
    }
    static bool MakeRoom(long bytes) {
        if(cachedBytes+bytes<=Budget) return true;
        var active=new HashSet<int>();
        foreach(var source in Resources.FindObjectsOfTypeAll<AudioSource>()) {
            if(source!=null && source.clip!=null) active.Add(source.clip.GetInstanceID());
        }
        var keys=new List<string>(cache.Keys);
        keys.Sort((a,b)=>touched[a].CompareTo(touched[b]));
        foreach(var path in keys) {
            if(cachedBytes+bytes<=Budget) break;
            var clip=cache[path];
            if((DateTime.UtcNow-touched[path]).TotalSeconds<1 || (clip!=null && active.Contains(clip.GetInstanceID()))) continue;
            if(clip!=null) UnityEngine.Object.Destroy(clip);
            cachedBytes-=sizes[path]; cache.Remove(path); sizes.Remove(path); touched.Remove(path);
            logger.LogInfo("Audio evicted: "+path);
        }
        return cachedBytes+bytes<=Budget;
    }
    public static void StageNames(Henley.Battle.BackgroundSystem __instance) {
        if(stageDumped) return;
        try {
            if(!__instance.IsInitialized) return;
            stageDumped=true;
            int count=Math.Min(128,__instance.GetBackgroundCount());
            for(int i=0;i<count;i++) {
                string id=__instance.ConvertBackgroundId(i);
                logger.LogInfo("STAGE MAP | "+i+" | "+id+" | "+__instance.GetStageName(id));
            }
        } catch(Exception e) {logger.LogWarning("Stage mapping: "+e.Message);}
    }
    public override void Load() {
        logger = Log;
        enabled = Config.Bind("Music", "ReplaceWav", true, "Replace matching native BGM clips").Value;

        folder = Path.Combine(Paths.PluginPath, "CustomMusic");
        Directory.CreateDirectory(folder);
        diskCache=Path.Combine(folder,".pcm-cache");
        diskEnabled=Config.Bind("Music","PersistentCache",true,"Keep up to 1 GiB decoded PCM on disk").Value;
        if(diskEnabled) try {Directory.CreateDirectory(diskCache);} catch {diskEnabled=false;}
        foreach(var pair in folders) {
            string dir=Path.Combine(folder,pair.Value); Directory.CreateDirectory(dir);
            AddFiles(pair.Key,dir);
            if(pair.Key.StartsWith("BattleBGM_")) AddFiles(pair.Key,Path.Combine(folder,"Stages/Stage"+pair.Key.Substring(pair.Key.Length-2)));
        }
        foreach(string path in Directory.GetFiles(folder)) if(IsAudio(path)) AddFile(Path.GetFileNameWithoutExtension(path),path);
        foreach(var key in files.Keys) chosen[key]=Pick(key,null);
        // Warm title and main menu first; other tracks load on demand.
        foreach(string key in new string[]{"MenuBGM_MainM","MenuBGM_Title"}) if(chosen.ContainsKey(key)) Queue(chosen[key]);
        StartDecode();
        var h = new Harmony("local.hxh.custommusic");
        try {
            var update = AccessTools.Method(typeof(AudioSystem), "Update", Type.EmptyTypes);
            if (update == null) throw new MissingMethodException("AudioSystem.Update");
            h.Patch(update, postfix: new HarmonyMethod(typeof(HxHCustomMusic), "Pump"));
            Log.LogInfo("Hook installed: AudioSystem.Update");
        } catch (Exception e) { Log.LogError(e); }
        try {
            var target=AccessTools.Method(typeof(Henley.Battle.BackgroundSystem),"GetStageName",new Type[]{typeof(string)});
            h.Patch(target,postfix:new HarmonyMethod(typeof(HxHCustomMusic),"StageNames"));
        } catch(Exception e) {Log.LogWarning(e.Message);}
        try {
            h.Patch(AccessTools.Method(typeof(Henley.UI.Views.StageSelectTopView),"GetStageName",new Type[]{typeof(Henley.UI.StageSelect)}),postfix:new HarmonyMethod(typeof(HxHCustomMusic),"WarmStage"));
            Log.LogInfo("Hook installed: stage warmup");
        } catch(Exception e) {Log.LogWarning(e.Message);}
        foreach(var method in typeof(BGMCtrl).GetMethods()) {
            if(method.Name=="Stop" || method.Name=="FadeOut" || method.Name=="Pause" || method.Name=="PauseCurrent") {
                try { h.Patch(method,prefix:new HarmonyMethod(typeof(HxHCustomMusic),"CancelLate")); } catch(Exception e) {Log.LogWarning(e.Message);}
            }
        }
        foreach (string method in new string[] {"Play", "FadeIn"}) {
            try {
                var args = method == "Play" ? new Type[] {typeof(AudioClip),typeof(bool),typeof(float),typeof(int)} : new Type[] {typeof(AudioClip),typeof(bool),typeof(float),typeof(int),typeof(float)};
                var target = AccessTools.Method(typeof(BGMCtrl), method, args);
                if (target == null) throw new MissingMethodException(method);
                h.Patch(target, prefix: new HarmonyMethod(typeof(HxHCustomMusic), method=="Play"?"PlayPrefix":"FadePrefix"));
                Log.LogInfo("Hook installed: BGMCtrl." + method);
            } catch (Exception e) { Log.LogError(e); }
        }
    }
    static void Replace(BGMCtrl ctrl,ref AudioClip __0,bool flag,float vol,int index,bool fade,float time) {
        try {
            if(replaying) return;
            CancelLate(ctrl);
            if (__0 == null) return;
            string name = __0.name;
            if (String.IsNullOrEmpty(name)) return;
            if (seen.Add(name)) logger.LogInfo("BGM discovered: " + name);
            if(!enabled) return;
            Predict(name);
            if(!files.ContainsKey(name)) return;
            string path;
            if(!chosen.TryGetValue(name,out path)||path==null||failed.Contains(path)) chosen[name]=path=Pick(name,null);
            if(path==null) return;
            string candidate;
            if(next.TryGetValue(name,out candidate) && candidate!=null && cache.ContainsKey(candidate) && (!touched.ContainsKey(path) || (DateTime.UtcNow-touched[path]).TotalSeconds>=3)) {
                chosen[name]=path=candidate; next.Remove(name);
            }
            Queue(path); StartDecode();
            AudioClip clip;
            if(cache.TryGetValue(path,out clip) && clip!=null) {
                __0=clip; touched[path]=DateTime.UtcNow;
                logger.LogInfo("BGM replaced: "+name+" | "+Path.GetFileName(path));
                if(!next.ContainsKey(name) || (next[name]!=null && failed.Contains(next[name]))) next[name]=Pick(name,path);
                Queue(next[name]);
            } else {
                late[ctrl.GetInstanceID()]=new LateRequest {Ctrl=ctrl,Name=name,Path=path,Flag=flag,Vol=vol,Index=index,Fade=fade,Time=time,Created=DateTime.UtcNow};
                logger.LogInfo("BGM waiting: "+name+" | "+Path.GetFileName(path));
            }
        } catch (Exception e) { logger.LogWarning("Original BGM retained: " + e.Message); }
    }
    public static void Pump() {
        try {
            ApplyLate();
            if(DateTime.UtcNow<retryAfter) return;
            string key = null;
            foreach (var entry in pending) if (entry.Value.IsCompleted) { key = entry.Key; break; }
            if(key==null) { StartDecode(); return; }
            var task=pending[key];
            try {
                Decoded decoded=task.GetAwaiter().GetResult();
                float[] data=decoded.Data; long bytes=data.Length*4L;
                if(!MakeRoom(bytes)) { retryAfter=DateTime.UtcNow.AddSeconds(1); logger.LogWarning("Cache busy; retrying: "+key); return; }
                var uploadWatch=System.Diagnostics.Stopwatch.StartNew();
                var samples=new Il2CppStructArray<float>(data.Length);
                for(int i=0;i<data.Length;i++) samples[i]=data[i];
                var clip=AudioClip.Create(FindNativeKey(key),data.Length/decoded.Channels,decoded.Channels,decoded.Rate,false);
                if(clip==null || !clip.SetData(samples,0)) { if(clip!=null) UnityEngine.Object.Destroy(clip); throw new InvalidDataException("Unity rejected clip"); }
                clip.hideFlags=HideFlags.DontUnloadUnusedAsset;
                cache[key]=clip; sizes[key]=bytes; touched[key]=DateTime.UtcNow; cachedBytes+=bytes;
                logger.LogInfo("Audio ready: "+key+" | upload "+uploadWatch.ElapsedMilliseconds+" ms");
            } catch(Exception e) { failed.Add(key); logger.LogWarning("Audio rejected: "+key+" | "+e.Message); }
            pending.Remove(key); ApplyLate(); StartDecode();
        } catch (Exception e) { logger.LogWarning("Audio pump: " + e.Message); }
    }
    sealed class Decoded {
        public float[] Data; public int Channels; public int Rate;
    }
    static Decoded ReadSamples(int channels, int rate, Func<float[],int,int,int> read) {
        if (channels < 1 || channels > 2 || rate < 8000 || rate > 96000) throw new InvalidDataException("Unsupported channel count or sample rate");
        int limit = Math.Min(MaxSamples, rate * channels * 300);
        var data = new List<float>(); var block = new float[8192];
        while (data.Count < limit) {
            int n = read(block, 0, Math.Min(block.Length, limit-data.Count));
            if (n == 0) break;
            if (n < 0 || n > block.Length) throw new InvalidDataException("Invalid decoder output");
            if(n==block.Length) data.AddRange(block); else for(int i=0;i<n;i++) data.Add(block[i]);
        }
        int count = data.Count - data.Count % channels;
        if(count == 0) throw new InvalidDataException("Empty audio");
        return new Decoded { Data = data.GetRange(0,count).ToArray(), Channels=channels, Rate=rate };
    }
    static Decoded Decode(string path) {
        if(new FileInfo(path).Length > 64L*1024*1024) throw new InvalidDataException("Input exceeds 64 MiB");
        byte[] head = new byte[12];
        using(var f=File.OpenRead(path)) if(f.Read(head,0,12)!=12) throw new InvalidDataException("Short audio file");
        string magic=System.Text.Encoding.ASCII.GetString(head,0,4);
        if(magic=="OggS") using(var v=new VorbisReader(path)) return ReadSamples(v.Channels,v.SampleRate,v.ReadSamples);
        if(magic=="RIFF" && System.Text.Encoding.ASCII.GetString(head,8,4)=="WAVE") return ReadWav(path);
        if((head[0]==73 && head[1]==68 && head[2]==51) || (head[0]==255 && (head[1]&224)==224))
            using(var m=new MpegFile(path)) return ReadSamples(m.Channels,m.SampleRate,m.ReadSamples);
        throw new InvalidDataException("Unrecognized audio header");
    }
    static Decoded ReadWav(string path) {
        using(var r=new BinaryReader(File.OpenRead(path))) {
            r.BaseStream.Position=12; int channels=0, rate=0, bits=0, format=0; long start=-1, size=0;
            while(r.BaseStream.Position+8<=r.BaseStream.Length) {
                string tag=new string(r.ReadChars(4)); uint n=r.ReadUInt32(); long pos=r.BaseStream.Position;
                if(n>r.BaseStream.Length-pos) throw new InvalidDataException("Invalid WAV chunk");
                if(tag=="fmt " && n>=16) { format=r.ReadUInt16(); channels=r.ReadUInt16(); rate=r.ReadInt32(); r.ReadInt32(); r.ReadUInt16(); bits=r.ReadUInt16(); }
                if(tag=="data") {start=pos;size=n;}
                r.BaseStream.Position=pos+n+(n&1);
            }
            if(format!=1 || bits!=16 || start<0) throw new InvalidDataException("WAV must be 16-bit PCM");
            r.BaseStream.Position=start; long remaining=size/2;
            return ReadSamples(channels,rate,(b,o,n)=>{int k=(int)Math.Min(n,remaining);for(int i=0;i<k;i++)b[o+i]=r.ReadInt16()/32768f;remaining-=k;return k;});
        }
    }
}
