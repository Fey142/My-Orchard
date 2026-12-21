using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Orchard
{
    sealed partial class App
    {
        // prepare-pdf-search.py stores normalized text and four 16-bit coordinates
        // per character. Check the source digest before using page coordinates.
        sealed class SearchPage
        {
            public string Key;
            public byte[] Boxes;
            public int First, Limit;

            public Rect Box(int pos,double width,double height)
            {
                int i=pos*8;
                double x=BitConverter.ToUInt16(Boxes,i), y=BitConverter.ToUInt16(Boxes,i+2);
                return new Rect(x*width/65535,y*height/65535,
                    Math.Max(0,BitConverter.ToUInt16(Boxes,i+4)-x)*width/65535,
                    Math.Max(0,BitConverter.ToUInt16(Boxes,i+6)-y)*height/65535);
            }

            public static SearchPage[] Read(int year,string path,int count)
            {
                using(var resource=typeof(App).Assembly.GetManifestResourceStream("pdf-search-"+year+".gz"))
                using(var zip=new GZipStream(resource,CompressionMode.Decompress))
                using(var reader=new BinaryReader(zip)) {
                    using(var hash=SHA256.Create())
                    using(var file=File.OpenRead(path))
                        if(!reader.ReadBytes(32).SequenceEqual(hash.ComputeHash(file)) || reader.ReadInt32()!=count)
                            throw new InvalidDataException();
                    var pages=new SearchPage[count];
                    for(int i=0;i<count;i++) {
                        string text=Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
                        var boxes=reader.ReadBytes(text.Length*8);
                        if(boxes.Length!=text.Length*8) throw new EndOfStreamException();
                        pages[i]=new SearchPage{Key=text,Boxes=boxes};
                    }
                    return pages;
                }
            }
        }

        struct PdfHit { public int Page, Start; }
        readonly List<PdfHit> pdfHits=new List<PdfHit>();
        SearchPage[] searchPages;
        int activeHit=-1, searchLength;
        static readonly Brush MatchInk=Art.Ink("75FFDF31"), ActiveInk=Art.Ink("99FF9020");

        // Draw only the visible page's results, in its own coordinate system.
        sealed class PdfSheet : Image
        {
            public App Owner;
            public int Index;
            protected override void OnRender(DrawingContext dc)
            {
                base.OnRender(dc);
                if(Source==null || Owner.searchPages==null) return;
                var text=Owner.searchPages[Index];
                for(int n=text.First;n<text.Limit;n++) {
                    int start=Owner.pdfHits[n].Start;
                    var ink=n==Owner.activeHit?ActiveInk:MatchInk;
                    var line=Rect.Empty;
                    for(int j=start;j<start+Owner.searchLength;j++) {
                        if(text.Key[j]==' ') continue;
                        var box=text.Box(j,ActualWidth,ActualHeight);
                        if(!line.IsEmpty && (box.Top>line.Bottom || box.Bottom<line.Top ||
                            box.Left<line.Left-3 || box.Left-line.Right>Math.Max(line.Height*2,8))) {
                            dc.DrawRectangle(ink,null,line);
                            line=Rect.Empty;
                        }
                        box.Inflate(0.7,1.5);
                        line.Union(box);
                    }
                    if(!line.IsEmpty) dc.DrawRectangle(ink,null,line);
                }
            }
        }

        void SetupPdfSearch()
        {
            Input("PdfFind").TextChanged+=(s,e)=>FindInPdf();
            Click("PdfFindPrev",()=>StepPdfHit(-1));
            Click("PdfFindNext",()=>StepPdfHit(1));
            Click("PdfFindClear",()=>{ Input("PdfFind").Clear(); Input("PdfFind").Focus(); });
            ResetPdfSearch();
        }

        void ResetPdfSearch()
        {
            searchPages=null;
            Input("PdfFind").Clear();
            Input("PdfFind").IsEnabled=false;
            FindInPdf();
        }

        async void PreparePdfSearch(int year,string path)
        {
            int session=pdfSession, count=pdfAspect.Length;
            Input("PdfFind").IsEnabled=true;
            try {
                var pages=await Task.Run(()=>SearchPage.Read(year,path,count));
                if(session!=pdfSession) return;
                searchPages=pages;
                FindInPdf();
            } catch(Exception) {
                if(session!=pdfSession) return;
                Input("PdfFind").IsEnabled=false;
                Text("PdfMatches").Text=Lang.T("Search unavailable for this PDF");
            }
        }

        bool PdfSearchKey(KeyEventArgs e)
        {
            var field=Input("PdfFind");
            if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control) {
                field.Focus();
                field.SelectAll();
            } else if(e.Key==Key.F3 || (field.IsKeyboardFocused && e.Key==Key.Enter))
                StepPdfHit((Keyboard.Modifiers & ModifierKeys.Shift)!=0?-1:1);
            else if(field.IsKeyboardFocused && e.Key==Key.Escape && field.Text.Length>0) field.Clear();
            else return false;
            return true;
        }

        void FindInPdf()
        {
            var raw=Input("PdfFind").Text;
            var query=String.Join(" ",raw.Normalize(NormalizationForm.FormKC).Split((char[])null,
                StringSplitOptions.RemoveEmptyEntries).Select(Catalog.Fold).Where(word=>word.Length>0));
            Show("PdfFindClear",raw.Length>0);
            searchLength=query.Length;
            pdfHits.Clear();
            activeHit=-1;
            if(searchPages!=null) {
                for(int i=0;i<searchPages.Length;i++) {
                    var page=searchPages[i];
                    page.First=pdfHits.Count;
                    if(searchLength>0) {
                        int start=0;
                        while((start=page.Key.IndexOf(query,start,StringComparison.Ordinal))>=0) {
                            if(activeHit<0 && i>=pdfPage-1) activeHit=pdfHits.Count;
                            pdfHits.Add(new PdfHit{Page=i,Start=start});
                            start+=searchLength;
                        }
                    }
                    page.Limit=pdfHits.Count;
                }
            }
            Btn("PdfFindPrev").IsEnabled=Btn("PdfFindNext").IsEnabled=pdfHits.Count>0;
            if(pdfHits.Count>0) SelectPdfHit(Math.Max(0,activeHit));
            else {
                Text("PdfMatches").Text=query.Length==0?"":searchPages==null?Lang.T("Searching…"):Lang.T("No matches");
                foreach(var image in pdfImages.Values) image.InvalidateVisual();
            }
        }

        void StepPdfHit(int direction)
        {
            if(pdfHits.Count>0) SelectPdfHit((activeHit+direction+pdfHits.Count)%pdfHits.Count);
        }

        void SelectPdfHit(int index)
        {
            activeHit=index;
            Text("PdfMatches").Text=(index+1)+Lang.T(" of ")+pdfHits.Count;
            var hit=pdfHits[index];
            var scroll=UI<ScrollViewer>("PdfScroll");
            var box=searchPages[hit.Page].Box(hit.Start,pdfWidth,pdfWidth*pdfAspect[hit.Page]);
            StopPdfScroll();
            scroll.ScrollToVerticalOffset(pdfTop[hit.Page]+box.Top+box.Height/2-scroll.ViewportHeight/2);
            scroll.ScrollToHorizontalOffset(pdfLeft+box.Left-scroll.ViewportWidth/3);
            scroll.UpdateLayout();
            UpdatePdfPages();
            foreach(var image in pdfImages.Values) image.InvalidateVisual();
        }
    }
}
