// Upscale por IA (Real-ESRGAN ncnn/Vulkan) de um trecho do vídeo.
// Quadros em blocos pequenos: decodifica -> IA -> codifica, sem lotar o disco.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace RecortarVideo
{
    public class UpscaleMode
    {
        public readonly string Model; public readonly int ModelScale, Scale;
        public UpscaleMode(string model, int modelScale, int scale) { Model = model; ModelScale = modelScale; Scale = scale; }
    }

    public class Upscaler
    {
        const int Chunk = 48;
        public string FFmpeg, Tool, Source, Target;
        public string Rate;            // ex.: 30000/1001
        public double Start, Length;
        public int TotalFrames, Height;
        public bool Silent, UntaggedColor;
        public UpscaleMode Mode;
        public Action<int> Progress;   // quadros prontos

        readonly object gate = new object();
        readonly List<Process> running = new List<Process>();
        volatile bool cancelled;
        string work;

        // null = deu certo; senão, a mensagem de erro
        public string Run()
        {
            work = Path.Combine(Path.GetTempPath(), "recorte-ia-" + Guid.NewGuid().ToString("N"));
            string inDir = Path.Combine(work, "in"), outDir = Path.Combine(work, "out");
            var decErr = new StringBuilder();
            var encErr = new StringBuilder();
            Process dec = null, enc = null;
            try
            {
                Directory.CreateDirectory(inDir);
                Directory.CreateDirectory(outDir);
                dec = Launch(FFmpeg, DecodeArgs(), null, false, decErr);
                enc = Launch(FFmpeg, EncodeArgs(), null, true, encErr);
                Drain(enc.StandardOutput);
                Stream frames = new BufferedStream(dec.StandardOutput.BaseStream, 1 << 20);
                Stream sink = enc.StandardInput.BaseStream;

                int done = 0;
                while (!cancelled)
                {
                    int n = 0;
                    while (n < Chunk)
                    {
                        string file = Path.Combine(inDir, n.ToString("D4") + ".png");
                        bool got;
                        using (var f = File.Create(file)) got = CopyPng(frames, f);
                        if (!got) { File.Delete(file); break; }
                        n++;
                    }
                    if (n == 0) break;

                    string error = Enhance(inDir, outDir, n, done);
                    if (error != null) return error;
                    for (int i = 0; i < n; i++)
                    {
                        string file = Path.Combine(outDir, i.ToString("D4") + ".png");
                        using (var f = File.OpenRead(file)) f.CopyTo(sink);
                        File.Delete(file);
                        File.Delete(Path.Combine(inDir, i.ToString("D4") + ".png"));
                    }
                    done += n;
                    Report(done);
                    if (n < Chunk) break;
                }
                if (cancelled) return "cancelado";
                dec.WaitForExit();
                sink.Close();
                enc.WaitForExit();
                if (dec.ExitCode != 0) return Last(decErr, "falha ao ler o vídeo");
                if (enc.ExitCode != 0) return Last(encErr, "falha ao salvar o vídeo");
                return done == 0 ? "nenhum quadro no trecho" : null;
            }
            catch (Exception ex)
            {
                if (cancelled) return "cancelado";
                return Last(encErr, ex.Message);
            }
            finally
            {
                KillAll();
                DeleteWork();
            }
        }

        public void Cancel()
        {
            cancelled = true;
            KillAll();
            DeleteWork();
        }

        string Enhance(string inDir, string outDir, int count, int before)
        {
            var err = new StringBuilder();
            var p = Launch(Tool, "-i \"" + inDir + "\" -o \"" + outDir + "\" -n " + Mode.Model + " -s " + Mode.ModelScale + " -f png",
                           Path.GetDirectoryName(Tool), false, err);
            Drain(p.StandardOutput);
            while (!p.WaitForExit(400))
                Report(before + Math.Max(0, Directory.GetFiles(outDir, "*.png").Length - 1));
            p.WaitForExit();
            if (cancelled) return "cancelado";
            bool ok = p.ExitCode == 0;
            for (int i = 0; i < count && ok; i++)
            {
                var f = new FileInfo(Path.Combine(outDir, i.ToString("D4") + ".png"));
                ok = f.Exists && f.Length > 0;
            }
            lock (gate) running.Remove(p);
            return ok ? null : "a IA não rodou na placa de vídeo (" + Last(err, "código " + p.ExitCode) + ")";
        }

        string DecodeArgs()
        {
            // sem etiqueta de cor, vídeo HD é BT.709 (o padrão do ffmpeg seria BT.601)
            string matrix = UntaggedColor && Height >= 720 ? ":in_color_matrix=bt709" : "";
            return "-hide_banner -v error -nostdin -ss " + Num(Start) + " -i " + Q(Source) + " -t " + Num(Length) +
                   " -map 0:V:0 -vf \"scale=iw*sar:ih" + matrix + ",setsar=1,format=rgb24\" -fps_mode cfr -r " + Rate +
                   " -f image2pipe -c:v png -compression_level 1 pipe:1";
        }

        string EncodeArgs()
        {
            string ext = Path.GetExtension(Target).ToLowerInvariant();
            string shrink = Mode.Scale == Mode.ModelScale ? "" :
                "iw*" + Mode.Scale + "/" + Mode.ModelScale + ":ih*" + Mode.Scale + "/" + Mode.ModelScale + ":flags=lanczos:";
            var a = new StringBuilder("-hide_banner -v error -y -f image2pipe -framerate " + Rate + " -c:v png -i pipe:0");
            a.Append(" -ss " + Num(Start) + " -t " + Num(Length) + " -i " + Q(Source));
            a.Append(" -map 0:v " + (Silent ? "-an" : "-map 1:a?") + " -map 1:s? -map_metadata 1");
            a.Append(" -vf \"scale=" + shrink + "out_color_matrix=bt709:out_range=tv,format=yuv420p\"");
            a.Append(" -colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv");
            if (ext == ".webm") a.Append(" -c:v libvpx-vp9 -crf 24 -b:v 0 -deadline realtime -cpu-used 4 -row-mt 1 -c:a libopus");
            else if (ext == ".wmv") a.Append(" -c:v wmv2 -q:v 3 -c:a wmav2 -b:a 192k");
            else a.Append(" -c:v libx264 -preset veryfast -crf 18 -c:a aac -b:a 192k");
            a.Append(" -c:s copy");
            if (ext == ".mp4" || ext == ".mov" || ext == ".m4v") a.Append(" -movflags +faststart");
            a.Append(" " + Q(Target));
            return a.ToString();
        }

        // copia um PNG inteiro do fluxo; false quando o fluxo acaba
        static bool CopyPng(Stream s, Stream o)
        {
            var b = new byte[65536];
            int first = s.ReadByte();
            if (first < 0) return false;
            b[0] = (byte)first;
            Need(s, b, 1, 7);
            o.Write(b, 0, 8);
            while (true)
            {
                Need(s, b, 0, 8);
                o.Write(b, 0, 8);
                bool end = b[4] == 'I' && b[5] == 'E' && b[6] == 'N' && b[7] == 'D';
                long left = (((long)b[0] << 24) | ((long)b[1] << 16) | ((long)b[2] << 8) | b[3]) + 4; // dados + CRC
                while (left > 0)
                {
                    int n = (int)Math.Min(left, b.Length);
                    Need(s, b, 0, n);
                    o.Write(b, 0, n);
                    left -= n;
                }
                if (end) return true;
            }
        }

        static void Need(Stream s, byte[] b, int offset, int count)
        {
            while (count > 0)
            {
                int n = s.Read(b, offset, count);
                if (n <= 0) throw new EndOfStreamException("leitura interrompida");
                offset += n; count -= n;
            }
        }

        Process Launch(string exe, string args, string dir, bool stdin, StringBuilder err)
        {
            var psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.RedirectStandardInput = stdin;
            if (dir != null) psi.WorkingDirectory = dir;
            var p = new Process();
            p.StartInfo = psi;
            p.ErrorDataReceived += delegate(object o, DataReceivedEventArgs e)
            {
                if (e.Data != null) lock (err) { if (err.Length < 20000) err.AppendLine(e.Data); }
            };
            lock (gate)
            {
                if (cancelled) throw new OperationCanceledException();
                p.Start();
                running.Add(p);
            }
            p.BeginErrorReadLine();
            return p;
        }

        static void Drain(StreamReader r)
        {
            var t = new Thread(delegate() { try { r.ReadToEnd(); } catch (Exception) { } });
            t.IsBackground = true;
            t.Start();
        }

        void KillAll()
        {
            lock (gate)
            {
                foreach (var p in running)
                {
                    try { if (!p.HasExited) { p.Kill(); p.WaitForExit(2000); } } catch (Exception) { }
                }
                running.Clear();
            }
        }

        void DeleteWork()
        {
            for (int i = 0; i < 5 && work != null && Directory.Exists(work); i++)
            {
                try { Directory.Delete(work, true); } catch (Exception) { Thread.Sleep(100); }
            }
        }

        void Report(int n) { if (Progress != null) Progress(Math.Min(n, TotalFrames)); }

        static string Last(StringBuilder sb, string fallback)
        {
            string text;
            lock (sb) text = sb.ToString().Trim();
            if (text.Length == 0) return fallback;
            var lines = text.Split('\n');
            return lines[lines.Length - 1].Trim();
        }

        static string Num(double d) { return d.ToString("0.###", CultureInfo.InvariantCulture); }
        static string Q(string s) { return "\"" + s + "\""; }
    }
}
