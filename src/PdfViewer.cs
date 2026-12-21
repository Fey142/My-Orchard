using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Orchard
{
    sealed partial class App
    {
        PdfDocument pdf;
        int pdfPage, pdfSession;
        bool pdfRendering;
        double pdfZoom;
        bool pdfFullScreen;
        WindowState pdfPreviousState;
        WindowStyle pdfPreviousStyle;
        ResizeMode pdfPreviousResize;
        UIElement pdfReturn;

        // The Framework compiler uses Windows' split metadata files. Bridge the
        // WinRT operations here so builds do not need an additional SDK.
        static Task<T> ReadPdfAsync<T>(IAsyncOperation<T> operation)
        {
            var task=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed=(op,status)=>{
                try { task.SetResult(op.GetResults()); }
                catch(Exception ex) { task.SetException(ex); }
            };
            return task.Task;
        }

        static Task RenderPdfAsync(IAsyncAction operation)
        {
            var task=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed=(op,status)=>{
                try { op.GetResults(); task.SetResult(true); }
                catch(Exception ex) { task.SetException(ex); }
            };
            return task.Task;
        }

        void SetupPdf()
        {
            SetupPdfSearch();
            Click("ClosePdf",ClosePdf);
            Click("PdfFullScreen",TogglePdfFullScreen);
            UI<Grid>("PdfSurface").PreviewMouseWheel+=(s,e)=>{
                e.Handled=true;
                PdfWheel(e.Delta,(Keyboard.Modifiers & ModifierKeys.Control)!=0,e.GetPosition(UI<ScrollViewer>("PdfScroll")));
            };
            Click("PdfPrev",()=>ShowPdfPage(pdfPage-1));
            Click("PdfNext",()=>ShowPdfPage(pdfPage+1));
            Click("PdfPlus",()=>ZoomPdf(1.25));
            Click("PdfMinus",()=>ZoomPdf(0.8));
            Click("PdfFit",()=>{int page=pdfPage; pdfZoom=1; SizePdf(); ShowPdfPage(page);});
            var scroll=UI<ScrollViewer>("PdfScroll");
            scroll.ScrollChanged+=(s,e)=>UpdatePdfPages();
            scroll.PreviewMouseDown+=(s,e)=>StopPdfScroll();
            win.Closed+=(s,e)=>StopPdfScroll();
            UI<Grid>("PdfSurface").SizeChanged+=(s,e)=>SizePdf();
            Input("PdfNumber").GotKeyboardFocus+=(s,e)=>Input("PdfNumber").SelectAll();
            Input("PdfNumber").LostKeyboardFocus+=(s,e)=>Input("PdfNumber").Text=pdfPage.ToString();
        }

        void PdfKey(KeyEventArgs e)
        {
            if(PdfSearchKey(e)) { e.Handled=true; return; }
            if(Input("PdfFind").IsKeyboardFocused && (e.Key==Key.Left || e.Key==Key.Right)) return;
            if(e.Key==Key.F11 || (e.Key==Key.Escape && pdfFullScreen)) TogglePdfFullScreen();
            else if(e.Key==Key.Escape) ClosePdf();
            else if(Input("PdfNumber").IsKeyboardFocused) {
                if(e.Key!=Key.Enter) return;
                int page;
                if(Int32.TryParse(Input("PdfNumber").Text,out page) && pdf!=null && page>=1 && page<=pdf.PageCount) {
                    Btn("ClosePdf").Focus();
                    ShowPdfPage(page);
                } else Input("PdfNumber").SelectAll();
            } else if(e.Key==Key.PageDown || e.Key==Key.Right) ShowPdfPage(pdfPage+1);
            else if(e.Key==Key.PageUp || e.Key==Key.Left) ShowPdfPage(pdfPage-1);
            else return;
            e.Handled=true;
        }

        async void OpenPDF(int year,int page=1)
        {
            if(UI<Grid>("PdfPanel").Visibility==Visibility.Visible) return;
            int session=++pdfSession;
            pdfReturn=Keyboard.FocusedElement as UIElement;
            CloseSuggestions();
            UI<Grid>("Workspace").IsEnabled=UI<Grid>("LibraryPanel").IsEnabled=false;
            Text("PdfTitle").Text=year==1923?"Praktični sadjar (1923)":
                year==1928?"Sadni izbor za Slovenijo (1928)":Library.Title(year);
            Text("PdfTitle").ToolTip=year==1923?Text("PdfTitle").Text:Library.Title(year);
            Text("PdfMessage").Text=Lang.T("Opening PDF…");
            UI<StackPanel>("PdfTools").IsEnabled=false;
            Input("PdfNumber").Clear();
            Text("PdfCount").Text="";
            Show("PdfPanel",true);
            Btn("ClosePdf").Focus();
            try {
                string path=Library.Document(year,AppDomain.CurrentDomain.BaseDirectory);
                if(!File.Exists(path)) {
                    Text("PdfMessage").Text=Lang.T("PDF unavailable. Restore ")+Path.GetFileName(path)+Lang.T(" in the references folder.");
                    return;
                }
                var file=await ReadPdfAsync(StorageFile.GetFileFromPathAsync(path));
                if(session!=pdfSession) return;
                var document=await ReadPdfAsync(PdfDocument.LoadFromFileAsync(file));
                if(session!=pdfSession) return;
                if(document.PageCount==0) throw new InvalidDataException();
                var ratios=await Task.Run(()=>PageSizes(document));
                if(session!=pdfSession) return;
                pdfAspect=ratios;
                pdf=document;
                pdfZoom=1;
                Text("PdfCount").Text=Lang.T("of ")+pdf.PageCount;
                UI<StackPanel>("PdfTools").IsEnabled=true;
                SizePdf();
                ShowPdfPage(page>=1 && page<=pdf.PageCount?page:1);
                PreparePdfSearch(year,path);
            } catch(Exception) {
                if(session==pdfSession) Text("PdfMessage").Text=Lang.T("Could not open this PDF. Check the file in the references folder.");
            }
        }

        // Keep only nearby page images in memory, even for long scanned books.
        readonly System.Collections.Generic.Dictionary<int,Image> pdfImages=
            new System.Collections.Generic.Dictionary<int,Image>();
        double[] pdfAspect, pdfTop;
        double pdfWidth, pdfLeft;
        bool pdfLayout, pdfMoving;
        double pdfTarget;
        readonly System.Diagnostics.Stopwatch pdfClock=new System.Diagnostics.Stopwatch();

        static double[] PageSizes(PdfDocument document)
        {
            var ratios=new double[document.PageCount];
            for(uint i=0;i<document.PageCount;i++)
                using(var page=document.GetPage(i)) ratios[i]=page.Size.Height/page.Size.Width;
            return ratios;
        }

        int PageAt(double y)
        {
            int i=Array.BinarySearch(pdfTop,y);
            return Math.Max(0,Math.Min(pdfAspect.Length-1,i<0?~i-1:i));
        }

        void ShowPdfPage(int number)
        {
            if(pdf==null || number<1 || number>pdfAspect.Length) return;
            StopPdfScroll();
            var scroll=UI<ScrollViewer>("PdfScroll");
            double inset=Math.Max(0,(scroll.ViewportHeight-pdfWidth*pdfAspect[number-1]-12)/2);
            scroll.ScrollToVerticalOffset(pdfTop[number-1]-inset);
            scroll.UpdateLayout();
            UpdatePdfPages();
        }

        void UpdatePdfPages()
        {
            if(pdf==null || pdfLayout || pdfTop==null) return;
            var scroll=UI<ScrollViewer>("PdfScroll");
            double top=scroll.VerticalOffset, bottom=top+scroll.ViewportHeight;
            int current=PageAt((top+bottom)/2);
            pdfPage=current+1;
            if(!Input("PdfNumber").IsKeyboardFocused) Input("PdfNumber").Text=pdfPage.ToString();
            Btn("PdfPrev").IsEnabled=current>0;
            Btn("PdfNext").IsEnabled=pdfPage<pdfAspect.Length;
            int first=Math.Max(0,PageAt(top)-1),last=Math.Min(pdfAspect.Length-1,PageAt(bottom)+1);
            var canvas=UI<Canvas>("PdfPages");
            foreach(int i in new System.Collections.Generic.List<int>(pdfImages.Keys)) {
                if(i>=first && i<=last) continue;
                canvas.Children.Remove(pdfImages[i]);
                pdfImages.Remove(i);
            }
            int next=-1;
            for(int i=first;i<=last;i++) {
                Image image;
                if(!pdfImages.TryGetValue(i,out image)) {
                    image=new PdfSheet{Owner=this,Index=i,Tag=i+1};
                    System.Windows.Media.RenderOptions.SetBitmapScalingMode(image,System.Windows.Media.BitmapScalingMode.HighQuality);
                    System.Windows.Automation.AutomationProperties.SetName(image,Lang.T("Page ")+(i+1));
                    pdfImages.Add(i,image);
                    canvas.Children.Add(image);
                }
                Canvas.SetLeft(image,pdfLeft);
                Canvas.SetTop(image,pdfTop[i]);
                image.Width=pdfWidth;
                image.Height=pdfWidth*pdfAspect[i];
                if(image.Source==null && image.ToolTip==null && (next<0 || Math.Abs(i-current)<Math.Abs(next-current))) next=i;
            }
            var visible=pdfImages[current];
            Text("PdfMessage").Text=visible.ToolTip!=null?Lang.T("Could not display this page. Try another page."):
                visible.Source==null?Lang.T("Loading page…"):"";
            if(!pdfRendering && next>=0) RenderNearbyPage(next);
        }

        async void RenderNearbyPage(int index)
        {
            int session=pdfSession;
            var document=pdf;
            pdfRendering=true;
            try {
                var bitmap=await Task.Run(()=>ReadPageImage(document,index));
                if(session==pdfSession && pdfImages.ContainsKey(index)) pdfImages[index].Source=bitmap;
            } catch(Exception) {
                if(session==pdfSession && pdfImages.ContainsKey(index)) pdfImages[index].ToolTip=Lang.T("Page unavailable");
            } finally {
                if(session==pdfSession) {
                    pdfRendering=false;
                    UpdatePdfPages();
                }
            }
        }

        static async Task<BitmapSource> ReadPageImage(PdfDocument document,int index)
        {
            using(var page=document.GetPage((uint)index))
            using(var stream=new InMemoryRandomAccessStream()) {
                var options=new PdfPageRenderOptions();
                if(page.Size.Width>page.Size.Height) options.DestinationWidth=2600;
                else options.DestinationHeight=2600;
                await RenderPdfAsync(page.RenderToStreamAsync(stream,options));
                using(var reader=new DataReader(stream.GetInputStreamAt(0))) {
                    var bytes=new byte[checked((int)stream.Size)];
                    await ReadPdfAsync(reader.LoadAsync((uint)bytes.Length));
                    reader.ReadBytes(bytes);
                    using(var data=new MemoryStream(bytes)) {
                        var bitmap=BitmapFrame.Create(data,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                        bitmap.Freeze();
                        return bitmap;
                    }
                }
            }
        }

        void TogglePdfFullScreen()
        {
            if(!pdfFullScreen) {
                pdfPreviousState=win.WindowState;
                pdfPreviousStyle=win.WindowStyle;
                pdfPreviousResize=win.ResizeMode;
                win.WindowState=WindowState.Normal;
                win.WindowStyle=WindowStyle.None;
                win.ResizeMode=ResizeMode.NoResize;
                win.WindowState=WindowState.Maximized;
            } else {
                win.WindowState=WindowState.Normal;
                win.WindowStyle=pdfPreviousStyle;
                win.ResizeMode=pdfPreviousResize;
                win.WindowState=pdfPreviousState;
            }
            pdfFullScreen=!pdfFullScreen;
            var frame=UI<Border>("PdfFrame");
            frame.Margin=new Thickness(pdfFullScreen?0:14);
            if(pdfFullScreen) frame.CornerRadius=new CornerRadius(0);
            else frame.ClearValue(Border.CornerRadiusProperty);
            var button=Btn("PdfFullScreen");
            string label=pdfFullScreen?Lang.T("Exit full screen"):Lang.T("Full screen");
            button.ToolTip=label+" (F11)";
            System.Windows.Automation.AutomationProperties.SetName(button,label);
            UI<System.Windows.Shapes.Path>("PdfCorners").Data=System.Windows.Media.Geometry.Parse(pdfFullScreen?
                "M1,6 H6 V1 M12,1 V6 H17 M1,12 H6 V17 M12,17 V12 H17":
                "M1,6 V1 H6 M12,1 H17 V6 M1,12 V17 H6 M12,17 H17 V12");
        }

        void PdfWheel(int delta,bool control,System.Windows.Point pointer)
        {
            if(pdf==null || delta==0) return;
            if(control) {
                ZoomPdf(Math.Pow(1.25,delta/120.0),pointer);
                return;
            }
            var scroll=UI<ScrollViewer>("PdfScroll");
            if(!pdfMoving || (pdfTarget-scroll.VerticalOffset)*delta>0) pdfTarget=scroll.VerticalOffset;
            pdfTarget=Math.Max(0,Math.Min(scroll.ScrollableHeight,pdfTarget-delta*0.8));
            if(!SystemParameters.ClientAreaAnimation) { scroll.ScrollToVerticalOffset(pdfTarget); return; }
            if(pdfMoving) return;
            pdfMoving=true;
            pdfClock.Restart();
            System.Windows.Media.CompositionTarget.Rendering+=AnimatePdfScroll;
        }

        void AnimatePdfScroll(object sender,EventArgs e)
        {
            var scroll=UI<ScrollViewer>("PdfScroll");
            pdfTarget=Math.Min(pdfTarget,scroll.ScrollableHeight);
            double distance=pdfTarget-scroll.VerticalOffset;
            double step=1-Math.Exp(-pdfClock.Elapsed.TotalMilliseconds/45);
            pdfClock.Restart();
            if(Math.Abs(distance)<0.5) {
                scroll.ScrollToVerticalOffset(pdfTarget);
                StopPdfScroll();
            } else scroll.ScrollToVerticalOffset(scroll.VerticalOffset+distance*step);
        }

        void StopPdfScroll()
        {
            if(!pdfMoving) return;
            System.Windows.Media.CompositionTarget.Rendering-=AnimatePdfScroll;
            pdfClock.Stop();
            pdfMoving=false;
        }

        void ZoomPdf(double factor,System.Windows.Point? pointer=null)
        {
            if(pdf==null) return;
            var scroll=UI<ScrollViewer>("PdfScroll");
            var anchor=pointer ?? new System.Windows.Point(scroll.ViewportWidth/2,scroll.ViewportHeight/2);
            pdfZoom=Math.Min(5,Math.Max(0.5,pdfZoom*factor));
            SizePdf(anchor);
        }

        void SizePdf(System.Windows.Point? pointer=null)
        {
            if(pdf==null || pdfLayout) return;
            bool opening=pdfTop==null;
            StopPdfScroll();
            var scroll=UI<ScrollViewer>("PdfScroll");
            var canvas=UI<Canvas>("PdfPages");
            var area=UI<Grid>("PdfSurface");
            double width=Math.Max(1,area.ActualWidth-SystemParameters.VerticalScrollBarWidth);
            double height=Math.Max(1,area.ActualHeight);
            var anchor=pointer ?? new System.Windows.Point(width/2,height/2);
            int index=pdfTop==null?0:PageAt(scroll.VerticalOffset+anchor.Y);
            double x=pdfTop==null?0.5:Math.Max(0,Math.Min(1,(scroll.HorizontalOffset+anchor.X-pdfLeft)/pdfWidth));
            double y=pdfTop==null?pdfAspect[0]/2:(scroll.VerticalOffset+anchor.Y-pdfTop[index])/pdfWidth;
            pdfLayout=true;
            try {
                pdfWidth=Math.Max(1,Math.Min(width-12,(height-12)/System.Linq.Enumerable.Max(pdfAspect))*pdfZoom);
                pdfLeft=Math.Max(0,pointer.HasValue?anchor.X-x*pdfWidth:(width-pdfWidth)/2);
                canvas.Width=pointer.HasValue
                    ? Math.Max(pdfLeft+pdfWidth,width+pdfWidth*x-anchor.X+pdfLeft)
                    : Math.Max(width,pdfWidth);
                pdfTop=new double[pdfAspect.Length+1];
                pdfTop[0]=Math.Max(0,(height-pdfWidth*pdfAspect[0]-12)/2);
                for(int i=0;i<pdfAspect.Length;i++) pdfTop[i+1]=pdfTop[i]+pdfWidth*pdfAspect[i]+12;
                canvas.Height=pdfTop[pdfAspect.Length]+Math.Max(0,(height-pdfWidth*pdfAspect[pdfAspect.Length-1]-12)/2);
                scroll.UpdateLayout();
                scroll.ScrollToHorizontalOffset(pdfLeft+x*pdfWidth-anchor.X);
                scroll.ScrollToVerticalOffset(pdfTop[index]+y*pdfWidth-anchor.Y);
                scroll.UpdateLayout();
            } finally { pdfLayout=false; }
            Btn("PdfMinus").IsEnabled=pdfZoom>0.5;
            Btn("PdfPlus").IsEnabled=pdfZoom<5;
            if(!opening) UpdatePdfPages();
        }

        void ClosePdf()
        {
            if(pdfFullScreen) TogglePdfFullScreen();
            ++pdfSession;
            pdf=null;
            pdfRendering=false;
            StopPdfScroll();
            pdfTop=pdfAspect=null;
            pdfImages.Clear();
            ResetPdfSearch();
            UI<Canvas>("PdfPages").Children.Clear();
            Show("PdfPanel",false);
            UI<Grid>("LibraryPanel").IsEnabled=true;
            UI<Grid>("Workspace").IsEnabled=UI<Grid>("LibraryPanel").Visibility!=Visibility.Visible;
            if(pdfReturn!=null) pdfReturn.Focus();
            pdfReturn=null;
        }
    }
}
