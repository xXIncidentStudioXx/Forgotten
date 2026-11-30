// =====================================================================================
// TEMPORARY - MARKED FOR TERMINATION. NOT PART OF THE REAL GAME / DEMO.
// Dev-only footage tool (F8 records). It only compiles in the Unity Editor and Development
// Builds, so it is automatically left out of release/demo builds.
// TO REMOVE: delete this file (and its .meta). Nothing else references it.
// =====================================================================================
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace Forgotten.Blocks
{
    /// <summary>
    /// Video capture from inside the game (2026-11-23, user: "Recording in game").
    /// F8 starts and stops it. Frames (with the HUD) are read back from the screen and piped to ffmpeg,
    /// which writes an H.264 .mp4; the game's sound is tapped off the audio listener into a .wav and
    /// muxed in when you stop. Files go to Videos/Forgotten.
    /// Needs ffmpeg.exe: next to the game (the project folder in the editor), in Videos/Forgotten, in the
    /// persistent data folder, or on PATH. Standalone: it attaches itself on load, no other file changes.
    /// </summary>
    public class GameRecorder : MonoBehaviour
    {
        const int Fps = 30;
        const int MaxWidth = 1920;        // wider screens are scaled down to this
        const int MaxQueue = 30;          // frames waiting for ffmpeg; beyond that frames are dropped
        const float LeadIn = 1.2f;        // the "recording" message shows this long before frames are taken
        const bool FlipVertical = false;  // (this Unity/DX11 setup already gives the right way up; set true if it comes out upside down)
        static readonly Key RecordKey = Key.F8;

        static GameRecorder instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Game Recorder");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameRecorder>();
        }

        class Frame { public byte[] data; public int copies; }

        volatile int state;               // 0 idle, 1 recording, 2 saving
        string pending;                   // a message from the saving thread
        RenderTexture rt;                 // what is read back (scaled to w x h)
        RenderTexture full;               // the whole screen, when it is wider than MaxWidth
        int w, h;
        volatile int inFlight;
        double lastCallback;
        int asked, got, resets;
        Coroutine capturing;
        Process ff;
        Thread writer;
        BlockingCollection<Frame> queue;
        readonly ConcurrentBag<byte[]> pool = new ConcurrentBag<byte[]>();
        WavSink sink;
        AudioTap tap;
        string tmpVideo, tmpWav, finalPath;
        string toast;
        float toastUntil;
        GUIStyle style, shadow;

        void Say(string s, float seconds) { toast = s; toastUntil = Time.unscaledTime + seconds; Debug.Log("[GameRecorder] " + s); }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb[RecordKey].wasPressedThisFrame)
            {
                if (state == 0) Begin();
                else if (state == 1) End();
                else if (state == 2) Say("STILL SAVING THE LAST RECORDING", 3f);
            }
            string p = Interlocked.Exchange(ref pending, null);
            if (p != null) Say(p, 7f);
        }

        void OnDestroy()
        {
            if (rt != null) { rt.Release(); Destroy(rt); }   // (Release frees the GPU copy only - Destroy the object too, 2026-11-27 cleanup)
            if (full != null) { full.Release(); Destroy(full); }
        }

        static string OutDir()
        {
            string dir;
#if UNITY_EDITOR
            dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings"));   // in the editor: <project>/Recordings
#else
            try { dir = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos); } catch { dir = ""; }
            if (string.IsNullOrEmpty(dir)) dir = Application.persistentDataPath;
            dir = Path.Combine(dir, "Forgotten");
