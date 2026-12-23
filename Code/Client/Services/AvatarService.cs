using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;

namespace Chat.Client.Services
{
    public sealed class AvatarService : IDisposable
    {
        public const int MinAvatarId = 0;
        public const int MaxAvatarId = 7;
        public const int DefaultAvatarId = 0;
        public const int AvatarCount = MaxAvatarId - MinAvatarId + 1;

        private const string ResourcePrefix = "Chat.Client.Resources.Avatars.";
        private static readonly Assembly ResourceAssembly = typeof(AvatarService).Assembly;

        private readonly Image?[] _cache = new Image?[AvatarCount];
        private readonly object _lock = new();
        private Image? _fallbackPlaceholder;
        private bool _disposed;

        public static bool IsValidAvatarId(int avatarId)
            => avatarId is >= MinAvatarId and <= MaxAvatarId;

        public Image GetAvatar(int avatarId)
        {
            int safeId = IsValidAvatarId(avatarId) ? avatarId : DefaultAvatarId;

            lock (_lock)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_cache[safeId] is Image cached)
                    return cached;

                Image? loaded = TryLoadFromResource(safeId);
                if (loaded is not null)
                {
                    _cache[safeId] = loaded;
                    return loaded;
                }

                if (safeId != DefaultAvatarId)
                {
                    Debug.WriteLine($"[AvatarService] Missing avatar_{safeId}.png, fallback to avatar_0.png.");
                    if (_cache[DefaultAvatarId] is Image defaultCached)
                        return defaultCached;

                    Image? defaultLoaded = TryLoadFromResource(DefaultAvatarId);
                    if (defaultLoaded is not null)
                    {
                        _cache[DefaultAvatarId] = defaultLoaded;
                        return defaultLoaded;
                    }
                }

                Debug.WriteLine("[AvatarService] Missing default avatar_0.png, using generated placeholder.");
                return _fallbackPlaceholder ??= CreatePlaceholderImage();
            }
        }

        private Image? TryLoadFromResource(int avatarId)
        {
            string resourceName = $"{ResourcePrefix}avatar_{avatarId}.png";
            using Stream? stream = ResourceAssembly.GetManifestResourceStream(resourceName);
            if (stream is null)
                return null;

            try
            {
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                ms.Position = 0;
                using var temp = Image.FromStream(ms);
                return new Bitmap(temp);
            }
            catch (Exception ex) when (
                ex is ArgumentException or
                IOException or
                BadImageFormatException or
                OutOfMemoryException)
            {
                Debug.WriteLine($"[AvatarService] Failed to load resource {resourceName}: {ex.Message}");
                return null;
            }
        }

        private static Image CreatePlaceholderImage()
        {
            var bmp = new Bitmap(64, 64);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.LightGray);
            using var pen = new Pen(Color.DarkGray, 2);
            g.DrawRectangle(pen, 1, 1, 61, 61);
            return bmp;
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed) return;
                _disposed = true;

                for (int i = 0; i < _cache.Length; i++)
                {
                    _cache[i]?.Dispose();
                    _cache[i] = null;
                }

                _fallbackPlaceholder?.Dispose();
                _fallbackPlaceholder = null;
            }
        }
    }
}