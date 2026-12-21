using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace TatCalendar
{
    internal static class Program
    {
        [STAThread]
        internal static void Main()
        {
            try
            {
                var english = CultureInfo.GetCultureInfo("en-US");
                CultureInfo.DefaultThreadCurrentCulture = english;
                CultureInfo.DefaultThreadCurrentUICulture = english;
                var app = new Application();
                var desktop = new MainWindow(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), CalendarStore.NewYork);
                desktop.Window.ContentRendered += delegate { desktop.StartAppCheck(); desktop.StartCalendar(); };
                app.Run(desktop.Window);
            }
            catch (Exception error)
            {
                MessageBox.Show(error is InvalidDataException ? error.Message :
                    "Calendar Manager could not start. Check the installation and local permissions.",
                    "TAT Calendar Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    internal sealed partial class MainWindow
    {
        internal readonly Window Window;
        static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
        static readonly Brush Navy = Ink("#172033"), Slate = Ink("#4C5F78"), Blue = Ink("#255BDB"),
            LineBrush = Ink("#DCE5F0"), SoftBlue = Ink("#EAF1FF"), SoftRed = Ink("#FDEBEC"), Red = Ink("#9F2635"),
            SoftGold = Ink("#FFF1D8"), Gold = Ink("#85500E"), SoftGreen = Ink("#E7F5EE"), Green = Ink("#1C674A");
        static readonly string[] Navigation = { "NavUpcoming", "NavCalendar", "NavRules" };
        readonly string local;
        readonly Func<DateTime> today;
        CalendarCatalog catalog;
        readonly CalendarUpdates updates;
        readonly List<string> registered = new List<string>();
        bool live;
        CalendarDraft draft;
        bool unsaved;
        string notice;
        DateTime month, displayedDay;
        int view;
        readonly int[] periods = CalendarDraft.PeriodOptions.ToArray();
        bool blackoutOnly;
        ScrollViewer viewScroll;

        internal MainWindow(string localAppData, Func<DateTime> today)
        {
            local = localAppData;
            this.today = today;
            updates = new CalendarUpdates(local);
            catalog = updates.Catalog(today().Date);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                Window = (Window)XamlReader.Load(stream);

            var periodPicker = Control<ComboBox>("Range");
            periodPicker.ItemsSource = periods.Select(days => days + " days").ToArray();
            periodPicker.SelectionChanged += delegate
            {
                if (busy || draft == null || periodPicker.SelectedIndex < 0) return;
                int days = periods[periodPicker.SelectedIndex];
                if (days == draft.PeriodDays) return;
                draft.PeriodDays = days;
                viewScroll = null;
                SaveDraft();
            };
            Bind("Test", () => SwitchInstance(false));
            Bind("Live", () => SwitchInstance(true));
            Bind("ReadAccess", RequestRead);
            Bind("TatLocation", ShowTatLocation);
            Bind("RefreshCalendar", ShowCalendarSources);
            Bind("About", ShowAbout);
            Bind("Refresh", ReloadConnection);
            Bind("Preview", () => Preview(null, true));
            for (int i = 0; i < Navigation.Length; i++)
            {
                int selected = i;
                Bind(Navigation[i], delegate
                {
                    if (view == selected) return;
                    view = selected;
                    viewScroll = null;
                    Render();
                });
            }
            Window.Closing += OnClosing;
            var calendarClock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            calendarClock.Tick += delegate { RefreshDay(); };
            Window.Loaded += delegate { calendarClock.Start(); };
            Window.Closed += delegate { calendarClock.Stop(); };
            LoadDraft();
            Discover();
            Render();
        }

        static Brush Ink(string hex)
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();
            return brush;
        }

        static DateTime First(DateTime day) { return new DateTime(day.Year, day.Month, 1); }
        static DateTime PeriodStart(DateTime day)
        {
            return day.Date < DateTime.MaxValue.Date ? day.Date.AddDays(1) : day.Date;
        }

        static string PeriodLabel(ChangeSet plan)
        {
            return PeriodStart(plan.Day).ToString("MMM d, yyyy", English) + " – " +
                plan.End.ToString("MMM d, yyyy", English);
        }

        string CatalogWarning(ChangeSet plan)
        {
            if (plan.End <= catalog.Through) return null;
            string end = catalog.Through.ToString("MMM d, yyyy", English);
            return plan.Day >= catalog.Through
                ? "Event catalog expired " + end + ". Check all dates in this period manually."
                : "Event catalog ends " + end + ". Check later dates manually.";
        }

        static string Date(DateTime day) { return day.ToString("dddd, MMM d, yyyy", English); }

        T Control<T>(string name) where T : FrameworkElement { return (T)Window.FindName(name); }
        void Bind(string name, Action execute)
        {
            Control<Button>(name).Click += delegate { if (!busy) execute(); };
        }

        T Register<T>(string name, T element) where T : FrameworkElement
        {
            element.Name = name;
            Window.RegisterName(name, element);
            registered.Add(name);
            return element;
        }

        bool MayLeaveDraft()
        {
            if (!unsaved) return true;
            var dialog = new CalendarDialog(Window, "UnsavedDialog", "Unsaved changes in " + AccessName,
                "The local draft could not be saved. Retry saving, discard your changes or cancel to keep editing.", 530);
            bool discard = false;
            dialog.Button("Discard", "Discard changes", () => discard = true, false);
            dialog.Button("Retry", "Retry save", delegate { }, true);
            if (dialog.Window.ShowDialog() != true) return false;
            if (discard) return true;
            SaveDraft();
            return !unsaved;
        }

        void SwitchInstance(bool selected)
        {
            if (live == selected || !MayLeaveInstance(selected)) return;
            OpenInstance(selected);
        }

        void OpenInstance(bool selected)
        {
            live = selected;
            LoadDraft();
            Discover();
            viewScroll = null;
            Render();
            OfferRead();
        }

        void LoadDraft()
        {
            selectedStrategy = null;
            strategyReview = false;
            notice = null;
            unsaved = false;
            try { draft = new CalendarDraft(local, live); }
            catch (InvalidDataException error) { UseTransientDraft(error); }
            catch (IOException error) { UseTransientDraft(error); }
            catch (UnauthorizedAccessException error) { UseTransientDraft(error); }
            catch (InvalidOperationException error) { UseTransientDraft(error); }
            month = First(PeriodStart(today().Date));
            initialPlan = PlanIdentity();
        }

        void UseTransientDraft(Exception error)
        {
            draft = new CalendarDraft();
            notice = "Local settings could not be loaded. " + error.Message;
        }

        void SaveDraft()
        {
            if (busy) return;
            unsaved = true;
            try { draft.Save(); notice = null; unsaved = false; }
            catch (InvalidDataException error) { notice = "Local settings could not be saved. " + error.Message; }
            catch (IOException error) { notice = "Local settings could not be saved. " + error.Message; }
            catch (UnauthorizedAccessException error) { notice = "Local settings could not be saved. " + error.Message; }
            Render();
        }

        internal void RefreshDay()
        {
            if (busy || Window.OwnedWindows.Count != 0 || displayedDay == today().Date) return;
            if (!unsaved && draft.Persistent) notice = null;
            Render();
        }

        void Render()
        {
            var focused = Keyboard.FocusedElement as FrameworkElement;
            string focusName = focused != null && registered.Contains(focused.Name) ? focused.Name : null;
            double offset = viewScroll == null ? 0 : viewScroll.VerticalOffset;
            foreach (string name in registered) Window.UnregisterName(name);
            registered.Clear();
            viewScroll = null;

            displayedDay = today().Date;
            Control<TextBlock>("TodayText").Text = "New York  ·  " + Date(displayedDay);
            var state = Control<TextBlock>("State");
            state.Text = live ? "LIVE" : "TEST";
            state.Foreground = live ? Gold : Blue;
            Control<Border>("InstanceBadge").Background = live ? SoftGold : SoftBlue;
            var plan = new ChangeSet(snapshot, draft, catalog, displayedDay);
            var picker = Control<ComboBox>("Range");
            picker.IsEnabled = !busy;
            picker.SelectedIndex = Array.IndexOf(periods, draft.PeriodDays);
            Control<TextBlock>("PeriodDates").Text = PeriodLabel(plan);
            if (month < First(PeriodStart(plan.Day)) || month > First(plan.End))
                month = First(PeriodStart(plan.Day));
            RenderConnection(plan);
            RenderCalendarStatus();
            SetInstanceButton("Test", !live, SoftBlue, Blue);
            SetInstanceButton("Live", live, SoftGold, Gold);

            for (int i = 0; i < Navigation.Length; i++)
            {
                var button = Control<Button>(Navigation[i]);
                button.IsEnabled = !busy;
                button.Background = i == view ? Ink("#244575") : Brushes.Transparent;
                button.Foreground = i == view ? Brushes.White : Ink("#CCD8EC");
                AutomationProperties.SetHelpText(button, i == view ? "Current view" : "");
            }

            var body = Control<DockPanel>("Body");
            body.Children.Clear();
            var intro = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            DockPanel.SetDock(intro, Dock.Top);
            body.Children.Add(intro);
            string[] headings = { "Upcoming Events", "Calendar", "Trading Rules" };
            string[] descriptions = {
                plan.HasStrategies ? "Select a date status to edit global or strategy settings. Read TAT to compare active schedules." :
                    "Only dates in the save period can change in TAT. Each change applies to all active trade schedules.",
                "The calendar and Upcoming Events share one save period. Select a day to see why it is marked Normal or No Trade.",
                "Global rules apply to every schedule unless you choose a strategy exception. Single dates take priority."
            };
            intro.Children.Add(Label(headings[view], 27, Navy, true));
            string warning = CatalogWarning(plan);
            if (warning != null)
            {
                var text = Register("CatalogWarning", Label(warning, 13, Gold, true));
                AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Polite);
                intro.Children.Add(new Border
                {
                    Child = text, Background = SoftGold, CornerRadius = new CornerRadius(5),
                    Margin = new Thickness(0, 7, 0, 0), Padding = new Thickness(11, 6, 11, 6)
                });
            }
            string guide = Guide(plan);
            bool saved = !String.IsNullOrEmpty(guide) && (guide.StartsWith("Saved and verified", StringComparison.Ordinal) ||
                guide.StartsWith("Nothing changed in TAT ", StringComparison.Ordinal));
            if (!busy && snapshot != null && (String.IsNullOrEmpty(guide) ||
                (saved && String.IsNullOrEmpty(plan.Block) && !plan.CanApply)))
                intro.Children.Add(ComparisonBanner(plan, saved ? guide : null));
            else if (!String.IsNullOrEmpty(guide))
            {
                intro.Children.Add(new Border
                {
                    Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(11, 7, 11, 7),
                    Background = saved ? SoftGreen : SoftGold, CornerRadius = new CornerRadius(5),
                    Child = Label(guide, 13, saved ? Green : Gold, true)
                });
                if (saved && plan.CanApply) intro.Children.Add(ComparisonBanner(plan, null));
            }
            else
            {
                var description = Label(descriptions[view], 13, Slate);
                description.Margin = new Thickness(0, 3, 0, 0);
                intro.Children.Add(description);
            }

            FrameworkElement content;
            switch (view)
            {
                case 1: content = BuildCalendar(plan); break;
                case 2: content = BuildRules(); break;
                default: content = BuildUpcoming(plan); break;
            }
            content.IsEnabled = !busy;
            body.Children.Add(content);
            var activeScroll = viewScroll;
            Window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                if (activeScroll != viewScroll) return;
                if (activeScroll != null && offset > 0) activeScroll.ScrollToVerticalOffset(offset);
                if (focusName != null && Window.FindName(focusName) is FrameworkElement)
                    ((FrameworkElement)Window.FindName(focusName)).Focus();
            }));
        }

        void SetInstanceButton(string name, bool selected, Brush tint, Brush text)
        {
            var button = Control<Button>(name);
            button.IsEnabled = !busy;
            button.Background = selected ? tint : Brushes.White;
            button.Foreground = selected ? text : Slate;
            button.BorderBrush = selected ? text : LineBrush;
            AutomationProperties.SetHelpText(button, selected ? "Selected TAT instance" : "Switch to " + button.Content);
        }
    }
}
