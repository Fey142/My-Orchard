using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;

namespace Orchard
{
    // CLSS publishes links per square in the interactive map, not a URL
    // template. Use its normal square selection; never guess flight blocks.
    internal static class ClssViewer
    {
        static bool loaderConfigured;
        internal static Task<CoreWebView2Environment> CreateEnvironment(string folder)
        {
            if(!loaderConfigured){
                CoreWebView2Environment.SetLoaderDllFolderPath(BridgeResources.LoaderFolder);
                loaderConfigured=true;
            }
            return CoreWebView2Environment.CreateAsync(null,folder,null);
        }
        public static async Task<Uri> Find(Window owner,string id,string folder,CancellationToken cancel)
        {
            var env=await CreateEnvironment(folder);
            cancel.ThrowIfCancellationRequested();
            // The page lays out its map only in an active controller. Keep that
            // surface separate from the orchard, with no focus or taskbar entry.
            var host=new Window{Owner=owner,ShowInTaskbar=false,ShowActivated=false,
                WindowStyle=WindowStyle.None,Opacity=0,Width=1,Height=1};
            host.Show();
            CoreWebView2Controller control=null;
            try {
                control=await env.CreateCoreWebView2ControllerAsync(new WindowInteropHelper(host).Handle);
                control.IsVisible=true;
                control.ShouldDetectMonitorScaleChanges=false;
                control.RasterizationScale=1;
                control.Bounds=new System.Drawing.Rectangle(0,0,1600,900);
                var web=control.CoreWebView2;
                web.Settings.AreHostObjectsAllowed=false;
                web.Settings.IsWebMessageEnabled=false;
                web.Settings.AreDefaultScriptDialogsEnabled=false;
                web.Settings.AreDevToolsEnabled=false;
                web.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                web.NewWindowRequested+=(s,e)=>e.Handled=true;
                web.DownloadStarting+=(s,e)=>e.Cancel=true;
                web.NavigationStarting+=(s,e)=>{if(!e.Uri.StartsWith("https://clss.si/",StringComparison.Ordinal)) e.Cancel=true;};
                // No point clouds are needed to select a square in the 2D map.
                web.AddWebResourceRequestedFilter("*/ept-data/*",CoreWebView2WebResourceContext.All);
                web.WebResourceRequested+=(s,e)=>e.Response=env.CreateWebResourceResponse(null,204,"No Content","");
                CoreWebView2Frame map=null;
                web.FrameCreated+=(s,e)=>{
                    var frame=e.Frame;
                    frame.NavigationCompleted+=(sender,args)=>{if(args.IsSuccess) map=frame;};
                };
                web.Navigate(Pof.ViewerUrl(id));
                for(int i=0;i<60;i++) {
                    await Task.Delay(400,cancel);
                    if(map==null) continue;
                    // Select the center of the left-hand map once it has rendered.
                    string point=await map.ExecuteScriptAsync(@"(()=>{
                        if(location.origin!=='https://lift.clss.si')return null;
                        const canvas=document.querySelector('.ol-viewport canvas');
                        if(!canvas)return null;
                        const r=canvas.closest('.ol-viewport').getBoundingClientRect();
                        return r.width>100&&r.height>100?{x:r.left+r.width/2,y:r.top+r.height/2}:null;
                    })()");
                    if(point=="null") continue;
                    if(i%6==0) {
                        string pos=await web.ExecuteScriptAsync(@"(()=>{const r=document.querySelector('iframe').getBoundingClientRect();const p="+point+
                            ";return {x:r.left+p.x,y:r.top+p.y}})()");
                        if(pos=="null") continue;
                        foreach(var action in new[]{"mousePressed","mouseReleased"})
                            await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",pos.TrimEnd('}')+
                                ",\"button\":\"left\",\"type\":\""+action+"\",\"clickCount\":1}");
                    }
                    string link=await map.ExecuteScriptAsync(@"(()=>{if(location.origin!=='https://lift.clss.si')return null;
                        const a=Array.from(document.links).find(a=>a.pathname.endsWith('/POF_"+id+@".tif'));
                        return a?a.href:null;})()");
                    if(link!="null") return Pof.PublicLink(id,link.Trim('"'));
                }
                return null;
            } finally { if(control!=null) control.Close(); if(host.IsVisible) host.Close(); }
        }
    }
}
