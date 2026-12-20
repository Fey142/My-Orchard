using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Orchard
{
    // Null components denote unknown precision. Never substitute today's month or day.
    internal struct PlantingDate
    {
        public string Year;
        public int? Month, Day;

        public bool IsValid {
            get {
                if(!Store.ValidYear(Year)) return false;
                if(!Month.HasValue) return !Day.HasValue;
                if(Year=="" || Month<1 || Month>12) return false;
                return !Day.HasValue || (Day>=1 && Day<=DateTime.DaysInMonth(Int32.Parse(Year),Month.Value));
            }
        }

        public static string MonthName(int month)
        {
            return CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(month);
        }

        public override string ToString()
        {
            if(!Month.HasValue) return Year ?? "";
            return (Day.HasValue ? Day.Value.ToString(CultureInfo.InvariantCulture)+" " : "")+
                MonthName(Month.Value)+" "+Year;
        }
    }

    sealed partial class App
    {
        // Only Confirm or Clear transfers the temporary selection to the open form.
        PlantingDate draftDate, pendingDate;

        void SetupPlantingDate()
        {
            var years=UI<ListBox>("DateYears");
            years.ItemsSource=Enumerable.Range(1000,9000).ToArray();
            years.SelectionChanged+=(s,e)=>{
                if(years.SelectedItem==null) return;
                pendingDate=new PlantingDate { Year=years.SelectedItem.ToString() };
                RenderDate();
            };
            for(int month=1;month<=12;month++) {
                int m=month;
                var button=DateButton(PlantingDate.MonthName(m));
                button.Click+=(s,e)=>{
                    if(pendingDate.Month!=m) {
                        pendingDate.Month=m;
                        pendingDate.Day=null;
                        RenderDate();
                    }
                };
                UI<UniformGrid>("DateMonths").Children.Add(button);
            }
            Click("PickDate",OpenDate);
            Click("DateYearOnly",()=>{ pendingDate.Month=null; pendingDate.Day=null; RenderDate(); });
            Click("DateMonthOnly",()=>{ pendingDate.Day=null; RenderDate(); });
            Click("DateClear",()=>{ pendingDate=new PlantingDate{Year=""}; CloseDate(true); });
            Click("DateConfirm",()=>CloseDate(true));
            Click("DateCancel",()=>CloseDate(false));
        }

        Button DateButton(string label)
        {
            return new Button{Content=label,Style=(Style)win.Resources["DateCell"]};
        }

        void OpenDate()
        {
            CloseSuggestions();
            var years=UI<ListBox>("DateYears");
            years.SelectedItem=draftDate.Year=="" ? null : (object)Int32.Parse(draftDate.Year);
            pendingDate=draftDate;
            RenderDate();
            UI<Grid>("Workspace").IsEnabled=false;
            Show("DatePickerPanel",true);
            years.ApplyTemplate();
            years.UpdateLayout();
            // The current year is a scroll target only, never a default value.
            int year=(int?)years.SelectedItem ?? DateTime.Today.Year;
            ((ScrollViewer)years.Template.FindName("DateYearScroll",years)).ScrollToVerticalOffset(Math.Max(0,year-1000-4));
            years.Focus();
        }

        void CloseDate(bool accept)
        {
            if(accept) SetDraftDate(pendingDate);
            Show("DatePickerPanel",false);
            UI<Grid>("Workspace").IsEnabled=true;
            Btn("PickDate").Focus();
        }

        void SetDraftDate(PlantingDate date)
        {
            draftDate=date;
            Btn("PickDate").Content=date.ToString();
        }

        void RenderDate()
        {
            bool year=!String.IsNullOrEmpty(pendingDate.Year), month=pendingDate.Month.HasValue;
            Text("DatePreview").Text=pendingDate.ToString();
            Show("DateHint",!year);
            Show("DateDetails",year);
            Show("DateYearOnly",month);
            Show("DateDaySection",month);
            Show("DateMonthOnly",pendingDate.Day.HasValue);
            Show("DateYearHint",year && !month);
            Btn("DateConfirm").IsEnabled=year;
            var months=UI<UniformGrid>("DateMonths");
            for(int i=0;i<months.Children.Count;i++)
                ((Button)months.Children[i]).Tag=pendingDate.Month==i+1 ? "active" : null;
            var days=UI<UniformGrid>("DateDays");
            days.Children.Clear();
            if(!month) return;
            int y=Int32.Parse(pendingDate.Year), m=pendingDate.Month.Value;
            // Only calculate the weekday offset for layout. No day is selected here.
            days.FirstColumn=((int)new DateTime(y,m,1).DayOfWeek+6)%7;
            int count=DateTime.DaysInMonth(y,m);
            for(int day=1;day<=count;day++) {
                int d=day;
                var button=DateButton(d.ToString(CultureInfo.InvariantCulture));
                button.Tag=pendingDate.Day==d ? "active" : null;
                button.Click+=(s,e)=>{
                    pendingDate.Day=d;
                    foreach(Button cell in days.Children) cell.Tag=cell==button ? "active" : null;
                    Show("DateMonthOnly",true);
                    Text("DatePreview").Text=pendingDate.ToString();
                };
                days.Children.Add(button);
            }
        }
    }
}
