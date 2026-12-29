// Recortar Vídeo - C# 5 / WPF (compila com o csc.exe que já vem no Windows)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RecortarVideo
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            var app = new Application();
            app.Run(new MainWindow(args.Length > 0 ? args[0] : null));
        }
    }

    // ---------------------------------------------------------------- linha do tempo
    public class Timeline : FrameworkElement
    {
        const double Pad = 14;
        public double Duration, Start, End, Position;
        public readonly List<ImageSource> Thumbs = new List<ImageSource>();
        public int ThumbSlots = 12;
        public event Action<double> Seek;
        public event Action RangeChanged;
        int drag; // 0 nada, 1 início, 2 fim, 3 cursor

        static readonly Brush Back = Frozen("#22252B");
        static readonly Brush Accent = Frozen("#FFC83D");
        static readonly Brush Shade = Frozen("#B0101114");
        static readonly Brush Grip = Frozen("#3A2E08");

        static Brush Frozen(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        double W { get { return Math.Max(1, ActualWidth - 2 * Pad); } }
        double X(double t) { return Pad + (Duration > 0 ? t / Duration : 0) * W; }
        double T(double x) { return Math.Max(0, Math.Min(Duration, (x - Pad) / W * Duration)); }

        protected override void OnRender(DrawingContext dc)
        {
            double h = ActualHeight;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, h));
            var strip = new Rect(Pad, 4, W, Math.Max(1, h - 8));
            dc.DrawRoundedRectangle(Back, null, strip, 4, 4);

            dc.PushClip(new RectangleGeometry(strip));
            double slot = W / ThumbSlots;
            for (int i = 0; i < Thumbs.Count; i++)
            {
                var img = Thumbs[i];
                if (img == null) continue;
                var cell = new Rect(Pad + i * slot, strip.Y, slot + 1, strip.Height);
                double scale = Math.Max(cell.Width / img.Width, cell.Height / img.Height);
                var r = new Rect(cell.X + (cell.Width - img.Width * scale) / 2,
                                 cell.Y + (cell.Height - img.Height * scale) / 2,
                                 img.Width * scale, img.Height * scale);
                dc.PushClip(new RectangleGeometry(cell));
                dc.DrawImage(img, r);
                dc.Pop();
            }
            dc.Pop();

            if (Duration <= 0) return;
            double a = X(Start), b = X(End);
            dc.DrawRectangle(Shade, null, new Rect(Pad, strip.Y, Math.Max(0, a - Pad), strip.Height));
            dc.DrawRectangle(Shade, null, new Rect(b, strip.Y, Math.Max(0, Pad + W - b), strip.Height));
            dc.DrawRectangle(null, new Pen(Accent, 3), new Rect(a, strip.Y, Math.Max(0, b - a), strip.Height));
            dc.DrawRoundedRectangle(Accent, null, new Rect(a - 12, 2, 12, h - 4), 4, 4);
            dc.DrawRoundedRectangle(Accent, null, new Rect(b, 2, 12, h - 4), 4, 4);
            dc.DrawRectangle(Grip, null, new Rect(a - 7, h / 2 - 9, 2, 18));
            dc.DrawRectangle(Grip, null, new Rect(b + 5, h / 2 - 9, 2, 18));
            dc.DrawRectangle(Brushes.White, null, new Rect(X(Position) - 1, 0, 2, h));
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (Duration <= 0 || !IsEnabled) return;
            double x = e.GetPosition(this).X;
            if (x >= X(Start) - 16 && x <= X(Start) + 4) drag = 1;
            else if (x >= X(End) - 4 && x <= X(End) + 16) drag = 2;
            else drag = 3;
            CaptureMouse();
            Apply(x);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            double x = e.GetPosition(this).X;
            if (drag != 0) { Apply(x); return; }
            bool edge = Math.Abs(x - (X(Start) - 6)) < 10 || Math.Abs(x - (X(End) + 6)) < 10;
            Cursor = edge ? Cursors.SizeWE : Cursors.Hand;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            drag = 0;
            ReleaseMouseCapture();
        }

        protected override void OnLostMouseCapture(MouseEventArgs e) { drag = 0; }

        void Apply(double x)
        {
            double t = T(x);
            double min = Math.Min(0.1, Duration);
            if (drag == 1) { Start = Math.Max(0, Math.Min(t, End - min)); t = Start; }
            else if (drag == 2) { End = Math.Min(Duration, Math.Max(t, Start + min)); t = End; }
            Position = t;
            if (drag != 3 && RangeChanged != null) RangeChanged();
            if (Seek != null) Seek(t);
            InvalidateVisual();
        }
    }

    // ---------------------------------------------------------------- janela
    public class MainWindow : Window
    {
        const string Xaml = @"
<Grid xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
      xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Margin='16'>
  <Grid.Resources>
    <Style x:Key='flat' TargetType='ButtonBase'>
      <Setter Property='Foreground' Value='#F2F3F5'/>
      <Setter Property='Background' Value='#2C3038'/>
      <Setter Property='FontSize' Value='14'/>
      <Setter Property='Padding' Value='18,9'/>
      <Setter Property='Margin' Value='8,0,0,0'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Focusable' Value='False'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='ButtonBase'>
            <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='8' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.85'/></Trigger>
              <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.7'/></Trigger>
              <Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.4'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType='Button' BasedOn='{StaticResource flat}'/>
    <Style TargetType='RadioButton'>
      <Setter Property='Foreground' Value='#C9CDD4'/>
      <Setter Property='Margin' Value='0,0,6,0'/>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Focusable' Value='False'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='RadioButton'>
            <Border x:Name='b' Background='#2C3038' CornerRadius='8' Padding='12,6'><ContentPresenter/></Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='b' Property='Background' Value='#FFC83D'/>
                <Setter Property='Foreground' Value='#1B1B1B'/>
              </Trigger>
              <Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.4'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType='RepeatButton' BasedOn='{StaticResource flat}'/>
  </Grid.Resources>
  <Grid.RowDefinitions>
    <RowDefinition Height='*'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/>
    <RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/>
  </Grid.RowDefinitions>
  <Border Background='Black' CornerRadius='8' ClipToBounds='True'>
    <Grid>
      <MediaElement x:Name='player' LoadedBehavior='Manual' UnloadedBehavior='Manual' ScrubbingEnabled='True' Stretch='Uniform'/>
      <TextBlock x:Name='noPreview' Foreground='#9AA0AA' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Collapsed'
                 Text='Sem prévia para este formato. Use as miniaturas para recortar.'/>
    </Grid>
  </Border>
  <Border x:Name='timelineHost' Grid.Row='1' Height='64' Margin='-14,14,-14,6'/>
  <TextBlock x:Name='times' Grid.Row='2' Foreground='#C9CDD4' FontSize='13' HorizontalAlignment='Center'/>
  <ProgressBar x:Name='progress' Grid.Row='3' Height='4' Margin='0,10,0,0' Maximum='1' Foreground='#FFC83D' Background='#2C3038' BorderThickness='0' Visibility='Hidden'/>
  <DockPanel Grid.Row='4' Margin='0,10,0,0' LastChildFill='False'>
    <Button x:Name='mute' DockPanel.Dock='Left' Margin='0' Width='110' Padding='0,6' Content='🔊  Som' ToolTip='Liga/desliga o som da prévia (M)'/>
    <CheckBox x:Name='precise' DockPanel.Dock='Right' Foreground='#C9CDD4' VerticalAlignment='Center' Margin='16,0,0,0' Focusable='False' Content='Corte preciso'
              ToolTip='Desligado: instantâneo e sem perda, mas o início pode voltar alguns segundos (quadro-chave). Ligado: exato no quadro, porém recodifica e demora mais.'/>
    <CheckBox x:Name='noAudio' DockPanel.Dock='Right' Foreground='#C9CDD4' VerticalAlignment='Center' Focusable='False' Content='Salvar sem áudio'
              ToolTip='O vídeo salvo ou sobrescrito fica sem som.'/>
  </DockPanel>
  <DockPanel Grid.Row='5' Margin='0,10,0,0' LastChildFill='True'>
    <TextBlock DockPanel.Dock='Left' Text='Upscale por IA' Foreground='#C9CDD4' VerticalAlignment='Center' Margin='0,0,10,0'/>
    <StackPanel x:Name='upPanel' DockPanel.Dock='Left' Orientation='Horizontal' ToolTipService.ShowOnDisabled='True'>
      <RadioButton x:Name='upOff' Content='Desligado' IsChecked='True' ToolTip='Salva só o recorte'/>
      <RadioButton x:Name='up2' Content='2× rápido' ToolTip='Melhor para animação, tela e jogos'/>
      <RadioButton x:Name='up4' Content='4× rápido' ToolTip='Para vídeos bem pequenos (até 720p)'/>
      <RadioButton x:Name='up2hq' Content='2× detalhado' ToolTip='Melhor para filmagem real. Bem mais lento.'/>
    </StackPanel>
    <TextBlock x:Name='upInfo' Foreground='#9AA0AA' VerticalAlignment='Center' Margin='12,0,0,0' TextTrimming='CharacterEllipsis'/>
  </DockPanel>
  <DockPanel Grid.Row='6' Margin='0,10,0,0' LastChildFill='True'>
    <Button x:Name='play' DockPanel.Dock='Left' Margin='0' Width='110' Content='▶  Tocar' ToolTip='Espaço'/>
    <RepeatButton x:Name='prevFrame' DockPanel.Dock='Left' Padding='12,9' Delay='350' Interval='90' Content='◀ Quadro' ToolTip='Voltar 1 quadro (tecla , ou Ctrl+←). Segure para repetir.'/>
    <RepeatButton x:Name='nextFrame' DockPanel.Dock='Left' Padding='12,9' Delay='350' Interval='90' Content='Quadro ▶' ToolTip='Avançar 1 quadro (tecla . ou Ctrl+→). Segure para repetir.'/>
    <Button x:Name='overwrite' DockPanel.Dock='Right' Content='Sobrescrever' ToolTip='Ctrl+Shift+S (o original vai para a Lixeira)'/>
    <Button x:Name='save' DockPanel.Dock='Right' Content='Salvar cópia' Background='#FFC83D' Foreground='#1B1B1B' FontWeight='SemiBold' ToolTip='Ctrl+S'/>
    <TextBlock x:Name='status' Foreground='#9AA0AA' VerticalAlignment='Center' Margin='14,0' TextTrimming='CharacterEllipsis'/>
  </DockPanel>
</Grid>";

        readonly string input;
        string ffmpeg, ffprobe, tempOutput;
        readonly MediaElement player;
        readonly Timeline timeline = new Timeline();
        readonly TextBlock times, status, noPreview;
        readonly ProgressBar progress;
        readonly Button play, save, overwrite, mute;
        readonly CheckBox precise, noAudio;
        readonly RepeatButton prevFrame, nextFrame;
        double fps = 30;
        readonly StackPanel upPanel;
        readonly RadioButton upOff, up2, up4, up2hq;
        readonly TextBlock upInfo;
        string upTool, rate = "30", colorSpace = "", colorTransfer = "";
        int videoWidth, videoHeight;
        Upscaler upscaler;

        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);
        readonly DispatcherTimer timer = new DispatcherTimer();
        bool playing, busy, closed, previewReady;
        int stage;               // 0 original, 1 cópia MP4 rápida, 2 cópia convertida, 3 sem prévia
        string videoCodec = "", pixelFormat = "", previewPath, proxyFile;
        Process proxyJob;
        double pendingSeek = -1;
        Process job;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public MainWindow(string path)
        {
            input = path == null ? null : Path.GetFullPath(path);
            Title = input == null ? "Recortar vídeo" : "Recortar — " + Path.GetFileName(input);
            Width = 960; Height = 700; MinWidth = 800; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0x17, 0x19, 0x1D));
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;

            var root = (Grid)XamlReader.Parse(Xaml);
            Content = root;
            player = (MediaElement)root.FindName("player");
            times = (TextBlock)root.FindName("times");
            status = (TextBlock)root.FindName("status");
            noPreview = (TextBlock)root.FindName("noPreview");
            progress = (ProgressBar)root.FindName("progress");
            play = (Button)root.FindName("play");
            save = (Button)root.FindName("save");
            overwrite = (Button)root.FindName("overwrite");
            precise = (CheckBox)root.FindName("precise");
            mute = (Button)root.FindName("mute");
            noAudio = (CheckBox)root.FindName("noAudio");
            upPanel = (StackPanel)root.FindName("upPanel");
            upOff = (RadioButton)root.FindName("upOff");
            up2 = (RadioButton)root.FindName("up2");
            up4 = (RadioButton)root.FindName("up4");
            up2hq = (RadioButton)root.FindName("up2hq");
            upInfo = (TextBlock)root.FindName("upInfo");
            foreach (var r in new[] { upOff, up2, up4, up2hq }) r.Checked += delegate { UpdateTimes(); };
            ((Border)root.FindName("timelineHost")).Child = timeline;

            prevFrame = (RepeatButton)root.FindName("prevFrame");
            nextFrame = (RepeatButton)root.FindName("nextFrame");
            prevFrame.Click += delegate { Step(-1); };
            nextFrame.Click += delegate { Step(1); };
            play.Click += delegate { Toggle(); };
            mute.Click += delegate { ToggleMute(); };
            save.Click += delegate { Export(false); };
            overwrite.Click += delegate { Export(true); };
            timeline.Seek += delegate(double t) { Pause(); pendingSeek = t; UpdateTimes(); };
            timeline.RangeChanged += UpdateTimes;
            player.MediaFailed += delegate { NextPreview(); };
            player.MediaOpened += delegate
            {
                if (player.NaturalVideoWidth <= 0) { NextPreview(); return; } // abriu sem imagem (falta codec)
                previewReady = true;
                noPreview.Visibility = Visibility.Collapsed;
                play.IsEnabled = !busy;
                pendingSeek = timeline.Position;
            };
            player.MediaEnded += delegate { Pause(); };
            PreviewKeyDown += OnKey;

            timer.Interval = TimeSpan.FromMilliseconds(40);
            timer.Tick += delegate { Tick(); };

            SourceInitialized += delegate
            {
                try
                {
                    int dark = 1;
                    var h = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                    DwmSetWindowAttribute(h, 20, ref dark, 4); // barra de título escura
                }
                catch (Exception) { }
            };
            Loaded += delegate { Open(); };
            Closed += delegate { Cleanup(); };
            SetEnabled(false);
        }

        // ---------------- abrir
        void Open()
        {
            if (input == null || !File.Exists(input)) { status.Text = "Abra pelo botão direito em um vídeo."; return; }
            ffmpeg = FindTool("ffmpeg.exe");
            ffprobe = FindTool("ffprobe.exe");
            upTool = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "upscale", "realesrgan-ncnn-vulkan.exe");
            if (ffmpeg == null || ffprobe == null) { status.Text = "FFmpeg não encontrado. Rode o instalar.bat de novo."; return; }

            status.Text = "Abrindo…";

            Background_(delegate
            {
                string text = Capture(ffprobe, "-v error -show_entries format=duration -of default=nw=1:nk=1 " + Quote(input)).Trim();
                double d;
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out d) || d <= 0)
                {
                    Ui(delegate { status.Text = "Não consegui ler este vídeo."; });
                    return;
                }
                string info = Capture(ffprobe, "-v error -select_streams V:0 -show_entries stream=codec_name,pix_fmt,avg_frame_rate,width,height,color_space,color_transfer:stream_side_data=rotation -of default=nw=1 " + Quote(input));
                foreach (string line in info.Split('\n'))
                {
                    if (line.StartsWith("codec_name=")) videoCodec = line.Substring(11).Trim();
                    if (line.StartsWith("pix_fmt=")) pixelFormat = line.Substring(8).Trim();
                    if (line.StartsWith("avg_frame_rate=")) 
                    {
                        string r = line.Substring(15).Trim();
                        fps = ParseRate(r);
                        rate = Math.Abs(ParseRate(r) - 30) < 1e-9 ? "30" : r;
                    }
                    int size;
                    if (line.StartsWith("width=") && int.TryParse(line.Substring(6), out size)) videoWidth = size;
                    if (line.StartsWith("height=") && int.TryParse(line.Substring(7), out size)) videoHeight = size;
                    if (line.StartsWith("color_space=")) colorSpace = line.Substring(12).Trim();
                    if (line.StartsWith("color_transfer=")) colorTransfer = line.Substring(15).Trim();
                    if (line.StartsWith("rotation=") && int.TryParse(line.Substring(9), out size) && Math.Abs(size) % 180 == 90)
                    {
                        int w = videoWidth; videoWidth = videoHeight; videoHeight = w; // vídeo de celular em pé
                    }
                }
                Ui(delegate
                {
                    timeline.Duration = d; timeline.Start = 0; timeline.End = d;
                    for (int i = 0; i < timeline.ThumbSlots; i++) timeline.Thumbs.Add(null);
                    status.Text = "";
                    SetEnabled(true);
                    UpdateTimes();
                    timer.Start();
                    StartPreview();
                });
                LoadThumbs(d);
            });
        }

        void LoadThumbs(double duration)
        {
            int n = timeline.ThumbSlots;
            for (int i = 0; i < n && !closed && !busy; i++)
            {
                var psi = Info(ffmpeg, "-v error -nostdin -ss " + Num(duration * (i + 0.5) / n) + " -i " + Quote(input) +
                               " -frames:v 1 -vf scale=-2:96 -f image2pipe -c:v mjpeg pipe:1");
                psi.RedirectStandardError = false;
                try
                {
                    var ms = new MemoryStream();
                    using (var p = Process.Start(psi))
                    {
                        p.StandardOutput.BaseStream.CopyTo(ms);
                        p.WaitForExit();
                    }
                    if (ms.Length == 0) continue;
                    ms.Position = 0;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();
                    int index = i;
                    Ui(delegate { timeline.Thumbs[index] = bmp; timeline.InvalidateVisual(); });
                }
                catch (Exception) { }
            }
        }

        // ---------------- prévia
        void StartPreview()
        {
            string ext = Path.GetExtension(input).ToLowerInvariant();
            if (ext == ".mp4" || ext == ".m4v" || ext == ".mov" || ext == ".wmv") Show(input);
            else NextPreview(); // MKV e outros: já prepara uma cópia compatível
        }

        void Show(string path)
        {
            previewPath = path;
            player.Source = new Uri(path);
            player.Play(); player.Pause(); // carrega o primeiro quadro
        }

        void NextPreview()
        {
            if (busy || closed || stage >= 3) return;
            Pause();
            previewReady = false;
            previewPath = null;
            play.IsEnabled = false;
            player.Close();
            player.Source = null;
            stage++;
            if (stage == 1 && !(videoCodec == "h264" && pixelFormat == "yuv420p")) stage = 2;
            noPreview.Visibility = Visibility.Visible;
            if (stage >= 3) { noPreview.Text = "Sem prévia para este vídeo. Use as miniaturas para recortar."; return; }

            noPreview.Text = "Preparando prévia…";
            if (proxyFile != null) TryDelete(proxyFile);
            string file = Path.Combine(Path.GetTempPath(), "recorte-previa-" + Guid.NewGuid().ToString("N") + ".mp4");
            proxyFile = file;
            string video = stage == 1
                ? " -c:v copy"
                : " -vf \"scale=-2:'trunc(min(480,ih)/2)*2'\" -c:v libx264 -preset ultrafast -crf 28 -pix_fmt yuv420p -g 15";
            string args = "-hide_banner -v error -nostdin -y -progress pipe:1 -nostats -i " + Quote(input) +
                          " -map 0:V:0 -map 0:a:0?" + video + " -c:a aac -ac 2 -b:a 128k -movflags +faststart " + Quote(file);
            double length = timeline.Duration;

            Background_(delegate
            {
                string error = Run(args, length,
                    delegate(double v) { if (proxyFile == file) noPreview.Text = "Preparando prévia… " + (int)(v * 100) + "%"; },
                    delegate(Process p) { proxyJob = p; });
                if (closed) return;
                Ui(delegate
                {
                    if (busy || proxyFile != file) return;
                    if (error == null) Show(file); else NextPreview();
                });
            });
        }

        // ---------------- reprodução
        void Toggle()
        {
            if (busy || timeline.Duration <= 0 || !play.IsEnabled) return;
            if (playing) { Pause(); return; }
            double t = timeline.Position;
            if (t < timeline.Start || t >= timeline.End - 0.05) t = timeline.Start;
            pendingSeek = -1;
            player.Position = TimeSpan.FromSeconds(t);
            player.Play();
            playing = true;
            play.Content = "❚❚  Pausar";
        }

        void Pause()
        {
            if (!playing) return;
            player.Pause();
            playing = false;
            play.Content = "▶  Tocar";
        }

        void Tick()
        {
            if (pendingSeek >= 0) // limita a taxa de busca ao arrastar
            {
                // mira no meio do quadro, para nunca cair no vizinho
                double middle = Math.Min((FrameAt(pendingSeek) + 0.5) / fps, Math.Max(0, timeline.Duration - 0.5 / fps));
                player.Position = TimeSpan.FromSeconds(middle);
                pendingSeek = -1;
                return;
            }
            if (!playing) return;
            timeline.Position = player.Position.TotalSeconds;
            if (timeline.Position >= timeline.End) { Pause(); timeline.Position = timeline.End; }
            timeline.InvalidateVisual();
            UpdateTimes();
        }

        UpscaleMode SelectedUpscale()
        {
            if (up2.IsChecked == true) return new UpscaleMode("realesr-animevideov3", 2, 2);
            if (up4.IsChecked == true) return new UpscaleMode("realesr-animevideov3", 4, 4);
            if (up2hq.IsChecked == true) return new UpscaleMode("realesrgan-x4plus", 4, 2);
            return null;
        }

        // motivo pelo qual a IA não pode ser usada, ou null
        string UpscaleBlocked()
        {
            if (!File.Exists(upTool)) return "Para ativar, rode instalar-upscale.bat";
            if (colorTransfer == "smpte2084" || colorTransfer == "arib-std-b67") return "Indisponível para vídeo HDR";
            if (videoWidth <= 0 || videoHeight <= 0) return "Indisponível para este vídeo";
            return null;
        }

        // trecho em limites exatos de quadro
        void ExactRange(out double start, out double length)
        {
            // folga de uma fração de quadro: o primeiro e o último quadro saem exatamente os escolhidos
            double end = timeline.End >= timeline.Duration ? timeline.Duration : (Math.Round(timeline.End * fps) - 0.6) / fps;
            start = Math.Max(0, (FrameAt(timeline.Start) - 0.25) / fps);
            length = Math.Max(0.5 / fps, end - start);
        }

        static double ParseRate(string text) // ex.: 30000/1001
        {
            var parts = text.Split('/');
            double a, b = 1;
            if (!double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out a)) return 30;
            if (parts.Length > 1 && !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out b)) return 30;
            double r = b > 0 ? a / b : 0;
            return r >= 1 && r <= 1000 ? r : 30;
        }

        // número do quadro visível no instante t (a folga cobre arredondamento de milissegundos)
        long FrameAt(double t) { return (long)Math.Floor(t * fps + 0.05); }

        void Step(int direction)
        {
            if (busy || timeline.Duration <= 0) return;
            long last = Math.Max(0, (long)Math.Ceiling(timeline.Duration * fps - 0.05) - 1);
            long n = Math.Max(0, Math.Min(last, FrameAt(timeline.Position) + direction));
            Move(n / fps);
            if (precise.IsChecked != true) status.Text = "Para cortar no quadro exato, ligue Corte preciso.";
        }

        void ToggleMute()
        {
            player.IsMuted = !player.IsMuted;
            mute.Content = player.IsMuted ? "🔇  Mudo" : "🔊  Som";
        }

        void Move(double t)
        {
            Pause();
            timeline.Position = Math.Max(0, Math.Min(timeline.Duration, t));
            pendingSeek = timeline.Position;
            timeline.InvalidateVisual();
            UpdateTimes();
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { Close(); return; }
            if (busy || timeline.Duration <= 0) return;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            if (e.Key == Key.Space) Toggle();
            else if (e.Key == Key.OemComma || (e.Key == Key.Left && ctrl)) Step(-1);
            else if (e.Key == Key.OemPeriod || (e.Key == Key.Right && ctrl)) Step(1);
            else if (e.Key == Key.M) ToggleMute();
            else if (e.Key == Key.S && ctrl) Export(shift);
            else if (e.Key == Key.Left) Move(timeline.Position - (shift ? 5 : 1));
            else if (e.Key == Key.Right) Move(timeline.Position + (shift ? 5 : 1));
            else if (e.Key == Key.I && timeline.Position < timeline.End) { timeline.Start = timeline.Position; timeline.InvalidateVisual(); UpdateTimes(); }
            else if (e.Key == Key.O && timeline.Position > timeline.Start) { timeline.End = Math.Min(timeline.Duration, (FrameAt(timeline.Position) + 1) / fps); // inclui o quadro visível
                timeline.InvalidateVisual(); UpdateTimes(); }
            else return;
            e.Handled = true;
        }

        void UpdateTimes()
        {
            string blocked = timeline.Duration > 0 ? UpscaleBlocked() : "";
            upPanel.IsEnabled = !busy && blocked == null;
            var mode = SelectedUpscale();
            if (blocked != null) upInfo.Text = blocked;
            else if (mode == null) upInfo.Text = "";
            else upInfo.Text = videoWidth + "×" + videoHeight + " → " + videoWidth * mode.Scale + "×" + videoHeight * mode.Scale +
                               " · " + Math.Round((timeline.End - timeline.Start) * fps) + " quadros";
            times.Text = "Início " + Clock(timeline.Start) + "     Fim " + Clock(timeline.End) +
                         "     Duração " + Clock(timeline.End - timeline.Start) + "     (atual " + Clock(timeline.Position) + " · quadro " + (FrameAt(timeline.Position) + 1) + ")";
        }

        static string Clock(double s)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, s));
            return (t.TotalHours >= 1 ? ((int)t.TotalHours) + ":" : "") + t.ToString(@"mm\:ss\.ff");
        }

        // ---------------- exportar
        void Export(bool replace)
        {
            if (busy || timeline.Duration <= 0) return;
            var mode = UpscaleBlocked() == null ? SelectedUpscale() : null;
            if (mode != null && Math.Max(videoWidth, videoHeight) * mode.Scale > 8192)
            {
                status.Text = "Resultado grande demais (máximo 8192 px). Use 2× ou desligue o upscale.";
                return;
            }
            Pause();
            busy = true;
            SetEnabled(false);
            Kill(proxyJob); // libera o original caso a prévia ainda esteja sendo gerada
            progress.Value = 0;
            progress.Visibility = Visibility.Visible;
            status.Text = "Salvando…";

            string dir = Path.GetDirectoryName(input);
            string name = Path.GetFileNameWithoutExtension(input);
            string ext = Path.GetExtension(input);
            string temp = Path.Combine(dir, "~recorte-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ext);
            string copy = Path.Combine(dir, name + " (recorte)" + ext);
            for (int i = 2; File.Exists(copy); i++) copy = Path.Combine(dir, name + " (recorte " + i + ")" + ext);
            tempOutput = temp;

            double start = timeline.Start, length = timeline.End - timeline.Start;
            if (precise.IsChecked == true || mode != null) ExactRange(out start, out length);
            bool silent = noAudio.IsChecked == true;
            string args = BuildArgs(input, temp, start, length, precise.IsChecked == true, silent);

            Background_(delegate
            {
                string error = mode != null ? RunUpscale(mode, temp, start, length, silent) : Run(args, length,
                    delegate(double v) { progress.Value = v; },
                    delegate(Process p) { job = p; });
                if (closed) return;
                Ui(delegate
                {
                    if (error == null && (!File.Exists(temp) || new FileInfo(temp).Length == 0)) error = "arquivo vazio";
                    if (error != null) { TryDelete(temp); Fail("Falhou: " + error); return; }
                    if (replace) ReplaceOriginal(temp);
                    else
                    {
                        try { File.Move(temp, copy); tempOutput = null; Done("✓ Salvo: " + Path.GetFileName(copy)); }
                        catch (Exception ex) { Fail("Falhou: " + ex.Message); }
                    }
                });
            });
        }

        // roda fora da thread da interface
        string RunUpscale(UpscaleMode mode, string temp, double start, double length, bool silent)
        {
            SetThreadExecutionState(0x80000001); // não deixa o PC dormir no meio
            int total = Math.Max(1, (int)Math.Round(length * fps));
            var clock = Stopwatch.StartNew();
            var u = new Upscaler();
            u.FFmpeg = ffmpeg; u.Tool = upTool; u.Source = input; u.Target = temp;
            u.Rate = rate; u.Start = start; u.Length = length; u.TotalFrames = total; u.Height = videoHeight;
            u.Silent = silent; u.Mode = mode;
            u.UntaggedColor = colorSpace.Length == 0 || colorSpace == "unknown";
            u.Progress = delegate(int n)
            {
                double left = n > 0 ? clock.Elapsed.TotalSeconds / n * (total - n) : -1;
                string text = "IA: quadro " + n + " de " + total + (left >= 0 ? " · faltam " + Clock(left).Split('.')[0] : "") + " · Esc cancela";
                Ui(delegate { if (busy) { progress.Value = (double)n / total; status.Text = text; } });
            };
            upscaler = u;
            if (closed) return "cancelado";
            Ui(delegate { status.Text = "Preparando a IA… Esc cancela"; });
            string error = u.Run();
            upscaler = null;
            SetThreadExecutionState(0x80000000);
            return error;
        }

        void ReplaceOriginal(string temp)
        {
            tempOutput = null; // daqui em diante o temporário nunca é apagado
            timer.Stop();
            player.Stop();
            player.Close();    // libera o arquivo original
            player.Source = null;
            int tries = 0;
            var retry = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            retry.Tick += delegate
            {
                tries++;
                try
                {
                    // abre com acesso exclusivo para ter certeza de que ninguém está usando
                    using (File.Open(input, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                    Recycle(input);
                    File.Move(temp, input);
                    retry.Stop();
                    Done("✓ Sobrescrito");
                }
                catch (Exception ex)
                {
                    if (tries < 20) return;
                    retry.Stop();
                    Fail("Não sobrescrevi (" + ex.Message + "). Recorte em " + Path.GetFileName(temp));
                }
            };
            retry.Start();
        }

        public static string BuildArgs(string src, string dst, double start, double length, bool exact, bool silent)
        {
            string ext = Path.GetExtension(dst).ToLowerInvariant();
            var a = new StringBuilder("-hide_banner -v error -nostdin -y -progress pipe:1 -nostats");
            a.Append(" -ss " + Num(start) + " -i " + Quote(src) + " -t " + Num(length));
            a.Append(" -map 0:V? " + (silent ? "-an" : "-map 0:a?") + " -map 0:s? -map_metadata 0");
            if (!exact) a.Append(" -c copy -avoid_negative_ts make_zero");
            else
            {
                if (ext == ".webm") a.Append(" -c:v libvpx-vp9 -crf 30 -b:v 0 -deadline realtime -cpu-used 4 -c:a libopus");
                else if (ext == ".wmv") a.Append(" -c:v wmv2 -q:v 3 -c:a wmav2 -b:a 192k");
                else a.Append(" -c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p -c:a aac -b:a 192k");
                a.Append(" -c:s copy");
            }
            if (ext == ".mp4" || ext == ".mov" || ext == ".m4v") a.Append(" -movflags +faststart");
            a.Append(" " + Quote(dst));
            return a.ToString();
        }

        // retorna null se deu certo, ou a mensagem de erro
        string Run(string args, double length, Action<double> report, Action<Process> track)
        {
            var errors = new StringBuilder();
            try
            {
                using (var p = new Process())
                {
                    p.StartInfo = Info(ffmpeg, args);
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) errors.AppendLine(e.Data); };
                    p.Start();
                    track(p);
                    p.BeginErrorReadLine();
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        long us;
                        if (line.StartsWith("out_time_us=") && long.TryParse(line.Substring(12), out us))
                        {
                            double v = Math.Max(0, Math.Min(1, us / 1e6 / length));
                            Ui(delegate { report(v); });
                        }
                    }
                    p.WaitForExit();
                    track(null);
                    if (p.ExitCode == 0) return null;
                    var lines = errors.ToString().Trim().Split('\n');
                    return lines[lines.Length - 1].Trim();
                }
            }
            catch (Exception ex) { track(null); return ex.Message; }
        }

        void Done(string message)
        {
            progress.Value = 1;
            status.Text = message;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            t.Tick += delegate { t.Stop(); busy = false; Close(); };
            t.Start();
        }

        void Fail(string message)
        {
            busy = false;
            progress.Visibility = Visibility.Hidden;
            status.Text = message;
            status.ToolTip = message;
            timer.Start();
            SetEnabled(true);
            if (player.Source == null)
            {
                if (previewPath != null && File.Exists(previewPath)) Show(previewPath);
                else { stage = 0; StartPreview(); }
            }
        }

        void SetEnabled(bool on)
        {
            save.IsEnabled = overwrite.IsEnabled = play.IsEnabled = precise.IsEnabled = noAudio.IsEnabled = mute.IsEnabled = prevFrame.IsEnabled = nextFrame.IsEnabled = timeline.IsEnabled = on;
            if (!previewReady) play.IsEnabled = false;
            UpdateTimes();
        }

        void Cleanup()
        {
            closed = true;
            timer.Stop();
            Kill(job);
            var u = upscaler;
            if (u != null) u.Cancel();
            Kill(proxyJob);
            player.Close();
            if (proxyFile != null) TryDelete(proxyFile);
            if (tempOutput != null) TryDelete(tempOutput);
        }

        // ---------------- utilidades
        static void Kill(Process p)
        {
            if (p != null) { try { p.Kill(); p.WaitForExit(2000); } catch (Exception) { } }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

        // Manda para a Lixeira sem nenhuma janela. Sem Lixeira (rede, pendrive), apaga direto.
        static void Recycle(string path)
        {
            var op = new SHFILEOPSTRUCT();
            op.wFunc = 3; // FO_DELETE
            op.pFrom = path + "\0\0";
            op.fFlags = 0x40 | 0x10 | 0x4 | 0x400; // ALLOWUNDO, NOCONFIRMATION, SILENT, NOERRORUI
            int code = SHFileOperation(ref op);
            if (code != 0 || File.Exists(path)) throw new IOException("erro " + code + " ao substituir");
        }

        static string FindTool(string exe)
        {
            string here = AppDomain.CurrentDomain.BaseDirectory;
            var dirs = new List<string>();
            dirs.Add(here);
            string cfg = Path.Combine(here, "ffmpeg.txt");
            if (File.Exists(cfg)) dirs.Add(File.ReadAllText(cfg, Encoding.UTF8).Trim());
            dirs.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
            foreach (var d in dirs)
            {
                try
                {
                    if (d.Length == 0) continue;
                    string full = Path.Combine(d, exe);
                    if (File.Exists(full)) return full;
                }
                catch (ArgumentException) { }
            }
            return null;
        }

        static ProcessStartInfo Info(string exe, string args)
        {
            var psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            return psi;
        }

        static string Capture(string exe, string args)
        {
            try
            {
                var psi = Info(exe, args);
                psi.RedirectStandardError = false;
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    return o;
                }
            }
            catch (Exception) { return ""; }
        }

        static void Background_(ThreadStart work)
        {
            var t = new Thread(work);
            t.IsBackground = true;
            t.Start();
        }

        void Ui(Action a) { Dispatcher.BeginInvoke(a); }
        static string Num(double d) { return d.ToString("0.###", CultureInfo.InvariantCulture); }
        static string Quote(string s) { return "\"" + s + "\""; }
        static void TryDelete(string f) { try { File.Delete(f); } catch (Exception) { } }
    }
}
