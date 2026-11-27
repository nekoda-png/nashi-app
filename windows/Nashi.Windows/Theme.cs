using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
namespace Nashi.Windows;

internal static class Theme
{
    internal static bool Dark{get;private set;}
    /// The winter look of the Claude usage widget: night-blue gradient, ice-blue accents and falling snow.
    internal static bool Snow{get;private set;}
    internal static event Action? Changed;
    internal static Brush Primary=>Snow?new LinearGradientBrush(Color.FromRgb(111,195,247),Color.FromRgb(221,244,255),0):new LinearGradientBrush(Color.FromRgb(227,184,89),Color.FromRgb(245,209,125),0);
    /// Window icon; the Snow appearance uses its own snowy variant and leaves the official icon untouched.
    internal static ImageSource AppIcon=>System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/"+(Snow?"NashiIconSnow":"NashiIcon")+".png"));
    internal static Brush Brush(string name)=>(Brush)Application.Current.FindResource(name);
    internal static void Apply(string appearance)
    {
        Snow=appearance=="snow";
        Dark=Snow||appearance=="dark"||(appearance=="system"&&Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is int value&&value==0);
        foreach(var (key,light,dark,snow) in new[]{("Paper","#F9F6ED","#111A14","#0A1B30"),("Ink","#243B2B","#E7EBE6","#F2FAFF"),("Surface","#FFFEF7","#1C281F","#143656"),("Inset","#F1EDE0","#151F18","#0F2944"),("Muted","#596650","#A9B5A8","#9CC3DE"),("Line","#DCDDD1","#344237","#2F5F86"),("Sage","#E0EBD2","#243928","#24608C"),("Sand","#F6E7BE","#3C3421","#2A4D6E"),("Gold","#E8BF59","#E8BF59","#8FD3FF")})
            Application.Current.Resources[key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(Snow?snow:Dark?dark:light));
        if(Snow)
        {
            var paper=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(0,1)};
            paper.GradientStops.Add(new(Color.FromRgb(10,27,48),0));paper.GradientStops.Add(new(Color.FromRgb(18,51,83),.6));paper.GradientStops.Add(new(Color.FromRgb(31,82,120),1));
            Application.Current.Resources["Paper"]=paper;
        }
        foreach(Window window in Application.Current.Windows)ApplyTitleBar(window);
        Changed?.Invoke();
    }
    internal static void Attach(Window window)
    {
        window.SetResourceReference(Window.BackgroundProperty,"Paper");window.SetResourceReference(Window.ForegroundProperty,"Ink");
        window.Loaded+=(_,_)=>{if(window.WindowStyle!=WindowStyle.None)DesktopGeometry.FitToWorkArea(window);L10n.Bind(window,Window.TitleProperty,window.Title);L10n.Attach(window);AddSnow(window);};
        window.SourceInitialized+=(_,_)=>ApplyTitleBar(window);
    }
    // Only the Home and Settings windows get snow; editors keep a calm preview.
    private static void AddSnow(Window window)
    {
        if(window is not (MainWindow or SettingsWindow)||window.Content is not UIElement old||old is SnowHost)return;
        window.Content=null;var host=new SnowHost();host.Children.Add(old);host.Children.Add(new SnowLayer(40));window.Content=host;
    }
    private sealed class SnowHost:Grid{}
    internal static void Entrance(UIElement element)
    {
        if(!WheelPresentation.Preferences.Animations||!SystemParameters.ClientAreaAnimation)return;
        element.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(180)));
        var offset=new TranslateTransform();element.RenderTransform=offset;
        offset.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,0,TimeSpan.FromMilliseconds(180)){DecelerationRatio=.8});
    }
    private static void ApplyTitleBar(Window window)
    {
        var handle=new WindowInteropHelper(window).Handle;if(handle==IntPtr.Zero)return;var dark=Dark?1:0;_ = DwmSetWindowAttribute(handle,20,ref dark,sizeof(int));
        // Windows 11 title bar colour (DWMWA_CAPTION_COLOR, COLORREF 0x00BBGGRR); -1 (DWMWA_COLOR_DEFAULT) restores it.
        var caption=Snow?0x00301B0A:-1;_ = DwmSetWindowAttribute(handle,35,ref caption,sizeof(int));
    }
    [DllImport("dwmapi.dll")]private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
}

/// Falling snow like the Claude usage widget: each flake runs two WPF animations (fall and sway), so nothing runs per frame in code.
/// It is shown only while the Snow appearance is active and never takes mouse or drag input.
internal sealed class SnowLayer:Canvas
{
    private readonly int count;
    internal SnowLayer(int count)
    {
        this.count=count;IsHitTestVisible=false;ClipToBounds=true;
        Loaded+=(_,_)=>{Theme.Changed+=Rebuild;Rebuild();};
        Unloaded+=(_,_)=>{Theme.Changed-=Rebuild;Children.Clear();};
        SizeChanged+=(_,_)=>Rebuild();
    }
    private void Rebuild()
    {
        Children.Clear();
        var w=ActualWidth;var h=ActualHeight;
        if(!Theme.Snow||!WheelPresentation.Preferences.Animations||!SystemParameters.ClientAreaAnimation||w<=0||h<=0)return;
        var random=new Random();var forever=RepeatBehavior.Forever;
        for(var i=0;i<count;i++)
        {
            var size=1.5+random.NextDouble()*3.0;
            var flake=new Ellipse{Width=size,Height=size,Fill=Brushes.White,Opacity=.30+random.NextDouble()*.55};Children.Add(flake);
            // A bigger flake looks closer, so it falls faster.
            var seconds=Math.Max(3,(13.0-size*1.8+random.NextDouble()*3.0)*Math.Max(1,h/300));
            var fall=new DoubleAnimation(-6,h+6,TimeSpan.FromSeconds(seconds)){RepeatBehavior=forever,BeginTime=TimeSpan.FromSeconds(-random.NextDouble()*seconds)};
            Timeline.SetDesiredFrameRate(fall,30);flake.BeginAnimation(TopProperty,fall);
            var x=random.NextDouble()*w;var drift=4.0+random.NextDouble()*8.0;var swaySeconds=2.5+random.NextDouble()*3.0;
            var sway=new DoubleAnimation(x-drift,x+drift,TimeSpan.FromSeconds(swaySeconds)){AutoReverse=true,RepeatBehavior=forever,BeginTime=TimeSpan.FromSeconds(-random.NextDouble()*swaySeconds),EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
            Timeline.SetDesiredFrameRate(sway,30);flake.BeginAnimation(LeftProperty,sway);
        }
    }
}
