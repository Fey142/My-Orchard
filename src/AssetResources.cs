using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;

namespace Orchard
{
    // Large, read-only resources are stored outside the executable. The open
    // stream is independent of the ZIP, so updates never wait on an asset lock.
    internal static class AssetResources
    {
        internal const string PackName="My Orchard.assets.zip";
        internal const string MissingPack="The asset pack is missing. Restore Data/My Orchard.assets.zip or extract a new release.";
        static readonly object gate=new object();
        internal static string InstalledPackPath(string root)
        {
            // A release may stage a new pack beside the executable for compatibility.
            // Until startup succeeds, the previous pack in Data is left untouched for rollback.
            string incoming=Path.Combine(root,PackName);
            return File.Exists(incoming)?incoming:Path.Combine(root,"Data",PackName);
        }
        internal static void RelocatePack(string root)
        {
            if(typeof(AssetResources).Assembly.GetManifestResourceInfo("OrchardPanorama.png")!=null)return;
            lock(gate){
                string incoming=Path.Combine(root,PackName),data=Path.Combine(root,"Data"),dest=Path.Combine(data,PackName);
                if(!File.Exists(incoming))return;
                Directory.CreateDirectory(data);
                foreach(string path in new[]{root,data,incoming,dest})
                    if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                        throw new IOException("Asset pack path is a reparse point.");
                if(File.Exists(dest))File.Replace(incoming,dest,null);else File.Move(incoming,dest);
            }
        }
        internal static Stream Open(string name)
        {
            // The legacy self-contained build remains compatible with old updaters.
            var embedded=typeof(AssetResources).Assembly.GetManifestResourceStream(name);
            if(embedded!=null)return embedded; lock(gate)return OpenFromPack(InstalledPackPath(AppDomain.CurrentDomain.BaseDirectory),name);
        }
        internal static Stream OpenFromPack(string path,string name)
        {
            if(!File.Exists(path))throw new FileNotFoundException(MissingPack);
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){
                var entry=zip.GetEntry(name);
                if(entry==null)return null;
                if(entry.Length<0||entry.Length>64L*1024*1024)throw new InvalidDataException("Invalid asset size.");
                var result=new MemoryStream((int)entry.Length);
                try {
                    using(var from=entry.Open()){
                        var bytes=new byte[65536];int n;long length=0;
                        while((n=from.Read(bytes,0,bytes.Length))>0){
                            length+=n;if(length>entry.Length)throw new InvalidDataException("Invalid asset size.");result.Write(bytes,0,n);
                        }
                        if(length!=entry.Length)throw new InvalidDataException("Incomplete asset.");
                    }
                    result.Position=0;
                    return result;
                }catch{result.Dispose();throw;}
            }
        }
    }
}
