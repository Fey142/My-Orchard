using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace Orchard
{
    internal static class BridgeResources
    {
        internal const string Managed="Microsoft.Web.WebView2.Core.dll";
        internal const string Native="WebView2Loader.dll";
        internal static readonly string[] Names={Managed,Native};
        const string CoreHash="E0D7CE1A7CD11F5BA3CA15986EEF8FEE405B40B72AA69D0FA98030BAA910B9E7";
        const string NativeHash="AAB9CEDC175F7C4173A864E4D8B5708CCDE7A2BD5FD07EA7365E85944E6AAFF3";
        static string root;
        static Assembly managed;
        static bool initialized;
        static string Hash(string path)
        {
            using(var h=SHA256.Create())using(var stream=File.OpenRead(path))
                return BitConverter.ToString(h.ComputeHash(stream)).Replace("-","");
        }
        internal static bool IsBridge(string name){return name==Managed||name==Native;}
        internal static string DistributedRelativePath(string install,string name)
        {
            if(!IsBridge(name))throw new ArgumentException("Unknown bridge.");
            return File.Exists(Path.Combine(install,name))?name:"Data/"+name;
        }
        static bool Valid(string path,string name)
        {
            if(!File.Exists(path))return false;
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
            return Hash(path)==(name==Managed?CoreHash:NativeHash);
        }
        static void ValidateFolder(string path)
        {
            if(Directory.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Unexpected WebView2 bridge folder.");
        }
        static string ResolvePath(string name)
        {
            string canonical=Path.Combine(root,"Data",name),transport=Path.Combine(root,name);
            if(Valid(canonical,name))return canonical;
            if(Valid(transport,name))return transport;
            throw new FileNotFoundException("Missing or damaged WebView2 bridge: "+name);
        }
        internal static string LoaderFolder { get {return Path.GetDirectoryName(ResolvePath(Native));} }
        internal static void Initialize(string install,bool prepareData)
        {
            if(initialized)return;
            root=Path.GetFullPath(install);
            ValidateFolder(root);ValidateFolder(Path.Combine(root,"Data"));
            foreach(string name in Names){
                string transport=Path.Combine(root,name),data=Path.Combine(root,"Data"),canonical=Path.Combine(data,name);
                if(File.Exists(transport)&&!Valid(transport,name))
                    throw new InvalidDataException("Unexpected WebView2 bridge: "+name);
                if(prepareData&&!File.Exists(canonical)&&Valid(transport,name)){
                    Directory.CreateDirectory(data);
                    CopyVerified(transport,canonical);
                }
                ResolvePath(name);
            }
            AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
                if(new AssemblyName(e.Name).Name!="Microsoft.Web.WebView2.Core")return null;
                return managed??(managed=Assembly.LoadFrom(ResolvePath(Managed)));
            };
            // Resolve the pinned managed assembly before any code references the SDK.
            managed=Assembly.LoadFrom(ResolvePath(Managed));
            initialized=true;
        }
        static void CopyVerified(string src,string dest)
        {
            string temp=dest+".bridge-"+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.Copy(src,temp,false);
                if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        // Root transport files remain until successful startup. If a DLL was locked
        // by the loader, leave the verified duplicate for cleanup on the next launch.
        internal static void RelocateAfterReady()
        {
            string data=Path.Combine(root,"Data");ValidateFolder(data);
            Directory.CreateDirectory(data);
            foreach(string name in Names){
                string transport=Path.Combine(root,name),canonical=Path.Combine(data,name);
                if(!File.Exists(transport))continue;
                if(!Valid(transport,name))throw new InvalidDataException("Unexpected WebView2 transport file.");
                if(!Valid(canonical,name)){
                    if(File.Exists(canonical)&&(File.GetAttributes(canonical)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected WebView2 destination.");
                    CopyVerified(transport,canonical);
                }
                try{File.Delete(transport);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }

#if !TEST
    internal static class AppBootstrap
    {
        [STAThread] public static void Main(string[] args)
        {
            try{
                // The helper must never initialize App (its static artwork needs the asset pack).
                // It only verifies and replaces files, so run it before loading UI dependencies.
                if(args.Length>0&&args[0]=="--apply-update"){OrchardUpdater.RunHelper(args);return;}
                BridgeResources.Initialize(AppDomain.CurrentDomain.BaseDirectory,true);
                Run(args);
            }catch(Exception e){
                System.Windows.MessageBox.Show(e.GetBaseException().Message,"My Garden Planner",System.Windows.MessageBoxButton.OK,System.Windows.MessageBoxImage.Error);
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run(string[] args){App.Run(args);}
    }
#endif
}
