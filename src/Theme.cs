using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orchard
{
    enum ColorPalette { DaylightBlaze, MossyMidnight, CharcoalGrove }

    // One palette per window. XAML uses dynamic resources. Drawings and
    // controls built in code keep a live brush so drafts need no rebuild.
    sealed class Palette
    {
        readonly Dictionary<string,Color[]> colors=new Dictionary<string,Color[]>();
        readonly Dictionary<string,SolidColorBrush> live=new Dictionary<string,SolidColorBrush>();
        public readonly ResourceDictionary Resources=new ResourceDictionary();

        public Palette()
        {
            Add("ReferenceHint","EFF5EC","294535","333333");
            Add("CanvasBase","F5F6F0","101B16","181818");
            Add("Caption","21563E","16251F","202020");
            Add("CaptionText","FFFFFF","EDF6ED","F4F4F4");
            Add("TopBar","FFFEFA","16251F","202020");
            Add("Paper","FFFFFF","1B2C25","252525");
            Add("Field","FFFFFF","13231C","1C1C1C");
            Add("Text","213C30","EDF6ED","F2F2F2");
            Add("Green","21563E","96E8BE","A6CBFF");
            Add("Muted","637269","B0C7BA","BCBCBC");
            Add("Line","DFE5DC","344F42","414141");
            Add("HarvestOverlap","103C2C","34835C","34835C");
            Add("HarvestActive","347650","7CCC97","7CCC97");
            Add("HarvestMixed","898D4A","898D4A","898D4A");
            Add("HarvestPlanned","DC983A","FFD396","FFD396");
            Add("HarvestPlannedOverlap","A6600C","DC983A","DC983A");
            Add("OnAccent","FFFFFF","0C291C","102239");
            Add("SelectedChip","FFFFFF","335844","424242");
            Add("AccentText","1C5739","B0F1CC","C8DEFF");
            Add("ChipEdge","DFE6DA","476C57","626262");
            Add("FieldText","1D382C","EDF6ED","F2F2F2");
            Add("FieldEdge","D4DCD2","446353","5B5B5B");
            Add("ButtonEdge","D6DFD6","416151","595959");
            Add("FocusEdge","357C53","74D8A6","9AC4FF");
            Add("HoverEdge","79A783","77CF9E","91B8E8");
            Add("Placeholder","79857D","9AB4A6","A8A8A8");
            Add("ActiveRow","ECF4E8","294C3A","343942");
            Add("ActiveEdge","BDD4B6","548665","7495BD");
            Add("FocusRow","71A078","84E6AE","A6CBFF");
            Add("HoverRow","F6F7F1","263E32","323232");
            Add("PlantName","223D30","E4F5EB","F2F2F2");
            Add("IconGround","FAF2DF","554535","444444");
            Add("VersionText","666666","B5B5B5","B5B5B5");
            Add("LogoText","214B38","B4EBCB","F4F4F4");
            Add("HeroTitle","193F2C","E5F8EC","F5F5F5");
            Add("Greeting","244B33","E5F8EC","F5F5F5");
            Add("HeroButton","FAFFFFFF","FA1B2C25","FA252525");
            Add("HeroBorder","E1E7D7","49705C","595959");
            Add("Secondary","476449","BCD4C5","CDCDCD");
            Add("FormLabel","43594A","D3E6D9","DEDEDE");
            Add("NotesText","44554A","D5E5DA","E2E2E2");
            Add("SearchIcon","66796D","A0BDA9","B8B8B8");
            Add("CheckIcon","568663","8DDBA6","A6CBFF");
            Add("InfoIcon","558260","91CCA6","A6CBFF");
            Add("Link","20573E","90EBBE","B0D4FF");
            Add("PanelStrip","F1F4EE","102019","181818");
            Add("Segments","EFF3EB","102019","191919");
            Add("CalendarCell","F3F6F0","263D31","363636");
            Add("SpeciesHeader","EEF4EA","294535","343434");
            Add("SpeciesTitle","356043","B0E6C7","DCE9FF");
            Add("ChoiceText","204732","ECFAF0","F2F2F2");
            Add("ChoiceSub","586E5D","BDD0C3","CACACA");
            Add("ChoiceHover","F1F6ED","273F32","363636");
            Add("ChoiceSelect","DDEDD6","345D45","3C4B60");
            Add("PopupEdge","AECAAF","4D755E","646464");
            Add("ChoiceHint","52705D","B5CCBC","C2C2C2");
            Add("Badge","EEF2E9","2D4838","3B3B3B");
            Add("BadgeText","42604A","B8EAC6","DEDEDE");
            Add("CountText","425F49","B8EAC6","E1E1E1");
            Add("CountIcon","52775C","A6DCB6","C1D9FF");
            Add("Danger","AA4032","FFA59E","FFA59E");
            Add("Trash","D12F2F","FF827D","FF827D");
            Add("GroupRow","F7FAF4","21372B","2E2E2E");
            Add("GroupHover","EDF4E9","2B4938","3A3A3A");
            Add("HarvestBadge","E2EEDD","314F3B","3B3B3B");
            Add("MissingBadge","E4EBDF","314F3B","393939");
            Add("ViewStrip","E8EEE3","102019","181818");
            Add("Planted","2A653F","A5EABE","A5EABE");
            Add("PlantedFill","DDEED6","294D38","294D38");
            Add("Planned","8C581B","FFD396","FFD396");
            Add("PlannedFill","FAEAC7","533F24","533F24");
            Add("NoteHint","758078","ADC4B5","BDBDBD");
            Add("NoteBody","394D40","E3F1E8","ECECEC");
            Add("Tile","F3F4EC","16251F","202020");
            Add("PhotoArea","F7F9F4","16261E","202020");
            Add("PhotoEdge","D8E3D3","365445","505050");
            Add("Description","344D40","DAECE1","E5E5E5");
            Add("Source","536B5C","B0C7BA","C3C3C3");
            Add("DateRange","CFE7CC","335F48","3B526D");
            Add("TableHint","5B7061","B3CEBC","C2C2C2");
            Add("TableHeader","EFF4EC","2A4034","333333");
            Add("HeadingText","516A57","C3DCCC","D9D9D9");
            Add("TableText","243F31","E4F3EA","EEEEEE");
            Add("SummaryFooterText","243F31","FFFFFF","FFFFFF");
            Add("MonthEdge","AABFAA","607965","717171");
            Add("MonthEven","E4EEDF","304438","404040");
            Add("MonthOdd","EDF3E9","293B31","363636");
            Add("TrackEven","F0F5ED","21352B","303030");
            Add("TrackOdd","FAFBF8","192A21","222222");
            Add("MonthText","254F38","D6F3DE","ECECEC");
            Add("DayText","536E5B","BED3C5","C6C6C6");
            Add("WeekEdge","D1DFCE","405647","505050");
            Add("BandEdge","8DB59C","4C996B","4C996B");
            Add("DayMarker","A76A1B","FFB54F","FFB54F");
            Add("HeroFill","FAF7E9","21392E","292929");
            Add("Shade","650E2B1D","650E2B1D","65000000");
            Add("PdfShade","850E2B1D","850E2B1D","85000000");
            Add("PhotoViewer","182520","182520","181818");
        }

        void Add(string name,string daylight,string moss,string charcoal)
        {
            colors.Add(name,new[]{Art.Ink(daylight).Color,Art.Ink(moss).Color,Art.Ink(charcoal).Color});
        }

        public SolidColorBrush[] Preview(ColorPalette choice)
        {
            return Array.ConvertAll(new[]{"CanvasBase","Paper","Text","Green"},
                key=>new SolidColorBrush(colors[key][(int)choice]));
        }

        public SolidColorBrush this[string name] {
            get {
                SolidColorBrush brush;
                if(!live.TryGetValue(name,out brush)) {
                    brush=((SolidColorBrush)Resources[name]).Clone();
                    live.Add(name,brush);
                }
                return brush;
            }
        }

        public void Apply(ColorPalette choice)
        {
            Resources["ColorMode"]=choice==ColorPalette.DaylightBlaze?"Light":"Dark";
            foreach(var pair in colors) {
                var color=pair.Value[(int)choice];
                var brush=new SolidColorBrush(color);
                brush.Freeze();
                Resources[pair.Key]=brush;
                SolidColorBrush current;
                if(live.TryGetValue(pair.Key,out current)) current.Color=color;
            }
        }
    }

    sealed partial class App
    {
        readonly Palette theme=new Palette();

        // Windows 11 uses COLORREF (0x00BBGGRR) for native title bar colors.
        const int CaptionColor=35, CaptionTextColor=36;
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);

        static int ColorRef(Color color)
        {
            return color.R | (color.G<<8) | (color.B<<16);
        }

        void UpdateCaption()
        {
            var handle=new WindowInteropHelper(win).Handle;
            if(handle==IntPtr.Zero || SystemParameters.HighContrast) return;
            int background=ColorRef(theme["Caption"].Color);
            int text=ColorRef(theme["CaptionText"].Color);
            if(DwmSetWindowAttribute(handle,CaptionColor,ref background,sizeof(int))==0)
                DwmSetWindowAttribute(handle,CaptionTextColor,ref text,sizeof(int));
        }

        void SetupSettings()
        {
            Lang.Code=db.LoadLanguage();
            ShowLanguage();
            Click("English",()=>ChangeLanguage("en"));
            Click("Slovenian",()=>ChangeLanguage("sl"));
            Click("German",()=>ChangeLanguage("de"));
            var saved=db.LoadPalette();
            theme.Apply(saved);
            win.SourceInitialized+=(s,e)=>UpdateCaption();
            win.Resources.MergedDictionaries.Add(theme.Resources);
            foreach(ColorPalette choice in Enum.GetValues(typeof(ColorPalette))) {
                var card=UI<RadioButton>(choice.ToString());
                card.Tag=theme.Preview(choice);
                card.IsChecked=choice==saved;
                card.Checked+=(s,e)=>{
                    theme.Apply(choice);
                    UpdateCaption();
                    PaintHeader();
                    if(!db.SavePalette(choice)) Message(Lang.T("Could not save the color palette for the next launch."),true);
                };
            }
            Click("Settings",()=>{
                CloseSuggestions();
                placePopup.IsOpen=false;
                UI<Grid>("Workspace").IsEnabled=false;
                Show("SettingsPanel",true);
                UI<Grid>("SettingsPanel").Focus();
            });
            Click("CloseSettings",CloseSettings);
            var panel=UI<Grid>("SettingsPanel");
            panel.MouseLeftButtonDown+=(s,e)=>{
                if(e.OriginalSource==panel) { e.Handled=true; CloseSettings(); }
            };
        }

        void CloseSettings()
        {
            if(updateWorking)return;
            Show("SettingsPanel",false);
            UI<Grid>("Workspace").IsEnabled=true;
            Btn("Settings").Focus();
        }
    }
}
