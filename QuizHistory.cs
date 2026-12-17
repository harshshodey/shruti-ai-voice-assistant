using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

// One encrypted queue across PDFs. Keys include a fingerprint of the extracted pages.
// No document paths, questions, microphone input or answer text are persisted.
internal sealed class QuizHistory {
    internal sealed class Review {
        public long Due {get;set;}
        public bool PassedOnce {get;set;}
    }
    readonly string file;
    readonly Func<DateTimeOffset> clock;
    readonly Dictionary<string,Review> pending=new Dictionary<string,Review>();
    internal bool Unavailable {get;private set;}
    internal QuizHistory(string path,Func<DateTimeOffset> now=null) {
        file=path;
        clock=now??(()=>DateTimeOffset.UtcNow);
        if(!File.Exists(file))return;
        try {
            byte[] bytes=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
            var saved=new JavaScriptSerializer().Deserialize<Dictionary<string,Review>>(Encoding.UTF8.GetString(bytes));
            if(saved==null||saved.Any(p=>p.Value==null||p.Key.Length!=64))throw new InvalidDataException();
            pending=saved;
        }catch(Exception){Unavailable=true;}
    }
    internal static string Fingerprint(string text) {
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");
    }
    internal bool Tracked(string key){return pending.ContainsKey(key);}
    internal long Priority(string key) {
        Review r;
        if(!pending.TryGetValue(key,out r))return long.MaxValue;
        return r.Due<=clock().UtcTicks?r.Due:long.MaxValue;
    }
    internal int DueCount {get{return Unavailable?0:pending.Values.Count(r=>r.Due<=clock().UtcTicks);}}
    internal string Status() {
        if(Unavailable)return "I can't read your quiz history. I left the saved file alone.";
        int due=DueCount;
        return "You have "+due+(due==1?" question":" questions")+" due for review across your PDFs, and "+(pending.Count-due)+" waiting for later.";
    }
    internal string Clear() {
        try {
            File.Delete(file);
            pending.Clear();Unavailable=false;
            return "Quiz history cleared. Your documents are unchanged.";
        }catch(Exception){return "I couldn't clear your quiz history.";}
    }
    internal string Record(string key,bool correct) {
        if(Unavailable)return "";
        Review prev;
        pending.TryGetValue(key,out prev);
        var now=clock();
        if(correct && (prev==null || prev.Due>now.UtcTicks))return "";
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            if(correct && prev.PassedOnce)pending.Remove(key);
            else pending[key]=new Review{PassedOnce=correct,Due=(correct?now.AddDays(1):now).UtcTicks};
            var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(pending));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(temp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
            if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            return correct?(prev.PassedOnce?"Review complete. ":"I'll check this again in a day. "):"";
        }catch(Exception){
            if(prev==null)pending.Remove(key);else pending[key]=prev;
            Unavailable=true;
            return "I couldn't save review progress. ";
        }finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
