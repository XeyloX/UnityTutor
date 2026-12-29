using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TutorStudy
{
    // A single previous generation is retained. Never replace the good backup
    // with a damaged primary when continuing after recovery.
    public static class ProgressStore
    {
        public static string Notice {get;private set;}
        private static T Read<T>(string path,Func<T,bool> valid,int maxBytes,out string json) where T:class
        {
            if(!TutorSecurityPrivacy.TryReadBoundedText(path,maxBytes,out json)) return null;
            try {
                if(!System.Text.RegularExpressions.Regex.IsMatch(json,@"""items""\s*:\s*\[")) return null;
                var state=JsonUtility.FromJson<T>(json);
                return state!=null && valid(state)?state:null;
            } catch(ArgumentException){return null;}
        }

        public static T Load<T>(string path,Func<T,bool> valid,bool notify=true) where T:class,new()
        {
            var state=Load(path,valid,out string recoveredSuffix);
            if(notify && recoveredSuffix!=null)
                Notice="Recovered "+Path.GetFileName(path)+" from a local checkpoint.";
            return state;
        }

        internal static T Load<T>(string path,Func<T,bool> valid,out string recoveredSuffix,
            int maxBytes=TutorSecurityPrivacy.MaxStoreBytes) where T:class,new()
        {
            recoveredSuffix=null;
            var primary=Read(path,valid,maxBytes,out _);
            if(primary!=null) return primary;
            foreach(var suffix in new[]{".tmp",".previous"}){
                var copy=Read(path+suffix,valid,maxBytes,out _);
                if(copy==null) continue;
                recoveredSuffix=suffix;
                return copy;
            }
            if(HasArtifact(path) || HasArtifact(path+".previous") || HasArtifact(path+".tmp"))
                throw new InvalidDataException("Cannot validate saved progress. Original files retained.");
            return new T();
        }

        private static bool HasArtifact(string path)
        {
            try { File.GetAttributes(path); return true; }
            catch(FileNotFoundException) { return false; }
            catch(DirectoryNotFoundException) { return false; }
            catch(IOException) { return true; }
            catch(UnauthorizedAccessException) { return true; }
        }

        public static void Save<T>(string path,T value,Func<T,bool> valid) where T:class =>
            Save(path,value,valid,TutorSecurityPrivacy.MaxStoreBytes);

        internal static void Save<T>(string path,T value,Func<T,bool> valid,int maxBytes) where T:class
        {
            if(!valid(value)) throw new InvalidDataException("Invalid checkpoint");
            string json=JsonUtility.ToJson(value,true);
            if(System.Text.Encoding.UTF8.GetByteCount(json)>maxBytes)
                throw new InvalidDataException("Checkpoint is too large to save safely.");
            var tmp=path+".tmp";
            var previous=path+".previous";
            if(TutorSecurityPrivacy.IsReparsePoint(path) || TutorSecurityPrivacy.IsReparsePoint(tmp) ||
                TutorSecurityPrivacy.IsReparsePoint(previous))
                throw new IOException("Refusing to write a checkpoint through a reparse point.");
            var primary=Read(path,valid,maxBytes,out _);
            if(primary==null && Read(tmp,valid,maxBytes,out var checkpointJson)!=null)
                TutorSecurityPrivacy.WriteTextAtomic(previous,checkpointJson);
            TutorSecurityPrivacy.WriteTextAtomic(path,json,primary==null?null:previous,tmp);
        }
        public static bool ValidBook(Lessons.Book b)=>b.items!=null && b.items.All(x=>x!=null && !string.IsNullOrEmpty(x.id) &&
            !string.IsNullOrEmpty(x.version) && x.index>=0 && x.index<=100);
        public static bool ValidHistory(Review.History h)=>h.items!=null && h.items.All(x=>x!=null &&
            !string.IsNullOrEmpty(x.id) && !string.IsNullOrEmpty(x.version) && x.hints>=0 && x.hints<=2 && x.last>=-1 && x.last<6 &&
            x.due>=0 && x.due<=DateTime.MaxValue.Ticks && x.streak>=0 && x.attempts>=0 && x.reviews>=0);
    }
}