#endif
            try { Directory.CreateDirectory(dir); } catch { }
            return dir;
        }

        static string FindFfmpeg(string outDir)
        {
            string[] spots =
            {
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ffmpeg.exe")),
                Path.Combine(outDir, "ffmpeg.exe"),
                Path.Combine(Application.persistentDataPath, "ffmpeg.exe"),
            };
            foreach (var s in spots) if (File.Exists(s)) return s;
            // an unzipped ffmpeg build (ffmpeg*/bin/ffmpeg.exe) on the desktop or in Downloads
            foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads") })
            {
                try
                {
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    foreach (var d in Directory.GetDirectories(root, "ffmpeg*"))
                    {
                        string f = Path.Combine(d, "bin", "ffmpeg.exe");
                        if (File.Exists(f)) return f;
                    }
                }
                catch { }
            }
            try
            {
                var psi = new ProcessStartInfo("ffmpeg", "-version")
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                };
                using (var p = Process.Start(psi))
                {
                    p.StandardOutput.ReadToEnd();
                    if (p.WaitForExit(3000) && p.ExitCode == 0) return "ffmpeg";
                }
            }
            catch { }
            return null;
        }

        void Begin()
        {
            state = 3;
            StartCoroutine(Probe());
        }

        /// <summary>Takes one screenshot to learn the size the screen really captures at (it need not equal Screen.width x Screen.height in the editor).</summary>
        IEnumerator Probe()
        {
            yield return new WaitForEndOfFrame();
            int sw = Screen.width, sh = Screen.height;
            try
            {
                var t = ScreenCapture.CaptureScreenshotAsTexture();
                if (t != null) { sw = t.width; sh = t.height; Destroy(t); }
            }
            catch (Exception e) { Debug.LogWarning("[GameRecorder] size probe failed: " + e.Message); }
            Debug.Log("[GameRecorder] Screen " + Screen.width + "x" + Screen.height + ", captured " + sw + "x" + sh);
            state = 0;
            BeginWith(sw, sh);
        }

        void BeginWith(int sw, int sh)
        {
            string dir = OutDir();
            string exe = FindFfmpeg(dir);
            if (exe == null) { Say("RECORDING NEEDS ffmpeg.exe - put it in " + dir, 8f); return; }

            float scale = Mathf.Min(1f, MaxWidth / (float)sw);
            w = ((int)(sw * scale)) & ~1;
            h = ((int)(sh * scale)) & ~1;
            if (w < 2 || h < 2) return;
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
                rt.Create();
                while (pool.TryTake(out _)) { }
            }
            if (full != null && (full.width != sw || full.height != sh || (w == sw && h == sh)))
            {
                full.Release(); Destroy(full);
                full = null;
            }
            if (full == null && (w != sw || h != sh))
            {
                full = new RenderTexture(sw, sh, 0, RenderTextureFormat.ARGB32);
                full.Create();
            }

            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            finalPath = Path.Combine(dir, "Forgotten_" + stamp + ".mp4");
            tmpVideo = Path.Combine(dir, "Forgotten_" + stamp + ".tmp.mp4");
            tmpWav = Path.Combine(dir, "Forgotten_" + stamp + ".tmp.wav");

            string args = "-y -f rawvideo -pix_fmt rgba -s " + w + "x" + h + " -framerate " + Fps + " -i - "
                + (FlipVertical ? "-vf vflip " : "")
                + "-c:v libx264 -preset veryfast -crf 20 -pix_fmt yuv420p \"" + tmpVideo + "\"";
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true,
                };
                ff = Process.Start(psi);
                ff.ErrorDataReceived += (s, e) => { };
                ff.OutputDataReceived += (s, e) => { };
                ff.BeginErrorReadLine();
                ff.BeginOutputReadLine();
            }
            catch (Exception e)
            {
                ff = null;
                Say("COULD NOT START ffmpeg: " + e.Message, 6f);
                return;
            }

            queue = new BlockingCollection<Frame>(MaxQueue);
            var q = queue; var stdin = ff.StandardInput.BaseStream;
            writer = new Thread(() =>
            {
                bool ok = true;
                foreach (var f in q.GetConsumingEnumerable())
                {
                    if (ok)
                    {
                        try { for (int i = 0; i < f.copies; i++) stdin.Write(f.data, 0, f.data.Length); }
                        catch { ok = false; }
                    }
                    pool.Add(f.data);
                }
            }) { IsBackground = true };
            writer.Start();

            sink = null; tap = null;
            var listener = UnityEngine.Object.FindAnyObjectByType<AudioListener>();
            if (listener != null)
            {
                try
                {
                    sink = new WavSink(tmpWav, AudioSettings.outputSampleRate);
                    tap = listener.gameObject.AddComponent<AudioTap>();
                    tap.sink = sink;
                }
                catch (Exception e) { Debug.LogWarning("[GameRecorder] no sound: " + e.Message); sink = null; }
            }

            inFlight = 0; asked = 0; got = 0; resets = 0; lastCallback = Time.unscaledTimeAsDouble;
            state = 1;
            Say("RECORDING - F8 TO STOP", LeadIn - 0.1f);
            capturing = StartCoroutine(Capture());
        }

        IEnumerator Capture()
        {
            var wait = new WaitForEndOfFrame();
            double t0 = Time.unscaledTimeAsDouble + LeadIn;
            long sent = 0;
            bool started = false;
            while (state == 1)
            {
                yield return wait;
                if (state != 1) break;
                double now = Time.unscaledTimeAsDouble;
                if (now < t0) continue;
                if (!started) { started = true; if (sink != null) sink.On = true; }
                long due = (long)((now - t0) * Fps) + 1 - sent;
                // after a long freeze (the world loading) readbacks can be lost: don't wait on them forever
                if (inFlight >= 4 && now - lastCallback > 1.5) { inFlight = 0; resets++; }
                // the audio listener's object can be replaced (a scene change): hook onto the new one
                if (sink != null && tap == null)
                {
                    var l = UnityEngine.Object.FindAnyObjectByType<AudioListener>();
                    if (l != null) { tap = l.gameObject.AddComponent<AudioTap>(); tap.sink = sink; }
                }
                if (due <= 0 || inFlight >= 4) continue;
                sent += due;
                int copies = (int)Math.Min(due, 150);   // a freeze is held as a still frame, up to 5 s
                if (full != null)
                {
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(full);   // the whole screen, then scaled down
                    Graphics.Blit(full, rt);
                }
                else ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);
                inFlight++; asked++;
                AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, req => OnFrame(req, copies));
            }
        }

        void OnFrame(AsyncGPUReadbackRequest req, int copies)
        {
            inFlight--; got++; lastCallback = Time.unscaledTimeAsDouble;
            var q = queue;
            if (req.hasError || q == null || q.IsAddingCompleted) return;
            int size = w * h * 4;
            if (!pool.TryTake(out var buf) || buf.Length != size) buf = new byte[size];
            req.GetData<byte>().CopyTo(buf);
            try { if (!q.TryAdd(new Frame { data = buf, copies = copies })) pool.Add(buf); }
            catch (InvalidOperationException) { }
        }

        void End()
        {
            state = 2;
            if (capturing != null) StopCoroutine(capturing);
            capturing = null;
            Debug.Log("[GameRecorder] frames asked " + asked + ", got " + got + ", still in flight " + inFlight + ", stuck resets " + resets);
            if (sink != null) sink.On = false;
            if (tap != null) Destroy(tap);
            tap = null;
            Say("SAVING...", 60f);

            var proc = ff; var q = queue; var wr = writer; var snk = sink;
            string vid = tmpVideo, wav = tmpWav, fin = finalPath;
            Task.Run(() =>
            {
                string msg;
                try
                {
                    q.CompleteAdding();
                    wr.Join();
                    try { proc.StandardInput.Close(); } catch { }
                    if (!proc.WaitForExit(120000)) { try { proc.Kill(); } catch { } }
                    bool haveVideo = File.Exists(vid) && new FileInfo(vid).Length > 0;
                    bool haveAudio = snk != null && snk.Finish();
                    if (!haveVideo) msg = "RECORDING FAILED - ffmpeg wrote nothing";
                    else if (haveAudio && Mux(proc.StartInfo.FileName, vid, wav, fin))
                    {
                        TryDelete(vid); TryDelete(wav);
                        msg = "SAVED " + fin;
                    }
                    else
                    {
                        if (File.Exists(fin)) TryDelete(fin);
                        File.Move(vid, fin);
                        TryDelete(wav);
                        msg = haveAudio ? "SAVED (without sound) " + fin : "SAVED " + fin;
                    }
                }
                catch (Exception e) { msg = "RECORDING FAILED: " + e.Message; }
                Interlocked.Exchange(ref pending, msg);
                state = 0;
            });
            ff = null; writer = null; queue = null; sink = null;
        }

        static bool Mux(string exe, string vid, string wav, string fin)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, "-y -i \"" + vid + "\" -i \"" + wav + "\" -c:v copy -c:a aac -b:a 192k \"" + fin + "\"")
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardError = true, RedirectStandardOutput = true,
                };
                using (var p = Process.Start(psi))
                {
                    p.ErrorDataReceived += (s, e) => { };
                    p.OutputDataReceived += (s, e) => { };
                    p.BeginErrorReadLine();
                    p.BeginOutputReadLine();
                    return p.WaitForExit(120000) && p.ExitCode == 0 && File.Exists(fin);
                }
            }
            catch { return false; }
        }

        static void TryDelete(string p) { try { File.Delete(p); } catch { } }

        void OnGUI()
        {
            if (toast == null || Time.unscaledTime >= toastUntil) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.LowerCenter, wordWrap = true };
                style.normal.textColor = new Color(1f, 0.85f, 0.85f, 0.95f);
                shadow = new GUIStyle(style);
                shadow.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            }
            var r = new Rect(Screen.width * 0.1f, Screen.height - 90f, Screen.width * 0.8f, 60f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), toast, shadow);
            GUI.Label(r, toast, style);
        }

        /// <summary>Sits on the audio listener's object while recording and hands what the game plays to the sink.</summary>
        class AudioTap : MonoBehaviour
        {
            public WavSink sink;
            void OnAudioFilterRead(float[] data, int channels)
            {
                var s = sink;
                if (s != null) s.Push(data, channels);
            }
        }

        /// <summary>Writes 16-bit PCM from the audio thread to a .wav on its own thread.</summary>
        class WavSink
        {
            readonly FileStream fs;
            readonly BlockingCollection<byte[]> q = new BlockingCollection<byte[]>();
            readonly Thread t;
            readonly int rate;
            volatile int ch;
            long bytes;
            public volatile bool On;

            public WavSink(string path, int rate)
            {
                this.rate = rate;
                fs = new FileStream(path, FileMode.Create, FileAccess.Write);
                fs.Write(new byte[44], 0, 44);
                t = new Thread(() =>
                {
                    foreach (var b in q.GetConsumingEnumerable()) { fs.Write(b, 0, b.Length); bytes += b.Length; }
                }) { IsBackground = true };
                t.Start();
            }

            public void Push(float[] d, int channels)
            {
                if (!On) return;
                ch = channels;
                var b = new byte[d.Length * 2];
                for (int i = 0; i < d.Length; i++)
                {
                    short v = (short)(Math.Min(Math.Max(d[i], -1f), 1f) * 32767f);
                    b[2 * i] = (byte)v;
                    b[2 * i + 1] = (byte)(v >> 8);
                }
                try { q.Add(b); } catch (InvalidOperationException) { }
            }

            /// <summary>Closes the file with a proper header; false if no sound arrived.</summary>
            public bool Finish()
            {
                On = false;
                q.CompleteAdding();
                t.Join();
                bool any = bytes > 0 && ch > 0;
                if (any)
                {
                    fs.Seek(0, SeekOrigin.Begin);
                    var bw = new BinaryWriter(fs);
                    bw.Write(new[] { 'R', 'I', 'F', 'F' });
                    bw.Write((int)(36 + bytes));
                    bw.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                    bw.Write(16);
                    bw.Write((short)1);
                    bw.Write((short)ch);
                    bw.Write(rate);
                    bw.Write(rate * ch * 2);
                    bw.Write((short)(ch * 2));
                    bw.Write((short)16);
                    bw.Write(new[] { 'd', 'a', 't', 'a' });
                    bw.Write((int)bytes);
                    bw.Flush();
                }
                fs.Close();
                return any;
            }
        }
    }
}
#endif
