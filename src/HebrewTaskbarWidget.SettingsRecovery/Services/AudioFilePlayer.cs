using Windows.Media.Core;
using Windows.Media.Playback;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>
    /// נגן קובץ שמע יחיד מעל Windows.Media.Playback.MediaPlayer, עם אותו ממשק שהיה ל-MediaPlayer של WPF
    /// (Open/Play/Stop/Close, MediaEnded/MediaFailed). האירועים מגיעים מחוט רקע, ואחרי Close לא נשלחים עוד.
    /// </summary>
    internal sealed class AudioFilePlayer
    {
        private readonly MediaPlayer _player = new() { AutoPlay = false };
        private int _closed;

        public event EventHandler? MediaEnded;
        public event EventHandler? MediaFailed;

        public AudioFilePlayer()
        {
            _player.MediaEnded += (_, _) => Raise(MediaEnded);
            _player.MediaFailed += (_, e) =>
            {
                ErrorLog.Write("Audio", new IOException($"{e.Error}: {e.ErrorMessage}"));
                Raise(MediaFailed);
            };
        }

        /// <summary>זורק FileNotFoundException אם הקובץ חסר; הקוראים תופסים.</summary>
        public void Open(Uri fileUri)
        {
            if (fileUri.IsFile && !File.Exists(fileUri.LocalPath))
            {
                throw new FileNotFoundException("קובץ שמע לא נמצא", fileUri.LocalPath);
            }

            _player.Source = MediaSource.CreateFromUri(fileUri);
        }

        public void Play()
        {
            if (Volatile.Read(ref _closed) == 0)
            {
                _player.Play();
            }
        }

        public void Stop()
        {
            if (Volatile.Read(ref _closed) == 0)
            {
                _player.Pause();
            }
        }

        public void Close()
        {
            if (Interlocked.Exchange(ref _closed, 1) == 0)
            {
                _player.Dispose();
            }
        }

        private void Raise(EventHandler? handler)
        {
            if (Volatile.Read(ref _closed) == 0)
            {
                handler?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
