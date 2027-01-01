using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The pictures of a -hands run: the finished frame, HUD and menus included, made small on the graphics card and written as a JPEG
    /// on another thread. The system's cursor is not part of a frame, so an arrow is drawn where it stands while the game shows one.
    /// </summary>
    public sealed class HandsEyes : IDisposable
    {
        const int Quality = 85;
        readonly ConcurrentBag<byte[]> _pool = new ConcurrentBag<byte[]>();
        readonly List<Task> _writing = new List<Task>();
        RenderTexture _screen, _small;
        int _failed;

        /// <summary>Pictures that could not be written since the last Settle.</summary>
        public int Failed => Volatile.Read(ref _failed);

        static bool Ensure(ref RenderTexture rt, int w, int h)
        {
            if (rt != null && rt.width == w && rt.height == h) return true;
            if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Hands " + w + "x" + h };
            return rt.Create();
        }

        /// <summary>The frame just drawn, into file. Call after WaitForEndOfFrame. arrow: the cursor in window pixels from the bottom left.</summary>
        public void Take(string file, int wide, Vector2? arrow)
        {
            int w = wide, h = Mathf.Max(2, Mathf.RoundToInt(wide * Screen.height / (float)Screen.width / 2f) * 2);
            if (!Ensure(ref _screen, Screen.width, Screen.height) || !Ensure(ref _small, w, h)) { Interlocked.Increment(ref _failed); return; }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_screen);
            if (MomentRecorder.FlipScreenCapture) Graphics.Blit(_screen, _small, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(_screen, _small);
            float k = w / (float)Screen.width;
            int ax = arrow.HasValue ? Mathf.RoundToInt(arrow.Value.x * k) : -1, ay = arrow.HasValue ? Mathf.RoundToInt(arrow.Value.y * k) : -1;
            AsyncGPUReadback.Request(_small, 0, TextureFormat.RGBA32, req =>
            {
                if (req.hasError) { Interlocked.Increment(ref _failed); return; }
                int bytes = w * h * 4;
                if (!_pool.TryTake(out byte[] buf) || buf.Length != bytes) buf = new byte[bytes];
                req.GetData<byte>().CopyTo(buf);
                _writing.Add(Task.Run(() => Write(file, buf, w, h, ax, ay)));
            });
        }

        void Write(string file, byte[] rgba, int w, int h, int ax, int ay)
        {
            try
            {
                if (ax >= 0) Arrow(rgba, w, h, ax, ay);
                File.WriteAllBytes(file, ImageConversion.EncodeArrayToJPG(rgba, GraphicsFormat.R8G8B8A8_UNorm, (uint)w, (uint)h, 0, Quality));
            }
            catch (Exception e)
            {
                if (Interlocked.Increment(ref _failed) <= 3) Debug.LogWarning($"{PlayerHands.LogTag} picture not written: {e.Message}");
            }
            _pool.Add(rgba);
        }

        /// <summary>A white arrow with a dark edge, its tip at (ax, ay); the first row of the bytes is the bottom of the picture. Pure (tests).</summary>
        public static void Arrow(byte[] rgba, int w, int h, int ax, int ay)
        {
            const int Long = 16;
            for (int down = 0; down <= Long; down++)
            {
                int reach = down <= 11 ? down : 3 + (Long - down) / 2;
                for (int right = 0; right <= reach; right++)
                {
                    int x = ax + right, y = ay - down;
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    byte v = (byte)(right == 0 || right == reach || down == Long ? 20 : 255);
                    int i = (y * w + x) * 4;
                    rgba[i] = rgba[i + 1] = rgba[i + 2] = v;
                    rgba[i + 3] = 255;
                }
            }
        }

        /// <summary>Waits until every picture asked for is on the disk; returns how many could not be written.</summary>
        public int Settle()
        {
            AsyncGPUReadback.WaitAllRequests();
            if (!Task.WaitAll(_writing.ToArray(), 20000)) Interlocked.Increment(ref _failed);
            _writing.Clear();
            return Interlocked.Exchange(ref _failed, 0);
        }

        public void Dispose()
        {
            if (_screen != null) _screen.Release();
            if (_small != null) _small.Release();
        }
    }
}
