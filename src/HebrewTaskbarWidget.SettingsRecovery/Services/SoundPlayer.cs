using System.Runtime.InteropServices;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>WAV מהזיכרון דרך winmm PlaySound, בלי חבילה נוספת. צליל חדש מחליף את הקודם.
    /// הזיכרון של הצליל המתנגן נשמר עד שהוא מוחלף או עד Stop.</summary>
    internal sealed partial class SoundPlayer
    {
        private const uint SND_ASYNC = 0x0001, SND_NODEFAULT = 0x0002, SND_MEMORY = 0x0004;
        private static readonly object Gate = new();
        private static IntPtr _playingBuffer;

        private readonly byte[] _wav;

        public SoundPlayer(Stream wavStream)
        {
            using var copy = new MemoryStream();
            wavStream.CopyTo(copy);
            _wav = copy.ToArray();
        }

        /// <summary>נשמר לתאימות עם SoundPlayer; הנתונים כבר בזיכרון.</summary>
        public void Load()
        {
        }

        public void Play()
        {
            IntPtr buffer = Marshal.AllocHGlobal(_wav.Length);
            Marshal.Copy(_wav, 0, buffer, _wav.Length);
            lock (Gate)
            {
                if (!PlaySoundW(buffer, IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT))
                {
                    Marshal.FreeHGlobal(buffer);
                    return;
                }

                // הצליל הקודם הוחלף ונעצר, אפשר לשחרר את הזיכרון שלו
                IntPtr previous = _playingBuffer;
                _playingBuffer = buffer;
                if (previous != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(previous);
                }
            }
        }

        public void Stop()
        {
            lock (Gate)
            {
                _ = PlaySoundW(IntPtr.Zero, IntPtr.Zero, 0);
                if (_playingBuffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_playingBuffer);
                    _playingBuffer = IntPtr.Zero;
                }
            }
        }

        [LibraryImport("winmm.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool PlaySoundW(IntPtr sound, IntPtr module, uint flags);
    }
}
